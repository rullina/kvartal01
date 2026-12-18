param(
    [Parameter(Mandatory)][string]$Player,
    [Parameter(Mandatory)][string]$Out
)

$ErrorActionPreference = 'Stop'
$Player = (Resolve-Path -LiteralPath $Player).Path
$Out = (New-Item -ItemType Directory -Force -Path $Out).FullName
$trace = Join-Path $Out 'input.log'
$playerArgs = '-force-d3d11 -force-driver-type-warp -screen-fullscreen 0 -screen-width 960 -screen-height 540 -noaudio'

function Write-Trace([string]$Message) {
    "$(Get-Date -Format o) $Message" | Tee-Object -FilePath $trace -Append | Write-Host
}

Write-Trace (Get-CimInstance Win32_OperatingSystem | ForEach-Object { "$($_.Caption) $($_.Version)" })
Write-Trace "Player executable SHA256 $((Get-FileHash -LiteralPath $Player).Hash)"
$workingDir = Split-Path -Parent $Player
$checkLog = Join-Path $Out 'sandbox-player.log'
$argsForCheck = "$playerArgs -kvSandboxCheck -logFile `"$checkLog`""
Write-Trace "Kvartal01.exe $argsForCheck"
$check = Start-Process -FilePath $Player -WorkingDirectory $workingDir -ArgumentList $argsForCheck -PassThru
$null = $check.Handle
if (!$check.WaitForExit(180000)) {
    $check.Kill()
    throw 'SandboxCheck timed out.'
}
$result = Get-Content -Raw -LiteralPath $checkLog
Write-Host $result
$checkPassed = $check.ExitCode -eq 0 -and $result -match '(?m)^KV-SANDBOX PASS 2/2\r?$' -and
    $result -notmatch 'KV-SANDBOX FAIL|Exception:|referenced script .* is missing'
if (!$checkPassed) {
    Write-Warning "SandboxCheck exited $($check.ExitCode); collecting the separate desktop input run."
}

# The second run drives the ordinary player window through Windows input.
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class SandboxDesktop
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint key, uint mode);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

    public static void Key(byte key, bool pressed) =>
        keybd_event(key, (byte)MapVirtualKey(key, 0), pressed ? 0u : 2u, UIntPtr.Zero);
    public static void Turn(int dx) => mouse_event(0x2001, dx, 0, 0, UIntPtr.Zero);
    public static void Click(bool pressed) => mouse_event(pressed ? 2u : 4u, 0, 0, 0, UIntPtr.Zero);
}
'@
[void][SandboxDesktop]::SetProcessDPIAware()

function Save-Frame([string]$Name) {
    $rect = [SandboxDesktop+Rect]::new()
    $origin = [SandboxDesktop+Point]::new()
    if ([SandboxDesktop]::GetForegroundWindow() -ne $window -or
        ![SandboxDesktop]::GetClientRect($window, [ref]$rect) -or
        ![SandboxDesktop]::ClientToScreen($window, [ref]$origin)) {
        throw 'The Unity player is not the active desktop window.'
    }
    $size = [Drawing.Size]::new($rect.Right, $rect.Bottom)
    $bitmap = [Drawing.Bitmap]::new($size.Width, $size.Height)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($origin.X, $origin.Y, 0, 0, $size)
        $bitmap.Save((Join-Path $Out "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
        Write-Trace "Frame $Name.png ($($size.Width)x$($size.Height))"
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

function Press-Key([byte]$Key, [int]$Milliseconds) {
    [SandboxDesktop]::Key($Key, $true)
    try { Start-Sleep -Milliseconds $Milliseconds }
    finally { [SandboxDesktop]::Key($Key, $false) }
}

function Look-AtWindow {
    # Move in small relative steps so the Windows acceleration threshold does not affect aim.
    foreach ($step in 1..46) {
        [SandboxDesktop]::Turn(4)
        Start-Sleep -Milliseconds 8
    }
    Start-Sleep -Milliseconds 300
}

$liveLog = Join-Path $Out 'playable-player.log'
$argsForPlay = "$playerArgs -logFile `"$liveLog`""
Write-Trace "Kvartal01.exe $argsForPlay"
$game = Start-Process -FilePath $Player -WorkingDirectory $workingDir -ArgumentList $argsForPlay -PassThru
try {
    $deadline = (Get-Date).AddSeconds(35)
    do {
        Start-Sleep -Milliseconds 250
        $game.Refresh()
        if ($game.HasExited) { throw "Unity player exited with code $($game.ExitCode)." }
        $window = $game.MainWindowHandle
    } until ($window -ne [IntPtr]::Zero -or (Get-Date) -gt $deadline)
    if ($window -eq [IntPtr]::Zero) { throw 'Unity player window did not appear.' }
    [void][SandboxDesktop]::SetForegroundWindow($window)
    Start-Sleep -Seconds 3

    Write-Trace 'B: return to spawn before taking the reference frame'
    Press-Key 0x42 150
    Start-Sleep -Milliseconds 350
    Save-Frame '01-start'

    Write-Trace 'W: walk forward'
    Press-Key 0x57 2850
    Start-Sleep -Milliseconds 350
    Save-Frame '02-walk'

    Write-Trace 'Space: jump from a standstill'
    Press-Key 0x20 120
    Start-Sleep -Milliseconds 170
    Save-Frame '03-jump'
    Start-Sleep -Milliseconds 900

    Write-Trace 'Esc: pause; hold W while paused, then resume'
    Press-Key 0x1B 150
    Press-Key 0x57 350
    Save-Frame '03b-paused'
    Press-Key 0x1B 150
    Start-Sleep -Milliseconds 300

    Write-Trace 'Mouse: turn right towards the intact pane'
    Look-AtWindow
    Save-Frame '04-intact'

    Write-Trace 'Left click: break the pane and capture the airborne shards'
    [SandboxDesktop]::Click($true)
    try { Start-Sleep -Milliseconds 100 }
    finally { [SandboxDesktop]::Click($false) }
    Start-Sleep -Milliseconds 170
    Save-Frame '05-shards'
    Start-Sleep -Milliseconds 3500
    Save-Frame '06-broken'

    Write-Trace 'B: restore the spawn, magazine and window'
    Press-Key 0x42 150
    Start-Sleep -Milliseconds 350
    Save-Frame '07-reset'

    Write-Trace 'W and mouse: approach the restored pane for a close view'
    Press-Key 0x57 2850
    Start-Sleep -Milliseconds 350
    Look-AtWindow
    Save-Frame '08-restored'
} finally {
    if (!$game.HasExited) {
        [void]$game.CloseMainWindow()
        if (!$game.WaitForExit(3000)) { $game.Kill() }
    }
    if (Test-Path -LiteralPath $liveLog) { Get-Content -LiteralPath $liveLog | Write-Host }
}
if (!$checkPassed) { throw "SandboxCheck failed with exit code $($check.ExitCode)." }
