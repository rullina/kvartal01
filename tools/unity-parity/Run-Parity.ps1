<#
Run the Godot ↔ Unity parity check on Windows with one command (U-03, rullina/kvartal01).

  .\tools\unity-parity\Run-Parity.ps1 [-Only room_203,corridor_night,yard_morning] [-Godot godot.exe]
        [-Unity 'C:\...\Unity.exe'] [-Out .\parity-out] [-GodotShots <existing-Godot-frames-directory>]
        [-Scene Assets/.../Game.unity] [-Points <file.json>]

1. Capture Godot views with tests/shots.tscn or pass existing frames via -GodotShots, e.g. from the archived Screenshots («Снимки») CI artifact.
2. Build the Unity player with Kvartal.Parity.Editor.ParityBatch.Build and run it with -parity-* flags.
3. python tools/unity-parity/compare.py writes comment.md and *_pair.jpg pairs in <Out>\report.
-Only defaults to the three U-03 acceptance points room_203, corridor_night and yard_morning.
Use explicit -Points first, then a compatible points.exported.json, then points.json.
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
    if (-not $Points -or -not (Test-Path -LiteralPath $Points -PathType Leaf)) { throw "Missing -Points file: $Points" }
    $Points = (Resolve-Path -LiteralPath $Points).Path
} else {
    $Points = Join-Path $PSScriptRoot 'points.json'
    $exportedPoints = Join-Path $PSScriptRoot 'points.exported.json'
    if (Test-Path -LiteralPath $exportedPoints -PathType Leaf) {
        if (Test-ExportedPoints $exportedPoints $Points) {
            $Points = $exportedPoints
        } else {
            Write-Warning "Incompatible $exportedPoints. Using $Points."
        }
    }
}
Write-Host "Points: $Points"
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
    if ($LASTEXITCODE -ne 0) { throw "Godot exited with code $LASTEXITCODE" }
}

# 2. Build and run Unity with a GPU. Omit -nographics.
$project = Join-Path $root 'unity\Kvartal01'
if (-not (Test-Path (Join-Path $project 'ProjectSettings'))) { throw "Missing Unity project $project (U-00 has not merged)" }
$unityArgs = @('-batchmode', '-quit', '-projectPath', $project, '-buildTarget', 'Win64',
          '-executeMethod', 'Kvartal.Parity.Editor.ParityBatch.Build', '-parity-build', $build,
          '-logFile', (Join-Path $Out 'unity-build.log'))
if ($Scene) { $unityArgs += @('-parity-scene', $Scene) }
& $Unity @unityArgs
if ($LASTEXITCODE -ne 0) { throw "Unity build exited with code $LASTEXITCODE. See unity-build.log" }
& (Join-Path $build 'KvartalParity.exe') -screen-width 1024 -screen-height 576 -screen-fullscreen 0 `
    -parity-out $unityOut -parity-points $Points -parity-only $only -logFile (Join-Path $Out 'unity-player.log')
if ($LASTEXITCODE -ne 0) { Write-Warning "Player returned $LASTEXITCODE (some points skipped). See unity-player.log" }

# 3. Compare frames.
python (Join-Path $PSScriptRoot 'compare.py') --godot $godotOut --unity $unityOut --out (Join-Path $Out 'report') --points $Points
if ($LASTEXITCODE -ne 0) { throw "compare.py exited with code $LASTEXITCODE" }
Write-Host "Done: $(Join-Path $Out 'report\comment.md')"
