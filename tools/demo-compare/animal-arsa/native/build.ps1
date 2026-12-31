param([string]$OutDir = "$PSScriptRoot/../work")
$ErrorActionPreference = 'Stop'
$qa = 'D:/DemoCompare-Dual-QA-1798046306954'
$vc = 'C:/Program Files (x86)/Microsoft Visual Studio/2019/BuildTools/VC/Tools/MSVC/14.29.30133'
$dir = [IO.Path]::GetFullPath($OutDir)
$env:CARGO_HOME = "$dir/cargo"
$env:CARGO_TARGET_DIR = "$dir/target"
$env:CARGO_NET_OFFLINE = 'true'
$env:TEMP = $env:TMP = "$dir/tmp"
$env:Path = "$qa/rustup-home/toolchains/1.100.1-x86_64-pc-windows-msvc/bin;$vc/bin/Hostx64/x64;" + $env:Path
$env:LIB = "$qa/sdk/c/um/x64;$qa/sdk/c/ucrt/x64;$vc/lib/x64;" + $env:LIB
$index = 'index.crates.io-1949cf8c6b5b557f'
$gitDb = 'git/db/arsa-c02c39c3082fca57'
foreach ($path in @("$dir/test",$env:TEMP,"$env:CARGO_HOME/git/db","$env:CARGO_HOME/registry/cache/$index","$env:CARGO_HOME/registry/index/$index/.cache/gl/am")) {
    New-Item -ItemType Directory -Force -Path $path | Out-Null
}
if (!(Test-Path "$env:CARGO_HOME/$gitDb")) {
    Copy-Item -Recurse -LiteralPath "$qa/cargo-home/$gitDb" -Destination "$env:CARGO_HOME/git/db"
}
foreach ($path in @("cache/$index/glam-0.29.3.crate","index/$index/config.json","index/$index/.cache/gl/am/glam")) {
    Copy-Item -LiteralPath "$qa/cargo-home/registry/$path" -Destination "$env:CARGO_HOME/registry/$path"
}
cargo build --manifest-path "$PSScriptRoot/Cargo.toml" --locked --offline --release -j 2
if ($LASTEXITCODE) { throw 'ARSA bridge failed' }
Copy-Item -LiteralPath "$env:CARGO_TARGET_DIR/release/kv_quad_arsa.dll" -Destination "$dir/test"
