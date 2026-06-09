#Requires -Version 5.1
<#
.SYNOPSIS
  Runs Unity EditMode and/or PlayMode tests headlessly and summarizes the NUnit results.
.EXAMPLE
  Tools/run-tests.ps1 -Platform EditMode
  Tools/run-tests.ps1 -Platform All
.NOTES
  The Unity Editor must be CLOSED (batchmode needs an exclusive project lock).
#>
[CmdletBinding()]
param(
    [ValidateSet('EditMode', 'PlayMode', 'All')]
    [string]$Platform = 'EditMode',
    [string]$UnityPath
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '_unity-path.ps1')

$projectRoot = Split-Path -Parent $PSScriptRoot
$unity = Resolve-UnityPath -UnityPath $UnityPath
Assert-EditorClosed -ProjectRoot $projectRoot

$resultsDir = Join-Path $PSScriptRoot 'results'
New-Item -ItemType Directory -Force -Path $resultsDir | Out-Null

$platforms = if ($Platform -eq 'All') { @('EditMode', 'PlayMode') } else { @($Platform) }
$anyFailed = $false

foreach ($p in $platforms) {
    $xml = Join-Path $resultsDir "$p.xml"
    $log = Join-Path $resultsDir "$p.log"
    if (Test-Path $xml) { Remove-Item $xml -Force }

    Write-Host "Running $p tests (this can take a minute)..." -ForegroundColor Cyan
    $exit = Invoke-Unity -Unity $unity -Arguments @(
        '-runTests', '-batchmode',
        '-projectPath', $projectRoot,
        '-testPlatform', $p,
        '-testResults', $xml,
        '-logFile', $log
    )

    if (Test-Path $xml) {
        [xml]$doc = Get-Content $xml
        $run = $doc.'test-run'
        Write-Host ("  {0}: total={1} passed={2} failed={3} skipped={4}" -f `
            $p, $run.total, $run.passed, $run.failed, $run.skipped)
        if ([int]$run.failed -gt 0) {
            $anyFailed = $true
            $doc.SelectNodes("//test-case[@result='Failed']") | ForEach-Object {
                Write-Host ("  FAILED: {0}" -f $_.fullname) -ForegroundColor Red
                $msg = $_.SelectSingleNode('failure/message')
                if ($msg) { Write-Host ("    {0}" -f $msg.InnerText.Trim()) -ForegroundColor Red }
            }
        }
    }
    else {
        $anyFailed = $true
        Write-Host "  No results file produced (exit $exit). See log: $log" -ForegroundColor Red
    }
}

if ($anyFailed) { exit 1 } else { Write-Host "All tests passed." -ForegroundColor Green; exit 0 }
