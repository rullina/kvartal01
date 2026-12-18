# Portable process smoke: pwsh -NoProfile -File tools/unity-sandbox/test_launch_guard.ps1
# Load only the two guard functions. Do not start the player or import Win32.
$ErrorActionPreference = 'Stop'
$tokens = $null
$errors = $null
$scriptPath = Join-Path $PSScriptRoot 'check_playable_win64.ps1'
$tree = [Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
foreach ($name in 'Assert-LaunchWindow', 'Wait-LaunchStability') {
    $definition = @($tree.FindAll({
        param($node)
        $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq $name
    }, $true))
    if ($definition.Count -ne 1) { throw "Expected one definition of $name." }
    . ([scriptblock]::Create($definition[0].Extent.Text))
}

function Test-LaunchWindowAccess([Diagnostics.Process]$Game, [IntPtr]$Window) {
    $script:checks++
    if ($script:releaseOnCheck -and $script:checks -eq 1) {
        [IO.File]::WriteAllText($script:releaseFile, '')
    }
    return ($script:windowMode -eq 'active' -or ($script:windowMode -eq 'lost' -and $script:checks -eq 1))
}

function Test-GuardCase([string]$Name, [string]$WindowMode, [string]$ExitCode, [string]$ExpectedError) {
    $script:windowMode = $WindowMode
    $script:checks = 0
    $script:releaseOnCheck = $ExitCode -ne ''
    $script:releaseFile = Join-Path $temp "$Name-go"
    $readyFile = Join-Path $temp "$Name-ready"
    $code = @'
[IO.File]::WriteAllText($env:KV_GUARD_READY, '')
while (![IO.File]::Exists($env:KV_GUARD_RELEASE)) { Start-Sleep -Milliseconds 25 }
exit ([int]$env:KV_GUARD_EXIT)
'@
    $start = [Diagnostics.ProcessStartInfo]::new($runner)
    $start.UseShellExecute = $false
    foreach ($arg in '-NoLogo', '-NoProfile', '-NonInteractive', '-EncodedCommand',
        ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($code)))) {
        $start.ArgumentList.Add($arg)
    }
    $start.Environment['KV_GUARD_READY'] = $readyFile
    $start.Environment['KV_GUARD_RELEASE'] = $script:releaseFile
    $start.Environment['KV_GUARD_EXIT'] = $ExitCode
    $game = [Diagnostics.Process]::Start($start)
    try {
        $ready = [Diagnostics.Stopwatch]::StartNew()
        while (![IO.File]::Exists($readyFile) -and !$game.HasExited -and $ready.ElapsedMilliseconds -lt 10000) {
            Start-Sleep -Milliseconds 25
        }
        if (![IO.File]::Exists($readyFile) -or $game.HasExited) { throw "[$Name] Dummy process did not start." }
        $duration = if ($script:releaseOnCheck) { 2000 } else { 500 }
        $elapsed = [Diagnostics.Stopwatch]::StartNew()
        $actualError = ''
        try {
            Wait-LaunchStability -Game $game -Window ([IntPtr]1) -Milliseconds $duration
        } catch {
            $actualError = $_.Exception.Message
        }
        if ($ExpectedError) {
            if ($actualError -notmatch $ExpectedError) { throw "[$Name] Expected $ExpectedError; got '$actualError'." }
        } elseif ($actualError -or $elapsed.ElapsedMilliseconds -lt $duration -or $script:checks -lt 2) {
            throw "[$Name] Process stability was not verified (error='$actualError', HWND observations=$script:checks)."
        }
        Write-Output "PASS $Name"
    } finally {
        if (!$game.HasExited) { $game.Kill() }
        [void]$game.WaitForExit(2000)
        $game.Dispose()
    }
}

$runner = (Get-Process -Id $PID).Path
$temp = Join-Path ([IO.Path]::GetTempPath()) ("kvartal-launch-guard-" + [Guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($temp)
try {
    Test-GuardCase 'survives' 'active' '' ''
    Test-GuardCase 'early-normal-exit' 'active' '0' 'exited early with code 0\.'
    Test-GuardCase 'early-error-exit' 'active' '23' 'exited early with code 23\.'
    Test-GuardCase 'window-unavailable' 'none' '' 'Cannot verify launch:.*active desktop window'
    Test-GuardCase 'window-lost' 'lost' '' 'Cannot verify launch:.*active desktop window'
} finally {
    [IO.Directory]::Delete($temp, $true)
}
