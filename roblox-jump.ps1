$ErrorActionPreference = 'Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Threading;
public static class JumpTest {
    [StructLayout(LayoutKind.Sequential)]
    struct Input {
        public uint type;
        public Payload payload;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Keyboard {
        public ushort vk, scan;
        public uint flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Mouse {
        public int x, y;
        public uint data, flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)]
    struct Payload {
        [FieldOffset(0)] public Keyboard key;
        [FieldOffset(0)] public Mouse mouse;
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);
    [DllImport("user32.dll", SetLastError=true)]
    static extern uint SendInput(uint count, Input[] inputs, int size);
    public static bool IsForeground(uint gameId) {
        uint foregroundId;
        return GetWindowThreadProcessId(GetForegroundWindow(), out foregroundId) != 0 && foregroundId == gameId;
    }
    public static bool TryJump(uint gameId) {
        int size = Marshal.SizeOf(typeof(Input));
        if (size != (IntPtr.Size == 8 ? 40 : 28))
            throw new InvalidOperationException("Unsupported INPUT layout.");
        if (!IsForeground(gameId))
            return false;
        var key = new Input { type = 1 };
        key.payload.key.scan = 0x39;
        key.payload.key.flags = 8;
        if (SendInput(1, new[]{key}, size) != 1)
            throw new InvalidOperationException("Space down failed.");
        try { Thread.Sleep(100); }
        finally {
            key.payload.key.flags |= 2;
            if (SendInput(1, new[]{key}, size) != 1)
                throw new InvalidOperationException("Space up failed.");
        }
        return true;
    }
}
'@
$games = @(Get-Process RobloxPlayerBeta -ErrorAction SilentlyContinue)
if (!$games.Count) { throw 'Join a Roblox game, then run this test again.' }
Write-Host 'Click inside Roblox to jump every 2-6 seconds. Ctrl+C to stop.'
$timer = [Diagnostics.Stopwatch]::StartNew()
while ($games = @($games | Where-Object { -not $_.HasExited })) {
    foreach ($game in $games) {
        $timer.Restart()
        if ([JumpTest]::TryJump($game.Id)) {
            $interval = Get-Random -Minimum 2000 -Maximum 6001
            Write-Host "Space sent. Next attempt in $interval ms."
            Start-Sleep -Milliseconds ([Math]::Max(0, $interval - $timer.ElapsedMilliseconds))
            break
        }
        Start-Sleep -Milliseconds 150
    }
}
Write-Host 'Roblox closed.'
