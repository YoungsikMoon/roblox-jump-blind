using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Net;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;

[assembly: AssemblyVersion("1.7.0.0")]
sealed class RobloxTools : Form {
    readonly CheckBox jump = new CheckBox { Text = "자동 점프", AutoSize = true };
    readonly CheckBox cover = new CheckBox { Text = "화면 가림막", AutoSize = true };
    readonly CheckBox move = new CheckBox { Text = "위치·크기 조절", Checked = true, AutoSize = true };
    readonly Label jumpBadge = new Label();
    readonly Label coverBadge = new Label();
    readonly Label status = new Label { AutoSize = true };
    readonly Label coverStatus = new Label { AutoSize = true };
    readonly ToolTip tips = new ToolTip { AutoPopDelay = 6000 };
    readonly Font interfaceFont = new Font("Malgun Gothic", 10);
    readonly Font bold = new Font("Malgun Gothic", 10, FontStyle.Bold);
    enum TrayMark { Off, On, Waiting, Error }
    readonly Icon off = MakeIcon(Color.Firebrick, TrayMark.Off), on = MakeIcon(Color.SeaGreen, TrayMark.On),
        waiting = MakeIcon(Color.DarkGoldenrod, TrayMark.Waiting), errorIcon = MakeIcon(Color.Firebrick, TrayMark.Error);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static Icon MakeIcon(Color color, TrayMark mark) {
        using (var bitmap = new Bitmap(32,32))
        using (var g = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(color))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(brush, 1, 1, 30, 30);
            switch (mark) {
                case TrayMark.Off:
                    g.FillRectangle(Brushes.White, 8, 14, 16, 4);
                    break;
                case TrayMark.On:
                    g.FillPolygon(Brushes.White, new[] { new Point(11, 7), new Point(24, 16), new Point(11, 25) });
                    break;
                case TrayMark.Waiting:
                    g.FillRectangle(Brushes.White, 9, 8, 5, 16);
                    g.FillRectangle(Brushes.White, 18, 8, 5, 16);
                    break;
                case TrayMark.Error:
                    g.FillRectangle(Brushes.White, 14, 7, 4, 13);
                    g.FillRectangle(Brushes.White, 14, 22, 4, 4);
                    break;
            }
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
    Form activeDialog;
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr owner, uint command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    readonly System.Threading.EventWaitHandle reopen;
    const string FocusHint = "숨긴 뒤 Alt+Tab으로 Roblox를 선택하세요. Roblox가 활성 창이어야 점프합니다.";
    const string FocusWaiting = "Roblox를 선택하면 재개";
    const string OtherDesktop = "다른 데스크톱에서 숨김";

    sealed class HelpTopic {
        public readonly string Title, Heading, Hint, Body;
        public HelpTopic(string title, string heading, string hint, string body) {
            Title = title;
            Heading = heading;
            Hint = hint;
            Body = body;
        }
    }
    static readonly HelpTopic JumpHelp = new HelpTopic("자동 점프", "점프 시작하기",
        "Roblox가 활성 창이면 2~6초 간격으로 입력을 보냅니다.",
        "게임에 접속한 뒤 자동 점프를 켜세요.\r\n" +
        "Roblox를 맨 앞에 띄우고 게임 화면을 클릭하세요.\r\n" +
        "가림막을 켜기 전에 점프가 되는지 직접 확인하세요.\r\n\r\n" +
        "활성 Roblox 창에 2~6초마다 입력을 보냅니다.\r\n" +
        "다른 창을 선택하거나 Windows를 잠그면 대기합니다.\r\n\r\n" +
        "입력에 실패하면 Roblox 창을 확인한 뒤 다시 켜세요.");
    static readonly HelpTopic CoverHelp = new HelpTopic("화면 가림막", "가릴 영역 정하기",
        "가림막은 Roblox가 있는 가상 데스크톱에서 표시됩니다.",
        "화면 가림막을 켜고 위치·크기 조절을 선택하세요.\r\n" +
        "손잡이를 끌어 가릴 영역에 맞추세요.\r\n\r\n" +
        "가림막은 Roblox가 있는 가상 데스크톱에서 표시됩니다.\r\n" +
        "보이지 않으면 제어 창에서 대기 이유를 확인하세요.");
    static readonly HelpTopic MoveHelp = new HelpTopic("위치·크기 조절", "두 모서리로 조절하기",
        "왼쪽 위 원은 이동, 오른쪽 아래 빗금은 크기 조절입니다.",
        "화면 가림막과 위치·크기 조절을 켜세요.\r\n\r\n" +
        "왼쪽 위 원을 끌면 가림막이 이동합니다.\r\n" +
        "오른쪽 아래 빗금을 끌면 크기가 바뀝니다.\r\n\r\n" +
        "영역을 맞춘 뒤 위치·크기 조절을 끄면 손잡이가 숨겨집니다.");
    static readonly HelpTopic TrayHelp = new HelpTopic("트레이와 종료", "창을 숨기고 다시 열기",
        "숨긴 뒤 시계 옆 트레이 아이콘에서 창을 다시 열 수 있습니다.",
        "창을 숨겨도 설정한 기능은 계속 실행됩니다.\r\n" +
        "자동 점프를 쓰려면 Alt+Tab으로 Roblox를 선택하세요.\r\n\r\n" +
        "시계 옆 트레이 아이콘을 더블클릭하면 창이 열립니다.\r\n" +
        "아이콘이 안 보이면 숨겨진 아이콘 화살표를 누르세요.\r\n\r\n" +
        "완전히 끝내려면 트레이에서 프로그램 종료를 선택하세요.\r\n" +
        "새 버전 알림을 클릭하면 GitHub 릴리즈가 열립니다.");
    static readonly HelpTopic[] HelpTopics = { JumpHelp, CoverHelp, MoveHelp, TrayHelp };

    Button Hint(HelpTopic topic) {
        var button = new Button { Text = "?", AccessibleName = topic.Title + " 도움말",
            AccessibleDescription = topic.Hint, Size = new Size(32, 30), Anchor = AnchorStyles.Left };
        tips.SetToolTip(button, topic.Hint);
        button.Click += delegate { ShowHelp(topic); };
        return button;
    }
    static Control Row(params Control[] controls) {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        foreach (var control in controls) { control.Anchor = AnchorStyles.Left; row.Controls.Add(control); }
        return row;
    }
    void ShowHelp(HelpTopic selected) {
        var workArea = Screen.FromControl(this).WorkingArea;
        using (var dialog = new Form { Text = "사용법", Font = Font, StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(Math.Min(510, workArea.Width - 32), Math.Min(384, workArea.Height - 64)),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false }) {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(16) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty, Multiline = true,
                AccessibleName = "도움말 주제" };
            foreach (var topic in HelpTopics) tabs.TabPages.Add(CreateHelpPage(topic));
            var done = new Button { Text = "닫기", AutoSize = true, Anchor = AnchorStyles.Right,
                Margin = new Padding(0, 12, 0, 0), Padding = new Padding(8, 3, 8, 3), DialogResult = DialogResult.Cancel };
            layout.Controls.Add(tabs, 0, 0);
            layout.Controls.Add(done, 0, 1);
            dialog.Controls.Add(layout);
            tabs.SelectedIndex = Array.IndexOf(HelpTopics, selected);
            dialog.ActiveControl = tabs;
            dialog.CancelButton = done;
            ShowOwnedDialog(dialog);
        }
    }
    TabPage CreateHelpPage(HelpTopic topic) {
        var page = new TabPage(topic.Title) { BackColor = SystemColors.Window, AutoScroll = true };
        var column = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(14, 14, 14, 8) };
        var heading = new Label { Text = topic.Heading, AutoSize = true, Font = bold,
            Margin = new Padding(0, 0, 0, 10) };
        var body = new Label { Text = topic.Body, AutoSize = true, Margin = Padding.Empty };
        column.Controls.AddRange(new Control[] { heading, body });
        page.Controls.Add(column);
        FlowLayoutPanel keys = null;
        if (topic == JumpHelp) {
            column.Controls.Add(new Label { Text = "트레이 표시", AutoSize = true, Font = bold,
                Margin = new Padding(0, 12, 0, 0) });
            keys = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 3, 0, 0) };
            keys.Controls.AddRange(new[] {
                TrayKey(on, "입력 중"), TrayKey(waiting, "대기"), TrayKey(off, "꺼짐"), TrayKey(errorIcon, "입력 실패")
            });
            column.Controls.Add(keys);
        }
        page.ClientSizeChanged += delegate {
            body.MaximumSize = new Size(Math.Max(1, page.ClientSize.Width - column.Padding.Horizontal
                - SystemInformation.VerticalScrollBarWidth), 0);
            if (keys != null) keys.MaximumSize = body.MaximumSize;
        };
        return page;
    }
    static Control TrayKey(Icon icon, string text) {
        var image = new PictureBox { Image = icon.ToBitmap(), Size = new Size(16, 16), SizeMode = PictureBoxSizeMode.Zoom };
        image.Disposed += delegate { image.Image.Dispose(); };
        return Row(image, new Label { Text = text, AutoSize = true, Margin = new Padding(3, 0, 14, 0) });
    }

    RobloxTools(System.Threading.EventWaitHandle reopen) {
        this.reopen = reopen;
        Text = "Roblox 점프와 가림막";
        Font = interfaceFont;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Control;
        var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 2, Padding = new Padding(16) };
        var settings = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, BackColor = SystemColors.Window,
            Padding = new Padding(14, 8, 14, 8), Margin = Padding.Empty, Dock = DockStyle.Fill };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        status.MinimumSize = new Size(TextRenderer.MeasureText(FocusWaiting, Font).Width, 0);
        coverStatus.MinimumSize = new Size(TextRenderer.MeasureText(OtherDesktop, Font).Width, 0);
        AddSetting(settings, 0, jump, JumpHelp, jumpBadge, status);
        AddSetting(settings, 1, cover, CoverHelp, coverBadge, coverStatus);
        AddSetting(settings, 2, move, MoveHelp, null, null);
        move.Margin = new Padding(16, 3, 12, 3);
        retry.Margin = new Padding(0, 6, 0, 4);
        settings.Controls.Add(retry, 0, 3);
        settings.SetColumnSpan(retry, 4);
        layout.Controls.Add(settings, 0, 0);

        var help = new Button { Text = "사용법", AutoSize = true, Anchor = AnchorStyles.Left,
            Padding = new Padding(6, 3, 6, 3), Margin = Padding.Empty };
        help.Click += delegate { ShowHelp(JumpHelp); };
        var hide = new Button { Text = "트레이로 숨기기", AutoSize = true, Padding = new Padding(6, 3, 6, 3) };
        if (!SystemInformation.HighContrast) {
            hide.FlatStyle = FlatStyle.Flat;
            hide.BackColor = Color.FromArgb(35, 79, 143);
            hide.ForeColor = Color.White;
            hide.FlatAppearance.MouseOverBackColor = Color.FromArgb(29, 65, 119);
            hide.FlatAppearance.MouseDownBackColor = Color.FromArgb(22, 53, 100);
        }
        hide.Click += delegate { HideToTray(); };
        var actions = Row(hide, Hint(TrayHelp));
        actions.Anchor = AnchorStyles.Right;
        actions.Margin = Padding.Empty;
        var footer = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(help, 0, 0);
        footer.Controls.Add(actions, 1, 0);
        layout.Controls.Add(footer, 0, 1);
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
        tray.Text = jumpBadge.Text;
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
    void AddSetting(TableLayoutPanel settings, int row, CheckBox toggle, HelpTopic topic, Label badge, Label detail) {
        toggle.Anchor = AnchorStyles.Left;
        toggle.Margin = new Padding(0, 3, 12, 3);
        settings.Controls.Add(toggle, 0, row);
        settings.Controls.Add(Hint(topic), 1, row);
        if (badge == null) return;
        badge.Font = bold;
        badge.Size = new Size(40, 24);
        badge.Anchor = AnchorStyles.Left;
        badge.TextAlign = ContentAlignment.MiddleCenter;
        badge.Margin = new Padding(9, 0, 9, 0);
        SetBadge(badge, false);
        settings.Controls.Add(badge, 2, row);
        detail.Anchor = AnchorStyles.Left;
        settings.Controls.Add(detail, 3, row);
    }
    static void SetBadge(Label badge, bool enabled) {
        badge.Text = enabled ? "ON" : "OFF";
        badge.BackColor = SystemInformation.HighContrast ? SystemColors.Window :
            enabled ? Color.FromArgb(229, 244, 236) : Color.FromArgb(251, 234, 236);
        badge.ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText :
            enabled ? Color.FromArgb(22, 93, 64) : Color.FromArgb(145, 37, 50);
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
    DialogResult ShowOwnedDialog(Form dialog) {
        activeDialog = dialog;
        try { return dialog.ShowDialog(this); }
        finally { activeDialog = null; }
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
            return ShowOwnedDialog(dialog);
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
        if (activeDialog != null && activeDialog.Visible) {
            SetForegroundWindow(activeDialog.Handle);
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
        string detail = "";
        if (failed) detail = "입력 실패로 중지";
        else if (jump.Checked) {
            if (!running) detail = "Roblox 실행 대기";
            else if (focused == 0) detail = FocusWaiting;
            else detail = lastInput;
        }
        SetBadge(jumpBadge, jump.Checked);
        SetBadge(coverBadge, cover.Checked);
        var state = jumpBadge.Text + (String.IsNullOrEmpty(detail) ? "" : " · " + detail);
        var icon = failed ? errorIcon : !jump.Checked ? off : focused == 0 ? waiting : on;
        if (tray.Icon != icon) tray.Icon = icon;
        if (tray.Text != state) tray.Text = state;
        status.Text = detail;
        status.ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText :
            failed ? Color.Firebrick : icon == waiting ? Color.FromArgb(113, 77, 15) : SystemColors.WindowText;
        coverStatus.Text = !cover.Checked ? "" : !running ? "Roblox 실행 대기" : show ? "표시 중" : OtherDesktop;
        if (blind.Visible != show) blind.Visible = show;
    }
    protected override void Dispose(bool disposing) {
        bool release = disposing && !IsDisposed;
        if (release) {
            updateTimer.Dispose();
            updateNotice.Dispose();
            timer.Dispose();
            tray.Visible = false;
            tray.ContextMenuStrip.Dispose();
            tray.Dispose();
            blind.Dispose();
            tips.Dispose();
            off.Dispose();
            on.Dispose();
            waiting.Dispose();
            errorIcon.Dispose();
        }
        base.Dispose(disposing);
        if (release) {
            bold.Dispose();
            interfaceFont.Dispose();
        }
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
                ui.NotifyUpdate(ParseRelease("{\"tag_name\":\"v" + ui.notifiedVersion.ToString(3) + "\"}"));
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
                if (ui.tray.Text != "ON · Roblox 실행 대기" || ui.coverStatus.Text != ui.status.Text || ui.tray.Icon != ui.waiting ||
                    ui.jumpBadge.Text != "ON" || ui.coverBadge.Text != "ON") return 2;
                ui.UpdateGameState(true, 1, true, send);
                var last = ui.status.Text;
                ui.UpdateGameState(true, 0, false, send);
                if (ui.tray.Text != "ON · Roblox를 선택하면 재개" || ui.coverStatus.Text != OtherDesktop || ui.tray.Icon != ui.waiting) return 3;
                ui.UpdateGameState(true, 1, true, send);
                if (!last.StartsWith("마지막 입력 ") || ui.tray.Text != "ON · " + last || sends != 1 || ui.tray.Icon != ui.on) return 4;
                ui.nextJump = 0;
                ui.UpdateGameState(true, 1, true, delegate { throw new InvalidOperationException(); });
                ui.UpdateGameState(false, 0, false, send);
                if (ui.Visible || ui.jump.Checked || ui.tray.Text != "OFF · 입력 실패로 중지" || ui.status.Text != "입력 실패로 중지" ||
                    ui.jumpBadge.Text != "OFF" || ui.tray.Icon != ui.errorIcon) return 5;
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
