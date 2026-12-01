# Run Unity Test Framework tests headlessly and summarise results.
#   Tools/run-tests.ps1 -Platform EditMode   # or PlayMode / All
# The Unity Editor must be CLOSED (batchmode needs an exclusive lock). Results -> Tools/results/.

param(
    [ValidateSet('EditMode', 'PlayMode', 'All')]
    [string]$Platform = 'EditMode',
    [string]$UnityPath,
    [ValidateScript({ -not [string]::IsNullOrWhiteSpace($_) })]
    [string]$TestFilter,
    [ValidateScript({ -not [string]::IsNullOrWhiteSpace($_) })]
    [string[]]$AssemblyNames
)

. "$PSScriptRoot/_unity-path.ps1"

$unity = Resolve-UnityPath -UnityPath $UnityPath
Assert-EditorClosed
$results = Get-ResultsDir
$root = Get-RepoRoot

$platforms = if ($Platform -eq 'All') { @('EditMode', 'PlayMode') } else { @($Platform) }
$anyFailed = $false
$matchedTests = 0
$filterArgs = @()
if ($TestFilter) { $filterArgs += @('-testFilter', $TestFilter) }
if ($AssemblyNames) { $filterArgs += @('-assemblyNames', ($AssemblyNames -join ';')) }

foreach ($p in $platforms) {
    $xml = Join-Path $results "$p.xml"
    $log = Join-Path $results "$p.log"
    if (Test-Path $xml) { Remove-Item $xml -Force }

    Write-Host "Running $p tests..." -ForegroundColor Cyan
    $unityArgs = @(
        '-runTests', '-batchmode',
        '-projectPath', $root,
        '-testPlatform', $p,
        '-testResults', $xml,
        '-logFile', $log
    )
    $exit = Invoke-Unity -UnityPath $unity -UnityArgs ($unityArgs + $filterArgs)

    if (-not (Test-Path $xml)) {
        Write-Host "  ${p}: no results file produced (exit $exit). Likely a compile failure -- check $log (run Tools/compile.ps1)." -ForegroundColor Red
        $anyFailed = $true
        continue
    }

    [xml]$doc = Get-Content $xml
    $run = $doc.'test-run'
    $total = [int]$run.total; $passed = [int]$run.passed; $failed = [int]$run.failed; $skipped = [int]$run.skipped
    $inconclusive = [int]$run.inconclusive
    $matchedTests += $total
    $runFailed = $exit -ne 0 -or $failed -gt 0 -or $inconclusive -gt 0
    $colour = if ($runFailed) { 'Red' } else { 'Green' }
    Write-Host "  ${p}: total=$total passed=$passed failed=$failed skipped=$skipped inconclusive=$inconclusive (Unity exit $exit)" -ForegroundColor $colour

    if ($runFailed) {
        $anyFailed = $true
        $cases = $doc.SelectNodes("//test-case[@result='Failed' or @result='Inconclusive']")
        foreach ($c in $cases) {
            Write-Host "    $($c.result): $($c.fullname)" -ForegroundColor Red
            $msg = $c.SelectSingleNode('failure/message|reason/message').InnerText
            if ($msg) { Write-Host "      $($msg -replace '\s+', ' ')" -ForegroundColor DarkRed }
        }
    }
}

if ($filterArgs.Count -gt 0 -and $matchedTests -eq 0 -and -not $anyFailed) {
    Write-Host "No tests matched the supplied filters." -ForegroundColor Red
    exit 1
}

if ($anyFailed) { exit 1 } else { Write-Host "All tests passed." -ForegroundColor Green; exit 0 }
