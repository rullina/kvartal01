param([string]$RayFire = 'auto', [string]$Editor = '', [switch]$Check)
$ErrorActionPreference = 'Stop'
$branch = 'unity/rayfire-car-demo'
$target = '@REVISION@'
if ($target -notmatch '^[0-9a-f]{40}$') { throw 'Используйте архив из GitHub Actions.' }
$root = $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $root '.git'))) { $root = Split-Path -Parent $root }
if (-not (Test-Path -LiteralPath (Join-Path $root '.git')) -or
    -not (Test-Path -LiteralPath (Join-Path $root 'unity/Kvartal01/ProjectSettings/ProjectVersion.txt'))) {
    throw 'Распакуйте файлы рядом с FirstRun-Unity.cmd в рабочей папке rullina/kvartal01.'
}
Set-Location -LiteralPath $root
function Invoke-CheckedGit {
    & git @args
    if ($LASTEXITCODE -ne 0) { throw "Git не выполнил команду $args. Локальные правки принудительно не сбрасываются." }
}
Write-Host 'rullina/kvartal01  |  RayFire Car  |  PR #116'
& git rev-parse --verify --quiet "$target^{commit}" | Out-Null
if ($LASTEXITCODE -ne 0) {
    Invoke-CheckedGit fetch --no-tags origin "refs/heads/$branch"
    if ((Invoke-CheckedGit rev-parse FETCH_HEAD) -ne $target) { throw 'SHA загруженной ветки отличается от проверенной версии PR #116.' }
}
& git show-ref --verify --quiet "refs/heads/$branch"
if ($LASTEXITCODE -ne 0) {
    Invoke-CheckedGit switch -c $branch $target
} else {
    & git merge-base --is-ancestor "refs/heads/$branch" $target
    if ($LASTEXITCODE -ne 0) { throw 'Ветка разошлась с проверенной версией. Локальные коммиты сохранены.' }
    Invoke-CheckedGit switch $branch
    Invoke-CheckedGit merge --ff-only $target
}
if ((Invoke-CheckedGit rev-parse HEAD) -ne $target) { throw 'Не удалось проверить SHA проекта.' }
& git diff --quiet HEAD -- tools/unity-project/First-Run.ps1 tools/unity-project/Test-CarPlayer.ps1 unity/Kvartal01/Assets/Kvartal/Bench/Editor/KvartalBuild.cs unity/Kvartal01/Assets/Kvartal/School/FractureSpikeRayFire
if ($LASTEXITCODE -ne 0) { throw 'В скрипте сборки или коде демки есть локальные изменения. Сборка остановлена.' }
$dest = Join-Path $root 'unity/Kvartal01.RayFireSpike/Build/RayFireCar'
$exe = Join-Path $dest 'RayFireCar.exe'
$marker = Join-Path $dest 'rayfire-car.txt'
$build = Join-Path $root 'tools/unity-project/First-Run.ps1'
$opts = @('-CarDemo','-RayFire',$RayFire)
if ($Editor) { $opts += @('-Editor',$Editor) }
& powershell -NoProfile -ExecutionPolicy Bypass -File $build @opts
if ($LASTEXITCODE -ne 0) { throw 'Сборка остановлена. Подробности выше. Старый EXE не запускается.' }
if (-not (Test-Path -LiteralPath $exe) -or -not (Test-Path -LiteralPath $marker) -or
    (Get-Content -Raw -LiteralPath $marker).Trim() -ne $target) { throw 'Не удалось подтвердить EXE и SHA сборки.' }
if ($Check) {
    & (Join-Path $root 'tools/unity-project/Test-CarPlayer.ps1')
    exit 0
}
$playerLog = Join-Path $dest 'RayFireCar-player.log'
$session = Join-Path $dest 'runs.log'
$from = if (Test-Path -LiteralPath $session) { (Get-Item -LiteralPath $session).Length } else { 0 }
$player = Start-Process -FilePath $exe -WorkingDirectory $dest -PassThru -ArgumentList '-force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "RayFireCar-player.log"'
Write-Host "Проверяю первый кадр. Журнал: $playerLog"
$limit = (Get-Date).AddSeconds(40)
while ((Get-Date) -lt $limit -and -not $player.HasExited) {
    Start-Sleep -Milliseconds 500
    if (-not (Test-Path -LiteralPath $session)) { continue }
    $stream = [System.IO.File]::Open($session, 'Open', 'Read', 'ReadWrite')
    try {
        $stream.Position = $from
        $reader = New-Object System.IO.StreamReader($stream)
        try { $text = $reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $stream.Dispose() }
    if ($text -match 'startup_failed') { Write-Host $text; break }
    if ($text -match 'startup_frame=(invalid|dark_or_flat|capture_failed)') { Write-Host $text; break }
    if ($text.Contains("start sha=$target") -and $text -match 'frame_end=.+camera=True' -and $text -match 'startup_frame=visible') {
        Write-Host 'Сцена запущена, первый кадр не однотонный и не чёрный.'
        exit 0
    }
}
Write-Host "Журналы: $session и $playerLog"
if (Test-Path -LiteralPath $playerLog) {
    Get-Content -LiteralPath $playerLog -Tail 120 | Select-String -Pattern 'error|fail|exception|shader|license' | Select-Object -Last 8
}
throw 'Не удалось подтвердить первый кадр. Окно игры не закрывается принудительно.'
