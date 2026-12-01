# Produce a headless StandaloneWindows64 player build via Spellships.Editor.BuildScript.Build.
#   Tools/build.ps1
# The Unity Editor must be CLOSED (batchmode needs an exclusive lock). Output -> Build/. Log -> Tools/results/build.log.

param([string]$UnityPath)

. "$PSScriptRoot/_unity-path.ps1"

$unity = Resolve-UnityPath -UnityPath $UnityPath
Assert-EditorClosed
$results = Get-ResultsDir
$root = Get-RepoRoot
$log = Join-Path $results 'build.log'
if (Test-Path $log) { Remove-Item $log -Force }

Write-Host "Building StandaloneWindows64 -> Build/ ..." -ForegroundColor Cyan
$exit = Invoke-Unity -UnityPath $unity -UnityArgs @(
    '-batchmode', '-quit', '-projectPath', $root,
    '-executeMethod', 'Spellships.Editor.BuildScript.Build',
    '-logFile', $log
)

$errors = @()
if (Test-Path $log) {
    $errors = Select-String -Path $log -Pattern 'error CS\d+|BuildScript: build failed|BuildScript: no scenes' |
        ForEach-Object { $_.Line.Trim() } | Sort-Object -Unique
}

if ($exit -ne 0 -or $errors.Count -gt 0) {
    Write-Host "Build FAILED (exit $exit)." -ForegroundColor Red
    $errors | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    Write-Host "Full log: $log" -ForegroundColor Yellow
    exit 1
}

Write-Host "Build succeeded -> Build/Spellships.exe" -ForegroundColor Green
exit 0
