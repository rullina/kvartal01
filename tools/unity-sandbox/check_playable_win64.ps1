param(
    [Parameter(Mandatory)][string]$Player,
    [Parameter(Mandatory)][string]$Out,
    [switch]$LaunchOnly
)

$ErrorActionPreference = 'Stop'
$Player = (Resolve-Path -LiteralPath $Player).Path
$Out = (New-Item -ItemType Directory -Force -Path $Out).FullName
$traceName = if ($LaunchOnly) { 'default-launch.log' } else { 'input.log' }
$trace = Join-Path $Out $traceName
$playerArgs = '-force-d3d11 -force-driver-type-warp -screen-fullscreen 0 -screen-width 960 -screen-height 540 -noaudio'

function Write-Trace([string]$Message) {
    "$(Get-Date -Format o) $Message" | Tee-Object -FilePath $trace -Append | Write-Host
}

Write-Trace (Get-CimInstance Win32_OperatingSystem | ForEach-Object { "$($_.Caption) $($_.Version)" })
Write-Trace "Player executable SHA256 $((Get-FileHash -LiteralPath $Player).Hash)"
$workingDir = Split-Path -Parent $Player
$sandboxAssembly = Join-Path $workingDir 'Kvartal01_Data/Managed/Kvartal.Sandbox.dll'
Write-Trace "Sandbox assembly SHA256 $((Get-FileHash -LiteralPath $sandboxAssembly).Hash)"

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

    public static void Key(byte key, bool pressed)
    {
        uint extended = (key == 0x25 || key == 0x27) ? 1u : 0u;
        keybd_event(key, (byte)MapVirtualKey(key, 0), extended | (pressed ? 0u : 2u), UIntPtr.Zero);
    }
    public static void Click(bool pressed) => mouse_event(pressed ? 2u : 4u, 0, 0, 0, UIntPtr.Zero);
}
'@
[void][SandboxDesktop]::SetProcessDPIAware()

function Wait-ForPlayerWindow([Diagnostics.Process]$Game) {
    $deadline = (Get-Date).AddSeconds(35)
    do {
        Start-Sleep -Milliseconds 250
        $Game.Refresh()
        if ($Game.HasExited) { throw "Unity player exited with code $($Game.ExitCode)." }
        $handle = $Game.MainWindowHandle
        if ($handle -eq [IntPtr]::Zero) { continue }
        if ([SandboxDesktop]::GetForegroundWindow() -eq $handle) { return $handle }
        [void][SandboxDesktop]::SetForegroundWindow($handle)
    } until ((Get-Date) -ge $deadline)
    throw 'The Unity player did not get an active desktop window.'
}

function Close-Player([Diagnostics.Process]$Game) {
    if (!$Game.HasExited) {
        [void]$Game.CloseMainWindow()
        if (!$Game.WaitForExit(3000)) { $Game.Kill() }
    }
}

function Test-FrameContent([Drawing.Bitmap]$Bitmap) {
    $colors = [Collections.Generic.HashSet[int]]::new()
    foreach ($column in 1..5) {
        foreach ($row in 1..5) {
            $pixel = $Bitmap.GetPixel([int]($Bitmap.Width * $column / 6), [int]($Bitmap.Height * $row / 6))
            [void]$colors.Add($pixel.ToArgb())
        }
    }
    return $colors.Count -ge 5
}

function Save-Frame([string]$Name, [switch]$WaitForContent) {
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
        $deadline = (Get-Date).AddSeconds(25)
        do {
            $graphics.CopyFromScreen($origin.X, $origin.Y, 0, 0, $size)
            $ready = !$WaitForContent -or (Test-FrameContent $bitmap)
            if (!$ready) { Start-Sleep -Milliseconds 500 }
        } until ($ready -or (Get-Date) -ge $deadline)
        $bitmap.Save((Join-Path $Out "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
        Write-Trace "Frame $Name.png ($($size.Width)x$($size.Height))"
        if (!$ready) { throw 'The player window stayed blank for 25 seconds.' }
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

if ($LaunchOnly) {
    $userProfileDir = [Environment]::GetFolderPath('UserProfile')
    $log = Join-Path $userProfileDir 'AppData/LocalLow/Kvartal/Kvartal01/Player.log'
    $started = Get-Date
    Write-Trace 'Kvartal01.exe (no arguments)'
    $game = Start-Process -FilePath $Player -WorkingDirectory $workingDir -PassThru
    try {
        $window = Wait-ForPlayerWindow $game
        Write-Trace "Player window $($game.MainWindowTitle)"
        Save-Frame '00-default-launch' -WaitForContent
    } finally {
        Close-Player $game
        if ((Test-Path -LiteralPath $log) -and (Get-Item -LiteralPath $log).LastWriteTime -ge $started) {
            Copy-Item -LiteralPath $log -Destination (Join-Path $Out 'default-player.log')
            Get-Content -LiteralPath $log | Write-Host
        }
    }
    return
}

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

function Press-Key([byte]$Key, [int]$Milliseconds) {
    [SandboxDesktop]::Key($Key, $true)
    try { Start-Sleep -Milliseconds $Milliseconds }
    finally { [SandboxDesktop]::Key($Key, $false) }
}

function Get-ColumnTint([Drawing.Bitmap]$Bitmap, [int]$X) {
    $y = [int]($Bitmap.Height / 2)
    $sum = 0
    foreach ($dy in 15..28) {
        $pixel = $Bitmap.GetPixel($X, $y + $dy)
        $sum += [int]$pixel.B - [int]$pixel.R
    }
    return $sum / 14
}

function Get-PaneTint([string]$Frame) {
    $bitmap = [Drawing.Bitmap]::new((Join-Path $Out "$Frame.png"))
    try {
        # Sample just below the reticle, inside the projected pane and clear of HUD.
        $x = $bitmap.Width / 2
        $sum = 0
        foreach ($dx in -10..10) {
            $sum += Get-ColumnTint $bitmap ($x + $dx)
        }
        return [Math]::Round($sum / 21, 1)
    } finally { $bitmap.Dispose() }
}

function Get-PaneOffset([string]$Frame) {
    $bitmap = [Drawing.Bitmap]::new((Join-Path $Out "$Frame.png"))
    try {
        $center = $bitmap.Width / 2
        $radius = [int]($bitmap.Width * 0.30)
        $start = -1
        $bestWidth = 0
        $bestCenter = 0
        for ($x = $center - $radius; $x -le $center + $radius; $x += 4) {
            # The intact pane is the wide blue strip just below the reticle.
            if ((Get-ColumnTint $bitmap $x) -lt 35) {
                $start = -1
                continue
            }
            if ($start -lt 0) { $start = $x }
            $width = $x - $start + 4
            if ($width -gt $bestWidth) {
                $bestWidth = $width
                $bestCenter = ($start + $x) / 2
            }
        }
        if ($bestWidth -lt 24) { throw "No intact pane was visible in $Frame.png." }
        return ($bestCenter - $center) / $center
    } finally { $bitmap.Dispose() }
}

function Look-AtWindow([string]$Frame) {
    # Use the real arrow-key input, then correct the aim from the rendered frame.
    Press-Key 0x27 270
    Start-Sleep -Milliseconds 350
    foreach ($attempt in 1..6) {
        Save-Frame $Frame
        $offset = Get-PaneOffset $Frame
        if ([Math]::Abs($offset) -le 0.045 -and (Get-PaneTint $Frame) -ge 28) { return }
        if ($attempt -eq 6) { break }
        # Match the sandbox camera's 94-degree horizontal FOV and arrow yaw rate.
        $yaw = [Math]::Atan([Math]::Abs($offset) * [Math]::Tan(47 * [Math]::PI / 180))
        $duration = [int][Math]::Max(40.0, [Math]::Min(225.0, 1000 * $yaw / 1.54))
        $key = if ($offset -lt 0) { 0x25 } else { 0x27 }
        Write-Trace "Center the pane for $Frame (offset $([Math]::Round($offset, 3)), ${duration}ms)"
        Press-Key $key $duration
        Start-Sleep -Milliseconds 350
    }
    throw "The reticle did not reach the center of the intact pane in $Frame.png."
}

$liveLog = Join-Path $Out 'playable-player.log'
$argsForPlay = "$playerArgs -logFile `"$liveLog`""
Write-Trace "Kvartal01.exe $argsForPlay"
$game = Start-Process -FilePath $Player -WorkingDirectory $workingDir -ArgumentList $argsForPlay -PassThru
try {
    $window = Wait-ForPlayerWindow $game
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

    Write-Trace 'Right Arrow: turn towards the intact pane'
    Look-AtWindow '04-intact'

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

    Write-Trace 'W and Right Arrow: approach the restored pane for a close view'
    Press-Key 0x57 2850
    Start-Sleep -Milliseconds 350
    Look-AtWindow '08-restored'

    $intactTint = Get-PaneTint '04-intact'
    $brokenTint = Get-PaneTint '06-broken'
    $restoredTint = Get-PaneTint '08-restored'
    Write-Trace "Pane tint (B minus R): intact=$intactTint broken=$brokenTint restored=$restoredTint"
    $minIntactTint = [Math]::Min($intactTint, $restoredTint)
    if ($minIntactTint -lt 28 -or $minIntactTint - $brokenTint -lt 18) {
        throw 'Desktop frames do not show the intact pane, break and restoration in order.'
    }
} finally {
    Close-Player $game
    if (Test-Path -LiteralPath $liveLog) { Get-Content -LiteralPath $liveLog | Write-Host }
}
if (!$checkPassed) { throw "SandboxCheck failed with exit code $($check.ExitCode)." }
