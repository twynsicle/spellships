# Spellships — Claude Code project guide

Spellships is an early-stage **Unity 6 (6000.4.10f1)** MOBA-like game where players are ocean-going
ships: **HDRP** (with the built-in Water System), the new **Input System**, **Netcode for
GameObjects** for host/client play, and **Multiplayer Play Mode** for local multi-player testing.
Read [docs/overview.md](docs/overview.md) before touching gameplay; it indexes the scripts, configs,
prefabs and network wiring. The codebase is young, and much of the structure is meant to grow.

## Where code lives

| Path | Assembly | Purpose |
| --- | --- | --- |
| `Assets/Scripts/` | `Spellships` | Runtime gameplay code outside the two subtrees below, grouped by area (`Ship/`, `Combat/`, `Match/`, `Networking/`, `World/`, `UI/`, …). |
| `Assets/Scripts/Core/` | `Spellships.Core` | Pure, Netcode-free logic (math, timers, finders, projection, `Team`, `MatchPhase`/`MatchRules`). No scene or network dependencies, so it is unit-testable in isolation. |
| `Assets/Scripts/Editor/` | `Spellships.Editor` | Editor tooling and menu items under `Spellships/`; `Editor/World/` holds the bakes and scatters. |
| `Assets/Tests/EditMode/`, `PlayMode/` | `Spellships.*.Tests` | Pure-C# tests (`[Test]`); in-runtime tests (`[UnityTest]`). |
| `Assets/Scenes/` | — | `Bootstrap` → `Lobby` → `Game` → `Results` (the match loop), plus `Sandbox` and `HudSandbox` for look and HUD work. |
| `Assets/Configs/`, `Prefabs/`, `Generated/`, `Settings/`, `Art/` | — | ScriptableObject balance data; combatant, world and VFX prefabs; baked terrain and minimap assets; HDRP assets and the mood profile; models and textures. |
| `Tools/`, `docs/`, `.claude/skills/` | — | CLI helpers; design docs and trap logs; project skills. |

New gameplay code goes under `Assets/Scripts/` so it joins the `Spellships` assembly and is reachable
from the test assemblies. Root namespace is `Spellships`.

## Hard rules

These are the rules whose violation costs hours or someone else's work. They override convenience.

- **Never close, kill or restart the Unity Editor.** Not to free a `-batchmode` lock, not to clear a
  wedge. Ask the user and wait for a yes.
- **Never leave a scene or prefab stage dirty.** The next reload raises a modal dialog that blocks
  the Editor until a person answers it. Save inside the same command that dirtied the scene
  (`EditorSceneGuard.Run`).
- **Never hand-edit `.unity`/`.prefab` wiring or `.meta` GUIDs, and never rewrite a scene file that
  is open in the Editor.** Change them through the live Editor.
- **Never refresh or recompile while the Editor is in Play mode** (the domain reload breaks the
  live NGO session), and never wait on Unity without a cap. `Tools/editor.py` (below) does both
  checks; when one of its waits expires, report what it printed instead of waiting again.
- **Unity is a single-writer resource.** One agent drives the Editor at a time; parallel agents do
  file edits only.
- **Tests: the smallest run that proves the change, and the full suite once per batch.**
  - A data-only change (art, an asset's values, a config no test reads) runs that data's own
    rebuild or bake and no tests. Data a test reads counts as code.
  - A code change runs the fixtures of the code it touched, in one call:
    `python Tools/editor.py test <Fixture> …`. PlayMode: only fixtures covering the changed behaviour.
  - The full EditMode suite (`python Tools/editor.py test --all editmode`) runs once per batch,
    by the agent that integrates the batch, before its commit. A subagent never runs it and a
    brief never asks for it. When it fails, isolate the failing fixture before running it again.
- **Commit as you go at known-good checkpoints** (it compiles and the touched fixtures pass), on a
  `<type>/<slug>` branch; **never to `main`; push or open PRs only when asked.** Stage explicit
  paths: anything already modified in the working tree is the user's work in progress. Commit
  before editing any prefab that others nest. Subagents do not commit.
- **Code review is the user's step, run when the work is finished.** Never start a review or
  simplifier agent, or a review skill, on your own initiative.
- **Verification is a final check, never a probe.** Hand a stage of visual work to a reviewer only
  when you believe it is finished and ready for the user (`/visual-verification`).
- **No paid generation service without an explicit user request.** Unity AI asset generation
  (`Unity_AssetGeneration_*`) spends the user's credits.
- **Shell habits:** run from the repo root with relative paths; `Read`/`Glob`/`Grep` for
  inspection; no pipes into cmdlets.

## Driving the Editor

```bash
python Tools/editor.py status                        # idle? Edit mode? unsaved scene or prefab stage?
python Tools/editor.py refresh                       # import, recompile, wait; prints compile errors
python Tools/editor.py test <Fixture> [<Fixture>…]   # named fixtures in one call (refreshes first)
python Tools/editor.py test --all editmode           # the full suite
python Tools/editor.py menu "Spellships/…" --expect-log "<text>"   # or --expect-file <path>
python Tools/editor.py eval <file.cs>                # C# in the Editor (no usings; fully qualify)
python Tools/editor.py delete <Assets/…> [<Assets/…>…]   # each asset with its .meta
python Tools/editor.py set <asset> <field> <value>   # a serialized field, saved to disk
python Tools/compile-check.py                        # compile check that does not touch the Editor
```

Each is one call: it refuses in Play mode or over unsaved work, caps its wait and prints a few
lines. Use them instead of chaining `unity cmd` steps or Unity MCP calls. A menu item reports
success even when its method threw, so give `menu` something to check. The headless
`Tools/*.ps1` wrappers are for when the Editor is already closed. Everything else, including
which scene to work in and what the Unity MCP is still for, is in [docs/tooling.md](docs/tooling.md).

## Subagents

A subagent starts cold with a large fixed context, and its report lands in yours. Use one for
work that is independent of yours or would flood your context.

- **One agent per batch** unless the work truly runs in parallel. The agent that makes a change
  checks it; no separate trace, integrate and fix agents for one small batch.
- **Put the rules it needs in the brief**: shell habits, what it may edit, that it does not commit,
  whether it may use the Editor (one agent at a time). It already has this file.
- **Point at the part, not the file**: a skill, or a doc's heading or line range. Never "in full".
- **Name the checks it runs**: the fixtures of the code it touches.
- **Ask for a report you can act on**: what changed, what was run and its result, what failed or
  was not verified, what needs a decision. Logs, measurements and per-item notes go in
  `Tools/results/agent-reports/<name>.md`, which the report names.

## Conventions

- **Data-driven**: `ScriptableObject` configs and JSON/CSV balance files, not numbers buried in
  scenes or prefabs. Keep `MonoBehaviour`/`NetworkBehaviour` components small and single-purpose.
- **Validate required serialized references once, fail loud, then disable the component**
  (`RequireReference.Missing(this, config)` in `OnNetworkSpawn`/`Awake`). Never half-guard a field.
- **Non-trivial math goes in a pure `Spellships.Core` class with EditMode tests in the same change.**
  Trig, quaternions, clamps, projection, launch velocity, timing, thresholds: the component keeps
  only the Transform/IO/network glue. Design default, not a cleanup step (`ArcMath`, `AimResolver`,
  `KeelMath`, `CannonArcMath` with `CannonMount` as its actuator).
- **Server-authoritative netcode**; clients send requests, never facts
  ([docs/gotchas/netcode.md](docs/gotchas/netcode.md)).
- **Closing the loop is part of the task.** A component or serialized reference counts only once
  it is present on the *saved* prefab or scene, checked by loading the asset again.
- **Style**: `.editorconfig` (4-space indent, LF). Match surrounding code.
- **Comments are for a stranger a year from now.** State the constraint, the mechanism, and what
  breaks if violated; how the code came to be goes in the commit message. A comment never cites
  another file (the reference rots): if the rationale outgrows the code it is documentation in
  `docs/`, which points at the code. Comments sit on their own line above the code. Delete
  commented-out code and stale TODOs.
- **A look value a human judges by eye lives on the asset, never in a `const` or a calibration
  tool.** Seed from code only when the asset does not exist; carry the existing value through rebuilds.

## Read before you touch

The traps live in the files below, under headings by kind of work. Before starting, open the
matching file and read the sections that cover your task; most entries are pre-emptive and none
of them error. Where a skill is listed, it replaces reading the long doc beside it.

| Before… | Read |
| --- | --- |
| Gameplay scripts, configs, prefabs or network wiring | [docs/overview.md](docs/overview.md) |
| A tool that writes prefabs, scenes, materials or assets; generated or imported art | [docs/gotchas/editor-tooling.md](docs/gotchas/editor-tooling.md) |
| Runtime C#, UI Toolkit, tests, or config data | [docs/gotchas/unity-runtime.md](docs/gotchas/unity-runtime.md) |
| Sky, fog, water, lighting, materials, post, captures, judging a render | [docs/gotchas/rendering.md](docs/gotchas/rendering.md) |
| Netcode for GameObjects or any networked code | [docs/gotchas/netcode.md](docs/gotchas/netcode.md) |
| Choosing a scene to work in; running a bake or setup menu | [docs/tooling.md](docs/tooling.md#scenes-which-one-to-work-in) |
| Compiling, running tests, building a player | `/unity-validate`, `/unity-test`, `/unity-build` |
| Multi-pass visual work or work held to a reference | `/visual-iteration` |
| Verifying a finished stage of visual work | `/visual-verification` |
| A playtest or bug batch | `/fix-batch` |
| Working unattended through a queue | `/afk` |

**Write a lesson down in the session that learns it**, tersely, where the next agent will meet it:
a trap in the matching gotchas file (the trap and how to avoid it); a command sequence that
worked in `Tools/editor.py`, [docs/tooling.md](docs/tooling.md) or the skill for that work; a
correction from the user about how to work in this guide or the matching skill. Memory is for the
user's preferences and direction, not for how the project's tools behave. Confirm Unity 6, HDRP,
Input System and Netcode for GameObjects APIs via `context7` before relying on memory.

## Documentation and task tracking

- Design docs live in [docs/](docs/); [docs/overview.md](docs/overview.md) is the entry point. Keep
  docs and code in sync **both ways** in the same change; a disagreement is a bug to reconcile.
- **Docs are timeless.** A doc describes the current state of a system and the constraints on
  changing it. No review-pass narration, phase logs, dated handoffs or before/after comparisons:
  fold surviving rules and measurements into the living doc and delete the rest.
- **A review handoff says** what to review now, which questions the pass decides, what changed,
  what is unresolved, and whether it is an intermediate pass or an end-state candidate.
- **The project has no issue tracker.** Open work is the *Not done yet* list in
  [docs/overview.md](docs/overview.md#not-done-yet-needs-a-human--future-work); keep it current
  and never leave a TODO comment in its place.
- **Something you find while you are already in the code is yours to fix**: a commit on the branch
  you are on, with the reason in its message. Add it to *Not done yet* instead only when you cannot
  do it now, and say which reason applies: the decision is the user's, it wants its own review, the
  branch has no business touching it, it would bury the change under review, or it needs an Editor
  or playtest you do not have. Say in your reply that you deferred it and why, and carry the
  measurements into the entry.
- Housekeeping (agent config, docs, tooling, small cleanups) goes straight to a `<type>/<slug>`
  branch.

## What needs a human

Agents are strong on C#, UXML/USS, editor tooling, tests and data. They are not a substitute for
human judgement on game-feel, animation, VFX, lighting, layout, audio and "is it fun". Flag those,
and steering/collision/feel questions, for the user rather than claiming them done.
