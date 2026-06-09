---
name: unity-build
description: Produce a headless player build of the Spellships Unity project (StandaloneWindows64). Use when asked to build the game, make a player build, or verify the project builds end-to-end.
---

# Build the Unity player

Runs a headless StandaloneWindows64 build via `Spellships.Editor.BuildScript.Build`.

## Prerequisite
The Unity Editor must be **closed** (batchmode lock). At least one scene must be enabled in Build Settings (otherwise the build script fails fast with a clear message).

## Steps
1. From the repo root:
   ```powershell
   Tools/build.ps1
   ```
   (Pass `-UnityPath` / set `$env:UNITY_PATH` if Unity isn't at the default Hub location.)
2. Output goes to `Build/` (gitignored). Full log: `Tools/results/build.log`.
3. On failure the script prints compiler/build errors from the log — report them. On success, report the output path.

## Notes
- Builds can take several minutes, especially the first time.
- To change target platform, output name, or scenes, edit `Assets/Scripts/Editor/BuildScript.cs`.
