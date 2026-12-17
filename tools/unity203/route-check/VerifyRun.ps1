param([Parameter(Mandatory=$true)][string]$RunPath)
$ErrorActionPreference = 'Stop'
$reports = @{}
foreach ($name in 'route','cold') {
    $lines = @(Get-Content -Encoding UTF8 -LiteralPath (Join-Path $RunPath "$name.txt"))
    if (!$lines.Count -or $lines[-1] -cne 'Failures: 0' -or ($lines -cmatch '^FAIL ')) {
        throw "Incomplete or failed report: $name"
    }
    $reports[$name] = $lines
}
$main = $reports['route']
foreach ($n in 1..11) {
    $id = 'RT-{0:D2}' -f $n
    if (!($main -cmatch "^PASS $id ")) { throw "Missing $id" }
}
# Demand evidence per combination. Four copies of a single passing run cannot pass.
$report = $main -join [char]10
foreach ($skip in 'False','True') {
    foreach ($via in 'False','True') {
        $start = "TEST skip=$skip via103=$via"
        $block = [regex]::Match($report,'(?ms)^'+$start+'\n(.*?)(?=^TEST |\z)').Groups[1].Value
        $ride = if ($skip -eq 'True') { 'RT-04' } else { 'RT-03' }
        if ($block -cnotmatch "(?m)^PASS $ride " -or
            $block -cnotmatch "(?m)^PASS RT-07 via103=$via stairsStart=False .* placements=0$" -or
            $block -cnotmatch '(?m)^PASS RT-08 retry Stairs$' -or
            $block -cnotmatch '(?m)^PASS RT-09 reload Stairs$') { throw "Missing evidence: $start" }
    }
}
foreach ($state in 'Driving','Parked','Walking') {
    if (!($main -cmatch "^PASS RT-06 pause $state$")) { throw "Missing pause in $state" }
}
foreach ($id in '08 retry Yard','09 reload Yard','10 close/open 103','10 close/open 203') {
    if (!($main -cmatch "^PASS RT-$id$")) { throw "Missing RT-$id" }
}
if (!($reports['cold'] -cmatch '^PASS RT-12 ') -or
    !($reports['cold'] -cmatch '^PASS RT-07 via103=True stairsStart=True .* placements=0$')) {
    throw 'Missing walk after process restart'
}

foreach ($name in 'menu','loading','drive','parked','yard','entrance','inside103','flight1',
                  'landing','pause','outside203','inside203','cold203') {
    $file = Get-Item -LiteralPath (Join-Path $RunPath "$name.png")
    if ($file.Length -lt 1024) { throw "Missing frame: $name" }
    $stream = $file.OpenRead()
    try {
        $header = New-Object byte[] 24
        if ($stream.Read($header,0,24) -ne 24 -or
            [BitConverter]::ToString($header,0,8) -ne '89-50-4E-47-0D-0A-1A-0A') {
            throw "Invalid PNG header: $name"
        }
        [Array]::Reverse($header,16,4)
        [Array]::Reverse($header,20,4)
        $size = '{0}x{1}' -f [BitConverter]::ToInt32($header,16),[BitConverter]::ToInt32($header,20)
    } finally { $stream.Dispose() }
    $source = if ($name -eq 'cold203') { 'cold' } else { 'route' }
    if (!($reports[$source] -cmatch "^FRAME $name $size ")) { throw "Missing frame measurement: $name" }
}
foreach ($log in 'editor.log','player.log','cold.log') {
    $path = Join-Path $RunPath $log
    $failures = Select-String -LiteralPath $path -Pattern 'error CS\d+|Shader error in |^\w+Exception:|^Exception:|^Missing Script|^The referenced script .*missing'
    if ($failures) { throw "Inspect $log for errors: $($failures[0].Line)" }
}
Write-Host "PASS RT-01..12: both rides x both walks, checkpoint restart, 13 local frames. Logs: $RunPath"
