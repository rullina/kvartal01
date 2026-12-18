#Requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'Run')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Run')][string]$Player,
    [Parameter(ParameterSetName = 'Run')][string]$Out = 'CourtyardWalkReports',
    [Parameter(ParameterSetName = 'Run')][switch]$Warp,
    [Parameter(Mandatory, ParameterSetName = 'Log')][string]$VerifyLog,
    [switch]$Footsteps
)
$ErrorActionPreference = 'Stop'

function Assert-WalkLog([string]$Path) {
    $lines = @(Get-Content -LiteralPath $Path | ForEach-Object { $_.Trim() } |
        Where-Object { $_.StartsWith('KV-COURTYARD-WALK ', [StringComparison]::Ordinal) })
    $expected = @(
        'KV-COURTYARD-WALK OK startup',
        'KV-COURTYARD-WALK OK look-and-return',
        'KV-COURTYARD-WALK OK forward',
        'KV-COURTYARD-WALK OK facade-stops-walking',
        'KV-COURTYARD-WALK OK retreat-from-facade',
        'KV-COURTYARD-WALK OK restore-ab-camera',
        'KV-COURTYARD-WALK PASS 6/6')
    if ($lines.Count -ne ($expected.Count + 1) -or
        !$lines[0].StartsWith('KV-COURTYARD-WALK START ', [StringComparison]::Ordinal)) {
        throw 'Expected one complete courtyard walk run, beginning with START and no extra status lines.'
    }
    for ($i = 0; $i -lt $expected.Count; $i++) {
        if ($lines[$i + 1] -cne $expected[$i]) {
            throw "Expected '$($expected[$i])', got '$($lines[$i + 1])'."
        }
    }
    $lines
}

function Assert-FootstepLog([string]$Path) {
    $prefix = 'KV-COURTYARD-FOOTSTEPS '
    $lines = @(Get-Content -LiteralPath $Path | ForEach-Object { $_.Trim() } |
        Where-Object { $_.StartsWith($prefix, [StringComparison]::Ordinal) })
    $expected = @('OK bank-and-idle', 'OK look-only-silent', 'OK grounded-walk-variants',
        'OK settled-wall-silent', 'OK rest-reset-exit', 'PASS 5/5') | ForEach-Object { $prefix + $_ }
    if (($lines -join [char]10) -cne ($expected -join [char]10)) {
        throw 'Expected all five courtyard footstep checks, followed by KV-COURTYARD-FOOTSTEPS PASS 5/5.'
    }
    $lines
}

if ($PSCmdlet.ParameterSetName -eq 'Log') {
    Assert-WalkLog $VerifyLog
    if ($Footsteps) { Assert-FootstepLog $VerifyLog }
    return
}
if (!$IsWindows) { throw 'Run the player on Windows, or use -VerifyLog to validate a saved walk log.' }
$executable = Get-Item -LiteralPath $Player
if ($executable -isnot [IO.FileInfo] -or $executable.Extension -ine '.exe') {
    throw 'Provide the locally built Courtyard.exe.'
}
$playerData = Join-Path $executable.DirectoryName ($executable.BaseName + '_Data')
if (!(Test-Path -LiteralPath $playerData -PathType Container)) {
    throw 'The complete local player is required; its _Data folder is missing.'
}
$root = (New-Item -ItemType Directory -Path $Out -Force).FullName
$report = (New-Item -ItemType Directory -Path (Join-Path $root ([Guid]::NewGuid().ToString('N')))).FullName
$log = Join-Path $report 'player.log'
# A Unity launcher can be identical between builds. Identify the content as well.
$packageFiles = @($executable) + @(Get-ChildItem -LiteralPath $playerData -File -Recurse | Sort-Object FullName)
$manifest = foreach ($file in $packageFiles) {
    $relative = [IO.Path]::GetRelativePath($executable.DirectoryName, $file.FullName)
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash
    "$hash  $relative"
}
Set-Content -LiteralPath (Join-Path $report 'player.sha256') -Value $manifest

$start = [Diagnostics.ProcessStartInfo]::new($executable.FullName)
$start.UseShellExecute = $false
$start.WorkingDirectory = $executable.DirectoryName
$mode = if ($Footsteps) { '-kvCourtyardFootstepSmoke' } else { '-kvCourtyardSmoke' }
foreach ($arg in @($mode, '-screen-fullscreen', '0', '-logFile', $log)) {
    $start.ArgumentList.Add($arg)
}
if ($Warp) {
    foreach ($arg in @('-force-d3d11', '-force-driver-type-warp')) { $start.ArgumentList.Add($arg) }
}
$process = [Diagnostics.Process]::Start($start)
try {
    if (!$process.WaitForExit(90000)) {
        if (!$process.HasExited) {
            $process.Kill($true)
            [void]$process.WaitForExit(3000)
        }
        throw "Courtyard walk timed out; see $log"
    }
    if ($process.ExitCode -ne 0) { throw "Courtyard exit code $($process.ExitCode); see $log" }
    Assert-WalkLog $log
    if ($Footsteps) { Assert-FootstepLog $log }
    Write-Host "Courtyard walk report: $report"
} finally {
    $process.Dispose()
}
