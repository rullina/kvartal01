<#
Паритетный стенд Godot ↔ Unity одной командой (Windows). Задача U-03, репозиторий rullina/kvartal01.
Не проверено: скрипт написан без запуска Godot и Unity.

  .\tools\unity-parity\Run-Parity.ps1 [-Only room_203,corridor_night,yard_morning] [-Godot godot.exe]
        [-Unity 'C:\...\Unity.exe'] [-Out .\parity-out] [-GodotShots <папка готовых Godot-кадров>] [-Scene Assets/.../Game.unity]

1. Godot: tests/shots.tscn снимает точки (или берём готовые -GodotShots, например из артефакта CI «Снимки»).
2. Unity: сборка плеера (Kvartal.Parity.Editor.ParityBatch.Build), запуск с ключами -parity-*.
3. python tools/unity-parity/compare.py: отчёт comment.md и пары *_pair.jpg в <Out>\report.
По умолчанию -Only = три точки приёмки U-03: room_203, corridor_night, yard_morning.
#>
param(
    [string[]]$Only = @('room_203', 'corridor_night', 'yard_morning'),
    [string]$Godot = 'godot',
    [string]$Unity = "$env:ProgramFiles\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe",
    [string]$Out = '',
    [string]$GodotShots = '',
    [string]$Scene = '',
    [string]$Points = ''
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $Out) { $Out = Join-Path $root ("parity-out\Run-" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
if (-not $Points) { $Points = Join-Path $PSScriptRoot 'points.json' }
$godotOut = Join-Path $Out 'godot'
$unityOut = Join-Path $Out 'unity'
$build = Join-Path $Out 'build'
New-Item -ItemType Directory -Force -Path $godotOut, $unityOut, $build | Out-Null
$only = $Only -join ','

# 1. Godot
if ($GodotShots) {
    Copy-Item -Path (Join-Path $GodotShots '*') -Destination $godotOut -Recurse -Force
} else {
    & $Godot --path $root --resolution 1024x576 --fixed-fps 60 --audio-driver Dummy tests/shots.tscn -- "--shots=$godotOut" --quality=3 --nomouse "--only=$only"
    if ($LASTEXITCODE -ne 0) { throw "Godot завершился с кодом $LASTEXITCODE" }
}

# 2. Unity: сборка и запуск (нужна видеокарта: без -nographics)
$project = Join-Path $root 'unity\Kvartal01'
if (-not (Test-Path (Join-Path $project 'ProjectSettings'))) { throw "Нет Unity-проекта $project (задача U-00 не слита)" }
$unityArgs = @('-batchmode', '-quit', '-projectPath', $project, '-buildTarget', 'Win64',
          '-executeMethod', 'Kvartal.Parity.Editor.ParityBatch.Build', '-parity-build', $build,
          '-logFile', (Join-Path $Out 'unity-build.log'))
if ($Scene) { $unityArgs += @('-parity-scene', $Scene) }
& $Unity @unityArgs
if ($LASTEXITCODE -ne 0) { throw "Сборка Unity завершилась с кодом $LASTEXITCODE, см. unity-build.log" }
& (Join-Path $build 'KvartalParity.exe') -screen-width 1024 -screen-height 576 -screen-fullscreen 0 `
    -parity-out $unityOut -parity-points $Points -parity-only $only -logFile (Join-Path $Out 'unity-player.log')
if ($LASTEXITCODE -ne 0) { Write-Warning "Плеер вернул код $LASTEXITCODE (часть точек пропущена), см. unity-player.log" }

# 3. Сравнение
python (Join-Path $PSScriptRoot 'compare.py') --godot $godotOut --unity $unityOut --out (Join-Path $Out 'report') --points $Points
Write-Host "Готово: $(Join-Path $Out 'report\comment.md')"
