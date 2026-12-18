#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Player,
    [string]$CaptureChecker = (Join-Path $PSScriptRoot 'check_capture.py'),
    [string]$Out = (Join-Path $PSScriptRoot '../../unity/Kvartal01/Reports/CourtyardAcceptance'),
    [string]$Python = 'python',
    [switch]$Warp,
    [ValidateRange(1, 3600)][int]$CaptureTimeoutSeconds = 90
)
$ErrorActionPreference = 'Stop'

function Assert-CaptureChecker([string]$Path) {
    # Pinned to tools/visual-demo/check_capture.py from 65a5dfe; accept Windows line endings.
    $text = [IO.File]::ReadAllText($Path).Replace("`r`n", "`n")
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $bytes = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))
        $hash = [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
    } finally { $sha.Dispose() }
    if ($hash -cne '1fdbdd0b6eb937ea59b7ff2455083d1a6e4c1705b8e574536ebaef5bf0e5fdda') {
        throw 'Use the original tools/visual-demo/check_capture.py from commit 65a5dfe.'
    }
}

function Test-Within([string]$Parent, [string]$Child) {
    $relative = [IO.Path]::GetRelativePath($Parent, $Child)
    return $relative -ne '..' -and !$relative.StartsWith('..' + [IO.Path]::DirectorySeparatorChar) -and
        ![IO.Path]::IsPathRooted($relative)
}

function Assert-OrdinaryDirectoryPath([string]$Path) {
    for ($item = [IO.DirectoryInfo]::new($Path); $null -ne $item; $item = $item.Parent) {
        if ($item.Exists -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Use an ordinary directory, not a redirected path: $($item.FullName)"
        }
    }
}

function Get-CourtyardPackageRoots([string]$Root) {
    Get-ChildItem -LiteralPath $Root -Force | Where-Object Name -ine 'Captures'
}

function Get-CourtyardFingerprint([string]$Root) {
    $items = foreach ($entry in Get-CourtyardPackageRoots $Root) {
        $entry
        if ($entry.PSIsContainer) { Get-ChildItem -LiteralPath $entry.FullName -Force -Recurse }
    }
    foreach ($item in $items) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Reparse points are not allowed in a player package: $($item.FullName)"
        }
    }
    $items | Where-Object { !$_.PSIsContainer } | Sort-Object FullName -CaseSensitive | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($Root, $_.FullName)
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash
        "$hash  $relative"
    }
}

function Assert-Fingerprint([string[]]$Expected, [string[]]$Actual, [string]$Phase) {
    if (($Expected -join "`n") -cne ($Actual -join "`n")) {
        throw "Courtyard player files changed: $Phase"
    }
}

function Invoke-CourtyardWalk([string]$Player, [string]$Out, [bool]$Warp) {
    & (Join-Path $PSScriptRoot 'verify-courtyard-walk.ps1') -Player $Player -Out $Out -Warp:$Warp
}

function Invoke-CourtyardCapture([string]$Player, [string]$Log, [bool]$Warp, [int]$TimeoutSeconds) {
    $start = [Diagnostics.ProcessStartInfo]::new($Player)
    $start.UseShellExecute = $false
    $start.WorkingDirectory = [IO.Path]::GetDirectoryName($Player)
    foreach ($arg in @('-kvVisualCapture', '-screen-fullscreen', '0', '-logFile', $Log)) {
        $start.ArgumentList.Add($arg)
    }
    if ($Warp) {
        foreach ($arg in @('-force-d3d11', '-force-driver-type-warp')) { $start.ArgumentList.Add($arg) }
    }
    $process = [Diagnostics.Process]::Start($start)
    try {
        if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
            if (!$process.HasExited) { $process.Kill($true); [void]$process.WaitForExit(3000) }
            throw "Courtyard A/B capture timed out; see $Log"
        }
        if ($process.ExitCode -ne 0) { throw "Courtyard A/B exit code $($process.ExitCode); see $Log" }
    } finally { $process.Dispose() }
}

function Invoke-CaptureChecker([string]$Python, [string]$Checker, [string]$Frames, [string]$Log) {
    & $Python $Checker $Frames --log $Log
    if ($LASTEXITCODE -ne 0) { throw "A/B capture checker failed ($LASTEXITCODE); see $Log" }
}

function Invoke-CourtyardAcceptance(
    [string]$Player, [string]$CaptureChecker, [string]$Out, [string]$Python,
    [bool]$Warp, [int]$CaptureTimeoutSeconds
) {
    $exe = Get-Item -LiteralPath $Player -Force
    if ($exe -isnot [IO.FileInfo] -or $exe.Name -ine 'Courtyard.exe') { throw 'Provide the local Courtyard.exe.' }
    $source = $exe.DirectoryName
    if (!(Test-Path -LiteralPath (Join-Path $source 'Courtyard_Data') -PathType Container) -or
        !(Test-Path -LiteralPath (Join-Path $source 'UnityPlayer.dll') -PathType Leaf)) {
        throw 'Use a complete local Courtyard build directory (Courtyard_Data and UnityPlayer.dll are required).'
    }
    $checker = (Get-Item -LiteralPath $CaptureChecker).FullName
    Assert-CaptureChecker $checker

    $outPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
    $id = [Guid]::NewGuid().ToString('N')
    $stage = Join-Path ([IO.Path]::GetTempPath()) "courtyard-acceptance-$id"
    if ((Test-Within $source $outPath) -or (Test-Within $source $stage)) {
        throw 'Report and staging directories must be outside the original player directory.'
    }
    Assert-OrdinaryDirectoryPath $source
    Assert-OrdinaryDirectoryPath $outPath
    Assert-OrdinaryDirectoryPath $stage
    $report = (New-Item -ItemType Directory -Path (Join-Path $outPath $id)).FullName
    Write-Host "Private Courtyard report: $report"
    [void](New-Item -ItemType Directory -Path $stage)
    try {
        $original = @(Get-CourtyardFingerprint $source)
        foreach ($entry in Get-CourtyardPackageRoots $source) {
            Copy-Item -LiteralPath $entry.FullName -Destination $stage -Recurse -Force
        }
        $expected = @(Get-CourtyardFingerprint $stage)
        Assert-Fingerprint $original $expected 'staging copy'
        Set-Content -LiteralPath (Join-Path $report 'before.sha256') -Value $expected

        $stagedPlayer = Join-Path $stage $exe.Name
        $captureDir = Join-Path $stage 'Captures'
        Invoke-CourtyardWalk $stagedPlayer (Join-Path $report 'walk') $Warp
        $afterWalk = @(Get-CourtyardFingerprint $stage)
        Set-Content -LiteralPath (Join-Path $report 'after-walk.sha256') -Value $afterWalk
        Assert-Fingerprint $expected $afterWalk 'after walk'
        if (Test-Path -LiteralPath $captureDir) { throw 'Captures unexpectedly exists before the A/B run.' }

        $captureLog = Join-Path $report 'capture.log'
        Invoke-CourtyardCapture $stagedPlayer $captureLog $Warp $CaptureTimeoutSeconds
        $afterCapture = @(Get-CourtyardFingerprint $stage)
        Set-Content -LiteralPath (Join-Path $report 'after-capture.sha256') -Value $afterCapture
        Assert-Fingerprint $expected $afterCapture 'after A/B capture'
        Assert-Fingerprint $original @(Get-CourtyardFingerprint $source) 'original player'
        $frames = Get-Item -LiteralPath $captureDir -Force
        if (!$frames.PSIsContainer -or ($frames.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'A/B run did not produce a regular Captures folder.'
        }
        $savedFrames = (New-Item -ItemType Directory -Path (Join-Path $report 'Captures')).FullName
        $frameNames = 'medium-before.png', 'medium-after.png', 'close-before.png', 'close-after.png'
        foreach ($name in $frameNames) {
            $frame = Get-Item -LiteralPath (Join-Path $captureDir $name) -Force
            if ($frame -isnot [IO.FileInfo] -or ($frame.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw "Capture is not a regular PNG file: $name"
            }
            Copy-Item -LiteralPath $frame.FullName -Destination $savedFrames
        }
        Invoke-CaptureChecker $Python $checker $savedFrames $captureLog |
            Tee-Object -FilePath (Join-Path $report 'capture-check.log')
    } finally {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
    Write-Host "W-01 local acceptance PASS (walk and A/B, unchanged player): $report"
}

if (!$IsWindows) { throw 'Courtyard acceptance requires Windows; this script runs a local Win64 player.' }
Invoke-CourtyardAcceptance -Player $Player -CaptureChecker $CaptureChecker -Out $Out -Python $Python -Warp $Warp.IsPresent -CaptureTimeoutSeconds $CaptureTimeoutSeconds
