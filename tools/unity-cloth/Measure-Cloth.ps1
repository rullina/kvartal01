[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$CsvPath,

    [Parameter(Mandatory)]
    [ValidateSet('S3', 'S5Pilot')]
    [string]$Scenario,

    [Parameter(Mandatory)]
    [ValidateSet('Baseline', 'Cloth', 'Obi', 'Magica')]
    [string]$Provider
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Read-Duration($Text, [string]$Column, [int]$Row) {
    $value = 0.0
    $valid = [double]::TryParse($Text, [Globalization.NumberStyles]::Float,
        [Globalization.CultureInfo]::InvariantCulture, [ref]$value)
    if (!$valid -or [double]::IsNaN($value) -or [double]::IsInfinity($value) -or $value -lt 0) {
        throw "CSV record $Row has an invalid $Column duration. Use a finite non-negative number with a decimal point."
    }
    return $value
}

function Get-Statistics([System.Collections.Generic.List[double]]$Values) {
    $Values.Sort()
    $lower = [int][Math]::Floor(($Values.Count - 1) / 2)
    $upper = [int][Math]::Floor($Values.Count / 2)
    $rank = [int][Math]::Ceiling(95.0 * $Values.Count / 100)
    [pscustomobject]@{
        Median = $Values[$lower] + (($Values[$upper] - $Values[$lower]) / 2)
        P95 = $Values[$rank - 1]
        Maximum = $Values[$Values.Count - 1]
    }
}

$rows = @(Import-Csv -LiteralPath $CsvPath -Encoding UTF8 -Header first, second, extra)
if ($rows.Count -le 1) {
    throw 'CSV contains no measured frames.'
}

if ($rows[0].first -ne 'frameMs' -or $rows[0].second -ne 'clothCpuMs' -or $null -ne $rows[0].extra) {
    throw 'CSV requires columns frameMs and clothCpuMs in that order.'
}

$frameTimes = [System.Collections.Generic.List[double]]::new()
$clothTimes = [System.Collections.Generic.List[double]]::new()
for ($record = 1; $record -lt $rows.Count; $record++) {
    $row = $rows[$record]
    if ($null -ne $row.extra) {
        throw "CSV record $record contains extra values. Use a decimal point for durations."
    }
    $frameMs = Read-Duration $row.first 'frameMs' $record
    $clothMs = Read-Duration $row.second 'clothCpuMs' $record
    if ($frameMs -eq 0) {
        throw "CSV record $record must have positive frameMs."
    }
    if ($Provider -eq 'Baseline' -and $clothMs -ne 0) {
        throw "CSV record $record must have zero clothCpuMs for Baseline."
    }
    $frameTimes.Add($frameMs)
    $clothTimes.Add($clothMs)
}

$frame = Get-Statistics $frameTimes
$cloth = Get-Statistics $clothTimes
if ($Provider -ne 'Baseline' -and $cloth.Maximum -eq 0) {
    throw 'Enabled providers need at least one frame with measured cloth CPU time.'
}

$frameBudget = if ($Scenario -eq 'S3') { 16.6 }
$clothBudget = if ($Provider -ne 'Baseline') {
    if ($Scenario -eq 'S3') { 1.5 } else { 0.5 }
}

[pscustomobject]@{
    Scenario = $Scenario
    Provider = $Provider
    Samples = $frameTimes.Count
    FrameMedianMs = $frame.Median
    FrameP95Ms = $frame.P95
    FrameBudgetMs = $frameBudget
    FrameWithinBudget = if ($null -ne $frameBudget) { $frame.P95 -le $frameBudget }
    ClothMedianMs = $cloth.Median
    ClothP95Ms = $cloth.P95
    ClothBudgetMs = $clothBudget
    ClothWithinBudget = if ($null -ne $clothBudget) { $cloth.P95 -le $clothBudget }
}
