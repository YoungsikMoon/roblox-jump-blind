using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyVersion("1.3.0.0")]
sealed class RobloxTools : Form {
    readonly CheckBox jump = new CheckBox { Text = "자동 점프 켜기 (2~6초 간격)", AutoSize = true };
    readonly CheckBox cover = new CheckBox { Text = "게임 화면 가리기", AutoSize = true };
    readonly CheckBox move = new CheckBox { Text = "가림막 이동 및 크기 조절", Checked = true, AutoSize = true };
    readonly Label status = new Label { Text = "자동 점프 꺼짐", AutoSize = true };
    readonly Label coverStatus = new Label { Text = "가림막 꺼짐", AutoSize = true };
    readonly Label retry = new Label { Text = "Roblox 창을 확인한 뒤 자동 점프를 다시 켜세요.", AutoSize = true, Visible = false };
    readonly BlindWindow blind = new BlindWindow {
        FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, BackColor = Color.Black,
        TopMost = true, ClientSize = new Size(640,360), MinimumSize = new Size(32,32)
    };
    readonly Timer timer = new Timer { Interval = 200 };
    readonly NotifyIcon tray = new NotifyIcon();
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
    const string Help = "1. 게임에 입장한 뒤 자동 점프를 켜고 Roblox 게임 화면을 클릭하세요.\n\n" +
        "2. Roblox가 프로그램 최상단의 활성 창이어야 점프합니다. 가림막을 켜기 전에 캐릭터가 실제로 점프하는지 직접 확인하세요. 다른 창을 클릭하거나 Windows를 잠그면 입력은 멈춥니다.\n\n" +
        "3. 게임 화면 가리기를 켜면 Roblox가 있는 가상 데스크톱에 가림막이 표시됩니다. 왼쪽 위 원을 끌어 이동하고 오른쪽 아래 빗금을 끌어 크기를 조절하세요. 이동 모드를 끄면 손잡이가 숨겨집니다.\n\n" +
        "4. " + FocusHint + " 트레이 아이콘을 더블클릭하면 창을 다시 열 수 있습니다. 완전히 끝내려면 트레이 메뉴에서 종료를 선택하세요.";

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
        help.Click += delegate { MessageBox.Show(this, Help, "사용법", MessageBoxButtons.OK, MessageBoxIcon.Information); };
        var hide = new Button { Text = "트레이로 숨기기", AutoSize = true };
        hide.Click += delegate { HideToTray(); };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        actions.Controls.AddRange(new Control[] { hide, help });
        var gripHint = new Label { Text = "왼쪽 위 원을 끌어 이동 · 오른쪽 아래 빗금으로 크기 조절", AutoSize = true };
        layout.Controls.Add(Section("자동 점프", jump, status, retry));
        layout.Controls.Add(Section("화면 가림막", cover, coverStatus, move, gripHint));
        layout.Controls.Add(actions);
        Controls.Add(layout);
        move.CheckedChanged += delegate { blind.MoveMode = move.Checked; blind.Invalidate(); };
        move.Enabled = gripHint.Visible = false;
        cover.CheckedChanged += delegate { move.Enabled = gripHint.Visible = cover.Checked; };
        jump.CheckedChanged += delegate {
            nextJump = 0;
            if (jump.Checked) { failed = false; retry.Visible = false; lastInput = null; }
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("창 열기", null, delegate { RestoreWindow(); });
        menu.Items.Add("프로그램 종료", null, delegate { Application.Exit(); });
        tray.Icon = SystemIcons.Application;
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
        string state = "자동 점프 꺼짐";
        if (failed) state = "입력 실패로 중지";
        else if (jump.Checked) {
            if (!running) state = "Roblox 실행 대기";
            else if (focused == 0) state = "Roblox를 선택하면 재개";
            else state = lastInput;
        }
        if (status.Text != state) { status.Text = state; tray.Text = state; }
        coverStatus.Text = !cover.Checked ? "가림막 꺼짐" : !running ? "Roblox 실행 대기" :
            show ? "가림막 표시 중" : "다른 데스크톱에서 숨김";
        if (blind.Visible != show) blind.Visible = show;
    }
    protected override void Dispose(bool disposing) {
        if (disposing && !IsDisposed) { timer.Dispose(); tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); blind.Dispose(); }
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
                ui.move.Checked = false;
                ui.Show();
                ui.HideToTray();
                if (ui.Visible) return 1;
                ui.jump.Checked = ui.cover.Checked = true;
                int sends = 0;
                Func<uint,bool> send = delegate { sends++; return true; };
                ui.UpdateGameState(false, 0, false, send);
                if (ui.tray.Text != "Roblox 실행 대기" || ui.coverStatus.Text != ui.tray.Text) return 2;
                ui.UpdateGameState(true, 1, true, send);
                var last = ui.status.Text;
                ui.UpdateGameState(true, 0, false, send);
                if (ui.tray.Text != "Roblox를 선택하면 재개" || ui.coverStatus.Text != "다른 데스크톱에서 숨김") return 3;
                ui.UpdateGameState(true, 1, true, send);
                if (!last.StartsWith("마지막 입력 ") || ui.tray.Text != last || sends != 1) return 4;
                ui.nextJump = 0;
                ui.UpdateGameState(true, 1, true, delegate { throw new InvalidOperationException(); });
                ui.UpdateGameState(false, 0, false, send);
                if (ui.Visible || ui.jump.Checked || ui.tray.Text != "입력 실패로 중지" || ui.status.Text != ui.tray.Text) return 5;
                ui.jump.Checked = true;
                ui.UpdateGameState(false, 0, false, send);
                if (ui.tray.Text != "Roblox 실행 대기") return 6;
                ui.jump.Checked = ui.cover.Checked = false;
                if (ui.move.Enabled || ui.move.Checked) return 7;
                signal.Set();
                ui.Tick(null, EventArgs.Empty);
                return ui.Visible && !ui.blind.MoveMode && !ui.blind.Visible && ui.tray.Visible && !ui.jump.Checked ? 0 : 1;
            }
            Application.Run(ui);
            }
        }
        return 0;
    }
}
