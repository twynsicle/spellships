#Requires -Version 5.1
<#
.SYNOPSIS
  Forces Unity to import/compile the project headlessly and surfaces compiler errors.
.NOTES
  The Unity Editor must be CLOSED. Use this as a fast "does it still compile?" check after edits.
#>
[CmdletBinding()]
param([string]$UnityPath)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '_unity-path.ps1')

$projectRoot = Split-Path -Parent $PSScriptRoot
$unity = Resolve-UnityPath -UnityPath $UnityPath
Assert-EditorClosed -ProjectRoot $projectRoot

$resultsDir = Join-Path $PSScriptRoot 'results'
New-Item -ItemType Directory -Force -Path $resultsDir | Out-Null
$log = Join-Path $resultsDir 'compile.log'

Write-Host "Compiling project headlessly..." -ForegroundColor Cyan
$exit = Invoke-Unity -Unity $unity -Arguments @(
    '-batchmode', '-quit',
    '-projectPath', $projectRoot,
    '-logFile', $log
)

# Surface compiler diagnostics from the log regardless of exit code.
$errors = Select-String -Path $log -Pattern ': error CS', 'Compilation failed' -SimpleMatch -ErrorAction SilentlyContinue
if ($errors) {
    Write-Host "Compiler errors:" -ForegroundColor Red
    $errors | ForEach-Object { Write-Host ("  " + $_.Line) -ForegroundColor Red }
    exit 1
}

if ($exit -ne 0) {
    Write-Host "Unity exited with code $exit. See log: $log" -ForegroundColor Red
    exit $exit
}

Write-Host "Compiled with no errors." -ForegroundColor Green
exit 0
