[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Player,
    [Parameter(Mandatory)][string]$Out,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$SourceSha
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Requires a Windows interactive desktop.' }
$SourceSha = $SourceSha.ToLowerInvariant()
$Player = (Resolve-Path -LiteralPath $Player).Path
if ((Split-Path -Leaf $Player) -ine 'Kvartal01.exe') { throw 'Expected Kvartal01.exe.' }
if (Get-Process -Name Kvartal01 -ErrorAction SilentlyContinue) {
    throw 'A Kvartal01 process is already running; no existing process was changed.'
}
$Out = [IO.Path]::GetFullPath($Out)
$null = New-Item -ItemType Directory -Path $Out -Force
$log = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData/LocalLow/Kvartal/Kvartal01/Player.log'
$report = Join-Path $Out 'route-check.txt'
[IO.File]::WriteAllText($report, "Expected source SHA: $SourceSha`r`nLaunch: Kvartal01.exe (no arguments)`r`n")

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class KvartalRouteDesktop
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardInput
    {
        public ushort VirtualKey, Scan;
        public uint Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput
    {
        public int X, Y;
        public uint Data, Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        // MOUSEINPUT determines the Win32 union size even for keyboard input.
        [FieldOffset(0)] MouseInput mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint Type;
        public InputData Data;
    }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, ref Input input, int size);

    public static void Key(ushort scan, bool down)
    {
        const uint Keyboard = 1;
        const uint ScanCode = 0x0008;
        const uint KeyUp = 0x0002;
        var input = new Input
        {
            Type = Keyboard,
            Data = new InputData
            {
                Keyboard = new KeyboardInput { Scan = scan, Flags = down ? ScanCode : ScanCode | KeyUp }
            }
        };
        if (SendInput(1, ref input, Marshal.SizeOf(typeof(Input))) != 1)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to send a physical key to the player.");
    }
}
'@
[void][KvartalRouteDesktop]::SetProcessDPIAware()
# Physical key positions stay the same across keyboard layouts.
$scan = @{ Forward = 0x11; Backward = 0x1F; Interact = 0x12; Camera = 0x2E; Brake = 0x39 }

function Note([string]$Message) { Add-Content -LiteralPath $report -Value $Message }

function Assert-Foreground {
    $game.Refresh()
    if ($game.HasExited) { throw "Player exited early: $($game.ExitCode)." }
    if ([KvartalRouteDesktop]::GetForegroundWindow() -ne $window) {
        throw 'Player lost foreground focus; no further keys sent.'
    }
}

function Find-Window {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $game.Refresh()
        if ($game.HasExited) { throw "Player exited during startup: $($game.ExitCode)." }
        $handle = $game.MainWindowHandle
        if ($handle -ne [IntPtr]::Zero) {
            if ([KvartalRouteDesktop]::GetForegroundWindow() -eq $handle) { return $handle }
            [void][KvartalRouteDesktop]::SetForegroundWindow($handle)
        }
        Start-Sleep -Milliseconds 150
    } while ($timer.Elapsed.TotalSeconds -lt 50)
    throw 'Player did not acquire an active desktop window.'
}

function Read-PlayerLog {
    if (-not (Test-Path -LiteralPath $log -PathType Leaf)) { return '' }
    if ((Get-Item -LiteralPath $log).LastWriteTimeUtc -lt $startedUt) { return '' }
    $share = [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete
    $stream = [IO.File]::Open($log, [IO.FileMode]::Open, [IO.FileAccess]::Read, $share)
    try {
        $reader = [IO.StreamReader]::new($stream)
        try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $stream.Dispose() }
}

$number = '-?\d+(?:\.\d+)?(?:[Ee][+-]?\d+)?'
$pattern = "(?m)^KV-ROUTE STATE scene=(?<scene>-?\d+) mode=(?<mode>walk|exterior|cabin) near=(?<near>[01]) px=(?<px>$number) py=(?<py>$number) pz=(?<pz>$number) cx=(?<cx>$number) cy=(?<cy>$number) cz=(?<cz>$number) speed=(?<speed>$number)[ \t]*\r?$"
$startPattern = '(?m)^KV-PLAYABLE START mode=normal scene=CourtyardNiva(?: sha=(?<sha>[0-9a-f]{40}|local))?[ \t]*\r?$'
$culture = [Globalization.CultureInfo]::InvariantCulture

function Convert-State([Text.RegularExpressions.Match]$Match, [int]$Count) {
    $result = [ordered]@{
        Scene = $Match.Groups['scene'].Value
        Mode = $Match.Groups['mode'].Value
        Near = $Match.Groups['near'].Value -eq '1'
        Count = $Count
    }
    foreach ($key in @('px','py','pz','cx','cy','cz','speed')) {
        $result[$key] = [double]::Parse($Match.Groups[$key].Value, $culture)
    }
    return [pscustomobject]$result
}

function Wait-State([string]$Label, [scriptblock]$Predicate, [int]$After = 0, [int]$Seconds = 10) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        Assert-Foreground
        $contents = Read-PlayerLog
        $startup = [regex]::Match($contents, $startPattern)
        if ($startup.Success) {
            $actualSha = $startup.Groups['sha'].Value
            if (!$actualSha) { throw 'Player did not report a build SHA.' }
            if ($actualSha -cne $SourceSha) { throw "Player source SHA is '$actualSha', expected '$SourceSha'." }
            $rows = [regex]::Matches($contents, $pattern)
            if ($rows.Count -gt $After) {
                $state = Convert-State $rows[$rows.Count - 1] $rows.Count
                if (& $Predicate $state) {
                    Note "$Label : $($rows[$rows.Count - 1].Value.Trim())"
                    return $state
                }
            }
        }
        Start-Sleep -Milliseconds 100
    } while ($timer.Elapsed.TotalSeconds -lt $Seconds)
    throw "Missing gameplay observation: $Label."
}

function Distance([double]$X0, [double]$Z0, [double]$X1, [double]$Z1) {
    return [Math]::Sqrt([Math]::Pow($X1 - $X0, 2) + [Math]::Pow($Z1 - $Z0, 2))
}

function Pulse-Key([ushort]$Key) {
    Assert-Foreground
    [KvartalRouteDesktop]::Key($Key, $true)
    try { Start-Sleep -Milliseconds 190 }
    finally { [KvartalRouteDesktop]::Key($Key, $false) }
}

function Hold-Until([ushort]$Key, [string]$Label, [scriptblock]$Predicate, [int]$After, [int]$Seconds) {
    Assert-Foreground
    [KvartalRouteDesktop]::Key($Key, $true)
    try { return (Wait-State $Label $Predicate $After $Seconds) }
    finally { [KvartalRouteDesktop]::Key($Key, $false) }
}

function Save-Frame([string]$Name, [int]$Seconds = 8) {
    Assert-Foreground
    $rect = [KvartalRouteDesktop+Rect]::new()
    $origin = [KvartalRouteDesktop+Point]::new()
    if (![KvartalRouteDesktop]::GetClientRect($window, [ref]$rect) -or
        ![KvartalRouteDesktop]::ClientToScreen($window, [ref]$origin)) {
        throw 'Cannot resolve the player client area.'
    }
    $client = [Drawing.Rectangle]::new($origin.X, $origin.Y, $rect.Right - $rect.Left, $rect.Bottom - $rect.Top)
    $bounds = [Drawing.Rectangle]::Intersect($client, [Windows.Forms.SystemInformation]::VirtualScreen)
    if ($bounds.Width -lt 400 -or $bounds.Height -lt 280) { throw 'The visible client area is too small.' }
    $bitmap = [Drawing.Bitmap]::new($bounds.Width, $bounds.Height)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $timer = [Diagnostics.Stopwatch]::StartNew()
        do {
            Assert-Foreground
            $graphics.CopyFromScreen($bounds.X, $bounds.Y, 0, 0, $bounds.Size)
            $colors = [Collections.Generic.HashSet[int]]::new()
            $pink = 0
            for ($y = 1; $y -le 11; $y++) {
                for ($x = 1; $x -le 15; $x++) {
                    $color = $bitmap.GetPixel([int]($bounds.Width * $x / 16), [int]($bounds.Height * $y / 12))
                    [void]$colors.Add((($color.R -band 0xF0) -shl 8) -bor (($color.G -band 0xF0) -shl 4) -bor ($color.B -band 0xF0))
                    if ($color.R -gt 205 -and $color.B -gt 205 -and $color.G -lt 50) { $pink++ }
                }
            }
            $ready = ($colors.Count -ge 12) -and ($pink -le 2)
            if ($ready) {
                $bitmap.Save((Join-Path $Out "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
                Note "Frame $Name.png ($($bounds.Width)x$($bounds.Height), sampled color groups=$($colors.Count), magenta=$pink)"
                return
            }
            Start-Sleep -Milliseconds 250
        } while ($timer.Elapsed.TotalSeconds -lt $Seconds)
        $bitmap.Save((Join-Path $Out "$Name-failed.png"), [Drawing.Imaging.ImageFormat]::Png)
        throw "Player client frame '$Name' is blank, nearly uniform, or shows missing materials."
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

$oldTrace = [Environment]::GetEnvironmentVariable('KVARTAL_ROUTE_TRACE', 'Process')
$startedUt = [DateTime]::UtcNow
$game = $null
$finished = $false
try {
    # Enables only passive telemetry. Do not pass any arguments to the tested executable.
    [Environment]::SetEnvironmentVariable('KVARTAL_ROUTE_TRACE', '1', 'Process')
    $game = Start-Process -FilePath $Player -WorkingDirectory (Split-Path -Parent $Player) -PassThru
    $window = Find-Window
    $spawn = Wait-State 'default spawn on foot, away from car' { param($s) $s.Mode -eq 'walk' -and -not $s.Near } 0 25
    Save-Frame '01-courtyard'
    $beforeFar = Wait-State 'still on foot before the out-of-range E check' { param($s) $s.Mode -eq 'walk' -and -not $s.Near } $spawn.Count 3
    Pulse-Key $scan.Interact
    $far = Wait-State 'E outside reach stays on foot' { param($s) $s.Mode -eq 'walk' -and -not $s.Near } ($beforeFar.Count + 3) 3
    $near = Hold-Until $scan.Forward 'walked to driver door' {
        param($s) $s.Mode -eq 'walk' -and $s.Near -and (Distance $spawn.px $spawn.pz $s.px $s.pz) -gt 1.5
    } $far.Count 10
    Pulse-Key $scan.Interact
    $seated = Wait-State 'entered exterior camera' { param($s) $s.Mode -eq 'exterior' } $near.Count
    Save-Frame '02-exterior'
    Assert-Foreground
    [KvartalRouteDesktop]::Key($scan.Forward, $true)
    try {
        $moving = Wait-State 'drove away with exterior camera' {
            param($s) $s.Mode -eq 'exterior' -and $s.speed -gt 2 -and (Distance $seated.cx $seated.cz $s.cx $s.cz) -ge 4
        } $seated.Count 12
        Pulse-Key $scan.Interact
        $blocked = Wait-State 'E at speed was rejected' {
            param($s) $s.Mode -eq 'exterior' -and (Read-PlayerLog) -match '(?m)^KV-ROUTE EXIT_BLOCKED speed\r?$'
        } $moving.Count 3
        Pulse-Key $scan.Camera
        $cabin = Wait-State 'switched to cabin camera while driving' {
            param($s) $s.Mode -eq 'cabin' -and $s.speed -gt 1
        } $blocked.Count 4
    } finally { [KvartalRouteDesktop]::Key($scan.Forward, $false) }
    $cabinStable = Wait-State 'cabin rendered after transition' { param($s) $s.Mode -eq 'cabin' } ($cabin.Count + 1)
    Save-Frame '03-cabin'
    $outsideFrame = Get-FileHash -LiteralPath (Join-Path $Out '02-exterior.png') -Algorithm SHA256
    $cabinFrame = Get-FileHash -LiteralPath (Join-Path $Out '03-cabin.png') -Algorithm SHA256
    if ($outsideFrame.Hash -eq $cabinFrame.Hash) { throw 'Exterior and cabin frames are identical.' }
    Pulse-Key $scan.Camera
    $outer = Wait-State 'returned to exterior camera' { param($s) $s.Mode -eq 'exterior' } $cabinStable.Count
    $stopped = Hold-Until $scan.Brake 'stopped outside initial parking position' {
        param($s) $s.Mode -eq 'exterior' -and [Math]::Abs($s.speed) -lt .14 -and
            (Distance $seated.cx $seated.cz $s.cx $s.cz) -ge 3.5
    } $outer.Count 10
    Pulse-Key $scan.Interact
    $exit = Wait-State 'exited beside stopped car rather than resetting' {
        param($s) $s.Mode -eq 'walk' -and (Distance $stopped.cx $stopped.cz $s.px $s.pz) -le 4 -and
            (Distance $spawn.px $spawn.pz $s.px $s.pz) -gt 2
    } $stopped.Count
    $walk = Hold-Until $scan.Backward 'continued walking while car stayed at exit position' {
        param($s) $s.Mode -eq 'walk' -and (Distance $exit.px $exit.pz $s.px $s.pz) -ge .7 -and
            (Distance $stopped.cx $stopped.cz $s.cx $s.cz) -le .45
    } $exit.Count 8
    Save-Frame '04-continued-on-foot'

    $contents = Read-PlayerLog
    $allRows = [regex]::Matches($contents, $pattern)
    $scenes = @($allRows | ForEach-Object { $_.Groups['scene'].Value } | Sort-Object -Unique)
    for ($i = 0; $i -lt $near.Count; $i++) {
        if ($allRows[$i].Groups['mode'].Value -ne 'walk') { throw 'Entered before reaching the driver door.' }
    }
    if ($scenes.Count -ne 1 -or $scenes[0] -ne $spawn.Scene -or $walk.Scene -ne $spawn.Scene) {
        throw 'The route did not stay in one scene.'
    }
    if ([regex]::Matches($contents, '(?m)^KV-PLAYABLE START ').Count -ne 1) {
        throw 'The player did not report exactly one route startup.'
    }
    $travel = Distance $seated.cx $seated.cz $stopped.cx $stopped.cz
    Note ([string]::Format($culture, 'PASS Windows keyboard route: scene={0} travel_m={1:F2} verified_sha={2}.', [object[]]@($spawn.Scene, $travel, $SourceSha)))
    $finished = $true
} finally {
    [Environment]::SetEnvironmentVariable('KVARTAL_ROUTE_TRACE', $oldTrace, 'Process')
    if ($null -ne $game) {
        if (!$game.HasExited) {
            [void]$game.CloseMainWindow()
            if (!$game.WaitForExit(4000)) { $game.Kill(); [void]$game.WaitForExit(3000) }
        }
        $contents = Read-PlayerLog
        if ($contents -match '(?m)^KV-PLAYABLE START mode=normal scene=CourtyardNiva(?: sha=\S+)?[ \t]*\r?$') {
            [IO.File]::WriteAllText((Join-Path $Out 'player.log'), $contents)
        }
    }
    if (!$finished) { Note 'FAIL Windows keyboard route.' }
}

Write-Host ([string]::Format($culture, 'PASS Win64 route verified_sha={0} travel_m={1:F2} state=walking-after-exit', [object[]]@($SourceSha, $travel)))
