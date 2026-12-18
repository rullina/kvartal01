<#
.SYNOPSIS
  Первый запуск Unity-проекта Kvartal01 на ПК одной командой (задача U-00c).

.DESCRIPTION
  Что делает по порядку (каждый шаг пишет статус в отчёт, сбой одного шага не прячет остальные):
    1. сведения о ПК, версия Git, поиск редактора Unity нужной версии;
    2. драйвер слияния UnityYAMLMerge для Git (один раз);
    3. тесты логики на dotnet (если dotnet установлен);
    4. импорт проекта и первичная настройка (пакеты, компиляция, URP, настройки игрока);
    5. EditMode-тесты Unity;
    6. сборка Windows 64 (Build\Win64\Kvartal01.exe);
    7. по ключу -Bench: замер URP против HDRP (сборка плеера на каждый вариант, прогон сцен, таблица BENCH.md);
    7б. по ключу -RayFire <пакет>: проба RayFire 2 на стене и окне школы (U-23c, docs/unity/rayfire-spike.md): копия проекта
        рядом (unity\Kvartal01.RayFireSpike), пакет импортируется только в копию, сборка плеера, три прогона своей нарезки и RayFire, таблица RAYFIRE.md;
    8. отчёт REPORT.md и архив для передачи; по ключу -Publish: ветка с отчётом и изменениями проекта в GitHub.

  Не проверялось: ни одна строка этого скрипта на настоящем Windows с Unity не запускалась (писался в облаке без Windows и Unity).
  Если что-то упало, отчёт всё равно создаётся и показывает, на каком шаге и с какой ошибкой.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1
  powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1 -Bench -Publish
  powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1 -CheckOnly
  powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1 -RayFire "D:\Downloads\RayFire 2 v2.13.unitypackage" -SkipUnityTests -SkipBuild
  FirstRun-Unity.cmd -CarDemo   # отдельный Win64-заезд, повторное использование импорта #111
  powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1 -RayFire auto -SkipUnityTests -SkipBuild   # поиск в кэше Asset Store и в Загрузках
#>
param(
    [string]$Editor = '',            # путь к Unity.exe; по умолчанию ищется версия из ProjectVersion.txt
    [string]$Editor67 = '',          # путь к Unity.exe версии 6.7 LTS для варианта urp67 (по желанию, только с -Bench)
    [switch]$RayFireFromRelease,     # только локальный ПК: скачать закреплённый пакет, если импорта/файла ещё нет
    [switch]$CarDemo,                # только заезд на копии #111, без прогона стенда и публикации
    [switch]$CheckOnly,              # только проверить окружение и показать план
    [switch]$SkipDotnet,
    [switch]$SkipUnityTests,
    [switch]$SkipBuild,
    [switch]$Bench,                  # замер URP против HDRP
    [int]$BenchSeconds = 60,         # длительность замера на сцену
    [string[]]$BenchRes = @('1920x1080', '2560x1440'),
    [string[]]$BenchApis = @('d3d12'),   # d3d12, d3d11
    [switch]$Publish,                # закоммитить отчёт и изменения проекта в новую ветку и отправить в GitHub
    [string]$RayFire = '',           # проба RayFire 2 (U-23c): путь к .unitypackage, к папке с ним или 'auto' (кэш Asset Store и Загрузки). Пакет в Git не попадает
    [ValidateRange(1, [int]::MaxValue)]
    [int]$SpikeRuns = 3,             # сколько раз повторить прогон пробы
    [int]$SpikeFrames = 300          # кадров окна замера на сценарий
)

if ($RayFireFromRelease -and (-not $CarDemo -or $env:GITHUB_ACTIONS -eq 'true')) { throw '-RayFireFromRelease is for local -CarDemo only.' }
$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'
if ($CarDemo) {
    if ($Publish -or $Bench) { throw 'Для -CarDemo не используйте -Publish и -Bench.' }
    if (-not $RayFire) { $RayFire = 'auto' }
    $ErrorActionPreference = 'Stop'
}
$script:Steps = New-Object System.Collections.ArrayList
$started = Get-Date

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$Project = Join-Path $RepoRoot 'unity\Kvartal01'
$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$spikeProj = Join-Path $RepoRoot 'unity\Kvartal01.RayFireSpike'
$Out = Join-Path $Project ("Reports\first-run-" + $Stamp)
if ($CarDemo) { $Out = Join-Path $spikeProj ("Logs\car-" + $Stamp) }
New-Item -ItemType Directory -Force -Path $Out | Out-Null

function Say([string]$text, [string]$color = 'Gray') { Write-Host $text -ForegroundColor $color }

function Add-Step([string]$name, [string]$status, [string]$detail = '') {
    [void]$script:Steps.Add([pscustomobject]@{ Step = $name; Status = $status; Detail = $detail })
    $c = 'Gray'
    if ($status -eq 'OK') { $c = 'Green' } elseif ($status -eq 'FAIL') { $c = 'Red' } elseif ($status -eq 'WARN') { $c = 'Yellow' }
    Say ("[{0}] {1}  {2}" -f $status, $name, $detail) $c
}

function Publish-RunReport([string]$Branch, [string[]]$Paths) {
    & git -C $RepoRoot checkout -b $Branch
    if ($LASTEXITCODE -ne 0) {
        Add-Step 'Публикация' 'FAIL' "Не удалось создать ветку $Branch. Отчёт сохранён локально."
        return
    }
    & git -C $RepoRoot add -- @Paths
    if ($LASTEXITCODE -ne 0) {
        Add-Step 'Публикация' 'FAIL' 'git add завершился ошибкой. Отчёт сохранён локально.'
        return
    }
    & git -C $RepoRoot commit --only -m "unity: отчёт первого запуска на ПК ($Stamp)" -- @Paths
    if ($LASTEXITCODE -ne 0) {
        Add-Step 'Публикация' 'FAIL' 'git commit завершился ошибкой. Отчёт сохранён локально.'
        return
    }
    & git -C $RepoRoot push -u origin $Branch
    if ($LASTEXITCODE -ne 0) {
        Add-Step 'Публикация' 'FAIL' "Не удалось отправить ветку $Branch. Коммит сохранён локально."
        return
    }
    Add-Step 'Публикация' 'OK' "Ветка отправлена: $Branch"
}

function Invoke-Proc([string]$File, [string]$Arguments, [string]$StdOut, [string]$StdErr, [int]$TimeoutMin, [string]$WorkDir = '') {
    $params = @{ FilePath = $File; ArgumentList = $Arguments; PassThru = $true }
    if ($IsWindows -ne $false) { $params['WindowStyle'] = 'Hidden' }   # в Windows PowerShell 5.1 переменной $IsWindows нет, это тоже «Windows»
    if ($StdOut) { $params['RedirectStandardOutput'] = $StdOut }
    if ($StdErr) { $params['RedirectStandardError'] = $StdErr }
    if ($WorkDir) { $params['WorkingDirectory'] = $WorkDir }
    $p = Start-Process @params
    $null = $p.Handle   # без этого в Windows PowerShell 5.1 ExitCode остаётся пустым
    if (-not $p.WaitForExit($TimeoutMin * 60 * 1000)) {
        try { $p.Kill() } catch { }
        return -999
    }
    return $p.ExitCode
}

function Invoke-Unity([string]$UnityExe, [string]$Arguments, [string]$Log, [int]$TimeoutMin) {
    $a = $Arguments + ' -logFile "' + $Log + '"'
    return Invoke-Proc $UnityExe $a '' '' $TimeoutMin
}

# Строки лога Unity, по которым видно причину сбоя.
function Get-UnityProblems([string]$Log, [int]$Max = 40) {
    if (-not (Test-Path -LiteralPath $Log)) { return @('лог не создан: ' + $Log) }
    $pat = 'error CS\d+|Aborting batchmode|Scripts have compiler errors|resolving packages|No valid Unity Editor license|license is invalid|KVARTAL-[A-Z]+: (сбой|нет|не |пакет)|Exception:|Cannot resolve|Unable to resolve'
    $lines = Select-String -LiteralPath $Log -Pattern $pat -Encoding UTF8 | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique
    return @($lines | Select-Object -First $Max)
}

function Get-EditorVersion {
    $f = Join-Path $Project 'ProjectSettings\ProjectVersion.txt'
    $line = Get-Content -LiteralPath $f -Encoding UTF8 | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
    return ($line -replace 'm_EditorVersion:\s*', '').Trim()
}

function Find-Editor([string]$Version) {
    $cands = New-Object System.Collections.ArrayList
    if ($env:UNITY_EDITOR) { [void]$cands.Add($env:UNITY_EDITOR) }
    if ($env:ProgramFiles) { [void]$cands.Add((Join-Path $env:ProgramFiles ("Unity\Hub\Editor\" + $Version + "\Editor\Unity.exe"))) }
    $sec = ''
    if ($env:APPDATA) { $sec = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json' }
    if ($sec -and (Test-Path -LiteralPath $sec)) {
        try {
            $p = (Get-Content -Raw -LiteralPath $sec | ConvertFrom-Json)
            if ($p) { [void]$cands.Add((Join-Path ([string]$p) ($Version + "\Editor\Unity.exe"))) }
        } catch { }
    }
    foreach ($d in (Get-PSDrive -PSProvider FileSystem)) {
        [void]$cands.Add((Join-Path $d.Root ("Unity\Hub\Editor\" + $Version + "\Editor\Unity.exe")))
        [void]$cands.Add((Join-Path $d.Root ("Program Files\Unity\Hub\Editor\" + $Version + "\Editor\Unity.exe")))
    }
    foreach ($c in $cands) { if ($c -and (Test-Path -LiteralPath $c -PathType Leaf)) { return $c } }
    return ''
}

# ---------------------------------------------------------------- вспомогательное для пробы RayFire (U-23c)
# Пакет ищется по пути, в папке или (для 'auto') в кэше Asset Store и в Загрузках. Берётся самый новый файл с RayFire в имени.
function Find-RayFirePackage([string]$Hint) {
    $roots = New-Object System.Collections.ArrayList
    if ($Hint -and $Hint -ne 'auto') {
        if (Test-Path -LiteralPath $Hint -PathType Leaf) { return (Resolve-Path -LiteralPath $Hint).Path }
        if (Test-Path -LiteralPath $Hint -PathType Container) { [void]$roots.Add($Hint) } else { return '' }
    } else {
        if ($CarDemo) { [void]$roots.Add((Join-Path $spikeProj 'LocalPackages')) }
        if ($env:APPDATA) { [void]$roots.Add((Join-Path $env:APPDATA 'Unity\Asset Store-5.x')) }
        if ($env:HOME) { [void]$roots.Add((Join-Path $env:HOME 'Library/Unity/Asset Store-5.x')); [void]$roots.Add((Join-Path $env:HOME '.local/share/unity3d/Asset Store-5.x')) }
        if ($env:USERPROFILE) { [void]$roots.Add((Join-Path $env:USERPROFILE 'Downloads')) }
    }
    $found = @()
    foreach ($r in $roots) {
        if (-not (Test-Path -LiteralPath $r)) { continue }
        $found += @(Get-ChildItem -LiteralPath $r -Recurse -Filter '*.unitypackage' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match 'RayFire' })
    }
    if ($found.Count -eq 0) { return '' }
    return ($found | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
}

# В RayFire 2.13 старые типы материалов остались в двух файлах, даже при поддержке Unity 6.
function Update-RayFireMaterialTypes([string]$SpikeProject) {
    $scripts = Join-Path $SpikeProject 'Assets/RayFire/Scripts/Classes'
    $encoding = [System.Text.UTF8Encoding]::new($false, $true)
    $changed = 0
    foreach ($relativePath in @('Man/RFMaterial.cs', 'Rigid/RFPhysic.cs')) {
        $path = Join-Path $scripts $relativePath
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        $source = $encoding.GetString([System.IO.File]::ReadAllBytes($path))
        # Сохраняем имя метода RFMaterialPresets.PhysicMaterial и его вызовы.
        $updated = $source -creplace '\bPhysicMaterial(?=\s+[A-Za-z_])', 'PhysicsMaterial'
        $updated = $updated -creplace '\bnew PhysicMaterial\b', 'new PhysicsMaterial'
        $updated = $updated -creplace '\bPhysicMaterialCombine\b', 'PhysicsMaterialCombine'
        if ($source -ceq $updated) { continue }
        $temp = "$path.kvartal.tmp"
        try {
            [System.IO.File]::WriteAllBytes($temp, $encoding.GetBytes($updated))
            [System.IO.File]::Replace($temp, $path, [NullString]::Value)
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -ErrorAction SilentlyContinue }
        }
        $changed++
    }
    return $changed
}

# Копия каталога без служебных папок. robocopy в Windows, иначе обычное копирование (для проверки скрипта в Linux).
function Copy-Tree([string]$From, [string]$To, [string[]]$ExcludeDirs = @()) {
    New-Item -ItemType Directory -Force -Path $To | Out-Null
    if (Get-Command robocopy -ErrorAction SilentlyContinue) {
        $a = @($From, $To, '/MIR', '/NFL', '/NDL', '/NJH', '/NJS', '/NP')
        if ($ExcludeDirs.Count -gt 0) { $a += '/XD'; $a += $ExcludeDirs }
        & robocopy @a | Out-Null
        return ($LASTEXITCODE -lt 8)
    }
    Get-ChildItem -LiteralPath $From -Force | Where-Object { $ExcludeDirs -notcontains $_.Name } | Copy-Item -Destination $To -Recurse -Force
    return $true
}

# Медианный по p95 кадра прогон из нескольких повторов одной пары «поставщик, сценарий».
function Select-MedianRun($Runs) {
    $sorted = @($Runs | Sort-Object { [double]$_.frameP95Ms })
    return $sorted[[int][math]::Floor(($sorted.Count - 1) / 2)]
}

function Format-Num($v, [string]$fmt = '0.00') {
    if ($null -eq $v -or [double]$v -lt 0) { return 'н/д' }
    return ([double]$v).ToString($fmt, [System.Globalization.CultureInfo]::InvariantCulture)
}

# Таблица RAYFIRE.md из JSON прогонов: по строке на пару «поставщик, сценарий» (медианный по p95 из повторов).
function New-RayFireTable([string]$ResultsDir) {
    $all = @()
    foreach ($f in (Get-ChildItem -LiteralPath $ResultsDir -Filter '*__*__*.json' -ErrorAction SilentlyContinue)) {
        try { $all += (Get-Content -Raw -Encoding UTF8 -LiteralPath $f.FullName | ConvertFrom-Json) } catch { }
    }
    $sb = New-Object System.Text.StringBuilder
    if ($all.Count -eq 0) { return '(результатов нет: плеер не записал ни одного JSON)' }
    [void]$sb.AppendLine('| Поставщик | Сценарий | Прогонов | Кадр, мс: медиана / p95 / p99 / макс | Стоимость выстрела или взрыва, мс | Physics.Simulate, мс: медиана / p95 | GC, байт/кадр | Тела: до / пик / после | Куски |')
    [void]$sb.AppendLine('|---|---|---|---|---|---|---|---|---|')
    foreach ($g in ($all | Group-Object provider, scenario | Sort-Object Name)) {
        $runs = @($g.Group)
        $okRuns = @($runs | Where-Object { $_.ok -eq $true })
        $first = $runs[0]
        if ($okRuns.Count -eq 0) {
            [void]$sb.AppendLine(('| {0} | {1} | 0 из {2} | не выполнено: {3} | | | | | |' -f $first.provider, $first.scenario, $runs.Count, ([string]$first.note -replace '\|', '/')))
            continue
        }
        $m = Select-MedianRun $okRuns
        [void]$sb.AppendLine(('| {0} | {1} | {2} из {3} | {4} / {5} / {6} / {7} | {8} | {9} / {10} | {11} | {12} / {13} / {14} | {15} |' -f `
            $m.provider, $m.scenario, $okRuns.Count, $runs.Count,
            (Format-Num $m.frameMedianMs), (Format-Num $m.frameP95Ms), (Format-Num $m.frameP99Ms), (Format-Num $m.frameMaxMs),
            (Format-Num $m.triggerMs), (Format-Num $m.physicsMedianMs), (Format-Num $m.physicsP95Ms), (Format-Num $m.gcBytesPerFrame '0'),
            $m.bodiesBefore, $m.bodiesPeak, $m.bodiesAfter, $m.fragmentsAfter))
    }
    return $sb.ToString()
}

# ---------------------------------------------------------------- 1. сведения
Say "== Квартал 01: первый запуск Unity-проекта ==" 'Cyan'
Say ("Репозиторий: " + $RepoRoot)
Say ("Отчёт:       " + $Out)

$sys = New-Object System.Text.StringBuilder
try {
    $os = Get-CimInstance Win32_OperatingSystem
    $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
    $gpus = Get-CimInstance Win32_VideoController | ForEach-Object { $_.Name + ' (драйвер ' + $_.DriverVersion + ')' }
    [void]$sys.AppendLine('- Windows: ' + $os.Caption + ' ' + $os.Version)
    [void]$sys.AppendLine('- Процессор: ' + $cpu.Name)
    [void]$sys.AppendLine('- ОЗУ: ' + [math]::Round($os.TotalVisibleMemorySize / 1MB, 1) + ' ГБ')
    [void]$sys.AppendLine('- Видеокарты: ' + ($gpus -join '; '))
} catch { [void]$sys.AppendLine('- не удалось прочитать сведения о ПК: ' + $_.Exception.Message) }

$git = Get-Command git -ErrorAction SilentlyContinue
$gitInfo = 'git не найден'
if ($git -and (Test-Path -LiteralPath (Join-Path $RepoRoot '.git'))) {
    $sha = (& git -C $RepoRoot rev-parse --short HEAD 2>$null)
    $br = (& git -C $RepoRoot rev-parse --abbrev-ref HEAD 2>$null)
    $gitInfo = "$br @ $sha"
}
[void]$sys.AppendLine('- Git: ' + $gitInfo)

$version = Get-EditorVersion
[void]$sys.AppendLine('- Версия Unity по проекту: ' + $version)
if (-not $Editor) { $Editor = Find-Editor $version }
if (-not $Editor -or -not (Test-Path -LiteralPath $Editor -PathType Leaf)) {
    Add-Step 'Редактор Unity' 'FAIL' ("не найден Unity $version. Установите через Unity Hub (Installs > Install Editor > Archive: $version, модуль Windows Build Support (Mono)) или передайте -Editor 'путь\Unity.exe'.")
    $Editor = ''
} else {
    Add-Step 'Редактор Unity' 'OK' $Editor
}

$assembly = Join-Path $spikeProj 'Assets\RayFire\Scripts\RayFireAssembly.asmdef'
$marker = Join-Path $spikeProj 'rayfire-imported.txt'
$reuse = $CarDemo -and $RayFire -eq 'auto' -and (Test-Path -LiteralPath $assembly) -and (Test-Path -LiteralPath $marker)
if ($CheckOnly -and $CarDemo) {
    Say "Win64 RayFireCar: $spikeProj"
    if ($reuse) { Say 'RayFire: ранее импортирован в копию' }
    elseif (Find-RayFirePackage $RayFire) { Say 'RayFire: найден локальный пакет' }
    else { throw 'Не найден RayFire. Укажите -RayFire с путём к пакету.' }
    if (-not $Editor) { exit 1 }
    return
}
if ($CheckOnly) {
    Say ''
    Say 'Режим -CheckOnly: план шагов' 'Cyan'
    Say '  1) dotnet-тесты  2) импорт + настройка  3) EditMode-тесты  4) сборка Win64  5) (-Bench) замер URP/HDRP  6) (-RayFire) проба RayFire  7) отчёт'
    if ($RayFire) {
        $pk = Find-RayFirePackage $RayFire
        Say ("RayFire:  " + $(if ($pk) { $pk } else { 'ПАКЕТ НЕ НАЙДЕН (укажите путь к .unitypackage: -RayFire "путь")' }))
    }
    Say ("Проект:  " + $Project)
    Say ("Редактор: " + $(if ($Editor) { $Editor } else { 'НЕ НАЙДЕН' }))
    return
}

function Build-RayFirePlayer {
    $spikeOk = $false
    New-Item -ItemType Directory -Force -Path $spikeOut | Out-Null
    $pkg = if ($reuse) { $assembly } else { Find-RayFirePackage $RayFire }
    if ($Editor -and -not $pkg -and $RayFireFromRelease -and $RayFire -eq 'auto') {
        $pkg = & (Join-Path $PSScriptRoot 'Get-RayFirePackage.ps1') -Destination (Join-Path $spikeProj 'LocalPackages')
    }
    if (-not $Editor) {
        Add-Step 'Проба RayFire' 'SKIP' 'нет редактора Unity'
    } elseif (-not $pkg) {
        Add-Step 'Проба RayFire' 'FAIL' ("пакет не найден по '" + $RayFire + "'. Дайте путь к .unitypackage: -RayFire ""D:\папка\RayFire 2 v2.13.unitypackage""")
    } else {
        Add-Step 'Проба RayFire: пакет' 'OK' $pkg
        # 1. копия проекта (пакеты Kvartal.* подключены относительными путями, поэтому копия лежит рядом с исходным проектом)
        $c1 = Copy-Tree (Join-Path $Project 'Assets') (Join-Path $spikeProj 'Assets') @('RayFire', 'Library', 'Temp')
        $c2 = Copy-Tree (Join-Path $Project 'ProjectSettings') (Join-Path $spikeProj 'ProjectSettings')
        New-Item -ItemType Directory -Force -Path (Join-Path $spikeProj 'Packages') | Out-Null
        Copy-Item -LiteralPath (Join-Path $Project 'Packages\manifest.json') -Destination (Join-Path $spikeProj 'Packages\manifest.json') -Force
        $lock = Join-Path $Project 'Packages\packages-lock.json'
        if (Test-Path -LiteralPath $lock) { Copy-Item -LiteralPath $lock -Destination (Join-Path $spikeProj 'Packages\packages-lock.json') -Force }
        if ($c1 -and $c2) { Add-Step 'Проба RayFire: копия проекта' 'OK' $spikeProj } else { Add-Step 'Проба RayFire: копия проекта' 'FAIL' 'не скопировались Assets или ProjectSettings' }

        $spikeOk = $c1 -and $c2
        $apiUpdate = if ($version -match '^6000\.') { ' -accept-apiupdate' } else { '' }
        # 2. импорт пакета (один раз на версию файла), символ KVARTAL_RAYFIRE, данные разрушения, настройка проекта
        $already = $reuse
        if (-not $already) {
            $pkgItem = Get-Item -LiteralPath $pkg
            $pkgId = $pkgItem.Length.ToString() + '|' + $pkgItem.LastWriteTimeUtc.Ticks.ToString()
            $already = (Test-Path -LiteralPath $marker) -and ((Get-Content -Raw -LiteralPath $marker).Trim() -eq $pkgId) -and (Test-Path -LiteralPath $assembly)
        }
        if ($spikeOk) {
            if ($already) {
                Add-Step 'Проба RayFire: импорт пакета' 'SKIP' 'этот файл уже импортирован в копию'
            } else {
                Say 'Проба RayFire: импорт проекта и пакета, первый раз 10-40 минут.' 'Yellow'
                $li = Join-Path $spikeOut 'unity-import-package.log'
                $ci = Invoke-Unity $Editor ('-batchmode -nographics -quit' + $apiUpdate + ' -projectPath "' + $spikeProj + '" -importPackage "' + $pkg + '"') $li 120
                if ($ci -eq 0 -and (Test-Path -LiteralPath (Join-Path $spikeProj 'Assets\RayFire\Scripts\RayFireAssembly.asmdef'))) {
                    Set-Content -LiteralPath $marker -Value $pkgId -Encoding ASCII
                    Add-Step 'Проба RayFire: импорт пакета' 'OK' 'Assets\RayFire появился в копии'
                } else {
                    Add-Step 'Проба RayFire: импорт пакета' 'FAIL' ("код Unity $ci, импорт не подтверждён. " + ((Get-UnityProblems $li 3) -join ' | '))
                    $spikeOk = $false
                }
            }
        }
        if ($spikeOk -and $apiUpdate) {
            try {
                $updatedFiles = Update-RayFireMaterialTypes $spikeProj
                if ($updatedFiles -gt 0) { Add-Step 'Проба RayFire: материалы Unity 6' 'OK' "обновлено файлов: $updatedFiles" }
            } catch {
                Add-Step 'Проба RayFire: материалы Unity 6' 'FAIL' $_.Exception.Message
                $spikeOk = $false
            }
        }
        if ($spikeOk) {
            $le = Join-Path $spikeOut 'unity-enable.log'
            $ce = Invoke-Unity $Editor ('-batchmode -nographics -quit' + $apiUpdate + ' -projectPath "' + $spikeProj + '" -executeMethod Kvartal.School.Fracture.SpikeEditor.FractureSpikeSetup.EnableRayFire') $le 60
            if ($ce -eq 0) { Add-Step 'Проба RayFire: символ KVARTAL_RAYFIRE' 'OK' 'поставлен в копии' }
            else { Add-Step 'Проба RayFire: символ KVARTAL_RAYFIRE' 'FAIL' ("код $ce; " + ((Get-UnityProblems $le 3) -join ' | ')); $spikeOk = $false }
        }
        if ($spikeOk) {
            $ld = Join-Path $spikeOut 'unity-data.log'
            $cd = Invoke-Unity $Editor ('-batchmode -nographics -quit -projectPath "' + $spikeProj + '" -executeMethod Kvartal.School.Fracture.SpikeEditor.FractureSpikeSetup.PrepareData') $ld 60
            $lb0 = Join-Path $spikeOut 'unity-bootstrap.log'
            $cb0 = Invoke-Unity $Editor ('-batchmode -nographics -quit -projectPath "' + $spikeProj + '" -executeMethod Kvartal.BenchTools.ProjectBootstrap.Run -kvPipeline urp') $lb0 120
            $bootOk = [bool](Select-String -LiteralPath $lb0 -Pattern 'KVARTAL-BOOT: OK' -Encoding UTF8 -ErrorAction SilentlyContinue)
            if ($cd -eq 0 -and $cb0 -eq 0 -and $bootOk) { Add-Step 'Проба RayFire: данные и настройка проекта' 'OK' 'JSON разрушения в StreamingAssets, URP назначен' }
            else {
                $pp = (Get-UnityProblems $lb0 3) -join ' | '
                $rfErr = @(Get-UnityProblems $lb0 40 | Where-Object { $_ -match 'error CS\d+' })
                Add-Step 'Проба RayFire: данные и настройка проекта' 'FAIL' ("данные $cd, настройка $cb0; ошибок компиляции: " + $rfErr.Count + "; $pp")
                $spikeOk = $false
            }
        }
        # 3. сборка плеера пробы (Development Build: тогда доступен счётчик Physics.Simulate)
        $name = if ($CarDemo) { 'RayFireCar' } else { 'spike' }
        $spikePlayer = Join-Path $spikeProj 'Build\Spike'
        if ($CarDemo) { $spikePlayer = Join-Path $spikeProj 'Build\RayFireCar' }
        $spikeExe = Join-Path $spikePlayer ($name + '.exe')
        if ($spikeOk) {
            if ($CarDemo) {
                $ready = Join-Path $spikePlayer 'rayfire-car.txt'
                if (Test-Path -LiteralPath $ready) { Remove-Item -LiteralPath $ready }
            }
            $lbp = Join-Path $spikeOut 'unity-build.log'
            $cbp = Invoke-Unity $Editor ('-batchmode -nographics -quit -projectPath "' + $spikeProj + '" -buildTarget Win64 -executeMethod Kvartal.BenchTools.KvartalBuild.BuildWin64 -kvOut "' + $spikePlayer + '" -kvName ' + $name + ' -kvDev') $lbp 90
            if ($cbp -eq 0 -and (Test-Path -LiteralPath $spikeExe) -and
                (-not $CarDemo -or (
                    (Select-String -LiteralPath $lbp -SimpleMatch 'KVARTAL-BUILD: Succeeded' -Quiet) -and
                    (Select-String -LiteralPath $lbp -SimpleMatch 'KVARTAL-CAR: scene=Assets/Kvartal/Scenes/RayFireCar.unity' -Quiet) -and
                    (Select-String -LiteralPath $lbp -SimpleMatch 'KVARTAL-CAR: material references=Universal Render Pipeline/Lit, Universal Render Pipeline/Unlit' -Quiet) -and
                    (Test-Path -LiteralPath (Join-Path $spikePlayer 'UnityPlayer.dll') -PathType Leaf) -and
                    (Test-Path -LiteralPath (Join-Path $spikePlayer 'RayFireCar_Data/Managed/Kvartal.School.Fracture.SpikeRayFire.dll') -PathType Leaf)))) {
                if ($CarDemo) {
                    $revision = if ($sha) { & git -C $RepoRoot rev-parse HEAD } else { 'unknown' }
                    Set-Content -LiteralPath (Join-Path $spikePlayer 'rayfire-car.txt') -Value $revision -Encoding ASCII
                } else {
                    Set-Content -LiteralPath (Join-Path $spikePlayer 'rayfire-watch-ready.txt') -Value 'kvSpikeWatch' -Encoding ASCII
                }
                Add-Step 'Проба RayFire: сборка плеера' 'OK' $spikeExe
            }
            else {
                if ($CarDemo) { Say "Проверьте сцену RayFireCar, DLL и журнал $lbp" 'Red' }
                $errs = @(Get-UnityProblems $lbp 12 | Where-Object { $_ -match 'error CS\d+' })
                Add-Step 'Проба RayFire: сборка плеера' 'FAIL' ("код $cbp, ошибок компиляции: " + $errs.Count + '; ' + (($errs | Select-Object -First 3) -join ' | '))
                $spikeOk = $false
            }
        }
    }
    if ($spikeOk) { return $spikeExe }
}

$spikeOut = Join-Path $Out 'rayfire'
# Успех старого плеера с нулём кусков не подтверждает рабочий SHA.
function Show-RayFireBaseline {
    $base = '295959cbc0cd0d38efb63c9961e5598ff2eb11a0'
    $reports = Join-Path $Project 'Reports'
    $runs = Get-ChildItem -LiteralPath $reports -Directory -Filter 'first-run-*' -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending
    foreach ($run in $runs) {
        $report = Join-Path $run.FullName 'REPORT.md'
        if (-not (Test-Path -LiteralPath $report)) { continue }
        $line = Select-String -LiteralPath $report -Encoding UTF8 -Pattern '^- Git: .* @ ([a-f0-9]{7,40})$' | Select-Object -First 1
        if (-not $line) { continue }
        foreach ($file in (Get-ChildItem -LiteralPath (Join-Path $run.FullName 'rayfire') -Filter '*__rayfire__wall_*.json' -ErrorAction SilentlyContinue)) {
            try { $row = Get-Content -Raw -LiteralPath $file.FullName -Encoding UTF8 | ConvertFrom-Json } catch { continue }
            if ($row.ok -ne $true -or ($row.fragmentsAfter -le 0 -and $row.bodiesPeak -le 0)) { continue }
            $id = $line.Matches[0].Groups[1].Value
            $match = if ($base.StartsWith($id)) { 'совпадает с #111' } else { 'отличается от базы 295959c' }
            return "RayFire: $($run.Name), $($row.providerVersion), SHA $id ($match)"
        }
    }
    return 'RayFire: в локальных отчётах нет SHA прогона стены с осколками. База #111 — 295959c.'
}

if ($CarDemo) {
    $baseline = Show-RayFireBaseline
    Say $baseline
    Set-Content -LiteralPath (Join-Path $Out 'baseline.txt') -Value $baseline -Encoding UTF8
    $exe = Build-RayFirePlayer
    if (-not $exe) { exit 1 }
    Say "Запуск: $exe" 'Green'
    exit 0
}

# ---------------------------------------------------------------- 2. UnityYAMLMerge
if ($git -and $Editor) {
    $merge = Join-Path (Split-Path $Editor -Parent) 'Data\Tools\UnityYAMLMerge.exe'
    if (Test-Path -LiteralPath $merge) {
        & git -C $RepoRoot config merge.unityyamlmerge.name 'Unity SmartMerge (UnityYAMLMerge)' | Out-Null
        $driver = '"' + ($merge -replace '\\', '/') + '" merge -p %O %B %A %P'
        & git -C $RepoRoot config merge.unityyamlmerge.driver $driver | Out-Null
        Add-Step 'Драйвер слияния Git' 'OK' 'UnityYAMLMerge подключён (.unity, .prefab, .asset, .mat)'
    } else {
        Add-Step 'Драйвер слияния Git' 'WARN' 'UnityYAMLMerge.exe не найден рядом с редактором'
    }
}

# ---------------------------------------------------------------- 3. dotnet
$dotnetLog = New-Object System.Text.StringBuilder
if ($SkipDotnet) {
    Add-Step 'dotnet-тесты логики' 'SKIP' 'ключ -SkipDotnet'
} elseif (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Add-Step 'dotnet-тесты логики' 'SKIP' 'dotnet не установлен (нужен .NET SDK 8, https://dotnet.microsoft.com/download)'
} else {
    $projs = Get-ChildItem -Path (Join-Path $RepoRoot 'unity') -Recurse -Filter *.csproj -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '\\\.dotnet-obj\\' -and $_.FullName -notmatch '\\Library\\' }
    $ran = 0; $bad = New-Object System.Collections.ArrayList
    foreach ($pr in $projs) {
        $text = Get-Content -Raw -LiteralPath $pr.FullName
        $mode = ''
        if ($text -match 'Microsoft\.NET\.Test\.Sdk') { $mode = 'test' }
        elseif ($text -match '<OutputType>\s*Exe\s*</OutputType>') { $mode = 'run' }
        if (-not $mode) { continue }
        $log = Join-Path $Out ('dotnet-' + $pr.BaseName + '.log')
        if ($mode -eq 'test') { $a = 'test "' + $pr.FullName + '" --nologo' } else { $a = 'run -c Release --project "' + $pr.FullName + '"' }
        $code = Invoke-Proc 'dotnet' $a $log ($log + '.err') 20
        $ran++
        $tail = ''
        if (Test-Path -LiteralPath $log) { $tail = (Get-Content -LiteralPath $log -Tail 3 | Where-Object { $_.Trim() } | Select-Object -Last 1) }
        [void]$dotnetLog.AppendLine('| ' + $pr.BaseName + ' | ' + $mode + ' | ' + $(if ($code -eq 0) { 'OK' } else { 'FAIL (' + $code + ')' }) + ' | ' + ($tail -replace '\|', '/') + ' |')
        if ($code -ne 0) { [void]$bad.Add($pr.BaseName) }
    }
    if ($ran -eq 0) { Add-Step 'dotnet-тесты логики' 'WARN' 'тестовые проекты не найдены' }
    elseif ($bad.Count -eq 0) { Add-Step 'dotnet-тесты логики' 'OK' ("проектов: $ran, все зелёные") }
    else { Add-Step 'dotnet-тесты логики' 'FAIL' ('упали: ' + ($bad -join ', ')) }
}

# ---------------------------------------------------------------- 4. импорт и настройка
$unityOk = $false
$importLog = Join-Path $Out 'unity-import.log'
if (-not $Editor) {
    Add-Step 'Импорт и настройка Unity' 'SKIP' 'нет редактора'
} else {
    Say 'Импорт проекта: первый раз долго (пакеты, шейдеры), 10-40 минут. Окно Unity не показывается.' 'Yellow'
    $args1 = '-batchmode -nographics -quit -projectPath "' + $Project + '" -executeMethod Kvartal.BenchTools.ProjectBootstrap.Run -kvPipeline urp'
    $code = Invoke-Unity $Editor $args1 $importLog 120
    $problems = Get-UnityProblems $importLog
    $boot = @(Select-String -LiteralPath $importLog -Pattern 'KVARTAL-BOOT: OK' -Encoding UTF8 -ErrorAction SilentlyContinue)
    $compileErrors = @($problems | Where-Object { $_ -match 'error CS\d+' })
    if ($code -eq 0 -and $boot.Count -gt 0) {
        $unityOk = $true
        if ($compileErrors.Count -gt 0) { Add-Step 'Импорт и настройка Unity' 'WARN' ('метод выполнился, но в логе есть error CS: ' + $compileErrors.Count) }
        else { Add-Step 'Импорт и настройка Unity' 'OK' 'компиляция без ошибок, URP назначен, настройки игрока применены' }
    } elseif ($compileErrors.Count -gt 0) {
        Add-Step 'Импорт и настройка Unity' 'FAIL' ("ошибок компиляции: " + $compileErrors.Count + " (первые в отчёте)")
    } else {
        Add-Step 'Импорт и настройка Unity' 'FAIL' ("код выхода $code; см. unity-import.log (лицензия, пакеты, версия редактора)")
    }
}

# ---------------------------------------------------------------- 5. EditMode-тесты
$testSummary = ''
if ($SkipUnityTests) {
    Add-Step 'EditMode-тесты Unity' 'SKIP' 'ключ -SkipUnityTests'
} elseif (-not $unityOk) {
    Add-Step 'EditMode-тесты Unity' 'SKIP' 'импорт не прошёл'
} else {
    $xml = Join-Path $Out 'editmode-results.xml'
    $tlog = Join-Path $Out 'unity-tests.log'
    $a = '-batchmode -nographics -projectPath "' + $Project + '" -runTests -testPlatform EditMode -testResults "' + $xml + '"'
    $code = Invoke-Unity $Editor $a $tlog 60
    if (Test-Path -LiteralPath $xml) {
        try {
            [xml]$doc = Get-Content -Raw -LiteralPath $xml -Encoding UTF8
            $run = $doc.'test-run'
            $testSummary = "код Unity $code, всего $($run.total), прошло $($run.passed), упало $($run.failed), пропущено $($run.skipped)"
            $fails = @($doc.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { $_.fullname })
            if ($code -eq 0 -and [int]$run.failed -eq 0 -and [int]$run.passed -gt 0) { Add-Step 'EditMode-тесты Unity' 'OK' $testSummary }
            else { Add-Step 'EditMode-тесты Unity' 'FAIL' ($testSummary + '; ' + (($fails | Select-Object -First 10) -join '; ')) }
        } catch { Add-Step 'EditMode-тесты Unity' 'FAIL' ('не разобрать XML: ' + $_.Exception.Message) }
    } else {
        Add-Step 'EditMode-тесты Unity' 'FAIL' ("нет файла результатов, код $code; см. unity-tests.log")
    }
}

# ---------------------------------------------------------------- 6. сборка Win64
$buildDir = Join-Path $Project 'Build\Win64'
if ($SkipBuild) {
    Add-Step 'Сборка Windows 64' 'SKIP' 'ключ -SkipBuild'
} elseif (-not $unityOk) {
    Add-Step 'Сборка Windows 64' 'SKIP' 'импорт не прошёл'
} else {
    $blog = Join-Path $Out 'unity-build.log'
    $a = '-batchmode -nographics -quit -projectPath "' + $Project + '" -buildTarget Win64 -executeMethod Kvartal.BenchTools.KvartalBuild.BuildWin64 -kvOut "' + $buildDir + '" -kvName Kvartal01'
    $code = Invoke-Unity $Editor $a $blog 90
    $exe = Join-Path $buildDir 'Kvartal01.exe'
    if ((Test-Path -LiteralPath $exe) -and $code -eq 0) {
        $txt = ''
        $bt = Join-Path $buildDir 'build.txt'
        if (Test-Path -LiteralPath $bt) { $txt = (Get-Content -LiteralPath $bt -Encoding UTF8 | Select-Object -First 1) }
        Add-Step 'Сборка Windows 64' 'OK' ($exe + '  ' + $txt)
    } else {
        Add-Step 'Сборка Windows 64' 'FAIL' ("код $code; см. unity-build.log")
    }
}

# ---------------------------------------------------------------- 7. замер URP против HDRP
$benchMd = ''
if ($Bench) {
    $benchRoot = Join-Path $Out 'bench'
    New-Item -ItemType Directory -Force -Path $benchRoot | Out-Null
    $variants = New-Object System.Collections.ArrayList
    [void]$variants.Add(@{ Name = 'urp63'; Pipe = 'urp'; Manifest = (Join-Path $Project 'Packages\manifest.json'); Exe = $Editor })
    [void]$variants.Add(@{ Name = 'hdrp63'; Pipe = 'hdrp'; Manifest = (Join-Path $RepoRoot 'tools\unity-project\manifests\manifest.hdrp.json'); Exe = $Editor })
    if ($Editor67) {
        if (Test-Path -LiteralPath $Editor67) { [void]$variants.Add(@{ Name = 'urp67'; Pipe = 'urp'; Manifest = (Join-Path $RepoRoot 'tools\unity-project\manifests\manifest.urp67.json'); Exe = $Editor67; Version = '6.7' }) }
        else { Add-Step 'Замер: вариант urp67' 'SKIP' "нет файла $Editor67" }
    }
    $sceneList = 'Bench_A_Room,Bench_B_Night,Bench_C_Load'
    foreach ($v in $variants) {
        $name = $v.Name
        if (-not $v.Exe -or -not (Test-Path -LiteralPath $v.Exe)) { Add-Step ("Замер $name") 'SKIP' 'нет редактора'; continue }
        if (-not (Test-Path -LiteralPath $v.Manifest)) { Add-Step ("Замер $name") 'SKIP' ('нет файла ' + $v.Manifest); continue }
        $vdir = Join-Path $benchRoot $name
        $proj = Join-Path $vdir 'proj'
        New-Item -ItemType Directory -Force -Path (Join-Path $proj 'Packages') | Out-Null
        # копия проекта: ассеты и настройки; сгенерированное и кэш не берём
        & robocopy (Join-Path $Project 'Assets') (Join-Path $proj 'Assets') /MIR /XD Generated Library Temp /NFL /NDL /NJH /NJS /NP | Out-Null
        & robocopy (Join-Path $Project 'ProjectSettings') (Join-Path $proj 'ProjectSettings') /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
        Remove-Item -LiteralPath (Join-Path $proj 'Assets\Kvartal\Rendering') -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath (Join-Path $proj 'Assets\Kvartal\Rendering.meta') -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath (Join-Path $proj 'Assets\Kvartal\Bench\Generated.meta') -Force -ErrorAction SilentlyContinue
        # манифест варианта без локальных пакетов Kvartal (для замера не нужны)
        $m = Get-Content -Raw -Encoding UTF8 -LiteralPath $v.Manifest | ConvertFrom-Json
        $deps = [ordered]@{}
        foreach ($prop in $m.dependencies.PSObject.Properties) { if ($prop.Name -notlike 'com.kvartal.*') { $deps[$prop.Name] = $prop.Value } }
        $json = (@{ dependencies = $deps } | ConvertTo-Json -Depth 5)
        [System.IO.File]::WriteAllText((Join-Path $proj 'Packages\manifest.json'), $json, (New-Object System.Text.UTF8Encoding($false)))

        Say ("Замер $name : импорт и сцены замера...") 'Yellow'
        $l1 = Join-Path $vdir 'import.log'
        $c1 = Invoke-Unity $v.Exe ('-batchmode -nographics -quit -projectPath "' + $proj + '" -executeMethod Kvartal.BenchTools.ProjectBootstrap.Run -kvPipeline ' + $v.Pipe + ' -kvBenchScenes') $l1 120
        $ok1 = [bool](Select-String -LiteralPath $l1 -Pattern 'KVARTAL-BOOT: OK' -Encoding UTF8 -ErrorAction SilentlyContinue)
        if ($c1 -ne 0 -or -not $ok1) {
            $pp = (Get-UnityProblems $l1 3) -join ' | '
            Add-Step ("Замер $name : подготовка") 'FAIL' ('код ' + $c1 + '; ' + $pp)
            continue
        }
        $l2 = Join-Path $vdir 'build.log'
        $player = Join-Path $vdir 'player'
        $c2 = Invoke-Unity $v.Exe ('-batchmode -nographics -quit -projectPath "' + $proj + '" -buildTarget Win64 -executeMethod Kvartal.BenchTools.KvartalBuild.BuildWin64 -kvOut "' + $player + '" -kvName bench') $l2 90
        $exe = Join-Path $player 'bench.exe'
        if ($c2 -ne 0 -or -not (Test-Path -LiteralPath $exe)) { Add-Step ("Замер $name : сборка") 'FAIL' ('код ' + $c2 + '; см. ' + $l2); continue }
        $nRuns = 0
        foreach ($api in $BenchApis) {
            foreach ($res in $BenchRes) {
                $wh = $res.Split('x')
                $tag = $name + '_' + $api + '_' + $res
                $resultDir = Join-Path $vdir ('results-' + $api + '-' + $res)
                New-Item -ItemType Directory -Force -Path $resultDir | Out-Null
                $pa = '-screen-width ' + $wh[0] + ' -screen-height ' + $wh[1] + ' -screen-fullscreen 0 -force-' + $api +
                      ' -kvBench -kvVariant ' + $tag + ' -kvScenes ' + $sceneList + ' -kvOut "' + $resultDir + '" -kvSeconds ' + $BenchSeconds + ' -kvWarmup 5 -logFile "' + (Join-Path $resultDir 'player.log') + '"'
                Say ("  прогон $tag (" + ($BenchSeconds + 5) + ' с на сцену, 3 сцены)') 'Gray'
                $c3 = Invoke-Proc $exe $pa '' '' (3 * ($BenchSeconds + 40) / 60 + 5)
                if ($c3 -eq 0) { $nRuns++ } else { Say ("  прогон $tag завершился с кодом $c3") 'Yellow' }
            }
        }
        if ($nRuns -gt 0) { Add-Step ("Замер $name") 'OK' ("прогонов: $nRuns") } else { Add-Step ("Замер $name") 'FAIL' 'ни один прогон не завершился' }
    }

    # ---- сводная таблица
    $rows = New-Object System.Collections.ArrayList
    foreach ($f in (Get-ChildItem -Path $benchRoot -Recurse -Filter '*__Bench_*.json' -ErrorAction SilentlyContinue)) {
        try {
            $j = Get-Content -Raw -Encoding UTF8 -LiteralPath $f.FullName | ConvertFrom-Json
            [void]$rows.Add($j)
        } catch { }
    }
    if ($rows.Count -gt 0) {
        $sb = New-Object System.Text.StringBuilder
        [void]$sb.AppendLine('| Вариант | Сцена | Экран | Кадр, мс: медиана / p95 / p99 / макс | GPU, мс (медиана) | CPU поток, мс (медиана) | Draw calls | Треугольники |')
        [void]$sb.AppendLine('|---|---|---|---|---|---|---|---|')
        foreach ($r in ($rows | Sort-Object variant, scene)) {
            $w = $r.wallMs
            $g = '-'; if ($r.gpuMs) { $g = $r.gpuMs.p50 }
            $c = '-'; if ($r.cpuMainMs) { $c = $r.cpuMainMs.p50 }
            $d = 'нет'; if ($r.countersAvailable -eq 1) { $d = [math]::Round($r.drawCallsAvg) }
            $t = 'нет'; if ($r.countersAvailable -eq 1) { $t = [math]::Round($r.trianglesAvg) }
            [void]$sb.AppendLine(('| {0} | {1} | {2}x{3} | {4} / {5} / {6} / {7} | {8} | {9} | {10} | {11} |' -f $r.variant, $r.scene, $r.width, $r.height, $w.p50, $w.p95, $w.p99, $w.max, $g, $c, $d, $t))
        }
        $benchMd = $sb.ToString()
        Set-Content -LiteralPath (Join-Path $Out 'BENCH.md') -Value $benchMd -Encoding UTF8
    } else {
        $benchMd = '(результатов замера нет: ни один JSON не создан)'
    }
}

# ---------------------------------------------------------------- 7б. проба RayFire (U-23c)
$rayfireMd = ''
if ($RayFire) {
    $spikeExe = Build-RayFirePlayer
    if ($spikeExe) {
        # 4. прогоны: own и rayfire, N повторов
        $wh = $BenchRes[0].Split('x')
        $api = $BenchApis[0]
        $nRuns = 0
        for ($i = 1; $i -le $SpikeRuns; $i++) {
            $pa = '-screen-width ' + $wh[0] + ' -screen-height ' + $wh[1] + ' -screen-fullscreen 0 -force-' + $api +
                  ' -kvFractureSpike -kvSpikeOut "' + $spikeOut + '" -kvSpikeRun r' + $i + ' -kvSpikeProviders own,rayfire -kvSpikeFrames ' + $SpikeFrames +
                  ' -logFile "' + (Join-Path $spikeOut ('player-r' + $i + '.log')) + '"'
            Say ("  прогон пробы $i из $SpikeRuns") 'Gray'
            $cr = Invoke-Proc $spikeExe $pa '' '' 15
            $done = Join-Path $spikeOut ('r' + $i + '__done.txt')
            if ($cr -eq 0 -and (Test-Path -LiteralPath $done) -and (Get-Content -Raw -Encoding UTF8 -LiteralPath $done).Trim() -eq 'ошибок: 0') {
                $nRuns++
            } else { Say ("  не все сценарии прогона $i выполнены, код плеера $cr") 'Yellow' }
        }
        if ($nRuns -eq $SpikeRuns) { Add-Step 'Проба RayFire: прогоны' 'OK' ("все сценарии выполнены в $nRuns прогонах") }
        else { Add-Step 'Проба RayFire: прогоны' 'FAIL' ("без ошибок $nRuns из $SpikeRuns. Подробности в RAYFIRE.md и rayfire/player-r*.log") }
        $rayfireMd = New-RayFireTable $spikeOut
        Set-Content -LiteralPath (Join-Path $Out 'RAYFIRE.md') -Value $rayfireMd -Encoding UTF8
    }
}

# ---------------------------------------------------------------- 8. отчёт
$gitStatus = ''
if ($git) { $gitStatus = (& git -C $RepoRoot status --short -- unity 2>$null | Select-Object -First 60) -join "`n" }

$rep = New-Object System.Text.StringBuilder
[void]$rep.AppendLine('# Отчёт первого запуска Unity-проекта Kvartal01')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('Репозиторий: rullina/kvartal01. Задача U-00c. Дата: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm') + ', заняло ' + [math]::Round(((Get-Date) - $started).TotalMinutes, 1) + ' мин.')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('## Итог по шагам')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('| Шаг | Статус | Подробности |')
[void]$rep.AppendLine('|---|---|---|')
foreach ($s in $script:Steps) { [void]$rep.AppendLine('| ' + $s.Step + ' | ' + $s.Status + ' | ' + ($s.Detail -replace '\|', '/') + ' |') }
[void]$rep.AppendLine('')
[void]$rep.AppendLine('## ПК')
[void]$rep.AppendLine('')
[void]$rep.AppendLine($sys.ToString())
if ($dotnetLog.Length -gt 0) {
    [void]$rep.AppendLine('## dotnet-проекты')
    [void]$rep.AppendLine('')
    [void]$rep.AppendLine('| Проект | Режим | Итог | Последняя строка |')
    [void]$rep.AppendLine('|---|---|---|---|')
    [void]$rep.AppendLine($dotnetLog.ToString())
}
if ($Editor -and (Test-Path -LiteralPath $importLog)) {
    $pr = Get-UnityProblems $importLog 40
    if ($pr.Count -gt 0) {
        [void]$rep.AppendLine('## Что нашлось в логе импорта (первые строки)')
        [void]$rep.AppendLine('')
        [void]$rep.AppendLine('```')
        foreach ($l in $pr) { [void]$rep.AppendLine($l) }
        [void]$rep.AppendLine('```')
        [void]$rep.AppendLine('')
    }
}
if ($testSummary) { [void]$rep.AppendLine('## EditMode-тесты Unity'); [void]$rep.AppendLine(''); [void]$rep.AppendLine($testSummary); [void]$rep.AppendLine('') }
if ($benchMd) {
    [void]$rep.AppendLine('## Замер URP против HDRP')
    [void]$rep.AppendLine('')
    [void]$rep.AppendLine('Правило решения из docs/unity/render-pipeline.md: бюджет — p99 не больше 16,6 мс в сцене C на 2560x1440 и медиана не выше 10 мс в сцене A на 1920x1080. Картинку сравнивает владелец вживую: сцены замера упрощённые, свет в HDRP не подгонялся.')
    [void]$rep.AppendLine('')
    [void]$rep.AppendLine($benchMd)
}
if ($rayfireMd) {
    [void]$rep.AppendLine('## Проба RayFire 2 (U-23c)')
    [void]$rep.AppendLine('')
    [void]$rep.AppendLine('Своя нарезка (own) против RayFire на одной стене 5x3x0,4 м (60 кусков) и одном окне 1,62x1,94 м. Development Build, Windows, прогонов: ' + $SpikeRuns + ', кадров: ' + $SpikeFrames + '. В строке медианный по p95 кадра прогон. Подробности и оговорки: docs/unity/rayfire-spike.md.')
    [void]$rep.AppendLine('')
    [void]$rep.AppendLine($rayfireMd)
}
[void]$rep.AppendLine('## Изменения в unity/ после запуска (git status)')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('Unity создаёт и нормализует файлы (.meta, packages-lock.json, ассеты URP в Assets/Kvartal/Rendering, ProjectSettings). Их стоит закоммитить: ключ -Publish сделает это в отдельную ветку.')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('```')
[void]$rep.AppendLine($gitStatus)
[void]$rep.AppendLine('```')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('## Честно о проверке')
[void]$rep.AppendLine('')
[void]$rep.AppendLine('Проверено этим запуском только то, что в таблице выше со статусом OK. Скорость кадров и картинка на реальной видеокарте, звук в наушниках и поведение игры вручную не проверялись.')
Set-Content -LiteralPath (Join-Path $Out 'REPORT.md') -Value $rep.ToString() -Encoding UTF8

$zip = $Out + '.zip'
try {
    Compress-Archive -Path (Join-Path $Out '*') -DestinationPath $zip -Force
    Say ("Архив для передачи: " + $zip) 'Cyan'
} catch { Say ('Архив не создан: ' + $_.Exception.Message) 'Yellow' }

# ---------------------------------------------------------------- 9. публикация
if ($Publish) {
    if (-not $git) {
        Add-Step 'Публикация' 'FAIL' 'git не найден. Отчёт сохранён локально.'
    } else {
        $branch = 'unity/first-run-' + $Stamp
        $reportPath = 'docs/unity/reports/first-run-' + $Stamp
        $dest = Join-Path $RepoRoot $reportPath
        New-Item -ItemType Directory -Force -Path $dest | Out-Null
        Copy-Item -LiteralPath (Join-Path $Out 'REPORT.md') -Destination $dest
        if (Test-Path -LiteralPath (Join-Path $Out 'BENCH.md')) { Copy-Item -LiteralPath (Join-Path $Out 'BENCH.md') -Destination $dest }
        if (Test-Path -LiteralPath (Join-Path $Out 'RAYFIRE.md')) {
            Copy-Item -LiteralPath (Join-Path $Out 'RAYFIRE.md') -Destination $dest
            $rfDest = Join-Path $dest 'rayfire'
            New-Item -ItemType Directory -Force -Path $rfDest | Out-Null
            foreach ($f in (Get-ChildItem -Path (Join-Path $Out 'rayfire') -Include '*.json', '*.csv' -Recurse -ErrorAction SilentlyContinue)) { Copy-Item -LiteralPath $f.FullName -Destination $rfDest }
        }
        if ($RayFire) {
            foreach ($lg in (Get-ChildItem -LiteralPath $spikeOut -Filter 'unity-*.log')) {
                Get-UnityProblems $lg.FullName 200 | Set-Content -LiteralPath (Join-Path $dest ('rayfire-' + $lg.BaseName + '.problems.txt')) -Encoding UTF8
            }
        }
        foreach ($f in (Get-ChildItem -Path $Out -Recurse -Filter '*__Bench_*.json' -ErrorAction SilentlyContinue)) { Copy-Item -LiteralPath $f.FullName -Destination $dest }
        # урезанные логи: только строки с проблемами
        foreach ($lg in (Get-ChildItem -Path $Out -Filter 'unity-*.log')) {
            Get-UnityProblems $lg.FullName 200 | Set-Content -LiteralPath (Join-Path $dest ($lg.BaseName + '.problems.txt')) -Encoding UTF8
        }
        # Из пробы публикуем только отчёт, даже если RayFire уже импортирован в основной проект.
        $publishPaths = @($reportPath)
        if (-not $RayFire -and -not (Test-Path -LiteralPath (Join-Path $Project 'Assets\RayFire'))) {
            $publishPaths += @('unity/Kvartal01/Assets', 'unity/Kvartal01/ProjectSettings', 'unity/Kvartal01/Packages', 'unity/Kvartal.Story', 'unity/Kvartal.Doors', 'unity/Kvartal.SoundDsp')
        }
        Publish-RunReport $branch $publishPaths
    }
}

Say ''
Say '== Итог ==' 'Cyan'
foreach ($s in $script:Steps) { Say ("[{0}] {1}" -f $s.Status, $s.Step) }
Say ("Отчёт: " + (Join-Path $Out 'REPORT.md')) 'Cyan'
if (-not $Publish) { Say 'Чтобы отправить отчёт и файлы Unity в GitHub, запустите ещё раз с ключом -Publish (импорт пройдёт быстро).' 'Gray' }
if ($script:Steps.Status -contains 'FAIL') { exit 1 }
