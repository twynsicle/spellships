---
name: unity-build
description: Produce a player build of the Spellships Unity project (StandaloneWindows64). Use when asked to build the game, make a player build, or verify the project builds end-to-end.
---

# Build the Unity player

Both routes build the scenes enabled in Build Settings to `Build/Spellships.exe` through
`Spellships.Editor.BuildScript`. At least one scene must be enabled (otherwise the build script
fails fast with a clear message); the entry scene is `Assets/Scenes/Bootstrap.unity`.

## With the Editor open

A development build from the open Editor, which stays open. The Editor is frozen while it
builds, for minutes, so pass a long cap:

```bash
python Tools/editor.py menu "Spellships/Build Player" --cap 1500 --expect-log "BuildScript: build succeeded"
```

## With the Editor closed

The headless release build needs the batchmode lock. If the Editor is open, use the route above
or ask the user to close it and wait; an agent never closes it (CLAUDE.md).

1. From the repo root:
   ```powershell
   Tools/build.ps1
   ```
   (Pass `-UnityPath` / set `$env:UNITY_PATH` if Unity isn't at the default Hub location.)
2. Output goes to `Build/` (gitignored). Full log: `Tools/results/build.log`.
3. On failure the script prints compiler/build errors from the log — report them. On success, report the output path.
4. `git restore ProjectSettings/ProjectSettings.asset` afterwards: a headless run rewrites a scripting define.

## Notes
- Builds can take several minutes, especially the first time.
- A player build is the only check that catches an Editor-only API used from a runtime assembly.
- To change target platform, output name, or scenes, edit `Assets/Scripts/Editor/BuildScript.cs`.
