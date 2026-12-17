param(
    [string]$Editor = "$env:ProgramFiles\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe",
    [switch]$CheckOnly,
    [switch]$CurtainProbe
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Unity'
$repo = (Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.FullName
$checks = Join-Path $PSScriptRoot 'route-check'
# Stage the unchanged slice exactly as the standalone Win64 test in #6 does.
& (Join-Path $PSScriptRoot 'Run203.ps1') -CheckOnly

$entries = @(Get-Content -Encoding UTF8 -LiteralPath (Join-Path $checks 'inputs.sha256'))
$seen = @{}
foreach ($line in $entries) {
    if ($line -cnotmatch '^([a-f0-9]{64})  ([a-zA-Z0-9_./-]+)$') { throw "Malformed input: $line" }
    $expected = $Matches[1]
    $path = $Matches[2]
    if ($seen.ContainsKey($path) -or $path.Contains('..') -or $path.StartsWith('/')) { throw "Invalid input: $path" }
    $seen[$path] = $true
    $file = Join-Path $repo $path
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing route input: $path" }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected) {
        throw "Route input differs from the tested revision: $path"
    }
}
if ($seen.Count -ne 32) { throw 'Incomplete route inputs' }
$packages = Get-Content -Raw -LiteralPath (Join-Path $project 'Packages\manifest.json') | ConvertFrom-Json
foreach ($module in 'audio','physics','imgui','jsonserialize','imageconversion','ui') {
    $name = 'com.unity.modules.' + $module
    if ($packages.dependencies.$name -ne '1.0.0') { throw "Missing module: $name" }
}
$scripts = Get-ChildItem -Recurse -File -Filter '*.cs' -LiteralPath (Join-Path $project 'Assets\Route')
foreach ($file in $scripts) {
    if (!$file.Length -or !(Test-Path -LiteralPath ($file.FullName+'.meta'))) { throw "Script or meta missing: $file" }
}
Write-Host "Route input OK: $($seen.Count) hashes, 6 modules, $($scripts.Count) scripts with .meta"
if ($CheckOnly) { return }
if (!(Test-Path -LiteralPath $Editor -PathType Leaf)) {
    throw "Install Unity 6000.3.30f1 with Windows x64 Mono or specify -Editor 'path\to\Unity.exe'."
}

$run = Join-Path $PSScriptRoot ('Run-Route-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run | Out-Null
Write-Host "Local results: $run"
function Invoke-RouteProcess([string]$File, [string]$Options, [int]$Seconds) {
    $process = Start-Process -FilePath $File -ArgumentList $Options -PassThru -WorkingDirectory $run
    $null = $process.Handle
    if (!$process.WaitForExit(1000*$Seconds)) {
        throw "Timeout. Inspect process $($process.Id) and logs in $run"
    }
    if ($process.ExitCode -ne 0) { throw "Exit $($process.ExitCode) from $File. See $run" }
}

$previous = $env:KV_ROUTE_RUN
try {
    $env:KV_ROUTE_RUN = $run
    $build = '-batchmode -quit -projectPath "{0}" -buildTarget Win64 -executeMethod Kvartal.Route.BuildRoute.Run -logFile "{1}\editor.log"' -f $project,$run
    Invoke-RouteProcess $Editor $build 1800
    $exe = Join-Path $run 'KvartalRoute.exe'
    if (!(Test-Path -LiteralPath $exe) -or
        (Get-Content -Raw -LiteralPath (Join-Path $run 'build.txt')) -ne '6000.3.30f1 Win64 OK') {
        throw 'Missing build or wrong Unity version'
    }
    $play = '-screen-fullscreen 0 -screen-width 1280 -screen-height 720 --verify-route -logFile "{0}\player.log"' -f $run
    if ($CurtainProbe) { $play += ' --probe-curtains' }
    Invoke-RouteProcess $exe $play 900
    $resume = '-screen-fullscreen 0 -screen-width 1280 -screen-height 720 --verify-route --resume-route -logFile "{0}\cold.log"' -f $run
    Invoke-RouteProcess $exe $resume 300
    & (Join-Path $checks 'VerifyRun.ps1') -RunPath $run
    Write-Host "Manual walk: $exe"
} finally {
    $env:KV_ROUTE_RUN = $previous
}
