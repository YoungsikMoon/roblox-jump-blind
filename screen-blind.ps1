Add-Type -AssemblyName System.Windows.Forms
[System.Windows.Forms.Application]::EnableVisualStyles()
Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVirtualDesktopManager {
    [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr window, [MarshalAs(UnmanagedType.Bool)] out bool current);
}

public class BlindWindow : Form {
    readonly IVirtualDesktopManager desktops = (IVirtualDesktopManager)Activator.CreateInstance(
        Type.GetTypeFromCLSID(new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A")));
    public bool OnCurrentDesktop(IntPtr window) {
        bool current;
        return window != IntPtr.Zero && desktops.IsWindowOnCurrentVirtualDesktop(window, out current) == 0 && current;
    }
    public bool MoveMode = true;
    public BlindWindow() { ResizeRedraw = true; }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (!MoveMode) return;
        e.Graphics.FillEllipse(Brushes.Silver, 4, 4, 16, 16);
        int x = ClientSize.Width - 5, y = ClientSize.Height - 5;
        using (var pen = new Pen(Color.Silver, 2)) {
            for (int length = 4; length <= 16; length += 6)
                e.Graphics.DrawLine(pen, x-length, y, x, y-length);
        }
    }
    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if (m.Msg != 0x84 || !MoveMode) return; // WM_NCHITTEST
        int xy = unchecked((int)m.LParam.ToInt64());
        var p = PointToClient(new Point((short)xy, (short)(xy >> 16)));
        if (!ClientRectangle.Contains(p)) return;
        int grip = Math.Min(36, Math.Min(ClientSize.Width, ClientSize.Height) / 2);
        if (p.X < grip && p.Y < grip) m.Result = (IntPtr)2; // HTCAPTION
        else if (p.X >= ClientSize.Width-grip && p.Y >= ClientSize.Height-grip)
            m.Result = (IntPtr)17; // HTBOTTOMRIGHT
    }
}
'@
$blind = New-Object BlindWindow
$menu = New-Object System.Windows.Forms.ContextMenuStrip
$tray = New-Object System.Windows.Forms.NotifyIcon
$timer = New-Object System.Windows.Forms.Timer
try {
    $blind.Text = 'Screen Blind'
    $blind.BackColor = [System.Drawing.Color]::Black
    $blind.ClientSize = New-Object System.Drawing.Size(640, 360)
    $blind.TopMost = $true
    $blind.MaximizeBox = $false
    $blind.ShowIcon = $false
    $blind.FormBorderStyle = 'None'
    $blind.ShowInTaskbar = $false
    $blind.MinimumSize = New-Object System.Drawing.Size(32, 32)
    $visibleItem = $menu.Items.Add('Show blind')
    $visibleItem.CheckOnClick = $true
    $visibleItem.Checked = $true
    $syncVisibility = {
        $show = $false
        if ($visibleItem.Checked) {
            foreach ($game in [Diagnostics.Process]::GetProcessesByName('RobloxPlayerBeta')) {
                try {
                    if ($blind.OnCurrentDesktop($game.MainWindowHandle)) { $show = $true }
                } catch [InvalidOperationException] {
                    # The game closed between enumeration and reading its window.
                } finally { $game.Dispose() }
            }
        }
        if ($blind.Visible -ne $show) { $blind.Visible = $show }
    }
    $visibleItem.Add_CheckedChanged($syncVisibility)
    $moveItem = $menu.Items.Add('Move mode')
    $moveItem.CheckOnClick = $true
    $moveItem.Checked = $true
    $moveItem.Add_CheckedChanged({
        $blind.MoveMode = $moveItem.Checked
        $blind.Invalidate()
    })
    $menu.Items.Add('Exit').Add_Click({ [System.Windows.Forms.Application]::ExitThread() })
    $tray.Icon = [System.Drawing.SystemIcons]::Application
    $tray.Text = 'Screen Blind'
    $tray.ContextMenuStrip = $menu
    $tray.Visible = $true
    $timer.Interval = 200
    $timer.Add_Tick($syncVisibility)
    $timer.Start()
    [System.Windows.Forms.Application]::Run()
} finally {
    $timer.Dispose()
    $tray.Dispose()
    $menu.Dispose()
    $blind.Dispose()
}
