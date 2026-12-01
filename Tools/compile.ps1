# Force Unity to import/compile and report any C# compiler errors.
#   Tools/compile.ps1
# The Unity Editor must be CLOSED (batchmode needs an exclusive lock). Log -> Tools/results/compile.log.

param([string]$UnityPath)

. "$PSScriptRoot/_unity-path.ps1"

$unity = Resolve-UnityPath -UnityPath $UnityPath
Assert-EditorClosed
$results = Get-ResultsDir
$root = Get-RepoRoot
$log = Join-Path $results 'compile.log'
if (Test-Path $log) { Remove-Item $log -Force }

Write-Host "Compiling project (importing + script compilation)..." -ForegroundColor Cyan
# Opening the project in batchmode triggers an asset import + script compilation; -quit exits after.
$exit = Invoke-Unity -UnityPath $unity -UnityArgs @(
    '-batchmode', '-quit', '-projectPath', $root, '-logFile', $log
)

if (-not (Test-Path $log)) {
    Write-Host "No log produced (exit $exit). Check the Unity install / path." -ForegroundColor Red
    exit 1
}

$errors = Select-String -Path $log -Pattern 'error CS\d+' | ForEach-Object { $_.Line.Trim() } | Sort-Object -Unique
if ($errors.Count -gt 0) {
    Write-Host "Compilation FAILED -- $($errors.Count) error line(s):" -ForegroundColor Red
    $errors | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    exit 1
}

if ($exit -ne 0) {
    Write-Host "Unity exited $exit but no 'error CS' lines were found. Inspect $log." -ForegroundColor Yellow
    exit $exit
}

Write-Host "Compile clean (no 'error CS' lines)." -ForegroundColor Green
exit 0
