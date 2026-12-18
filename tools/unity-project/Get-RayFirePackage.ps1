param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference = 'Stop'
# Owner's local Windows session only. Never fetch paid assets on Actions.
if ($env:GITHUB_ACTIONS -eq 'true') { throw 'RayFire download is local-only; Actions must reuse an existing local import/package.' }
if ($env:OS -ne 'Windows_NT') { throw 'Run this helper on the owner Windows PC.' }
$name = 'RayFire.2.v2.13.14.Sep.2026.unitypackage'
$size = 42517579
$digest = '7538304538ec39b221cc2d3f6a157ab8ed23f2896aa9c69429541ae21b7c3b3a'
$null = New-Item -ItemType Directory -Force -Path $Destination
$file = Join-Path $Destination $name
function Test-Package([string]$Path) {
    return ((Test-Path -LiteralPath $Path -PathType Leaf) -and
        (Get-Item -LiteralPath $Path).Length -eq $size -and
        (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $digest)
}
if (Test-Package $file) { Write-Output $file; return }
if (Test-Path -LiteralPath $file) { throw 'Existing RayFire file differs from the pinned release. Move it out of the destination first.' }
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'GitHub CLI (gh) is required. Alternatively download the package in the owner browser.' }
# Download to a unique temporary directory; never replace the cached file on failure.
$tmp = Join-Path $Destination ('.download-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $tmp
try {
    & gh release download asset --repo rullina/assets --pattern $name --dir $tmp | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'GitHub cannot read rullina/assets; sign in locally with an authorized account or download in the browser.' }
    $download = Join-Path $tmp $name
    if (-not (Test-Package $download)) { throw 'RayFire size or SHA-256 mismatch; import refused.' }
    Move-Item -LiteralPath $download -Destination $file
    Write-Output $file
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force
}
