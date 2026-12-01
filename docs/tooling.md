# Driving Unity and the MCP servers

How to compile, test, build and run editor commands without wedging the Editor. The hard rules
are in [CLAUDE.md](../CLAUDE.md); the traps that bite editor tools are in
[gotchas/editor-tooling.md](gotchas/editor-tooling.md). **For an Editor action, the first section
is all you need.** The rest is reference: open the heading you need.

## One call per Editor action

`Tools/editor.py` wraps each thing an agent does to the open Editor in one shell call that
answers in a few lines. Run it from the repo root.

| Call | What it does |
| --- | --- |
| `python Tools/editor.py status` | Idle or busy, Edit or Play mode, any unsaved scene or open prefab stage |
| `python Tools/editor.py refresh` | Imports changed, new and deleted assets, recompiles, waits out the domain reload, prints compile errors |
| `python Tools/editor.py test FixtureA FixtureB` | Refreshes, then runs each named fixture class; one line per fixture and one per failing test. Add `--playmode` for PlayMode fixtures |
| `python Tools/editor.py test --all editmode` | Refreshes, runs the whole mode through the results-file menu item, prints the count, the failures and the duration (`--all playmode` likewise) |
| `python Tools/editor.py menu "Spellships/…" --expect-log "<text>"` | Invokes the item, waits for the Editor to go idle, reports console errors raised since the call, and fails unless a console line contains the text (`--expect-file <path>`: unless the file was written by this run; `--cap <s>`: wait longer than 120 s, the menu call itself included) |
| `python Tools/editor.py eval <file.cs>` | Runs a C# file in the Editor and prints what it returns |
| `python Tools/editor.py delete <Assets/…> …` | Deletes each asset with its `.meta` through the AssetDatabase and confirms on disk |
| `python Tools/editor.py set <asset> <field> <value>` | Sets a serialized field (`--component <Type>` for a scene object), saves, and prints the line now on disk |

Exit codes: 0 done; 1 the action failed; 2 bad usage; 3 refused, nothing was run; 4 a wait expired.

What the script takes care of, so a caller does not:

- **It refuses in Play mode, over an unsaved scene and over an open prefab stage**, and says
  which. Those are the states in which a recompile disturbs a play session or a reload raises a
  modal dialog. Ask the user rather than working round a refusal.
- **Every wait is capped.** On expiry it lists the Editor's windows
  (`Tools/unity-modal-check.ps1`) and exits 4. Report that output; do not wait again.
- **`test` refreshes first**, because a run straight after an edit otherwise uses the old
  assemblies and reports the previous result. `--no-refresh` skips it when nothing was edited.
- **A fixture name that matches no test is a failure**, not a pass.
- **`menu` checks more than the return value**, which says only that the item was invoked.
- **An `eval` that overruns the Editor's five-second main-thread budget** is reported as a
  timeout that usually still completed: check what the code writes before running it again.
- **It targets this project's Editor only.** With a second project open in another Editor, the
  call still lands here (`UNITY_PROJECT_PATH` is set to the repo root for every CLI call).

For `eval`: the code has no `using` directives, so fully qualify (`UnityEngine.GameObject`);
`return` a string to see a result; a long job returns at once and finishes on
`EditorApplication.update`, writing a file to poll (`EditorApplication.delayCall` does not fire
from an eval).

"No reachable Editor" means no Editor with the `com.unity.pipeline` package has this project
open: the Editor is closed, still starting, or has not resolved the package yet (it resolves
when its window next has focus). An Editor that was already open when the package was added to
`Packages/manifest.json` can instead answer "compiling or reloading" on every call, which the
helper prints as `busy`: if `Packages/packages-lock.json` does not list `com.unity.pipeline`,
that is the cause, and the fix is the same.

## Tests

Which tests a change needs, and who runs the full suite, is a hard rule in
[CLAUDE.md](../CLAUDE.md). Around it:

- **The inner loop for asset and visual work is direct inspection plus a compile check**: rebuild
  the affected asset, inspect it, and capture only the views that decide the current issue.
- **One runner timeout, unexplained stall or stale result ends retrying for that phase.** Record
  the finding and continue with direct evidence.
- New tests go under `Assets/Tests/EditMode` or `Assets/Tests/PlayMode` so they join the existing
  test assemblies. CI (`.github/workflows/tests.yml`) runs both modes on every push and PR.

## Raw `unity cmd`

`Tools/editor.py` is built on the `unity` CLI, which talks to the Editor through the project's
`com.unity.pipeline` package. Use the CLI directly for anything the script has no action for.
Set `UNITY_PROJECT_PATH` to the repo root (or pass `--project-path`) when more than one Editor
is open.

```bash
unity status                         # every connected Editor: port, project, version, state
unity cmd --query <term>             # search the command list; --detail full prints parameters
unity cmd <group> <name> --param value --result-only   # the command's own JSON, without the envelope
unity recompile --timeout 150 --json # refresh assets, recompile, wait, list compile errors
unity cmd <group> <name> --detach    # returns a job id at once; `unity job wait <id> --timeout <s>` blocks for it
unity cmd console status --result-only                # compile-failure flag, counts and a cursor
unity cmd console get --since <cursor> --result-only  # entries logged after that cursor (100 unless --tail)
```

Commands are grouped (`editor status`, `script eval`, `test run`, `asset delete`, `component
set_field`, `editor invoke_menu`) and their parameters are kebab-case; an unknown parameter is
refused. `unity cmd <group>` lists a group's commands with their parameters.

- **Write C# to a file and use `script eval --file`.** Inline `--code` goes through shell quoting
  and backslashes do not survive it. Prefer `(char)92` and forward slashes over escaping. The
  result is the value the code returned; a failed eval comes back as an error envelope.
- **`test run --filter` is one case-insensitive substring.** A `|` between names matches nothing,
  a filter that matches nothing is an error, and `test list` takes no filter. Without
  `--async-tests true` an EditMode run blocks and returns the per-test results; a PlayMode run
  must be async, because entering Play mode cuts the connection, and its result arrives in
  `Temp/pipeline_test_status.json` and from `unity cmd test status --detail failures`.
- **`component set_field` changes the object in memory only.** The file changes on the next save
  (`AssetDatabase.SaveAssets()`, or a scene save for a scene object).
- **`save_path` on `capture_*` resolves against the authoring root, not the repo root.**
  `Captures/foo.png` lands in `Assets/Captures/`, where Unity imports it. Pass an absolute path.
- **A "Pipeline package is too old" refusal** means the CLI was updated past the project's
  `com.unity.pipeline`. `unity pipeline upgrade --no-skill` bumps the manifest; an unfocused
  Editor does not resolve it by itself, so follow with `unity cmd package resolve`, wait out the
  reload, and commit `manifest.json` with `packages-lock.json`. Updating the CLI itself
  (`unity self-update`) is the user's decision.

## Without the Editor connection

**To compile-check with the Editor open but unreachable, or without touching it**, use
`Tools/compile-check.py`. It feeds Unity's generated `.csproj` files to the Roslyn compiler Unity
ships and produces the same diagnostics:

```bash
python Tools/compile-check.py                    # every Spellships assembly
python Tools/compile-check.py Spellships.Editor --add Assets/Scripts/Editor/New.cs
python Tools/compile-check.py --overlay <dir> --without <list.txt>   # a change not made yet
```

Saving a script under `Assets/` recompiles the Editor, which must not happen while someone is
in Play mode. To check a change before it can be made, stage it in a directory that mirrors the
project and pass that as `--overlay`: `<dir>/Assets/Foo.cs` is compiled in place of
`Assets/Foo.cs`. `--without` names a text file of project paths, one per line, compiled as
though deleted. Copy the staged files in and delete the listed ones once Play stops.

A brand-new source file is in no `.csproj` until Unity next refreshes: pass it with `--add`
(which requires naming the assembly, or `ASSEMBLY=PATH`). Sibling assemblies are compiled from
source, dependencies first, so an edit that adds a symbol to `Spellships.Core` and uses it from
`Spellships` checks correctly; an assembly outside the run still resolves from
`Library/ScriptAssemblies` and needs that to be current. Two blind spots: it defines
`UNITY_EDITOR` like the in-editor compile, so it cannot catch editor-only APIs in runtime
assemblies, and it resolves every reference from the generated project, so it passes when an
`.asmdef` is missing a reference the Editor's own compile needs
([gotchas/unity-runtime.md](gotchas/unity-runtime.md)).

**To run pure-logic EditMode fixtures in the same situation**, `Tools/run-core-tests.py` takes
named fixtures and runs them under the mono Unity ships:

```bash
python Tools/run-core-tests.py ArcMathTests SeatPlannerTests
python Tools/run-core-tests.py NewThingTests --add Assets/Scripts/Core/NewThing.cs \
    --add Assets/Tests/EditMode/NewThingTests.cs
```

It compiles the test sources the Editor last listed in `Spellships.EditMode.Tests.csproj` against
the assemblies in `Library/ScriptAssemblies`; a listed source no longer on disk is skipped. When
those assemblies are behind the working tree, every Core file edited or added since the Editor
last compiled must be passed with `--add`, or the fixtures run against the old code; so must
every test file the Editor has not listed yet.

An added Core file compiles into the test assembly beside the stale `Spellships.Core.dll`, so a
type it declares exists twice. A listed test that hands a value of that type from another
assembly to the added code fails with `cannot convert from '<type> [...Spellships.Core.dll]'` and
takes the whole run down. That is this runner's limit, not a fault in the change; it goes away
once the Editor has compiled the change.

It refuses to run the whole suite, skips `[TestCase]` methods, and cannot touch the Editor API,
GameObjects, `[UnityTest]` coroutines or anything that calls into Unity's native runtime
(`Quaternion.Euler` is native; `Vector3` arithmetic is managed and works). Prefer
`Tools/editor.py test` whenever the Editor answers.

## With the Editor closed

The PowerShell helpers need an exclusive project lock, so they run only when the Editor is
already closed. Never close it to use them.

```powershell
Tools/run-tests.ps1 -Platform EditMode    # or PlayMode, or All
Tools/compile.ps1                         # force a compile, capture errors
Tools/build.ps1                           # headless StandaloneWindows64 build -> Build/

# One exact method, one fixture, one assembly
Tools/run-tests.ps1 -Platform EditMode -TestFilter '^Spellships\.Tests\.EditMode\.ArcMathTests\.LaunchVelocity_LaunchesUpward$'
Tools/run-tests.ps1 -Platform EditMode -TestFilter '\.ArcMathTests\.'
Tools/run-tests.ps1 -Platform EditMode -AssemblyNames 'Spellships.EditMode.Tests'
```

`-TestFilter` takes a Unity Test Framework name pattern; escape and anchor the NUnit full name to
select exactly one case. `-AssemblyNames` takes assembly names without `.dll`. Both together
intersect. A filtered run fails if it selects zero tests. Results and logs go to `Tools/results/`
(gitignored): NUnit XML in `<Platform>.xml`, the underlying error in `<Platform>.log`. Pass
`-UnityPath` or set `$env:UNITY_PATH` when Unity is not at the default Hub location.

**A headless run rewrites `ProjectSettings/ProjectSettings.asset`**: a package re-evaluates a
scripting define on launch and drops `SENTIS_ANALYTICS_ENABLED` from the Standalone symbols. It
is unrelated to any change. `git restore ProjectSettings/ProjectSettings.asset` before staging.

## A player build from the open Editor

`Spellships/Build Player` makes a development build of the enabled scenes to
`Build/Spellships.exe` from the open Editor (it shares `BuildScript` with `Tools/build.ps1` but
never exits the Editor). The Editor is frozen while it builds, for minutes, and Unity's own
build progress dialog is up meanwhile; pass a long cap so the call waits it out:

```bash
python Tools/editor.py menu "Spellships/Build Player" --cap 1500 --expect-log "BuildScript: build succeeded"
```

## Scenes, dialogs and what blocks the Editor

A modal dialog blocks Unity's main thread, so every command hangs until a person answers it, and
the Editor is usually minimised where nobody sees it. `Tools/editor.py` refuses to start over the
states that raise one; a tool or eval that changes a scene has to leave it clean itself.

- **Any command that creates, moves or destroys a scene object dirties the scene**: a temporary
  capture camera, wiring a Volume, nudging the Main Camera. `DestroyImmediate` on the temporary
  object does not clear the flag. The dialog then appears at some later, unrelated reload.
- **Save inside the same command that dirtied the scene**, not in a follow-up call. Project menu
  items go through `EditorSceneGuard.Run` or `EditorSceneGuard.SaveDirtyScenes`
  ([Assets/Scripts/Editor/EditorSceneGuard.cs](../Assets/Scripts/Editor/EditorSceneGuard.cs));
  route new scene-touching tools through it.
- **A tool whose scene changes are all disposable reloads instead of saving.**
  `EditorSceneManager.OpenScene(path, Single)` discards unsaved changes without prompting, where
  saving re-serialises the whole scene with fresh local fileIDs. Such a tool must refuse to start
  over a dirty scene or prefab stage (`EditorSceneGuard.NothingUnsavedIsOpen`), since the reload
  would discard someone else's work.
- **A dirty prefab stage raises its own dialog**, and the user may have opened a prefab while you
  were working. A domain reload with a stage open is also the likeliest way a prefab loses
  hand-placed content on disk.
- **Never change the YAML of a scene that is open in the Editor** with an external process, even
  one serialized field: Unity raises "scene changed on disk — reload?" and a person has to pick
  the copy that wins. Make the change in the Editor, mark the scene dirty and save it in the same
  command. `AssetDatabase.ImportAsset(scenePath, ForceUpdate)` on an open scene raises the same
  dialog.
- **A hung call with Unity still responding is a modal or Unity merely busy.** A test run blocks
  commands in the same way and clears by itself. Run `Tools/unity-modal-check.ps1` (exit 2 means a
  dialog is up, and it names it), then tell the user which dialog is open. Never restart anything
  to clear it.

For a wait `Tools/editor.py` does not cover, trigger the work, then poll its result file from the
shell with a capped loop. An expired cap is a finding to report, never a reason to wait again.

## Scenes: which one to work in

| Scene | Purpose | Multiplayer / Bootstrap machinery |
| --- | --- | --- |
| `Bootstrap.unity` | Entry point; boots NGO and loads the rest. | Yes |
| `Lobby` / `Game` / `Results` | The real match loop (host/client, NGO spawns, HUD). | Yes |
| `Sandbox.unity` | A single-scene world for iterating on **look-and-feel**. | No |
| `HudSandbox.unity` | A plain scene for iterating on the **HUD and on-screen controls**: a ship plus the HUD, filled with dummy data by `HudPreviewPopulator` (`[ExecuteAlways]`), so it renders in the Game view at edit time. | No |

- **Look-and-feel work (sky, fog, terrain colour, props, water, lighting, post) happens in
  `Sandbox`, not `Game`.** It opens and renders directly with no Bootstrap → NGO → in-scene-spawn
  machinery, so the active scene stays put, cameras exist at edit time and captures are truthful.
- **HUD work happens in `HudSandbox`**, and is verified with a real Game view screenshot
  ([gotchas/rendering.md](gotchas/rendering.md)).
- **Sandbox drifts from `Game`.** They share the data-driven bakes but are separate scene assets.
  After changing a world bake or the mood, re-run the bakes in both scenes (below), and set
  per-scene state (the sun, `WorldWater` properties) in both.

## Editing rules for agents

- **Safe to edit directly**: C# scripts, UXML/USS, `.asmdef` files, and ScriptableObject `.asset`
  YAML.
- **Do not hand-edit** scene (`.unity`) or prefab (`.prefab`) wiring or `.meta` GUIDs: the YAML is
  GUID-linked and easy to corrupt. Change them through the live Editor, or describe the change
  and leave it for the user.
- After creating a `.cs` or `.asmdef` file, run `python Tools/editor.py refresh` and confirm its
  `.meta` exists before committing.
- The player starts at `Assets/Scenes/Bootstrap.unity`, which hosts and loads `Lobby`.

## Reference: the menu items

Invoke these with `python Tools/editor.py menu`, passing a console line or a written file to
check. Each is described in [overview.md](overview.md) beside the script that implements it.

| Menu item | What it does | What to read |
| --- | --- | --- |
| `Spellships/Bake Terrain From MapLayout` | Bakes the relief mesh, shore albedo and water from `MapLayout` into shared assets under `Assets/Generated/` and the open scene | console, `git diff --stat` |
| `Spellships/Scatter Decoration` | Seeded scatter of the snow props under `WorldDecor` in the open scene | console, the scene |
| `Spellships/Scatter Shore Mist` | Scatters the `LocalVolumetricFog` banks under `ShoreMist` in the open scene | console, the scene |
| `Spellships/Bake Minimap` | Bakes the top-down terrain image and assigns it to `HudController` | the PNG it writes |
| `Spellships/Setup/Build World`, `Build Match`, `Build Session` | Create the world, match and session data and wiring; re-runnable | console, `git status` |
| `Spellships/Setup/Apply Quaternius Art` | Swaps the combatant prefabs' visuals for the Quaternius models and re-stamps team tints | the prefabs |
| `Spellships/Setup/Build Impact VFX`, `Build Death VFX` | Build the particle materials and VFX prefabs from code, in place | the prefabs and materials |
| `Spellships/Build Player` | A development build to `Build/` from the open Editor ([above](#a-player-build-from-the-open-editor)) | console line `BuildScript: build succeeded` |
| `Spellships/Run EditMode Tests (write results file)`, `Run PlayMode Tests (write results file)` | Run a whole test mode and write `started`, then `passed=… failed=… skipped=…`, a `FAIL:` line per failure, the duration and the ten slowest tests. `Tools/editor.py test --all` drives these | `Tools/results/editmode-editor.txt`, `playmode-editor.txt` |

The bakes and scatters act on the **open scene**: run them once with `Sandbox` open and once
with `Game` open.

## MCP servers

`.mcp.json` at the repo root declares the project's MCP servers and `.claude/settings.json`
enables them via `enabledMcpjsonServers`. The Editor is driven from the shell
(`Tools/editor.py`), so the MCP server is kept for what the CLI does not do.

- **`unity-mcp`** is the Unity AI Assistant relay (`%USERPROFILE%\.unity\relay\relay_win.exe`,
  installed when the AI Assistant package's MCP is enabled). Use it for **asset generation**
  (`Unity_AssetGeneration_*`) and **Scene view or camera captures**. Do not use it to refresh,
  compile, run tests or invoke menu items: those go through `Tools/editor.py`, which checks Play
  mode and unsaved work first and caps its waits.
  - *"Connection revoked"*: Project Settings → AI → Unity MCP. The `claude-code` client must be
    approved under Other Connections, and only one client slot exists. The user closes other
    Claude Code windows, revokes stale entries, restarts the bridge and approves the new
    connection. It is a blocker to report, not to work around.
  - `Unity_RunCommand` notes: `System.Reflection` is blocked; set private `[SerializeField]`
    fields through `SerializedObject`; the wrapper hoists names into a `Unity.*` namespace, so
    fully qualify (`UnityEditor.Compilation.CompilationPipeline`); `ExecutionResult.Log` wraps
    each `{N}` argument in literal brackets; `EditorApplication.delayCall` scheduled from a
    command never fires.
  - `Unity_Camera_Capture` with a camera id fails in Play mode; the no-argument call captures
    the Scene view and works. Capture twice after moving the camera: the first frame carries the
    move's motion blur.
- **`context7`** fetches current library and API docs (`npx @upstash/context7-mcp@latest`, so
  Node.js must be on PATH). Confirm Unity 6, HDRP, Input System and Netcode for GameObjects APIs
  with it before relying on memory.

Asset generation spends the user's Unity AI credits: see the hard rule in
[CLAUDE.md](../CLAUDE.md). Its pipeline notes are in
[gotchas/editor-tooling.md](gotchas/editor-tooling.md#generated-and-imported-art).
