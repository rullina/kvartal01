param(
    [string]$RayFire = 'auto',
    [string]$Editor = ''
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Для сборки и автозаезда нужен ПК с Windows x64.' }

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$revision = 'b456f2dd31692b2a695a1b7cb01d1aae9fa448de'
$id = [guid]::NewGuid().ToString('N')
$source = Join-Path $root "builds/rf-$($id.Substring(0, 12))"

if ($RayFire -ne 'auto') {
    $package = Get-Item -LiteralPath $RayFire
    if ($package.PSIsContainer -or $package.Extension -ne '.unitypackage') {
        throw 'Укажите файл RayFire 2 v2.13 с расширением .unitypackage или -RayFire auto.'
    }
    $RayFire = $package.FullName
}
if ($Editor) { $Editor = (Resolve-Path -LiteralPath $Editor).Path }

& git -C $root rev-parse --verify --quiet "$revision^{commit}" | Out-Null
if ($LASTEXITCODE -ne 0) {
    & git -C $root fetch --no-tags origin $revision
    if ($LASTEXITCODE -ne 0) { throw "Не удалось получить контрольный коммит $revision из origin." }
}

Write-Host "Рабочая копия $revision`: $source"
& git -C $root worktree add --detach -- $source $revision
if ($LASTEXITCODE -ne 0) { throw 'Не удалось создать рабочую копию для RayFire.' }

$buildOptions = @{ CarDemo = $true; RayFire = $RayFire }
if ($Editor) { $buildOptions.Editor = $Editor }
& (Join-Path $source 'tools/unity-project/First-Run.ps1') @buildOptions
if ($LASTEXITCODE -ne 0) {
    throw "Сборка RayFire завершилась с ошибкой. Журналы в $source/unity/Kvartal01.RayFireSpike/Logs."
}

& (Join-Path $source 'tools/unity-project/Test-CarPlayer.ps1') -CheckId $id
$report = Join-Path $source "unity/Kvartal01.RayFireSpike/Build/RayFireCar/check-$id"
$log = Join-Path $report 'runs.log'
$starts = @(Get-Content -LiteralPath $log -Encoding UTF8 | Where-Object { $_ -match ' start sha=' })
if ($starts.Count -ne 4 -or @($starts -cnotmatch ' unity=6000\.3\.30f1 package=RayFire 2 v2\.13$').Count) {
    throw "Версии Unity или RayFire отличаются от контрольных. См. $log"
}
Write-Host "Журнал автозаезда: $log"
