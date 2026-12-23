<#
Паритетный стенд Godot ↔ Unity одной командой (Windows). Задача U-03, репозиторий rullina/kvartal01.

  .\tools\unity-parity\Run-Parity.ps1 [-Only room_203,corridor_night,yard_morning] [-Godot godot.exe]
        [-Unity 'C:\...\Unity.exe'] [-Out .\parity-out] [-GodotShots <папка готовых Godot-кадров>]
        [-Scene Assets/.../Game.unity] [-Points <файл.json>]

1. Godot: tests/shots.tscn снимает точки (или берём готовые -GodotShots, например из артефакта CI «Снимки»).
2. Unity: сборка плеера (Kvartal.Parity.Editor.ParityBatch.Build), запуск с ключами -parity-*.
3. python tools/unity-parity/compare.py: отчёт comment.md и пары *_pair.jpg в <Out>\report.
По умолчанию -Only = три точки приёмки U-03: room_203, corridor_night, yard_morning.
Файл точек: явно заданный -Points, совместимый points.exported.json, затем points.json.
#>
param(
    [string[]]$Only = @('room_203', 'corridor_night', 'yard_morning'),
    [string]$Godot = 'godot',
    [string]$Unity = "$env:ProgramFiles\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe",
    [string]$Out = '',
    [string]$GodotShots = '',
    [string]$Scene = '',
    [string]$Points = '',
    [string]$GodotProject = $env:KVARTAL_GODOT_ARCHIVE
)
$ErrorActionPreference = 'Stop'

function Test-PointVector($Value) {
    if ($Value -isnot [array] -or $Value.Count -ne 3) { return $false }
    foreach ($component in $Value) {
        if ($component -isnot [long] -and $component -isnot [int] -and $component -isnot [double]) {
            return $false
        }
        if ([double]::IsNaN($component) -or [double]::IsInfinity($component)) { return $false }
    }
    return $true
}

function Test-ExportedPoints([string]$Path, [string]$DefaultPath) {
    try {
        $export = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($export.schema -ne 1 -or $export.points -isnot [array] -or $export.points.Count -eq 0) { return $false }
        if ($null -ne $export.godot -and $export.godot -isnot [pscustomobject]) { return $false }

        $exportById = @{}
        foreach ($point in $export.points) {
            if ($point.id -isnot [string] -or $point.id -cnotmatch '^[a-z0-9_]+$' -or $exportById.ContainsKey($point.id)) {
                return $false
            }
            if (-not (Test-PointVector $point.pos) -or $point.mode -cnotin @('player', 'free')) { return $false }
            if ($point.mode -eq 'free') {
                if (-not (Test-PointVector $point.look_at)) { return $false }
                $dx = $point.look_at[0] - $point.pos[0]
                $dy = $point.look_at[1] - $point.pos[1]
                $dz = $point.look_at[2] - $point.pos[2]
                if (($dx * $dx + $dy * $dy + $dz * $dz) -lt 1e-8) { return $false }
            }
            $exportById[$point.id] = $point
        }

        $defaults = Get-Content -LiteralPath $DefaultPath -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($point in $defaults.points) {
            if (-not $exportById.ContainsKey($point.id)) { return $false }
            $prep = $exportById[$point.id].prep
            if ($point.prep.id -and ($prep.id -cne $point.prep.id -or $prep.note -cne $point.prep.note)) { return $false }
        }
        return $true
    } catch {
        return $false
    }
}

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $Out) { $Out = Join-Path $root ("parity-out\Run-" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
if ($PSBoundParameters.ContainsKey('Points')) {
    if (-not $Points -or -not (Test-Path -LiteralPath $Points -PathType Leaf)) { throw "Файл -Points не найден: $Points" }
    $Points = (Resolve-Path -LiteralPath $Points).Path
} else {
    $Points = Join-Path $PSScriptRoot 'points.json'
    $exportedPoints = Join-Path $PSScriptRoot 'points.exported.json'
    if (Test-Path -LiteralPath $exportedPoints -PathType Leaf) {
        if (Test-ExportedPoints $exportedPoints $Points) {
            $Points = $exportedPoints
        } else {
            Write-Warning "Несовместимый $exportedPoints. Используется $Points."
        }
    }
}
Write-Host "Точки: $Points"
$godotOut = Join-Path $Out 'godot'
$unityOut = Join-Path $Out 'unity'
$build = Join-Path $Out 'build'
New-Item -ItemType Directory -Force -Path $godotOut, $unityOut, $build | Out-Null
$only = $Only -join ','

# 1. Godot
if ($GodotShots) {
    Copy-Item -Path (Join-Path $GodotShots '*') -Destination $godotOut -Recurse -Force
} else {
    if (!$GodotProject -or !(Test-Path -LiteralPath (Join-Path $GodotProject 'project.godot') -PathType Leaf)) {
        throw 'Specify -GodotShots or -GodotProject pointing to a checkout of archive/godot.'
    }
    & $Godot --path $GodotProject --resolution 1024x576 --fixed-fps 60 --audio-driver Dummy tests/shots.tscn -- "--shots=$godotOut" --quality=3 --nomouse "--only=$only"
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
if ($LASTEXITCODE -ne 0) { throw "compare.py завершился с кодом $LASTEXITCODE" }
Write-Host "Готово: $(Join-Path $Out 'report\comment.md')"
