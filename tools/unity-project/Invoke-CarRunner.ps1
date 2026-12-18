# Executed only in the trusted, opt-in self-hosted Windows job, after pinning the checkout.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'self-hosted' -or $env:OS -ne 'Windows_NT') {
    throw 'Only the dedicated self-hosted Windows Actions runner may execute this script.'
}
if ((Get-Process -Id $PID).SessionId -eq 0 -or -not [Environment]::UserInteractive) {
    throw 'Interactive Windows desktop required; do not run the runner as a service.'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Set-Location -LiteralPath $root
$sha = git rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $sha -ne $env:GITHUB_SHA) { throw 'Unexpected checkout SHA.' }
$spike = Join-Path $root 'unity/Kvartal01.RayFireSpike'
$localLog = Join-Path $spike ("Logs/actions-" + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Force -Path $localLog
$buildLog = Join-Path $localLog 'build.log'
$opts = @('-CarDemo')
if ($env:KVARTAL_RAYFIRE_PACKAGE) { $opts += @('-RayFire', $env:KVARTAL_RAYFIRE_PACKAGE) }
# Child processes prevent exit in First-Run.ps1 from exiting this wrapper.
# Full logs can contain local paths and vendor diagnostics; keep them on the runner.
$ErrorActionPreference = 'Continue'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'First-Run.ps1') @opts *> $buildLog
$buildCode = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($buildCode -ne 0) {
    $category = 'build_or_import'
    if (Select-String -LiteralPath $buildLog -Pattern 'license|licensing|лиценз' -Quiet) { $category = 'unity_license' }
    elseif (Select-String -LiteralPath $buildLog -Pattern 'пакет не найден' -Quiet) { $category = 'rayfire_missing' }
    elseif (Select-String -LiteralPath $buildLog -Pattern 'не найден Unity' -Quiet) { $category = 'unity_missing' }
    throw "RayFireCar build failed: category=$category exit=$buildCode. Full diagnostics stay on the PC (Logs/actions-* and Logs/car-*)."
}
Write-Host "RayFireCar Win64 built: sha=$sha"
$id = [guid]::NewGuid().ToString('N')
$testLog = Join-Path $localLog 'test.log'
$ErrorActionPreference = 'Continue'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-CarPlayer.ps1') -CheckId $id *> $testLog
$testCode = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
$report = Join-Path $spike "Build/RayFireCar/check-$id/runs.log"
# Emit only structured, bounded, non-sensitive telemetry. Never dump Unity stack traces,
# paths, raw player logs, screenshots, package contents or the executable.
if (Test-Path -LiteralPath $report) {
    foreach ($line in (Get-Content -LiteralPath $report -Encoding UTF8)) {
        if ($line -match ' run=[1-4] (?:scene=RayFireCar unity=[0-9.a-z]+ api=[A-Za-z0-9]+|start sha=[0-9a-f]{40} unity=[0-9.a-z]+ package=[A-Za-z0-9 ._-]{1,60}|frame_end=\d+ size=\d+x\d+ camera=(?:True|False)|render pipeline=[A-Za-z0-9_]+ device=[A-Za-z0-9]+|render surface=Universal Render Pipeline/(?:Lit|Unlit)|capture=(?:start|impact) range=\d+ bright_pct=\d+ error_pink_pct=\d+|touch normal_mps=[0-9.,]+|impact normal_mps=[0-9.,]+ contact_ms=[0-9.,]+ fragment_frame_ms=[0-9.,]+ peak_dynamic_fragments=\d+|reset|check=(?:light_ok|passed|failed reason=(?:start|light contact|fragments|metrics|timeout)))$') {
            Write-Host $Matches[0].Trim()
        } elseif ($line -match ' run=[1-4] startup_failed ') {
            Write-Host 'startup_failed (details on PC)'
        }
    }
} else { Write-Host 'No game telemetry: player did not reach scene startup or could not write the report.' }
if ($testCode -ne 0) { throw "RayFireCar automated drive failed (exit=$testCode). Full logs and PNG stay on the PC." }
Write-Host 'PASS: four impacts, three resets, non-uniform visible frames; manual keys and appearance still require visual acceptance.'
