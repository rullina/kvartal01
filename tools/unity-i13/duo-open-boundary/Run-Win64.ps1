# x64 Windows / .NET 8 SDK. Tests and staged SDK files never go under Assets.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$OpenSdk)
$ErrorActionPreference='Stop'
if($env:OS -ne 'Windows_NT' -or ![Environment]::Is64BitProcess){throw 'Use Windows x64 PowerShell'}
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$sdk=(Resolve-Path -LiteralPath $OpenSdk).Path
$lib=Join-Path $sdk 'SDK/bin/windows/delirium_physics.dll'
if((Get-FileHash -LiteralPath $lib).Hash.ToLowerInvariant() -ne '3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15'){throw 'Wrong Win64 native DLL'}
$out=Join-Path ([IO.Path]::GetTempPath()) ('I13-DuoBoundary-'+[guid]::NewGuid())
if([IO.Path]::GetFullPath($out).StartsWith($repo.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Select TEMP outside the checkout'}
New-Item -Type Directory -Path $out | Out-Null
$probe=Join-Path $out 'probe'; $boundary=Join-Path $out 'boundary'
dotnet build (Join-Path $repo 'tools/unity-i13/duo-open/Probe.csproj') -c Release -o $probe --artifacts-path (Join-Path $out 'build-orig')
if($LASTEXITCODE){throw 'Original project probe did not build'}
dotnet build (Join-Path $PSScriptRoot 'Boundary.csproj') -c Release "-p:NUnitRoot=$env:NUNIT_ROOT" -o $boundary --artifacts-path (Join-Path $out 'build-boundary')
if($LASTEXITCODE){throw 'Boundary test did not build'}
foreach($dst in @($probe,$boundary)){
    Copy-Item -LiteralPath @($lib,(Join-Path $sdk 'LICENSE'),(Join-Path $sdk 'CREDITS.md')) -Destination $dst
}
dotnet (Join-Path $boundary 'Boundary.dll') --managed > (Join-Path $out 'managed.log')
if($LASTEXITCODE){throw 'Managed guard tests failed'}
$hashes=@{}
foreach($i in 1,2){
    $dir=Join-Path $out "run$i"; New-Item -Type Directory -Path $dir | Out-Null
    Push-Location -LiteralPath $dir
    try{
        dotnet (Join-Path $probe 'Probe.dll') > steps.log; if($LASTEXITCODE){throw 'Original probe failed'}
        dotnet (Join-Path $boundary 'Boundary.dll') --boundary > boundary.log; if($LASTEXITCODE){throw 'Boundary test failed'}
        dotnet (Join-Path $boundary 'Boundary.dll') --suite --test=Kvartal.I13.Tests.DuoOpenTests --workers=0 --result=nunit.xml > nunit.log
        if($LASTEXITCODE){throw 'Explicit tests failed'}
        $xml=[xml](Get-Content -Raw -LiteralPath nunit.xml)
        $r=$xml.DocumentElement
        if($r.GetAttribute('result') -ne 'Passed' -or $r.GetAttribute('total') -ne '4' -or $r.GetAttribute('passed') -ne '4'){throw 'Expected all four explicit test cases'}
        foreach($f in 'centres.csv','steps.csv','rejection-steps.csv'){
            $h=(Get-FileHash -LiteralPath $f).Hash
            if($i -eq 1){$hashes[$f]=$h}elseif($h -ne $hashes[$f]){throw "Run mismatch: $f"}
        }
    } finally {Pop-Location}
}
"PASS (Win64); evidence: $out"
