param(
    [string]$Editor = "$env:ProgramFiles\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe",
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Unity'
$data = Join-Path $project 'Assets\StreamingAssets\203'
# From a checkout, stage the checked fixture and existing artwork.
$reference = Join-Path $PSScriptRoot 'reference'
$cameras = 'room_203','room_203_overview'
New-Item -ItemType Directory -Force -Path $data | Out-Null
foreach ($name in 'mesh.bin','slice.json','room_203.json','room_203_overview.json') {
    $source = Join-Path $reference $name
    $target = Join-Path $data $name
    if (!(Test-Path -LiteralPath $target -PathType Leaf)) {
        Copy-Item -LiteralPath $source -Destination $target
    } elseif ((Test-Path -LiteralPath $source) -and
              (Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
        throw "File differs from reference. Move it aside and retry: $target"
    }
}
$hashes = @{
    'map.png' = '145efcc9104eee46c92fc8c20ed7e05e798ddee7f5221435b46c17a9e2a0d738'
    'banner.png' = '4801426461d55a911070f52bad1839bf2a1d9cbd06fe466574e20fb96e69e074'
    'portrait.png' = '067a4754a09934c9c52ccea58bd9a8857a30b0d02055a68d0c7dddf45b55b1a0'
}
foreach ($key in $hashes.Keys) {
    $target = Join-Path $data "assets\satire\$key"
    if (!(Test-Path -LiteralPath $target)) {
        New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot "..\..\assets\satire\$key") -Destination $target
    }
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $hashes[$key]) { throw "PNG revision mismatch: $key" }
}
foreach ($item in @('slice.json','mesh.bin','room_203.json','room_203_overview.json',
                    'assets\satire\banner.png','assets\satire\portrait.png','assets\satire\map.png')) {
    $file = Get-Item -LiteralPath (Join-Path $data $item)
    if ($file.Length -eq 0) { throw "Empty input: $file" }
}
$manifest = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $data 'slice.json') | ConvertFrom-Json
if ($manifest.version -ne 1 -or $manifest.source -ne '9ecc86c7140791e254ae2bcfbd655150d6579f03' -or
    $manifest.meshes.Count -ne 37 -or $manifest.boxes.Count -ne 356) { throw 'Unexpected slice data' }
foreach ($id in $cameras) {
    $shot = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $data "$id.json") | ConvertFrom-Json
    if ($shot.id -cne $id -or $shot.pose.Count -ne 12 -or $shot.feet.Count -ne 3 -or
        $shot.targets.Count -ne 3 -or ($shot.size -join 'x') -ne '1024x576' -or
        $shot.fov -le 0 -or $shot.fov -ge 180 -or $shot.nearClip -le 0 -or $shot.farClip -le $shot.nearClip) {
        throw "Unexpected camera data: $id"
    }
}
$layout = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $project 'Assets\Layout203.json') | ConvertFrom-Json
if ($layout.columnStep -le 0 -or $layout.rowShiftZ.Count -ne 3 -or $layout.boardTrim -le 0) {
    throw 'Unexpected layout data'
}
foreach ($surface in 'white_stucco','linoleum_brown') {
    foreach ($channel in 'diff','nor_gl','rough') {
        $map = Join-Path $project "Assets\Finishes\${surface}_${channel}_1k.jpg"
        if ((Get-Item -LiteralPath $map).Length -eq 0 -or !(Test-Path -LiteralPath "$map.meta")) {
            throw "Missing finish: $map"
        }
    }
}
Write-Host "Input OK: $($manifest.meshes.Count) meshes, $($manifest.boxes.Count) boxes, $($cameras.Count) cameras, layout, 6 finish maps"
if ($CheckOnly) { return }
if (!(Test-Path -LiteralPath $Editor -PathType Leaf)) {
    throw "Editor not found. Install Unity 6000.3.30f1 or specify -Editor 'path\to\Unity.exe'."
}
$run = Join-Path $PSScriptRoot ('Run-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run | Out-Null
Write-Host "Logs: $run"
function Invoke-Room203Process([string]$File, [string]$Options, [int]$Seconds) {
    $proc = Start-Process -FilePath $File -ArgumentList $Options -PassThru -WorkingDirectory $run
    # Keep the process handle open for ExitCode on Windows PowerShell 5.1.
    $null = $proc.Handle
    if (!$proc.WaitForExit(1000 * $Seconds)) {
        throw "Timeout. Check logs in $run and the running process $($proc.Id)."
    }
    if ($proc.ExitCode -ne 0) { throw "Exit $($proc.ExitCode) from $File. See $run" }
}
$previous = $env:KV203_RUN
try {
    $env:KV203_RUN = $run
    $editorOptions = '-batchmode -quit -projectPath "{0}" -buildTarget Win64 -executeMethod Build203.Run -logFile "{1}\editor.log"' -f $project,$run
    Invoke-Room203Process $Editor $editorOptions 1800
    $exe = Join-Path $run 'Room203.exe'
    if (!(Test-Path "$run\build.txt") -or !(Test-Path $exe)) { throw 'Win64 build missing' }
    $options = '-screen-fullscreen 0 -screen-width 1024 -screen-height 576 -logFile "{0}\player.log" --verify203' -f $run
    Invoke-Room203Process $exe $options 180
    $lines = Get-Content -Encoding UTF8 -LiteralPath "$run\tests.txt"
    $lines | Write-Output
    if ($lines[-1] -ne 'Failures: 0') { throw 'Incomplete test run' }
    foreach ($id in 'TS-01','TS-02','TS-03','TS-04','TS-05') {
        if (!($lines -match "^PASS $id ")) { throw "Missing $id" }
    }
    foreach ($id in ($cameras + 'room_203_board' + 'room_203_curtain')) {
        if ((Get-Item "$run\$id.png").Length -le 0) { throw "Missing $id.png" }
    }
    Write-Host "Automated checks OK. Compare the two frames with Godot. Free walk: $exe"
} finally {
    $env:KV203_RUN = $previous
    $files = Get-ChildItem -LiteralPath $run -File | Where-Object { $_.Extension -in '.txt','.log','.png' }
    if ($files) { Compress-Archive -LiteralPath $files.FullName -DestinationPath "$run\results.zip" }
}
