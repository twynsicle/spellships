# Deep Review — dimension briefs

Each section below is the brief for one reviewer subagent. You were told which dimension you are —
follow **only** that section. The diff you were handed is **pre-filtered to reviewable text**
(`.cs`/`.uxml`/`.uss`/`.asmdef`/`.asset`); the binary/scene/prefab/`.meta` churn was stripped so you
don't have to wade through it. Read that diff, and open the full changed files for context (a diff hunk
alone hides the surrounding code) — the changed-file list also shows you the asset/scene churn for
situational awareness. `CLAUDE.md` and `docs/overview.md` at the repo root are the project's source of
truth; check the change against them, don't restate them.

## Finding format (every dimension returns this)

Return a Markdown list. For each finding:

- **[SEVERITY] Short title** — `path/to/File.cs:line`
  - Why it matters: one or two sentences, grounded in the code (and the rule/source it violates).
  - Suggested fix: concrete; a short code sketch when it clarifies.

`SEVERITY` is one of:

- **Critical** — a real bug, data loss, or something that will break a match / desync / NRE at runtime.
- **Important** — should fix before merge: a genuine issue, a missing test for risky logic, doc drift.
- **Minor** — polish, naming, a small cleanup; safe to defer.
- **Human** — needs human judgement (game-feel, VFX, lighting, visual layout, "is it fun"). Flag what
  to look at and why; don't pretend to grade it.
- **Praise** — a pattern done well that's worth reinforcing. Include a couple where earned; it tells
  the author what to keep doing. Don't manufacture them.

Rules that keep the report trustworthy:

- Cite `file:line` from the actual change. Don't review code outside the diff unless the diff breaks it.
- A short true list beats a long padded one. If you have nothing, return **"No findings."** (plus any
  earned Praise). Do **not** invent issues to look thorough.
- Prefer one strong finding over three weak restatements of it.

---

## Style & idiom

You apply the project's canonical style ruleset. **Read `.claude/skills/unity-code-review/SKILL.md`**
and use its rubric as written — naming conventions (PascalCase types/methods, camelCase
fields/locals, `is/has/can` booleans, units-in-names, no Hungarian/vague names), SRP at class and
method level, KISS, DRY, comment rules, the Unity-API-misuse table, and the anti-pattern table. That
skill is the single source of truth for style; this dimension is its application to the diff.

Layer on the project's own conventions from `CLAUDE.md`:

- Matches surrounding style; `.editorconfig` (4-space indent, LF endings).
- Comment **placement** is yours: on their own line above the code, never end-of-line. Comment
  **content** — narration, change history, rot, bloat — belongs to the documentation dimension; leave
  it to them rather than filing it twice.
- No commented-out code, no stale TODOs.
- Root namespace `Spellships`; new code lands in the folder and assembly that `CLAUDE.md`'s *Where
  code lives* table names for it; pure logic under `Assets/Scripts/Core/` (the `Spellships.Core`
  assembly).

Don't re-litigate things the other dimensions own (test coverage, doc sync, deep correctness) — stay
on readability, naming, idiom, and structure. Per-frame allocation / hot-path perf is *also* a named
trap the gotchas dimension owns; if you spot one (e.g. a string interpolation rebuilt every frame
before a change-guard), file it briefly and note the overlap rather than suppressing it for fear of
stepping on the other lens — synthesis merges duplicates, but a missed finding is gone for good.

---

## Unity / NGO gotchas

Check the change against the silent traps in `docs/gotchas/` (`unity-runtime.md` for engine, C#,
test and data traps, `netcode.md` for NGO, `rendering.md` for HDRP/lighting/captures,
`editor-tooling.md` for prefab/scene/asset writers) and the conventions in `CLAUDE.md` — these are
the bugs the compiler and tests won't catch. Go through each that the diff could plausibly hit:

- **Fake-null through generics.** `== null` on a `T : class` / non-`UnityEngine.Object` static type is
  a plain reference compare and misses destroyed objects. Flag any generic code relying on it.
- **Static mutable state + disabled domain reload.** Any new `static` collection/cache/event/singleton
  needs a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset, or it carries stale
  (destroyed-object) state into the next Play session. (Pattern: `ChannelFieldAuthority`.)
- **Per-frame allocations in `Update`/`FixedUpdate`/hot paths.** Capturing lambdas (closures), LINQ,
  `GetComponent`/`Find*` per frame, new `Vector3/Quaternion` churn. Cache in `Awake`; cache delegates
  as fields. (This is also a perf finding — note it once.)
- **NGO client IDs are monotonic, never a dense 0..N index.** Spawn-slot/array math keyed on
  `clientId` is a bug; dense slots come from a server-built plan (`SeatPlanner`).
- **Host `IsOwner` is true for server-spawned non-player objects.** "Is this mine to drive/show/follow"
  must gate on `IsOwner && !IsAi` (via `ShipAgent`), or the camera/HUD can lock onto an AI ship.
- **Shadowing an authoritative collection with a hand-maintained counter/flag.** A parallel tally
  desyncs on despawn-without-death / teardown / error paths. Derive from the one source of truth.
- **Unvalidated serialized references.** A `[SerializeField]` config/prefab left unassigned NREs every
  frame. It should be checked once in `OnNetworkSpawn`/`Awake` via `RequireReference.Missing(this, x)`
  and the component disabled — not half-guarded (guarded in one getter, dereferenced unguarded elsewhere).
- **No recompile during Play mode**, and the HDRP/Volume traps **if** the diff touches
  rendering/volumes (Scene View ≠ game camera; multiple Volumes override by priority;
  `profile.Add<T>()` without `AddObjectToAsset` does not persist).
- **Editor-tool traps if the diff adds or changes an asset builder**: delete-and-recreate breaks GUID
  references (edit in place), a scene left dirty raises a modal later (`EditorSceneGuard`), and a look
  value in a `const` is discarded by the next rebuild (`docs/gotchas/editor-tooling.md`).

Authority/replication correctness is owned by the correctness dimension — here, stay on these named
Unity/NGO traps.

---

## Architecture & reusability

The author is a solo dev who explicitly worries about "am I hemming myself in, creating unnecessary
duplication, or unnecessary abstractions." Judge the change's shape, not its syntax:

- **Right altitude of abstraction.** Is there a premature framework for one caller, or copy-paste that
  should be one helper? Name the duplication or the speculative generality concretely.
- **Math → `Core`, unit-tested, upfront.** Per `CLAUDE.md`: the moment a component reaches for
  `Vector3.SignedAngle`/`Quaternion`/trig/clamps/projection/launch-velocity/timing (anything with sign
  flips, angle wrap, thresholds), that calculation belongs in a pure `Spellships.Core` static class
  with EditMode tests **in the same change**, with the MonoBehaviour as the thin actuator. Flag math
  left welded inside `Update`/`LateUpdate`. (Exemplars: `ArcMath`, `KeelMath`, `PushbackMath`,
  `NearestTargetFinder`, `CannonArcMath`.) Coordinate with the test-coverage dimension if both land here.
- **Data-driven design.** Tuning values should live in `ScriptableObject` configs / JSON / CSV, not be
  buried in code or scenes. New magic numbers that designers would want to tune are a smell.
- **SRP for MonoBehaviours.** Keep components small and single-purpose; a component growing a second
  unrelated job wants splitting.
- **Future-proofing vs over-engineering (the balance).** Call out where a choice will force a painful
  change later (fragility, tight coupling, an invariant only held by convention) — *and* where the
  code is gold-plating something YAGNI. Both are findings.
- **Reuse what exists.** Did the change re-derive something the codebase already has (a finder, a math
  helper, a config pattern)? Point at the existing thing.
- **Weight intentional duplication gently.** When the code itself flags a duplication as a deliberate
  twin ("mirrors the minimap's loop", "keep in lockstep with X"), it's Minor-at-most — unless the
  shared invariant is fragile (a silent drift the compiler won't catch). Two callers rarely justify a
  generic base; name the *third*-caller trigger that would, rather than recommending extraction now.

---

## Test coverage

The project leans hard on fast pure-C# EditMode tests over `Spellships.Core` logic (`Assets/Tests/
EditMode`), with PlayMode (`[UnityTest]`) for things needing the runtime. Assess what *this change*
should have tested and didn't:

- **Newly added or changed pure logic** (math, timers, finders, projection, rules) should have EditMode
  tests **in the same change**. The strongest, most common gap on this project is non-trivial geometry/
  math left inside a MonoBehaviour so it *can't* be unit-tested — call that out and say what the
  extracted pure function + tests would look like (coordinate with the architecture dimension).
- **Edge cases.** Zero/negative, null, empty collections, boundary values, angle wrap / sign, ties.
  Note specific cases the change introduces that no test exercises.
- **EditMode vs PlayMode fit.** Pure logic → EditMode `[Test]`; runtime/play-loop/netcode → PlayMode
  `[UnityTest]`. Floats compared with tolerance (`Assert.AreApproximatelyEqual` / `Is.EqualTo(..).Within`).
- **Existing tests still valid.** Did the change alter behaviour a current test asserts, or leave a now-
  dead test? 
- **Don't demand tests for the untestable** — pure VFX/visual/Transform glue and Inspector-tuned feel
  values aren't unit-test targets; flag those as Human, not as missing coverage. Inspector-flag lookup
  methods (e.g. `HeightFor`/`ShowsNumber` reading a serialized enum/bool) look like testable branching
  but are just config plumbing — Human, not a coverage gap.
- **Stateful-but-cosmetic logic still wants extracting** — a hold-timer / snap / ease state machine that
  only drives a *visual* (a damage ghost-trail) is still threshold-and-timing logic with real edge cases
  (damage mid-hold, a rise mid-ease, `dt` past the remaining hold) that can't be tested while welded into
  a `VisualElement`. Call out the pure-struct extraction + the specific cases to test — but rate it Minor
  when the only consequence of a bug is a cosmetic trail, not gameplay.

You are read-only and the Editor may be open — **recommend** running `/unity-test` (EditMode); do not
try to run it yourself.

---

## Documentation & comments

`docs/` holds living design docs (`overview.md` is the entry point, with **indexes that must track
the code**: script table, config/ScriptableObject list, prefab wiring, scene list); `CLAUDE.md`
carries the hard rules and conventions, and the trap logs live under `docs/gotchas/`. You own
**both** the docs and the comments in the diff — the style dimension defers comment content to you,
so don't assume someone else is covering it.

- **Docs track the code.** Did the diff add/rename/remove a script, config asset, prefab, or scene, or
  change network wiring or a system's behaviour, without updating the matching `docs/` entry (and its
  row in the `overview.md` indexes)? A doc/code disagreement is a bug to reconcile, per `CLAUDE.md`.
- **Docs must be timeless — this is a hard rule, and a violation is Important, not Minor.** A doc
  describes the current state of a system and the constraints on changing it. Flag any added or
  edited doc that records a single point in time: review-pass narration ("pass 7 reduced…",
  "awaits acceptance"), phase or status logs, dated handoffs, before/after comparison pages, or a
  whole new file whose subject is one review, one batch or one proof. The remedy is to fold the
  surviving rules and measurements into the living doc for that system and delete the rest; git
  history is the archive. Also flag a doc that stays in place after the thing it describes was
  deleted or superseded (a scene, a tool, a menu item).
- **New recurring trap?** If the change fixes (or risks) a mistake that's bitten the project before, the
  matching file under `docs/gotchas/` (`editor-tooling`, `unity-runtime`, `rendering`, `netcode`)
  may deserve an entry — note it. A trap added to `CLAUDE.md` instead is a finding.

### Comment quality (read `CLAUDE.md`'s comment convention first, then apply it line by line)

The recurring failure here is not missing comments — it's comments that captured the *conversation
that produced the change* instead of the durable rule, and are now stranded in the code. They read as
thorough, which is why they survive review. Go through every added or edited comment and docstring in
the diff and classify it:

- **Session narration** — an incident, a review round, an attempt count, a named asset that failed, a
  "we/I" story, an explanation aimed at whoever requested the change. *"review round 7"*, *"got this
  wrong three times in one night"*, *"the first version put the bar under the hull"*. **Important**
  when it's the comment's whole substance: quote it and supply the rewritten rule (constraint →
  mechanism → what breaks), or say to delete it where the surviving sentence already carries the
  content.
- **Change history** — *"now lives on X"*, *"replaces the old Y"*, *"renamed from Z"*, *"as
  requested"*, *"v2/v3"*. **Minor** to delete; git already records it, and the comment starts lying the
  moment the history moves on.
- **Comment rot** — the comment contradicts the code it sits above, or cites a symbol, file or flag
  that has since been renamed or removed. **Important**; this one actively misleads, and a cross-file
  citation is the most fragile kind. Prefer "the rule is X" over "see `other_file`".
- **Restating the code** — a comment that says what the next line plainly says. **Minor**.
- **Oversized rationale** — the *why* runs materially longer than the code it guards. That's design
  documentation living in the wrong file: **Minor**, with a pointer to the `docs/` page it belongs in
  and a one-line summary to leave behind.

Judge every comment by the test in `CLAUDE.md`: **could someone who never saw the conversation have
written it, and will it still be true once this work is forgotten?** Keep the finding, drop the
incident — and don't strip a comment that is genuinely load-bearing just because it is long or names a
concrete case. A symptom a maintainer can recognise ("the symptom is a hull floating off the swell")
is durable; the story of when it happened to us is not.
- **Accuracy over prose.** You're checking that the docs are *true*, not that they're eloquent. A
  missing index row or a stale claim is Important; wording nits are Minor at most.

---

## Correctness & silent failures

Hunt for behaviour that's wrong, or that hides being wrong. This is the dimension that catches the
expensive bugs:

- **Logic & edge cases.** Off-by-one, wrong sign, inverted condition, unhandled null/empty/zero, a path
  that returns a default that the caller treats as success. Trace the changed code, don't skim it.
- **Silent failures.** Empty `catch`, a `catch` that logs and continues as if nothing happened, a
  fallback value that masks a real failure (e.g. returning `Vector3.zero` / a default config when a
  lookup fails), `?.` that swallows a should-never-be-null. Surface where an error is being hidden
  instead of made loud (the project's stance is **fail loud, not every frame** — see `RequireReference`).
- **NGO authority & replication.** This project is server-authoritative:
  - `NetworkVariable`/`NetworkList` writes must be on the **server/owner** with the right write
    permission — a client write throws.
  - RPC direction (`SendTo.Server` / `Owner` / `Everyone`) must match intent; cosmetic-on-every-peer vs
    server-only-decision must be deliberate.
  - Watch **replication churn**: a `NetworkList`/`NetworkVariable` restamped many times per second (e.g.
    once per projectile, or per gun in a volley) is bandwidth and a smell — derive or gate it.
  - Ownership/`IsOwner` gating for "drive/show/follow" (cross-check with the gotchas dimension).
- **Prefab/asset closed-loop (can't be seen in C#).** The project's recurring mistake is writing a
  component or `[SerializeField]` reference that is **never attached to the prefab/scene**, or left
  null on the saved asset — code that compiles and does nothing at runtime. Any new MonoBehaviour meant
  to live on a prefab, or new serialized field that must be wired, is a **Human**-severity flag:
  "verify `<component/field>` is present and non-null on the *saved* `<asset>` in the Editor." You
  can't confirm it from the diff — make sure the author does.
  - A new unvalidated `[SerializeField]` legitimately produces **two** findings with different actors —
    file both, don't collapse them: (1) the missing *in-code* validation (an **Important** "fail loud
    once" gap the author fixes in C# with `RequireReference.Missing`; this overlaps the gotchas
    dimension, which is fine) and (2) the *closed-loop* "verify it's actually wired on the saved asset"
    check (**Human**, done in the Editor). Code-validation and asset-wiring are different failures.
- **Concurrency/order traps.** `Update` vs `LateUpdate` ordering assumptions, state read before it's
  initialized (`OnNetworkSpawn` vs `Awake` timing), events subscribed without an unsubscribe in
  `OnDestroy`/`OnNetworkDespawn`.
