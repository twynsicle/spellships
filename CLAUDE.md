# Spellships — Claude Code project guide

Spellships is an early-stage **Unity 6 (6000.4.10f1)** game using the **Universal Render Pipeline (URP)**, the new **Input System**, and the **multiplayer-center** package. The codebase is young — much of the structure below is scaffolding meant to grow.

## Where code lives

| Path | Assembly | Purpose |
| --- | --- | --- |
| `Assets/Scripts/` | `Spellships` | Runtime gameplay code (excludes the `Core/` and `Editor/` subfolders). New gameplay scripts go here. |
| `Assets/Scripts/Core/` | `Spellships.Core` | Pure, Netcode-free logic (math, timers, finders, projection, `Team`, `MatchPhase`/`MatchRules`); no scene/network deps, so it stays unit-testable in isolation. |
| `Assets/Scripts/Editor/` | `Spellships.Editor` | Editor-only tooling (e.g. `BuildScript.cs`). |
| `Assets/Tests/EditMode/` | `Spellships.EditMode.Tests` | Fast pure-C# tests (`[Test]`). |
| `Assets/Tests/PlayMode/` | `Spellships.PlayMode.Tests` | In-runtime tests (`[UnityTest]`). |
| `Assets/Scenes/` | — | Scenes (`SampleScene.unity`). |
| `Assets/Settings/` | — | URP render pipeline assets (PC + Mobile). |
| `Assets/TutorialInfo/` | default | Leftover template content; ignore / safe to remove later. |

Put new gameplay code under `Assets/Scripts/` so it joins the `Spellships` assembly and is reachable from the test assemblies. Root namespace is `Spellships`.

## Conventions

- **Data-driven design**: prefer `ScriptableObject` config assets, and JSON/CSV balance files for tuning values, so gameplay numbers are text-editable and diffable rather than buried in scenes/prefabs.
- Keep `MonoBehaviour` components small and single-purpose.
- **Validate required serialized references; fail loud, not every frame.** A `[SerializeField]` config/prefab left unassigned `NullReferenceException`s on every `Update`/`FixedUpdate`. Check it once in `OnNetworkSpawn`/`Awake` and `Debug.LogError` + disable the component so the misconfiguration surfaces immediately and obviously. Use the `RequireReference.Missing(this, config)` helper. (Don't half-guard — e.g. guarding `config` in a HUD getter but dereferencing it unguarded in `OnNetworkSpawn` just hides the failure.)
- **Non-trivial math belongs in a pure `Spellships.Core` class with EditMode tests — write it that way upfront, don't bolt it onto a `MonoBehaviour` and wait for review to catch it.** The moment a component reaches for `Vector3.SignedAngle`/`Quaternion`/trig/clamps/projection/launch-velocity/timing — anything with edge cases like sign flips, angle wraparound, or thresholds — extract the calculation into a static class under `Assets/Scripts/Core/` (no scene/Transform/network deps) and add tests in `Assets/Tests/EditMode/` *in the same change*. The `MonoBehaviour` keeps only the Transform/IO glue and calls the pure function. This is a design default, not a cleanup step: see `ArcMath`, `AimResolver`, `NearestTargetFinder`, `KeelMath`, `PushbackMath`, and `CannonArcMath` (`CannonMount` is the actuator over it). The payoff is the edge cases get tested without a running scene; left inside `Update` they can't be.
- Match the surrounding code's style; `.editorconfig` at the repo root defines formatting (4-space indent, LF line endings).
- **Comments explain *why*, for the next maintainer — they don't narrate the change or address a collaborator.** A comment should justify a non-obvious decision or flag a trap in terms that still read correctly a year from now. Do **not** write comments that describe the edit itself or its history ("now lives on X", "replaces the old Y", "used to be Z", "as requested") or that talk to a human reviewer — that context belongs in the commit message/PR, and it rots the moment the history moves on. Put comments on their own line above the code, not at end of line. Delete commented-out code and stale TODOs rather than leaving them.

## Unity / NGO gotchas

These are silent traps the compiler and tests won't catch — watch for them when writing code and reviewing PRs:

- **Unity's fake-null doesn't apply through generics.** `UnityEngine.Object` overloads `==`/`!= null` to report destroyed objects as null, but a `== null` check on a `T : class` type parameter (or any non-`Object` static type) compiles to a plain reference comparison and *misses* destroyed objects. Don't rely on `== null` to filter destroyed objects in generic code; check `Object`-typed references directly, or guard before storing them.
- **`static` mutable state survives "Enter Play Mode" when domain reload is disabled.** Any static collection, cache, event, or singleton carries stale data (including destroyed-object references) into the next Play session. Give it a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` reset that clears it. See `ChannelFieldAuthority` for the pattern.
- **No per-frame allocations in `Update`/`FixedUpdate` (or other hot paths).** Avoid capturing lambdas (a lambda that closes over a field/`this` allocates a closure every call — cache it as a field once), `GetComponent`/`Find*` calls, and LINQ. Cache component references in `Awake`.
- **NGO client IDs are monotonic and never reused** across disconnect/reconnect — don't treat `clientId` as a dense 0..N index (e.g. for spawn-slot math). If you need a compact per-player slot, derive it from a server-built plan, not the client id. See `SeatPlanner` (a seat's index within its team is its dense spawn slot) + `ShipSpawnService` for the pattern.
- **On the host, `IsOwner` is true for server-spawned non-player objects too.** The host is the server, so anything spawned with `Spawn()` (server-owned — e.g. inert AI ships) reports `IsOwner == true` on the host. `IsOwner` alone therefore can't single out *the local player's own* ship. Gate "is this mine to drive / show / follow" on `IsOwner && !IsAi` (via the ship's `ShipAgent`), as `ShipMovementController` and `HudController.FindLocalShip` do — otherwise the camera/HUD can lock onto an AI ship.
- **Don't shadow an authoritative collection with a hand-maintained counter/flag.** A parallel tally (e.g. an `aliveCount` bumped on spawn and decremented in a death callback) only stays correct if *every* add/remove path updates it — despawn-without-death, scene teardown, and error paths silently desync it, and the bug surfaces far from its cause. Derive the value from the one source of truth instead (e.g. count `TargetRegistry` by team). See `OutpostSpawner.CountAlive`.

## HDRP rendering & Volume gotchas

- **Isolate pipeline-vs-scene rendering bugs with a throwaway scene.** When a rendering feature (sky, fog, reflections, post) misbehaves, the fastest diagnostic is a brand-new empty scene with the minimal setup (camera + light + the one feature) and test there. If it renders correctly in the fresh scene the bug is in your scene/assets, *not* the pipeline — stop before you nuke the Library or regenerate HDRP global settings (both are slow, disruptive, and usually irrelevant). The smallest scene that reproduces (or fails to reproduce) the exact problem is the single highest-value debugging move; purpose-built test scenes for look-and-feel work generally earn their keep.
- **Building a `VolumeProfile` in script: `profile.Add<T>()` alone does NOT persist — you must also `AssetDatabase.AddObjectToAsset(component, profile)` per component.** `Add<T>()` puts the component in the in-memory `components` list (so it renders this session and even survives a `ForceUpdate` reimport from the in-memory cache — misleadingly), but without `AddObjectToAsset` the component is never written into the `.asset` file, so `SaveAssets` serializes `components: []` and the profile loads **empty on the next editor restart** — silently killing the sky/fog/grade. Always verify the saved YAML actually contains the component objects (grep for `--- !u` count and a populated `components:` list), not just that the loaded asset looks right.
- **A `VolumeProfile`'s `components:` reference list can also break on an unusual reimport** (e.g. one triggered by deleting/regenerating the HDRP global settings), orphaning sub-objects that remain physically in the file while the profile references only a stale subset — overrides silently stop applying (`components.Count` collapses, `TryGet<T>` returns false, YAML blocks still present). Repair by re-linking: `AssetDatabase.LoadAllAssetsAtPath(path)` → collect every `VolumeComponent` → assign to `profile.components` → `SaveAssets`. Prefer authoring mood/post profiles as clean assets on an in-scene **Sky and Fog Volume** (prefab it for reuse) over the global Default Settings Volume Profile — the standard HDRP setup, and far more robust.
- **HDRP "no sky / no fog / flat water" is usually ONE bug — sky intensity, not three.** The visual sky, water reflections, and volumetric fog all depend on the sky being bright enough for the camera exposure. An LDR HDRI sky whose intensity is too low for the scene's Fixed Exposure renders black → water has nothing bright to reflect (looks flat) → fog has no light to scatter (invisible). Check `HDRISky` intensity (Exposure/Multiplier) against the scene `Exposure` component *first*. (This project: scene Exposure is Fixed 12; the HDRI sky needs ~exposure 13 to read. Mood lives in `Assets/Settings/SnowMood.asset` on `Assets/Prefabs/SkyAndFogVolume.prefab`.)
- **`VolumeManager.instance.stack` is NOT the per-camera stack — it lies.** Reading it returns HDRP defaults rather than what a camera actually rendered (e.g. it reports `skyType=0` while the camera renders an HDRI). Don't diagnose volume state from it. Trust the rendered pixels: render the real (or a positioned) camera to a `RenderTexture`, read it back / save a PNG, and inspect that.
- **Multiple volume profiles silently override each other.** The effective state is composed from the HDRP **Default Settings Volume Profile** (global base) + quality/custom default profiles + every scene `Volume` (by priority). A higher-priority or scene Volume overrides the default; a corrupted or blank one can wipe out what you set elsewhere. When a setting "won't take," enumerate every profile in the stack and their priorities before assuming the code is wrong.
- **The editor Scene View is not the game.** The Scene View has its own sky/effect toggles and can show a different sky than the game camera — don't trust Scene-View captures for look-and-feel verification. Render the actual game camera to a `RenderTexture` and inspect that.

## Common mistakes (running log)

A growing list of mistakes that have actually bitten us, so we stop repeating them. **When a mistake recurs, add it here** (terse: the trap + how to avoid it). Review this list before finishing a task.

- **Writing a component/asset but never attaching it.** A `MonoBehaviour` that compiles and is referenced by `WaterProbe`/docs can still be *absent from every prefab and scene* — the code does nothing at runtime and nothing flags it (e.g. `BobOnWater` existed and was wired to the water probe, but was on neither ship prefab, so hulls never bobbed). **Closing the loop is part of the task:** after creating or editing a component that is meant to live on a prefab/scene object, verify it is actually present on the *saved asset* (re-load the prefab/scene and check the component list), not just created in memory. The same applies to serialized references — confirm the field is non-null on the saved asset, not only assigned in a transient object.

## Editing rules for agents

- **Safe to edit directly**: C# scripts, UXML/USS, `.asmdef` files, and ScriptableObject `.asset` YAML.
- **Do NOT hand-edit** scene (`.unity`) / prefab (`.prefab`) wiring or `.meta` GUIDs by hand — the YAML is GUID-linked and easy to corrupt. Use the **Unity MCP** for scene/prefab/component/GameObject work (it talks to the live Editor), or describe the change and leave it for the user.
- After creating new `.cs`/`.asmdef` files, Unity must import them to generate `.meta` files — see "Validate your changes".

## Scenes — which one to work in

| Scene | Purpose | Has multiplayer/Bootstrap machinery? |
| --- | --- | --- |
| `Bootstrap.unity` | Entry point; boots NGO and loads the rest. | Yes |
| `Lobby` / `Game` / `Results` | The real match loop (host/client, NGO spawns, HUD). | Yes |
| `Sandbox.unity` | A plain, single-scene world for iterating on **look-and-feel**. | **No** |
| `HudSandbox.unity` | A plain scene for iterating on the **on-screen HUD / controls** (a ship + the HUD with dummy data via `HudPreviewPopulator`). | **No** |

- **For HUD / on-screen-UI work, use `HudSandbox`, not the lobby→game flow.** It shows the HUD over a ship with no netcode; `HudPreviewPopulator` (`[ExecuteAlways]`) fills the ability slots / speed / minimap with dummy data, so the HUD renders in the Game view *at edit time* — open the scene and look, no Play needed. **Capturing the HUD programmatically does not work here:** a UI Toolkit screen-overlay panel is composited outside the camera, and rendering it to an offscreen `RenderTexture` (clone PanelSettings → `targetTexture` → read back) comes back blank under HDRP. `Camera.Capture` won't include it either. Verify the HUD with a real GameView screenshot.
- **For look-and-feel work — sky, fog/mist, terrain colour, props, water, lighting, post — work in `Sandbox`, not `Game`.** It opens and renders directly with no Bootstrap → NGO → in-scene-spawn machinery, so the active scene stays put, cameras exist at edit time, and Scene-view/`Camera.Capture` shots are truthful. Driving these through `Game` means fighting scene reverts to Bootstrap and play-mode-only cameras for no benefit.
- **Sandbox can drift out of date** vs. `Game` (it shares the data-driven bakes but is a separate scene asset). When you change a world bake or the mood, **re-run the editor bakes in Sandbox and `Game` both** (`Spellships/Bake Terrain From MapLayout`, `Scatter Decoration`, `Scatter Shore Mist`) so they don't diverge — the mood itself lives on the HDRP **default volume profile** (`Assets/HDRPDefaultResources/DefaultSettingsVolumeProfile.asset`), which is global and applies to every scene at once.

## Build, test, validate

CLI helpers live in `Tools/` (PowerShell). **The Unity Editor must be CLOSED** when running these — `-batchmode` needs an exclusive lock on the project. If the Editor is open, either close it or use the **Unity MCP test runner** instead.

```powershell
Tools/run-tests.ps1 -Platform EditMode    # or PlayMode, or All
Tools/compile.ps1                         # force a compile, capture errors
Tools/build.ps1                           # headless StandaloneWindows64 build -> Build/
```

Results/logs are written to `Tools/results/` (gitignored). Tests output NUnit XML.

Prefer the project skills as the entry points:
- **`/unity-test`** — run tests and report pass/fail with failing test details.
- **`/unity-validate`** — quick "does it compile + console errors?" check. Run after edits before claiming success.
- **`/unity-build`** — produce a player build.

## Documentation

- **Gameplay design docs live in `docs/`.** Start with [`docs/overview.md`](docs/overview.md) — read it before touching gameplay scripts, configs, or network wiring. Keep entries terse; the design docs are expected to grow (upgrades, ship types, etc.).
- **Keep docs and code in sync (both ways).** When you change gameplay scripts, config assets, prefabs, or network wiring, update `docs/overview.md` in the *same* change — keep the script/config indexes accurate. When a doc and the code disagree, treat it as a bug to reconcile, not noise.
- Use the **`context7` MCP** for current Unity 6 / package API docs before relying on memory — Unity 6 APIs and package versions move faster than training data.

## MCP servers

`.mcp.json` at the repo root declares the project's expected MCP servers; Claude Code will prompt to approve them on first run.

- **`context7`** — fetches up-to-date library/API docs. Runs via `npx @upstash/context7-mcp@latest`, so Node.js must be on PATH.
- **`unity-mcp`** — talks to the live Unity Editor for scene/prefab/GameObject work and the in-Editor test runner. Resolves to `%USERPROFILE%\.unity\relay\relay_win.exe`, which Unity installs when the Unity MCP package is enabled in the Editor. Windows-only as written; Mac/Linux users will need to swap to the platform-appropriate relay binary.

## What needs a human

Agents are strong on C#, UXML/USS, editor tooling, tests, and ScriptableObject data. They are **not** a substitute for human judgement on game-feel, animation, VFX, lighting, and visual layout / "is it fun". Flag those for the user rather than claiming them done.
