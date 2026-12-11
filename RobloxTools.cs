using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Net;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;

[assembly: AssemblyVersion("1.5.0.0")]
sealed class RobloxTools : Form {
    readonly CheckBox jump = new CheckBox { Text = "자동 점프 켜기 (2~6초 간격)", AutoSize = true };
    readonly CheckBox cover = new CheckBox { Text = "게임 화면 가리기", AutoSize = true };
    readonly CheckBox move = new CheckBox { Text = "가림막 이동 및 크기 조절", Checked = true, AutoSize = true };
    readonly Label status = new Label { Text = "OFF", ForeColor = Color.Firebrick, AutoSize = true };
    readonly Label coverStatus = new Label { Text = "OFF", ForeColor = Color.Firebrick, AutoSize = true };
    readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000 };
    readonly Icon off = MakeIcon(Color.Firebrick, "−"), on = MakeIcon(Color.SeaGreen, "▶"),
        waiting = MakeIcon(Color.DarkGoldenrod, "Ⅱ"), errorIcon = MakeIcon(Color.Firebrick, "!");
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static Icon MakeIcon(Color color, string mark) {
        using (var bitmap = new Bitmap(32,32))
        using (var g = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(color))
        using (var font = new Font("Segoe UI Symbol", 18, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(brush, 1, 1, 30, 30);
            g.DrawString(mark, font, Brushes.White, new RectangleF(0,0,32,32), format);
            var handle = bitmap.GetHicon();
            try { using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
            finally { DestroyIcon(handle); }
        }
    }
    readonly Label retry = new Label { Text = "Roblox 창을 확인한 뒤 자동 점프를 다시 켜세요.", AutoSize = true, Visible = false };
    readonly BlindWindow blind = new BlindWindow {
        FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, BackColor = Color.Black,
        TopMost = true, ClientSize = new Size(640,360), MinimumSize = new Size(32,32)
    };
    readonly Timer timer = new Timer { Interval = 200 };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly NotifyIcon updateNotice = new NotifyIcon { Icon = SystemIcons.Information };
    readonly Timer updateTimer = new Timer { Interval = 6 * 60 * 60 * 1000 };
    readonly ToolStripMenuItem updateLink = new ToolStripMenuItem { Visible = false };
    const string ReleasePage = "https://github.com/YoungsikMoon/roblox-jump-blind/releases/latest";
    Version notifiedVersion = typeof(RobloxTools).Assembly.GetName().Version;
    bool checkingUpdate;
    readonly Random random = new Random();
    readonly Stopwatch clock = Stopwatch.StartNew();
    long nextJump;
    string lastInput;
    bool failed;
    Form closeDialog;
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr owner, uint command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    readonly System.Threading.EventWaitHandle reopen;
    const string FocusHint = "트레이로 숨긴 뒤 Alt+Tab으로 Roblox를 선택하거나 게임 화면을 클릭하세요. Roblox가 활성 창일 때만 자동 점프합니다.";
    static readonly string[] topics = { "자동 점프", "화면 가림막", "이동 및 크기 조절", "트레이와 종료" };
    static readonly string[] notes = {
        "Roblox가 최상단 활성 창이어야 합니다.\n게임을 클릭한 뒤 실제로 점프하는지 확인하세요.\n\n초록 ▶ 입력 중　 노랑 Ⅱ 대기\n빨강 − 꺼짐　 빨강 ! 입력 실패",
        "가림막을 켜면 게임 화면을 덮습니다.\nRoblox가 있는 가상 데스크톱에서만 표시됩니다.",
        "왼쪽 위 원을 끌면 위치가 바뀝니다.\n오른쪽 아래 빗금을 끌면 크기가 바뀝니다.\n이동 모드를 끄면 손잡이가 숨겨집니다.",
        "숨긴 뒤 Alt+Tab으로 Roblox를 선택하세요.\n트레이 아이콘에 마우스를 올리면 상태가 보입니다.\n\n더블클릭하면 제어 창을 다시 엽니다.\n완전히 끝내려면 트레이 메뉴에서 프로그램 종료를 선택하세요."
    };
    Button Hint(int topic) {
        var button = new Button { Text = "?", AccessibleName = topics[topic] + " 설명", Size = new Size(28,28) };
        tips.SetToolTip(button, notes[topic]);
        button.Click += delegate { tips.Show(notes[topic], button, 0, button.Height, 15000); };
        return button;
    }
    static Control Row(params Control[] controls) {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        foreach (var control in controls) { control.Anchor = AnchorStyles.Left; row.Controls.Add(control); }
        return row;
    }
    void ShowHelp() {
        using (var dialog = new Form { Text = "사용법 도움말", Font = Font, StartPosition = FormStartPosition.CenterParent,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false }) {
            var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 310, AccessibleName = "도움말 주제" };
            list.Items.AddRange(topics);
            var body = new Label { AutoSize = true, MaximumSize = new Size(420,0), MinimumSize = new Size(350,128) };
            list.SelectedIndexChanged += delegate { body.Text = notes[list.SelectedIndex]; };
            list.SelectedIndex = 0;
            var done = new Button { Text = "닫기", DialogResult = DialogResult.OK };
            dialog.Controls.Add(Section("도움말 주제", list, body, done));
            dialog.CancelButton = done;
            dialog.ShowDialog(this);
        }
    }

    RobloxTools(System.Threading.EventWaitHandle reopen) {
        this.reopen = reopen;
        Text = "Roblox 점프와 가림막";
        Font = new Font("Malgun Gothic", 10);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Control;
        var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(18) };
        var help = new Button { Text = "사용법 도움말", AutoSize = true };
        help.Click += delegate { ShowHelp(); };
        var hide = new Button { Text = "트레이로 숨기기", AutoSize = true };
        hide.Click += delegate { HideToTray(); };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        actions.Controls.AddRange(new Control[] { hide, Hint(3), help });
        layout.Controls.Add(Section("자동 점프", Row(jump, Hint(0), status), retry));
        layout.Controls.Add(Section("화면 가림막", Row(cover, Hint(1), coverStatus), Row(move, Hint(2))));
        layout.Controls.Add(actions);
        Controls.Add(layout);
        move.CheckedChanged += delegate { blind.MoveMode = move.Checked; blind.Invalidate(); };
        move.Enabled = false;
        cover.CheckedChanged += delegate { move.Enabled = cover.Checked; };
        jump.CheckedChanged += delegate {
            nextJump = 0;
            if (jump.Checked) { failed = false; retry.Visible = false; lastInput = null; }
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("창 열기", null, delegate { RestoreWindow(); });
        menu.Items.Add(updateLink);
        updateLink.Click += delegate { OpenRelease(); };
        updateNotice.BalloonTipClicked += delegate { OpenRelease(); };
        updateNotice.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenRelease(); };
        menu.Items.Add("프로그램 종료", null, delegate { Application.Exit(); });
        tray.Icon = off;
        tray.Text = status.Text;
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { RestoreWindow(); };
        tray.Visible = true;
        Resize += delegate { if (WindowState == FormWindowState.Minimized) HideToTray(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (e.CloseReason != CloseReason.UserClosing) return;
            var choice = ChooseCloseAction();
            e.Cancel = choice != DialogResult.OK;
            if (choice == DialogResult.Retry) HideToTray();
        };
        timer.Tick += Tick;
        timer.Start();
    }
    void OpenRelease() {
        updateNotice.Visible = false;
        try { Process.Start(new ProcessStartInfo(ReleasePage) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { MessageBox.Show("브라우저에서 다음 주소를 열어 주세요.\n" + ReleasePage, "최신 릴리즈"); }
    }
    static Version ParseRelease(string json) {
        var fields = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
        object tag;
        Version version;
        if (fields == null || !fields.TryGetValue("tag_name", out tag) || !(tag is string) ||
            !Version.TryParse(((string)tag).TrimStart('v','V'), out version)) return null;
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }
    async void CheckUpdate(object sender, EventArgs e) {
        if (checkingUpdate) return;
        checkingUpdate = true;
        try {
            using (var client = new WebClient()) {
                client.Headers[HttpRequestHeader.UserAgent] = "RobloxJumpBlind/" + typeof(RobloxTools).Assembly.GetName().Version;
                var json = await client.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/YoungsikMoon/roblox-jump-blind/releases/latest"));
                if (!IsDisposed && !Disposing) NotifyUpdate(ParseRelease(json));
            }
        } catch (WebException) { /* Offline or rate limited; retry on the next scheduled check. */ }
          catch (ArgumentException) { /* Unexpected release metadata. */ }
          catch (InvalidOperationException) { /* Invalid or incomplete response. */ }
        finally { checkingUpdate = false; }
    }
    void NotifyUpdate(Version latest) {
        if (latest == null || latest <= notifiedVersion) return;
        notifiedVersion = latest;
        string title = "새 버전 v" + latest.ToString(latest.Revision == 0 ? 3 : 4);
        updateLink.Text = title + " · GitHub에서 보기";
        updateLink.Visible = true;
        updateNotice.Text = title;
        updateNotice.Visible = true;
        updateNotice.ShowBalloonTip(8000, title, "클릭하면 GitHub 최신 릴리즈 페이지를 엽니다.", ToolTipIcon.Info);
    }
    static Control Section(string title, params Control[] items) {
        var panel = new FlowLayoutPanel { AutoSize = true, MinimumSize = new Size(390, 0),
            FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = SystemColors.Window,
            ForeColor = SystemColors.WindowText, Padding = new Padding(14), Margin = new Padding(0, 0, 0, 10) };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font("Malgun Gothic", 13, FontStyle.Bold),
            Margin = new Padding(2, 0, 2, 8) });
        panel.Controls.AddRange(items);
        return panel;
    }
    DialogResult ChooseCloseAction() {
        using (var dialog = new Form { Text = "창을 닫을까요?", Font = Font,
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink }) {
            var body = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, Padding = new Padding(16) };
            body.Controls.Add(new Label { AutoSize = true, Text = "숨기면 설정한 기능이 계속 실행됩니다.\n종료하면 자동 점프와 가림막이 모두 꺼집니다." });
            var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0,12,0,0) };
            var hide = new Button { AutoSize = true, Text = "트레이로 숨기기", DialogResult = DialogResult.Retry };
            var exit = new Button { AutoSize = true, Text = "프로그램 종료", DialogResult = DialogResult.OK };
            var cancel = new Button { AutoSize = true, Text = "취소", DialogResult = DialogResult.Cancel };
            actions.Controls.AddRange(new Control[] { hide, exit, cancel });
            body.Controls.Add(actions);
            dialog.Controls.Add(body);
            dialog.AcceptButton = hide;
            dialog.CancelButton = cancel;
            closeDialog = dialog;
            try { return dialog.ShowDialog(this); }
            finally { closeDialog = null; }
        }
    }
    void HideToTray() {
        if (!Visible) return;
        Hide();
        tray.ShowBalloonTip(6000, "작업 표시줄 트레이로 숨겼습니다",
            "시계 옆 아이콘을 더블클릭하거나 프로그램을 다시 실행하면 창이 열립니다." +
            (jump.Checked ? "\n" + FocusHint : ""), ToolTipIcon.Info);
    }
    void RestoreWindow() {
        if (closeDialog != null && closeDialog.Visible) {
            SetForegroundWindow(closeDialog.Handle);
            return;
        }
        var popup = GetWindow(Handle, 6); // GW_ENABLEDPOPUP also finds a modal that lost focus.
        if (popup != IntPtr.Zero && popup != Handle && IsWindowVisible(popup)) {
            SetForegroundWindow(popup);
            return;
        }
        WindowState = FormWindowState.Normal; Show(); Activate();
    }
    void Tick(object sender, EventArgs e) {
        if (reopen.WaitOne(0)) RestoreWindow();
        bool show = false;
        bool running = false;
        uint focused = 0;
        if (cover.Checked || jump.Checked) {
            foreach (var game in Process.GetProcessesByName("RobloxPlayerBeta")) using (game) {
                try {
                    if (game.HasExited || game.MainWindowHandle == IntPtr.Zero) continue;
                    running = true;
                    if (cover.Checked) show |= blind.OnCurrentDesktop(game.MainWindowHandle);
                    if (jump.Checked && JumpTest.IsForeground((uint)game.Id)) focused = (uint)game.Id;
                } catch (InvalidOperationException) { continue; } // Game exited during enumeration.
            }
        }
        UpdateGameState(running, focused, show, JumpTest.TryJump);
    }
    void UpdateGameState(bool running, uint focused, bool show, Func<uint,bool> send) {
        if (jump.Checked && focused != 0 && clock.ElapsedMilliseconds >= nextJump) {
            try {
                if (send(focused)) {
                    lastInput = "마지막 입력 " + DateTime.Now.ToString("HH:mm:ss");
                    nextJump = clock.ElapsedMilliseconds + random.Next(1900, 5901);
                } else focused = 0;
            } catch (InvalidOperationException) {
                failed = true;
                jump.Checked = false;
                retry.Visible = true;
                tray.ShowBalloonTip(6000, "입력 실패로 중지", retry.Text, ToolTipIcon.Warning);
            }
        }
        string state = "OFF";
        if (failed) state = "입력 실패로 중지";
        else if (jump.Checked) {
            if (!running) state = "Roblox 실행 대기";
            else if (focused == 0) state = "Roblox를 선택하면 재개";
            else state = lastInput;
        }
        if (jump.Checked) state = "ON · " + state;
        if (failed) state = "OFF · " + state;
        var icon = failed ? errorIcon : !jump.Checked ? off : focused == 0 ? waiting : on;
        if (tray.Icon != icon) tray.Icon = icon;
        status.ForeColor = icon == on ? Color.DarkGreen : icon == waiting ? Color.DarkGoldenrod : Color.Firebrick;
        if (status.Text != state) { status.Text = state; tray.Text = state; }
        coverStatus.Text = !cover.Checked ? "OFF" : !running ? "ON · Roblox 실행 대기" :
            show ? "ON" : "ON · 다른 데스크톱에서 숨김";
        coverStatus.ForeColor = cover.Checked ? Color.DarkGreen : Color.Firebrick;
        if (blind.Visible != show) blind.Visible = show;
    }
    protected override void Dispose(bool disposing) {
        if (disposing && !IsDisposed) { updateTimer.Dispose(); updateNotice.Dispose(); timer.Dispose(); tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); blind.Dispose(); tips.Dispose(); off.Dispose(); on.Dispose(); waiting.Dispose(); errorIcon.Dispose(); }
        base.Dispose(disposing);
    }
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles();
        bool test = args.Length == 1 && args[0] == "--self-test";
        bool first;
        using (var signal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset,
                test ? null : @"Local\YoungsikMoon.RobloxJumpBlind.Reopen", out first)) {
            if (!test && !first) {
                using (var self = Process.GetCurrentProcess())
                    foreach (var other in Process.GetProcessesByName(self.ProcessName)) using (other) {
                        if (other.Id != self.Id && other.SessionId == self.SessionId)
                            AllowSetForegroundWindow(other.Id);
                    }
                signal.Set();
                return 0;
            }
            using (var ui = new RobloxTools(signal)) {
            if (test) {
                ui.NotifyUpdate(ParseRelease("{\"tag_name\":\"v1.5.0\"}"));
                if (ui.updateNotice.Visible || ParseRelease("{\"tag_name\":\"v2.0.0-beta\"}") != null) return 8;
                ui.NotifyUpdate(ParseRelease("{\"tag_name\":\"v1.10.0\"}"));
                if (!ui.updateNotice.Visible || !ui.updateLink.Text.Contains("1.10.0")) return 9;
                ui.updateNotice.Visible = false;
                ui.NotifyUpdate(new Version(1,10,0,0));
                if (ui.updateNotice.Visible) return 10;
                ui.move.Checked = false;
                ui.Show();
                ui.HideToTray();
                if (ui.Visible) return 1;
                ui.jump.Checked = ui.cover.Checked = true;
                int sends = 0;
                Func<uint,bool> send = delegate { sends++; return true; };
                ui.UpdateGameState(false, 0, false, send);
                if (ui.tray.Text != "ON · Roblox 실행 대기" || ui.coverStatus.Text != ui.tray.Text || ui.tray.Icon != ui.waiting) return 2;
                ui.UpdateGameState(true, 1, true, send);
                var last = ui.status.Text;
                ui.UpdateGameState(true, 0, false, send);
                if (ui.tray.Text != "ON · Roblox를 선택하면 재개" || ui.coverStatus.Text != "ON · 다른 데스크톱에서 숨김" || ui.tray.Icon != ui.waiting) return 3;
                ui.UpdateGameState(true, 1, true, send);
                if (!last.StartsWith("ON · 마지막 입력 ") || ui.tray.Text != last || sends != 1 || ui.tray.Icon != ui.on) return 4;
                ui.nextJump = 0;
                ui.UpdateGameState(true, 1, true, delegate { throw new InvalidOperationException(); });
                ui.UpdateGameState(false, 0, false, send);
                if (ui.Visible || ui.jump.Checked || ui.tray.Text != "OFF · 입력 실패로 중지" || ui.status.Text != ui.tray.Text || ui.tray.Icon != ui.errorIcon) return 5;
                ui.jump.Checked = true;
                ui.UpdateGameState(false, 0, false, send);
                if (ui.tray.Text != "ON · Roblox 실행 대기") return 6;
                ui.jump.Checked = ui.cover.Checked = false;
                if (ui.move.Enabled || ui.move.Checked) return 7;
                signal.Set();
                ui.Tick(null, EventArgs.Empty);
                return ui.Visible && !ui.blind.MoveMode && !ui.blind.Visible && ui.tray.Visible && ui.tray.Icon == ui.off && !ui.jump.Checked ? 0 : 1;
            }
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ui.Shown += ui.CheckUpdate;
            ui.updateTimer.Tick += ui.CheckUpdate;
            ui.updateTimer.Start();
            Application.Run(ui);
            }
        }
        return 0;
    }
}
