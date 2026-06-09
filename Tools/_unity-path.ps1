# Shared helpers for the Tools/*.ps1 Unity CLI wrappers. Dot-source this file.

# Resolves the Unity 6000.4.10f1 editor executable.
# Precedence: explicit -UnityPath arg > $env:UNITY_PATH > default Unity Hub install location.
function Resolve-UnityPath {
    param([string]$UnityPath)

    $candidates = @()
    if ($UnityPath)            { $candidates += $UnityPath }
    if ($env:UNITY_PATH)       { $candidates += $env:UNITY_PATH }
    $candidates += 'C:\Program Files\Unity\Hub\Editor\6000.4.10f1\Editor\Unity.exe'

    foreach ($c in $candidates) {
        if ($c -and (Test-Path $c)) { return (Resolve-Path $c).Path }
    }

    throw @"
Could not find the Unity editor executable. Tried:
$([string]::Join("`n", ($candidates | ForEach-Object { "  $_" })))

Fix one of:
  - Pass -UnityPath 'C:\path\to\Unity.exe'
  - Set `$env:UNITY_PATH = 'C:\path\to\Unity.exe'
  - Install Unity 6000.4.10f1 to the default Hub location.
"@
}

# Launches Unity and BLOCKS until it exits, returning the real process exit code.
# This is required because Unity.exe is a GUI-subsystem executable: calling it with the
# call operator (`& $unity ...`) does NOT wait — PowerShell returns immediately, $LASTEXITCODE
# is empty, and any results file is checked before Unity has finished. Start-Process -Wait fixes that.
function Invoke-Unity {
    param(
        [Parameter(Mandatory)][string]$Unity,
        [Parameter(Mandatory)][string[]]$Arguments
    )
    $proc = Start-Process -FilePath $Unity -ArgumentList $Arguments -Wait -PassThru -NoNewWindow
    return $proc.ExitCode
}

# Fails fast if the Unity Editor appears to have the project open (-batchmode needs an exclusive lock).
function Assert-EditorClosed {
    param([Parameter(Mandatory)][string]$ProjectRoot)

    $lockFile = Join-Path $ProjectRoot 'Temp\UnityLockfile'
    if (Test-Path $lockFile) {
        throw @"
The Unity Editor appears to be open on this project (Temp\UnityLockfile exists).
Batchmode commands need an exclusive lock. Either:
  - Close the Unity Editor and re-run, or
  - Use the Unity MCP test runner instead (works while the Editor is open).
"@
    }
}
