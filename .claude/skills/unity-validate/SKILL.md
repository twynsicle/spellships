---
name: unity-validate
description: Quickly check that the Spellships Unity project still compiles and has no console/compiler errors after code edits. Use after writing or modifying C# scripts and before claiming a change is done, or when asked to validate, compile-check, or verify Unity code compiles.
---

# Validate Unity compiles

Fast "does it still compile?" gate. Run this after editing C# and before claiming success.

## Steps
1. **If the Unity Editor is open** (the usual case): run `python Tools/editor.py refresh`. It refuses in Play mode, imports and recompiles, waits out the reload and prints any compile errors. To check without recompiling the Editor (someone is in Play mode, the Editor is unreachable, or the change is not ready to land), run `python Tools/compile-check.py`. Never close the Editor to use the headless route.
2. **If the Editor is already closed**: run the headless compile from the repo root:
   ```powershell
   Tools/compile.ps1
   ```
   (Pass `-UnityPath` / set `$env:UNITY_PATH` if Unity isn't at the default Hub location.)
3. The script scans `Tools/results/compile.log` for `error CS...` lines and prints them. Exit 0 = clean compile.
4. Report any compiler errors with file + message. Only claim the change compiles once this passes.

## Notes
- New `.cs`/`.asmdef` files need Unity to import them first to generate `.meta` files: `python Tools/editor.py refresh` does that, and so does a headless compile. Confirm the `.meta` exists before committing.
- `Tools/compile-check.py` passes when an `.asmdef` is missing a reference the Editor's own compile needs, and cannot see an Editor-only API used from a runtime assembly. A change to an `.asmdef` or to which assembly code lives in is only proven by the Editor's compile.
- This checks **compilation only** — it does not assert behavior. Which tests the change needs is the Tests hard rule in `CLAUDE.md`; `/unity-test` runs them.
