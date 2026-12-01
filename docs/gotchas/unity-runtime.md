# Unity runtime, C#, tests and data — traps

Before writing or reviewing runtime C#, EditMode/PlayMode tests, or the config and balance data
the game reads, read the sections below that cover the task. Every entry has bitten this project
or its sibling project on the same Unity version; the compiler and the tests did not catch it.
**When one recurs, add it here** (terse: the trap + how to avoid it). Editor-tooling, rendering
and netcode traps have their own files beside this one.

## Engine behaviour

- **Unity's fake-null doesn't apply through generics.** `UnityEngine.Object` overloads `==`/`!=`
  to report destroyed objects as null, but a `== null` check on a `T : class` type parameter (or
  any non-`Object` static type) compiles to a plain reference comparison and **misses** destroyed
  objects. Don't rely on `== null` to filter destroyed objects in generic code; check
  `Object`-typed references directly, or guard before storing them.
- **`??`, `??=` and `?.` skip fake-null too.** In the Editor a missing component comes back from
  `GetComponent<T>()` as a non-null placeholder, so `GetComponent<Camera>() ?? AddComponent<Camera>()`
  returns the placeholder and the next call throws. Write the explicit
  `if (c == null) c = AddComponent<T>()`.
- **`static` mutable state survives "Enter Play Mode" when domain reload is disabled.** Any static
  collection, cache, event, or singleton carries stale data (including destroyed-object refs) into
  the next Play session. Give it a
  `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` reset that
  clears it. See `ChannelFieldAuthority` for the pattern.
- **No per-frame allocations in `Update`/`FixedUpdate` (or other hot paths).** Avoid capturing
  lambdas (a lambda closing over a field/`this` allocates a closure every call — cache it as a
  field once), `GetComponent`/`Find*` calls, and LINQ. Cache component references in `Awake`.
- **Don't shadow an authoritative collection with a hand-maintained counter/flag.** A parallel
  tally (e.g. an `aliveCount` bumped on spawn and decremented in a death callback) only stays
  correct if *every* add/remove path updates it — despawn-without-death, scene teardown, and error
  paths silently desync it, and the bug surfaces far from its cause. Derive the value from the one
  source of truth instead (count `TargetRegistry` by team). See `OutpostSpawner.CountAlive`.
- **A script change during Play reloads every script in place, and keeps only what Unity can
  serialize.** Any `AssetDatabase.Refresh` or recompile while playing serializes every live
  component, reloads the domain and deserializes them. Private fields survive; `readonly` fields
  come back as their initializer; non-serializable types come back `null` or `default`; statics
  reset; `InputAction` fields come back as detached copies that never fire. With NGO it leaves
  `NetworkManager` and every `NetworkObject` half-dead, and the live game spams
  `NullReferenceException` (`Projectile.OnTriggerEnter → NetworkObject.Despawn`) that reads as a
  code bug and is only reload fallout. Never refresh from a tool while the Editor is playing.
- **An Editor-only API in a runtime assembly passes every check except a player build.** The
  in-editor compile and `Tools/compile-check.py` both define `UNITY_EDITOR`, so `AssetDatabase`
  called from `Spellships` compiles clean and runs in every Editor-hosted test; only the
  StandaloneWindows64 build fails. Wrap the call in `#if UNITY_EDITOR` and fail loud in the
  `#else`.
- **An `.asmdef` does not auto-reference package assemblies.** A script using a package API fails
  to compile until that assembly is in the asmdef's `references`: `Unity.Netcode.Runtime`,
  `Unity.Cinemachine`, `Unity.InputSystem`, `Unity.Mathematics` (HDRP's water API takes
  `float3`). `autoReferenced: true` only controls whether *other* assemblies reference *this*
  one. An editor asmdef that touches NGO types needs `Unity.Netcode.Runtime` itself; it is not
  transitive.
- **A compile error puts the Editor in Safe Mode, where no user assembly loads**, and the console
  an automation client reads may show zero errors. `python Tools/editor.py refresh` prints the
  compile errors; failing that, grep `%LOCALAPPDATA%\Unity\Editor\Editor.log` for `error CS`.
- **The generated Input System wrapper compiles into whatever assembly its folder belongs to.**
  Keep the `.inputactions` asset and its generated `.cs` under `Assets/Scripts/Input/` so the
  class joins `Spellships`; left at the `Assets/` root it lands in `Assembly-CSharp`, which
  `Spellships` cannot reference.
- **`Physics.OverlapBoxNonAlloc` and the other `*NonAlloc` queries silently drop hits beyond the
  buffer.** A full buffer (`count == buffer.Length`) means hits were lost, so anything treated as
  "not seen this step" may still be there. Warn once when the buffer fills, and do not act on
  absence in a step that filled it.
- **Mono may evaluate a `float` sum at double precision, so never end a loop on exact float
  equality.** `x = a + b;` stores the rounded float, but a later `x < a + b` can compare it
  against the unrounded double and stay true forever, hanging the Editor's main thread. Compare
  with a tolerance and cap the passes.
- **Static field initializers of one `partial` class spread across files run in no set order.** A
  static that reads another static from a sibling file can see it still null or zero. Keep a
  static and everything its initializer reads in one file, or compute it lazily.
- **An interpolated `Rigidbody` overwrites its own Transform every frame, kinematic or not.**
  Move such an object by its Transform and the next frames drag it back toward its last simulated
  pose. Turn interpolation off for as long as the Transform, not physics, decides where it is.
- **Freeing a kinematic `Rigidbody` while it overlaps a solid collider fires it out.** Setting
  `isKinematic = false` hands the overlap to PhysX, which depenetrates it in one step. Move it
  clear first.
- **A static collider's `OnCollisionEnter` reaches only its own GameObject.** A rigidbody's
  collision messages go up to the rigidbody's object, but a collider with no rigidbody messages
  just the object it sits on, so a handler on a parent never fires and nothing errors.
- **`transform.root` of anything under a scene root object is that root, not the thing you
  meant.** Find an owner by a component it has (`GetComponentInParent<T>()`).
- **"Access version should be odd when acquiring lock" is engine noise** in Unity 6000.4.10f1
  (UUM-146734, an audio bug with no 6000.4 patch listed). Once it trips it is logged every audio
  update until the Editor closes: it floods the console (which holds only the newest entries, so
  real errors scroll out) and grows the log. Project code does not cause it; do not bisect it.
  Check with `grep -c "Access version should be odd" "$LOCALAPPDATA/Unity/Editor/Editor.log"`,
  and ask the user for a restart before diagnosing performance or reading the console.
- **F9 and F10 belong to the Editor** (profiler record, Recorder quick-record). Check a new
  development key against the Editor's shortcuts before binding it.

## UI Toolkit

- **Anchoring an overlay element to a world point needs a manual Y flip.**
  `Camera.WorldToScreenPoint` is bottom-left origin; the UI Toolkit panel is top-left.
  `RuntimePanelUtils.ScreenToPanel` handles panel scaling but does **not** flip Y, so an
  unflipped point lands vertically mirrored. Flip first, then map:
  `RuntimePanelUtils.ScreenToPanel(panel, new Vector2(sp.x, Screen.height - sp.y))`, and cull
  behind-camera points with `sp.z <= 0` before mapping. The projection lives in
  `WorldOverlayProjection` (tested).
- **Closing the last UI Toolkit panel can disable project-wide gameplay bindings.** The Input
  System UI provider disables its entire project-wide action asset on teardown. Gameplay input
  that must survive a menu closing or a scene unloading needs its own copy of the actions.
- **`-unity-slice-scale` needs a `px` unit** on a 9-sliced frame, or the slice is ignored.

## Data and sentinels

- **A "no value set" sentinel stops working the moment that value becomes meaningful, and the
  failure is total silence.** A zero that means *nobody authored this* is safe while the value is
  set by eye. Once the value is generated, zero is an ordinary result and is quietly treated as
  unset. Carry "was it set" as its own flag, and when a hand-set field becomes a derived one,
  grep its consumers for in-band sentinels (`== 0`, `== null`, `.Length == 0`, `== Vector3.zero`).
- **A data relationship inferred from how a key is spelled fails open.** Deriving one record's
  parent from its own name means a key that breaks the convention resolves to no parent at all,
  with no log and no failing test. Declare the relationship in the data, where the loader can
  validate it.
- **Widening a data file silently arms code paths whose only test was that the content couldn't
  reach them.** Before a data edit widens what the game can produce, grep the tests and comments
  for the reachability argument it is about to invalidate, then cover the newly reachable path or
  say in the commit why it stays uncovered.

## Tests

- **A test-only `MonoBehaviour` must live in the PlayMode test assembly.** `AddComponent` for one
  defined in the EditMode assembly returns `null`, silently: `Spellships.EditMode.Tests` is
  Editor-only, and Unity will not attach a behaviour whose script comes from an Editor-only
  assembly. Nothing is logged, so the first use is a bare `NullReferenceException` inside the
  code under test. Put the stub in `Assets/Tests/PlayMode/` and assert the component is non-null
  in `SetUp`.
- **A PlayMode test runs with no focused Game view, so keyboard state reaches the device and
  never the action.** `InputSettings.editorInputBehaviorInPlayMode` routes input by Game view
  focus, downstream of `QueueStateEvent`. Derive gameplay input tests from Unity's
  `InputTestFixture`, which installs an isolated runtime and pumps input from the player loop.
  Name your own setup/teardown something other than `SetUp`/`TearDown` so they do not hide the
  fixture's.
- **A looping particle system with `cullingMode` Automatic never emits in a PlayMode test with no
  camera.** Give the test a camera that frames the system for as long as it must simulate.
- **A test that runs a real builder over committed assets rewrites the working tree, pass or
  fail.** Snapshot every folder the builder writes before the run and restore it afterwards.
- **Prove a validation tool passes known-good input before trusting it, and prove it still fails
  broken input before relaxing it.** A guard whose exit code can never be 0 guards nothing, and
  widening it until it goes green can admit the very defects it exists to catch. Both runs belong
  in the same change as the tool.
- **Never `hasattr`-guard a symbol from this repo in a Python tool.** A guard against a misspelt
  name is `False` forever, so the fallback *is* the behaviour and no import error is raised.
  Import it by name and let it fail loudly.
