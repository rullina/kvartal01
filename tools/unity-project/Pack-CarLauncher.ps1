param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference = 'Stop'
$sha = git -C $PSScriptRoot rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $sha -notmatch '^[a-f0-9]{40}$') { throw 'Expected full Git SHA.' }
$src = Join-Path $PSScriptRoot 'car-launcher'
$null = New-Item -ItemType Directory -Force -Path $Destination
$ps = Join-Path $Destination 'Start-RayFireCar.ps1'
$cmd = Join-Path $Destination 'Start-RayFireCar.cmd'
$text = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $src 'Start-RayFireCar.ps1')
if (-not $text.Contains('@REVISION@')) { throw 'Missing revision placeholder.' }
$text = $text.Replace('@REVISION@', $sha)
[System.IO.File]::WriteAllText($ps, ($text -replace '\r?\n', "`r`n"), [System.Text.UTF8Encoding]::new($true))
Copy-Item -LiteralPath (Join-Path $src 'Start-RayFireCar.cmd') -Destination $cmd -Force
Copy-Item -LiteralPath (Join-Path $src 'Check-RayFireCar.cmd') -Destination $Destination -Force
foreach ($script in @($ps,(Join-Path $PSScriptRoot 'Test-CarPlayer.ps1'),(Join-Path $PSScriptRoot 'First-Run.ps1'),(Join-Path $PSScriptRoot 'Get-RayFirePackage.ps1'),(Join-Path $PSScriptRoot 'Invoke-CarRunner.ps1'))) {
    $errors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($script, [ref]$null, [ref]$errors)
    if ($errors.Count) { throw ($errors -join "`n") }
}
Write-Host "Launcher for rullina/kvartal01 $sha"
