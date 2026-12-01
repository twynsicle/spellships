---
name: unity-test
description: Run this Unity project's EditMode and/or PlayMode tests and report results. Use when asked to run tests, check that tests pass, validate a change with tests, or run the test suite for the Spellships Unity project.
---

# Run Unity tests

Which tests a change needs is the **Tests** hard rule in `CLAUDE.md`: the fixtures of the code
touched; the full EditMode suite once per batch, by the agent integrating it, before the commit.

## With the Editor open

One call each, from the repo root. Each refreshes and compiles first, refuses in Play mode or
over unsaved work, and prints the counts and every failure:

```bash
python Tools/editor.py test ArcMathTests SeatPlannerTests     # named EditMode fixtures
python Tools/editor.py test ExamplePlayModeTest --playmode
python Tools/editor.py test --all editmode                    # --all playmode is longer
```

A fixture reported as selecting 0 tests is a wrong name or the wrong mode, not a pass. For one
method or an assembly, use `unity cmd test run` as
[docs/tooling.md](../../../docs/tooling.md#raw-unity-cmd) describes.

When the Editor is open but does not answer (someone is in Play mode, or it is unreachable),
`python Tools/run-core-tests.py <Fixture> …` runs named pure-logic fixtures without it; its
limits are in [docs/tooling.md](../../../docs/tooling.md#without-the-editor-connection).

## With the Editor closed

Run `Tools/run-tests.ps1 -Platform EditMode` from the repo root. The platform can also be
`PlayMode` or `All`. Use [the headless filter examples](../../../docs/tooling.md#with-the-editor-closed)
to select a test, fixture or assembly. Pass `-UnityPath 'C:\path\to\Unity.exe'` or set
`$env:UNITY_PATH` if needed. The wrapper checks the project lock before launching Unity; an
agent never closes the Editor to use it. Afterwards, `git restore
ProjectSettings/ProjectSettings.asset` (a headless run rewrites a scripting define).

Report the mode, selection, pass/fail/skip counts and each failure's test name and message.
Headless runs write NUnit XML and logs to `Tools/results/`. If the XML is missing, read
`Tools/results/<Platform>.log` for the underlying error.
