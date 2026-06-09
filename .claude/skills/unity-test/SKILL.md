---
name: unity-test
description: Run this Unity project's EditMode and/or PlayMode tests and report results. Use when asked to run tests, check that tests pass, validate a change with tests, or run the test suite for the Spellships Unity project.
---

# Run Unity tests

Runs the project's Unity Test Framework tests via the headless CLI wrapper and reports pass/fail.

## Prerequisite
The Unity Editor must be **closed** — `-batchmode` needs an exclusive project lock. The helper (`Tools/_unity-path.ps1`) checks `Temp/UnityLockfile` and aborts with a clear message if the Editor is open. If it's open and you can't close it, use the **Unity MCP test runner** instead (works while the Editor is running) — list MCP tools with ToolSearch for `unity test`.

## Steps
1. Choose the platform from the request:
   - Fast logic tests → `EditMode`
   - Tests needing the runtime/play loop → `PlayMode`
   - Both → `All`
2. Run from the repo root:
   ```powershell
   Tools/run-tests.ps1 -Platform EditMode    # or PlayMode / All
   ```
   If Unity isn't at the default location, pass `-UnityPath 'C:\path\to\Unity.exe'` or set `$env:UNITY_PATH`.
3. The script prints a per-platform summary (`total/passed/failed/skipped`) and the full name + failure message of each failed test. Raw NUnit XML and the Unity log are under `Tools/results/`.
4. Report the outcome plainly: how many passed/failed, and the specifics of any failures. If the results file wasn't produced, read `Tools/results/<Platform>.log` to find the underlying error (often a compile failure — run `/unity-validate` first).

## Notes
- A first run after large changes can take a minute (domain reload).
- Add new tests under `Assets/Tests/EditMode` or `Assets/Tests/PlayMode` so they join the existing test assemblies.
