# Shared helpers for the Tools/*.ps1 Unity CLI wrappers. Dot-source this:  . "$PSScriptRoot/_unity-path.ps1"

$ErrorActionPreference = 'Stop'

# Repo root is the parent of this Tools/ folder.
$script:RepoRoot = (Resolve-Path "$PSScriptRoot/..").Path
$script:ResultsDir = Join-Path $PSScriptRoot 'results'

function Get-RepoRoot { $script:RepoRoot }

function Get-ResultsDir {
    if (-not (Test-Path $script:ResultsDir)) {
        New-Item -ItemType Directory -Path $script:ResultsDir -Force | Out-Null
    }
    $script:ResultsDir
}

# Resolve the Unity editor exe: explicit -UnityPath, then $env:UNITY_PATH, then the default Hub
# location for the version in ProjectSettings/ProjectVersion.txt.
function Resolve-UnityPath {
    param([string]$UnityPath)

    if ($UnityPath) {
        if (-not (Test-Path $UnityPath)) { throw "Unity not found at -UnityPath '$UnityPath'." }
        return $UnityPath
    }
    if ($env:UNITY_PATH) {
        if (-not (Test-Path $env:UNITY_PATH)) { throw "Unity not found at `$env:UNITY_PATH '$($env:UNITY_PATH)'." }
        return $env:UNITY_PATH
    }

    $versionFile = Join-Path $script:RepoRoot 'ProjectSettings/ProjectVersion.txt'
    $version = $null
    if (Test-Path $versionFile) {
        $line = Select-String -Path $versionFile -Pattern '^m_EditorVersion:\s*(.+)$' | Select-Object -First 1
        if ($line) { $version = $line.Matches[0].Groups[1].Value.Trim() }
    }
    if (-not $version) { throw "Could not read editor version from $versionFile. Pass -UnityPath or set `$env:UNITY_PATH." }

    $default = "C:/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe"
    if (-not (Test-Path $default)) {
        throw "Unity $version not found at '$default'. Pass -UnityPath or set `$env:UNITY_PATH."
    }
    $default
}

# -batchmode needs an exclusive lock; refuse to run while the Editor holds Temp/UnityLockfile.
function Assert-EditorClosed {
    $lock = Join-Path $script:RepoRoot 'Temp/UnityLockfile'
    if (Test-Path $lock) {
        $stream = $null
        try {
            # If we can open it exclusively, the Editor isn't actually holding it (stale lock).
            $stream = [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None')
        }
        catch {
            throw "The Unity Editor appears to be open (Temp/UnityLockfile is locked). Ask the user to close it, or drive the open Editor with: python Tools/editor.py (see docs/tooling.md)."
        }
        finally {
            if ($stream) { $stream.Close() }
        }
    }
}

# Run Unity in batchmode, streaming nothing (use the -logFile). Returns the process exit code.
# Unity.exe is a GUI-subsystem executable: the call operator (& $unity ...) returns at once with
# no exit code, so a results file would be read before Unity had written it. -Wait blocks.
function Invoke-Unity {
    param(
        [Parameter(Mandatory)] [string]$UnityPath,
        [Parameter(Mandatory)] [string[]]$UnityArgs
    )
    # Start-Process -ArgumentList does not quote array elements that contain spaces, so a checkout
    # under a path with a space gets split and corrupts -projectPath/-logFile. Build one command
    # line, quoting any argument with whitespace, so each argument reaches Unity intact.
    $line = ($UnityArgs | ForEach-Object {
        if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
    }) -join ' '
    $proc = Start-Process -FilePath $UnityPath -ArgumentList $line -PassThru -Wait -NoNewWindow
    return $proc.ExitCode
}
