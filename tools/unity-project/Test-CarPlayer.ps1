param([ValidatePattern('^[0-9a-f]{32}$')][string]$CheckId = ([guid]::NewGuid().ToString('N')))
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dest = Join-Path $root 'unity/Kvartal01.RayFireSpike/Build/RayFireCar'
$exe = Join-Path $dest 'RayFireCar.exe'
$sha = git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $sha -notmatch '^[0-9a-f]{40}$' -or
    (Get-Content -Raw -LiteralPath (Join-Path $dest 'rayfire-car.txt')).Trim() -ne $sha) {
    throw 'SHA сборки не совпадает с рабочей копией.'
}
$id = $CheckId
$report = Join-Path $dest "check-$id"
if (Test-Path -LiteralPath $report) { throw 'Check report already exists.' }
$null = New-Item -ItemType Directory -Path $report
Write-Host "Проверка RayFireCar. Кадры и журналы: $report"
$options = "-kvCarCheck $id -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile check-$id/player.log"
$player = Start-Process -FilePath $exe -WorkingDirectory $dest -ArgumentList $options -PassThru
$null = $player.Handle
if (-not $player.WaitForExit(210000)) {
    $player.Kill()
    throw 'Превышено время автозаезда. См. player.log и runs.log.'
}
$log = Get-Content -LiteralPath (Join-Path $report 'runs.log') -Encoding UTF8
if ($player.ExitCode -ne 0 -or -not ($log -match 'run=4 check=passed$') -or
    -not ($log -match 'run=1 check=light_ok$') -or @($log -match ' reset$').Count -ne 3 -or
    ($log -match 'startup_failed|check=failed| partial ')) {
    throw "Автозаезд не пройден. Код $($player.ExitCode). См. $report"
}
foreach ($n in 1..4) {
    $rows = @($log -match " run=$n ")
    if (-not ($rows -match " start sha=$sha ") -or -not ($rows -match ' frame_end=.*camera=True$') -or
        @($rows -match ' impact .*peak_dynamic_fragments=[1-9][0-9]*$').Count -ne 1) {
        throw "Неполные данные заезда $n."
    }
    foreach ($phase in 'start','impact') {
        $frame = Get-Item -LiteralPath (Join-Path $report "$n-$phase.png")
        if ($frame.Length -lt 100) { throw "Нет кадра $n-$phase." }
    }
    $rows -match ' start sha=| impact normal_mps=' | ForEach-Object { Write-Host $_ }
}
Write-Host 'OK: лёгкое касание, четыре удара с физическими телами, три сброса. Проверьте видимость осколков на PNG.'
