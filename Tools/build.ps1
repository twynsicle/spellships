#Requires -Version 5.1
<#
.SYNOPSIS
  Produces a headless StandaloneWindows64 player build via Spellships.Editor.BuildScript.Build.
.NOTES
  The Unity Editor must be CLOSED. Output goes to Build/ (gitignored).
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
$log = Join-Path $resultsDir 'build.log'

Write-Host "Building StandaloneWindows64 (this can take several minutes)..." -ForegroundColor Cyan
$exit = Invoke-Unity -Unity $unity -Arguments @(
    '-batchmode', '-quit',
    '-projectPath', $projectRoot,
    '-executeMethod', 'Spellships.Editor.BuildScript.Build',
    '-logFile', $log
)

if ($exit -ne 0) {
    Write-Host "Build failed (exit $exit). See log: $log" -ForegroundColor Red
    Select-String -Path $log -Pattern ': error CS', 'BuildFailedException', 'Build failed' -SimpleMatch -ErrorAction SilentlyContinue |
        ForEach-Object { Write-Host ("  " + $_.Line) -ForegroundColor Red }
    exit $exit
}

Write-Host "Build succeeded -> $projectRoot\Build\" -ForegroundColor Green
exit 0
