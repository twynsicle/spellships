# Editor tooling, prefabs, scenes and assets — traps

Before writing or running any editor tool that creates, rebuilds or rewrites prefabs, scenes,
materials or other assets, and before trusting what such a tool reports, read the sections below
that cover the task. Every entry has bitten this project or its sibling project on the same Unity
version, and errored nowhere. **When one recurs, add it here** (terse: the trap + how to avoid
it). The mechanics of driving the Editor (the one-call helper, the CLI, test runners, modal
dialogs) are in [tooling.md](../tooling.md); runtime, rendering and netcode traps are in the files
beside this one.

## Closing the loop

- **Writing a component or asset but never attaching it.** A `MonoBehaviour` that compiles and is
  referenced in docs can still be absent from every prefab and scene: the code does nothing at
  runtime and nothing flags it (`BobOnWater` existed and was wired to the water probe, but was on
  neither ship prefab, so hulls never bobbed). **Closing the loop is part of the task:** after
  creating or editing a component meant to live on a prefab or scene object, re-load the *saved*
  asset and verify the component is present and its serialized references are non-null, not just
  that it was created in memory.
- **An object-reference field assigned through `SerializedObject` can silently stay null.**
  `prop.objectReferenceValue = asset` has read back null immediately, with the property typed
  `ObjectReference` and nothing logged. Read the field back from the saved file after any
  scripted wiring.
- **A menu item reports success when the method it ran threw.** The call says the item was
  *invoked*: `ExecuteMenuItem` returns true and the exception goes to the console. Give
  `Tools/editor.py menu` an `--expect-log` or `--expect-file`, and verify the written artefact
  rather than the return value.
- **A broken in-editor compile leaves menu items running the old assembly, in silence.**
  `Tools/compile-check.py` passes even when an `.asmdef` is missing a reference the Editor's own
  compile needs, because the generated `.csproj` has every reference resolved. The Editor then
  keeps the last good assemblies and the tool quietly does what its previous version did. After
  editing editor-assembly code, `python Tools/editor.py refresh` and read its verdict before
  trusting the next menu item.
- **During a heavy background import the Editor may not load recompiled scripts for many calls.**
  A package install or a large asset import can leave an edited `[MenuItem]` running its stale
  body, and a new type unresolvable. Wait for `python Tools/editor.py status` to report idle, and
  if a stack trace cites an old source line, treat that as proof the loaded assembly is stale.
- **A cleanup sweep over the wrong level of the hierarchy is dead code that reads as a
  safeguard.** A sweep that scans scene roots for a name prefix matches nothing when the builder
  parents its output under its own transform. Assert the sweep found something, or count what it
  destroyed.
- **A scene switch unloads assets loaded before it.** `EditorSceneManager.OpenScene` (Single)
  unloads every asset the new scene does not hold, so a `ScriptableObject` a tool loaded earlier
  is a destroyed object afterwards. Carry asset paths across scene switches and load again after
  the last one.
- **`Time.timeScale` outlives Play and domain reloads.** A tool that changes the scale puts back
  1, never a remembered value. `TimeScaleGuard` resets a leaked scale on the return to Edit mode
  and warns.
- **An `eval` can report a main-thread timeout and still have applied.** Verify the written
  artefact on disk before retrying, or the edit lands twice. A long eval may also stop part way:
  count its output files rather than trusting the reply.

## Prefab writes and rebuilds

- **A rebuild tool that deletes and recreates an asset breaks every reference to it.**
  `AssetDatabase.DeleteAsset` followed by a fresh create writes a **new GUID**, so every other
  asset that referenced the old one renders magenta or loses its reference, silently and far from
  the cause (re-running `VfxSetup` once recreated `WaterSplash.mat`; the wake prefabs, built in a
  separate step, still pointed at the dead GUID). Load-or-create and edit in place:
  `var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(shader);
  AssetDatabase.CreateAsset(m, path); } else { m.shader = shader; }`, then `EditorUtility.SetDirty`.
  After changing how a builder makes assets, rebuild its separate dependents once.
- **Rebuilding a prefab in place keeps the GUID but replaces its components**, and a scene
  instance's override is keyed to the component it was set on, so every instance comes back with
  those fields empty. Re-wire in the same operation as the rebuild, never as a second menu item
  someone must remember.
- **Strip scripts before colliders.** Unity refuses to `DestroyImmediate` a component another one
  `[RequireComponent]`s, logs it and leaves it in place, so a single-pass strip carries the old
  collider into the rebuilt prefab.
- **`SaveAsPrefabAsset` isn't visible to the next `LoadPrefabContents` until you force an
  import.** A verify step right after the write passes, but a later tool in the same session can
  load the stale copy, modify that and save it back, silently reverting the first write. Follow
  every prefab write with `AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate)`, and
  when two tools run over one prefab, re-verify after the second.
- **Editing a nested prefab can roll its parents back on disk.** Detect it by diffing against
  `HEAD`, not by re-loading in the Editor, which may hand back the same stale copy. Recovery is
  `git checkout HEAD -- <path>` plus a forced import, which only works if the prefab was
  committed: **commit before editing any prefab that others nest.**
- **A transform written from an eval does not mark the scene dirty**, so a tool that saves only
  `if (scene.isDirty)` reports success while the move lives only in memory. Call
  `EditorSceneManager.MarkSceneDirty` before `SaveScene`, and confirm the file changed
  (`git diff --stat`).
- **`AssetDatabase.SaveAssets()` and a PlayMode run can rewrite materials nothing touched** with
  float-noise colour changes. Check `git status` after any tool or test run and restore those
  files rather than committing the noise.
- **Edit-mode rebuild paths tear down with `DestroyImmediate` and must not find their previous
  output through an instance field.** `Destroy()` errors in edit mode, and a non-serialized field
  does not survive a domain reload. Sweep by a shared name prefix or marker component.
- **An added-component override on a scene instance shadows the prefab's copy of that component
  entirely.** The scene runs a different instance of it with default values and nothing warns.
  HDRP is a usual source: it adds `HDAdditionalCameraData` and `HDAdditionalLightData` to any
  camera or light that lacks them, so an object that was in a scene before its prefab gained the
  component has a committed override. Check with `PrefabUtility.IsAddedComponentOverride`, fix
  with `PrefabUtility.RevertAddedComponent`, then `MarkSceneDirty` + `SaveScene` and re-verify
  after reopening the scene.
- **`AssetDatabase.RenameAsset` inside `StartAssetEditing`/`StopAssetEditing` corrupts assets**:
  batching desyncs the `.meta` and reassigns GUIDs. Call it un-batched, and commit before any
  mass asset operation.
- **A builder must not post-process YAML that Unity wrote.** Change what Unity serializes, never
  the text it serialized, or consecutive builds leave a mix of both forms.
- **A material created by script loses its emission unless the keyword is enabled after
  `CreateAsset` and the GI flags say emissive.**
- **A material deleted and created again at the same path in one Editor session can be saved
  with the shader's defaults.** After any delete-and-recreate, read the new `.mat` back.
- **`Renderer.bounds` is a world-axis box.** Writing its size into a turned object's local frame
  lays the result across the object. Measure with the object square to the world or from its
  local mesh bounds.

## Values a human sets by eye

- **A look value in a `const` is not a knob.** Turning it does nothing until someone re-runs the
  tool, and the next run of that tool discards any inspector edit. Put the value on the asset
  and have the generator read it back: seed from a const only when the object does not exist
  yet, then carry the existing value through the rebuild.
- **A serialized field on a component a builder adds with `AddComponent` is not a knob either**:
  it is back at its code default after the next build. A value judged by eye goes on an asset no
  build rewrites.
- **For by-eye alignment, author separate prefabs; don't build a calibration tool.** If the same
  number is being nudged a second time, the model is wrong: split the asset and let a human place
  the pieces, then consume the result without recomputing it.
- **Carry hand-set values across a rebuild**: read them off the existing asset before its
  children go and put them back after.

## Runtime objects the Editor keeps

- **A `HideFlags.DontSave` object outlives the scene that made it.** The flag also exempts it
  from destruction on scene load, so every reload strands another one, invisible to the Hierarchy
  and to `FindObjectsByType`. A stranded camera still renders every frame, and the Editor slows
  over a session with a trace that blames GUI repaint. Give such an object a marker component
  naming its owner, and sweep orphans on `sceneOpened` and on the return to Edit mode,
  enumerating with `Resources.FindObjectsOfTypeAll<T>()` filtered to `gameObject.scene.IsValid()`.
- **Never parent a runtime object into a prefab instance if its transform changes every frame.**
  The Editor re-diffs the prefab continuously, at a large frame-rate cost.
- **Asset work while the Editor is in Play mode is unreliable.** Check
  `python Tools/editor.py status` first.
- **A shell-side tool writing under `Assets/` while the Editor is open can fail intermittently
  with `OSError [Errno 22]`.** Retry the write a few times before failing.
- **Name temporary review objects with a clear prefix** (`ARTCHECK_`, `STAGE_`, `CMP_`) and
  delete them in the same command, then save the scene.

## Generated and imported art

- **Unity AI mesh generation is image-to-3D.** `GenerateMesh` (`model3d-tripo-p1`) errors
  without a reference image, and the image needs a transparent background: `GenerateImage` →
  `RemoveImageBackground` (it edits the source file in place, not the save path) →
  `GenerateMesh`.
- **The generated geometry lands in `<SavePath>_Assets/selected.glb`.** The `.prefab` at the save
  path holds a placeholder cube. Reference the `.glb`. It imports as a model only because
  `com.unity.cloud.gltfast` is installed.
- **`GenerateCubemap` with `skybox-cinematic` bakes foreground into the sky.** Prompt for open
  water, no foreground and a distant horizon, or giant pines read huge from a low camera.
  `UpscaleCubemap` fails on imported cubemaps.
- **Quaternius FBX bake size and up-axis into the import transform.** When parenting a model as a
  child, compose with the imported `localScale` and `localRotation`, never overwrite them
  (`localScale = importScale * frac`, `localRotation = Euler(0, yaw, 0) * importRot`), or the
  model collapses to centimetres and tips over. Forward differs by pack: PirateKit ships run
  along X, Ships-pack boats along Z.
- **PirateKit's shared atlas material imports without its texture bound** (white hulls).
  `ArtSetup` makes `PirateKit/Atlas_Pirate.mat` with the atlas in `_BaseMap`.
- **FantasyRTS per-building PNGs are glTF textures and do not map onto the FBX UVs.** Don't bind
  them.
- **Team tint is stamped into the prefabs.** After editing `TeamPalette`, re-run
  `Spellships/Setup/Apply Quaternius Art`.
- **An imported model's material slots come in the order each material is first used by the
  mesh's faces.** A prefab that holds materials by slot index gets them swapped, with no error,
  when a re-export reorders faces. Check the imported submesh order after a re-export.
