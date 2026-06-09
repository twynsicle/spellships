---
name: unity-validate
description: Quickly check that the Spellships Unity project still compiles and has no console/compiler errors after code edits. Use after writing or modifying C# scripts and before claiming a change is done, or when asked to validate, compile-check, or verify Unity code compiles.
---

# Validate Unity compiles

Fast "does it still compile?" gate. Run this after editing C# and before claiming success.

## Steps
1. **If the Unity Editor is open**: prefer the **Unity MCP** — refresh the asset database / trigger a recompile and read the Console for errors (find tools with ToolSearch for `unity console` / `unity refresh`). This is fastest and doesn't need a lock.
2. **If the Editor is closed** (or no MCP available): run the headless compile from the repo root:
   ```powershell
   Tools/compile.ps1
   ```
   (Pass `-UnityPath` / set `$env:UNITY_PATH` if Unity isn't at the default Hub location.)
3. The script scans `Tools/results/compile.log` for `error CS...` lines and prints them. Exit 0 = clean compile.
4. Report any compiler errors with file + message. Only claim the change compiles once this passes. Then consider `/unity-test`.

## Notes
- New `.cs`/`.asmdef` files need Unity to import them first to generate `.meta` files; a headless compile triggers that import.
- This checks **compilation only** — it does not assert behavior. Use `/unity-test` for that.
