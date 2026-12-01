# Lists the visible top-level windows of the Unity Editor that has this project open, flagging any
# that is not the main window.
#
# A modal dialog blocks Unity's main thread, so every command sent to the Editor hangs until a
# person answers it. The Editor cannot report this -- it is the thing that is blocked -- so the
# check has to come from outside it, which is what this is. It touches no Unity API and works
# while Unity is wedged, minimised, or both.
#
# Exit codes: 0 = only the main window, 2 = a probable dialog is up, 1 = no Editor has the
# project open.

param([string]$ProjectPath = (Resolve-Path "$PSScriptRoot/..").Path)

Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class UnityWindowEnum
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    public static List<string> TitlesForProcess(uint targetProcessId)
    {
        List<string> titles = new List<string>();
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint processId;
            GetWindowThreadProcessId(hWnd, out processId);
            if (processId != targetProcessId || !IsWindowVisible(hWnd))
            {
                return true;
            }

            int length = GetWindowTextLength(hWnd);
            if (length > 0)
            {
                StringBuilder text = new StringBuilder(length + 1);
                GetWindowText(hWnd, text, text.Capacity);
                titles.Add(text.ToString());
            }

            return true;
        }, IntPtr.Zero);
        return titles;
    }
}
"@

# Several Editors can be open at once, each with its own project, and asset-import workers are
# Unity.exe processes too. The main Editor is the one launched with -projectpath for this project
# and without -batchMode.
$wanted = $ProjectPath.Replace('/', '\').TrimEnd('\')
$editorIds = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue |
    Where-Object {
        $_.CommandLine -notmatch '(?i)-batchmode' -and
        $_.CommandLine -match ('(?i)-projectpath\s+"?' + [regex]::Escape($wanted) + '"?(\s|$)')
    } |
    ForEach-Object { $_.ProcessId })

$unity = $null
if ($editorIds.Count -gt 0) {
    $unity = Get-Process -Id $editorIds -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
}
if ($null -eq $unity) {
    Write-Output "No Unity Editor has $wanted open."
    exit 1
}

$mainTitle = $unity.MainWindowTitle
$titles = [UnityWindowEnum]::TitlesForProcess([uint32]$unity.Id)
$dialogs = @($titles | Where-Object { $_ -ne $mainTitle })

Write-Output "main: $mainTitle"
if ($dialogs.Count -eq 0) {
    Write-Output "no dialog windows"
    exit 0
}

Write-Output "DIALOG OPEN -- Unity's main thread is blocked and the Editor cannot answer commands:"
foreach ($dialog in $dialogs) { Write-Output "  $dialog" }
exit 2
