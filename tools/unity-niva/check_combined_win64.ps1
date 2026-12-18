param(
    [Parameter(Mandatory)][string]$Player,
    [Parameter(Mandatory)][string]$Out,
    [string]$Revision = 'local'
)

$ErrorActionPreference = 'Stop'
$Player = (Resolve-Path -LiteralPath $Player).Path
$Out = (New-Item -ItemType Directory -Force -Path $Out).FullName
$workingDir = Split-Path -Parent $Player
$windowArgs = @('-force-d3d11', '-force-driver-type-warp', '-screen-fullscreen', '0',
    '-screen-width', '1280', '-screen-height', '720', '-noaudio')

function Start-Player([string]$Log, [string[]]$Arguments = @()) {
    $startArgs = $windowArgs + $Arguments + @('-logFile', "`"$Log`"")
    $process = Start-Process -FilePath $Player -WorkingDirectory $workingDir -ArgumentList $startArgs -PassThru
    $null = $process.Handle
    return $process
}

function Stop-Player([Diagnostics.Process]$Game) {
    if (!$Game.HasExited) {
        [void]$Game.CloseMainWindow()
        if (!$Game.WaitForExit(3000)) { $Game.Kill() }
    }
}

function Get-Route([string]$Content) {
    ([regex]::Matches($Content, '(?m)^KV-NIVA ROUTE active=(\w+)\r?$') |
        ForEach-Object { $_.Groups[1].Value }) -join ' > '
}

function Wait-Route([Diagnostics.Process]$Game, [string]$Log, [string]$Expected) {
    $deadline = (Get-Date).AddSeconds(40)
    do {
        if ($Game.HasExited) { throw "Unity player exited early with code $($Game.ExitCode)." }
        $content = Get-Content -Raw -LiteralPath $Log -ErrorAction SilentlyContinue
        if ((Get-Route $content) -ceq $Expected) {
            Write-Host "KV-NIVA ROUTE VERIFIED $Expected"
            return
        }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Expected route '$Expected'. Observed '$(Get-Route $content)'. See $Log."
}

function Invoke-PlayerCheck([string]$Log, [string]$Marker, [string[]]$Arguments) {
    $game = Start-Player $Log $Arguments
    try {
        if (!$game.WaitForExit(180000)) { throw "Unity player timed out. See $Log." }
        $content = Get-Content -Raw -LiteralPath $Log
        Get-Content -LiteralPath $Log | Where-Object { $_ -match '^KV-(NIVA|SANDBOX) ' } | Write-Host
        if ($game.ExitCode -ne 0 -or !$content.Contains($Marker) -or
            $content -match 'KV-(NIVA|SANDBOX) FAIL|Exception:|referenced script .* is missing') {
            throw "Unity player failed with exit code $($game.ExitCode). See $Log."
        }
        return $content
    } finally { Stop-Player $game }
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class NivaDesktop
{
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint key, uint mode);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    public static void F9(bool pressed)
    {
        const byte key = 0x78;
        keybd_event(key, (byte)MapVirtualKey(key, 0), pressed ? 0u : 2u, UIntPtr.Zero);
    }
}
'@

function Press-F9([Diagnostics.Process]$Game) {
    $deadline = (Get-Date).AddSeconds(8)
    do {
        $Game.Refresh()
        $window = $Game.MainWindowHandle
        if ($window -ne [IntPtr]::Zero) {
            [void][NivaDesktop]::SetForegroundWindow($window)
            if ([NivaDesktop]::GetForegroundWindow() -eq $window) {
                Start-Sleep -Milliseconds 300
                [NivaDesktop]::F9($true)
                try { Start-Sleep -Milliseconds 160 }
                finally { [NivaDesktop]::F9($false) }
                return
            }
        }
        Start-Sleep -Milliseconds 150
    } while ((Get-Date) -lt $deadline)
    throw 'The Unity player is not the active desktop window.'
}

$routeLog = Join-Path $Out 'route-player.log'
$live = Start-Player $routeLog
try {
    Wait-Route $live $routeLog 'PlayableSandbox'
    Press-F9 $live
    Wait-Route $live $routeLog 'PlayableSandbox > NivaPilot'
    Press-F9 $live
    Wait-Route $live $routeLog 'PlayableSandbox > NivaPilot > PlayableSandbox'
} finally { Stop-Player $live }

$directLog = Join-Path $Out 'direct-player.log'
$direct = Start-Player $directLog @('-nivaPilot')
try { Wait-Route $direct $directLog 'PlayableSandbox > NivaPilot' }
finally { Stop-Player $direct }

$nivaLog = Join-Path $Out 'niva-player.log'
$nivaArgs = @('-nivaCheck', "`"$Out`"", '-nivaRevision', $Revision)
$nivaResult = Invoke-PlayerCheck $nivaLog "KV-NIVA PASS sha=$Revision " $nivaArgs
if ((Get-Route $nivaResult) -cne 'PlayableSandbox > NivaPilot') {
    throw 'The drive check did not reach the Niva scene from the sandbox.'
}
foreach ($frame in 'exterior.png', 'cabin.png') {
    if (!(Test-Path -LiteralPath (Join-Path $Out $frame))) { throw "Missing frame $frame." }
}

$sandboxLog = Join-Path $Out 'sandbox-player.log'
$sandboxResult = Invoke-PlayerCheck $sandboxLog 'KV-SANDBOX PASS 2/2' @('-kvSandboxCheck')
if ((Get-Route $sandboxResult) -cne 'PlayableSandbox') { throw 'The sandbox check left the sandbox.' }
