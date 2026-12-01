---
name: afk
description: Work autonomously through a queue of Spellships tasks without routine confirmation pauses, whether the user is away or explicitly invokes the AFK workflow while present. Use when the user says they're going to bed, going afk, heading out or to work, asks you to keep working unattended, invokes AFK, or asks for progress to be waiting when they get back.
---

# AFK autonomous work

This is an AFK-style autonomous run. The user may truly be away, or may be present but explicitly
using this workflow to avoid routine confirmation pauses. In either case, do not rely on immediate
answers to ordinary implementation questions. **The deliverable is a set of committed, verified,
reversible changes plus an honest report** — not maximum output.

## The three rules

1. **Do not invent a new direction on a judgement that is theirs.** Game-feel, animation, VFX,
   lighting, visual layout, audio, "is it fun", and hand-placed dressing are normally the user's
   calls (CLAUDE.md, "What needs a human"). But an accepted reference, a stated outcome, or an
   explicit instruction to use your best judgement delegates the implementation decisions needed
   to reach it. Do not turn quality judgements into blockers: choose the most supported answer,
   implement it, capture it in context, and iterate. Render A/B options only when materially
   different product directions remain and the user's preference cannot be inferred; keep working
   on everything those choices do not gate.
2. **Only commit known-good states.** Applicable compile checks and the current phase's direct
   evidence pass, and you have *looked* at the result—a capture or a measurement, not an assertion.
   Tests follow the Tests hard rule in `CLAUDE.md`: the touched fixtures at a code checkpoint, the
   full suite once per batch before its last commit, nothing after a visual or asset checkpoint. If something can't be verified, don't commit it; write
   it up as blocked.
3. **Report what actually happened.** Including what you got wrong, what you skipped, and what you
   ran out of time for. An overnight run that says "3 of 6 done, here's why" is worth more than one
   that pads. Never claim a task is done because you edited the file — close the loop on the saved
   asset.

## Completion is an evidence-backed acceptance decision

For multi-pass visual work, follow [`visual-iteration`](../visual-iteration/SKILL.md): issue
batches, phases, screenshot manifest, known-good checkpoints and task state. You own correctness;
verification by a fresh agent follows [`/visual-verification`](../visual-verification/SKILL.md)
and runs once per stage, only when you believe that stage is finished.

Before implementing, translate the request into an **observable finish line in the user's real
workflow**. "The prefab exists" is not a finish line. "The user can press Play on
`Bootstrap`, start a match, and see the replacement working on their ship" is. Record that finish line in
the task and do not weaken it later because an intermediate artifact exists.

Before submitting a stage or calling any item done, answer all of these yourself, with evidence:

- Does it fit the game's look and palette? The aesthetic is described in
  [docs/overview.md](../../../docs/overview.md#aesthetic-gritty-northern-fjord). Apply style
  adaptation before reference fidelity, and record literal versus style-adapted intent: detail
  copied faithfully from a reference can still clash with the shipped assets around it.
- Is the remaining effort proportionate to the asset's value? Consider reuse, a simpler
  interpretation, or another route before extending a bespoke detail-recreation loop. Persistence means useful progress, not maximizing detail on a few
  resources.
- Can the user reach and experience the result in the final context they requested?
- Is the evidence fresh, produced from the current saved state, and representative of normal use?
- Is every "done" claim anchored to a side-by-side against the reference IMAGE itself, not
  against the previous pass's capture or your own tests? Successive-capture comparison is how
  drift gets certified overnight - each pass inherits the last one's errors.
- Have you mapped every applicable accepted reference to its intended target and compared the
  result directly with it and all explicit complaints, side-by-side from a matched viewpoint?
- What are the largest remaining differences in silhouette, proportions, composition, depth,
  materials, colour, lighting, detail density, readability, and behaviour?
- Did you fix the material differences and recapture, rather than explain why they are acceptable?
- For each new world dressing, prop, or entity form, was production geometry anchored to an
  accepted concept — the handoff packet's views or a user-supplied image — rather than invented
  from primitives or generic style rules? If a required view is missing, park that item and
  request it; never draw, render or infer a substitute.
- Does each new form meet `visual-iteration`'s **authored complexity** exit criterion by your own
  check, ready for the blind read in its shape verification?
- At the applicable phase gate, do compile/tests/build and interaction checks pass? Between phase
  gates, use the current batch's direct evidence and avoid restarting heavyweight suites. These
  checks complement visual acceptance; they never substitute for it.

When you can answer every question and name nothing you would still change, verify that stage with
`/visual-verification`. For a mockup or concept-render target, the in-context stage's packet
holds a fresh capture of the current saved implementation **inside the game**, from the
reference's viewpoint, plus a wider in-context view. An isolated asset preview, asset-browser
thumbnail, or improvement over the previous version cannot pass on its own.

A stalled item never ends the run. The same blocking finding on three consecutive submissions, or
work alternating A → B → A, means stepping back as `/visual-verification` describes: re-derive the
spec from the reference, restart from the last known-good checkpoint with a different method, or
park that item with a decision packet and continue other work.

## Before starting

- Confirm the current task list through the available plan/task mechanism or durable task state;
  add anything from the user's final message that is missing. Order it yourself: **their explicitly
  named items first**, then the ones that unblock others. When the request and accepted references
  already determine the sequence, record it and continue rather than asking for confirmation.
- The queue is what the user named. This project has no issue tracker: when asked only to
  "keep going", take the *Not done yet* list in [docs/overview.md](../../../docs/overview.md)
  in the order the user last discussed it, and skip anything that turns on a human call
  (CLAUDE.md, "What needs a human"): those need the user's eye and cannot be finished overnight.
- `git status` first. **Anything already modified in the working tree is the user's in-progress
  work.** Never `git add -A` or `git add <directory>` — stage explicit file paths, every time, and
  re-read `git status --short` after staging to confirm you didn't sweep theirs in.
- Note the current branch. Keep using it unless the work is unrelated to it; never commit to
  `main`.
- For multi-pass visual work, create `.agent-state/<task-id>.md` from the visual-iteration schema.
  Record the fixed screenshot manifest, issue clusters, locked traits, current batch, and
  convergence history. This file is local operational memory and must be cleaned up at handoff.
- For a multi-asset visual backlog, take one exemplar per family through every stage before the
  rest of that family, and record the run's limits if the user gave any (duration, usage).
- For mockup-driven 3D work, complete visual-iteration's written reading of the reference
  before changing production geometry. An ambiguous
  shadow, material band, chamfer, gap, or separate member is not safe to guess unattended; obtain
  a secondary view/section or leave that cluster explicitly unresolved while progressing others.

## Pace: progress is the budget

The run's duration and stop criteria are the user's: use them when given. Slow work is expected
and is the point of an unattended run; do not stop early. Commits and reports are checkpoints, not
reasons to yield. Defer questions with the exact choice, affected IDs and evidence in the tracker;
stop only when the requested inventory is resolved or every remaining eligible task specifically
requires the user's feedback or intervention.

Paid generation needs the user's explicit request (`CLAUDE.md`); an unattended run does not
start any on its own judgement, and uses only what the user authorized for this run. Preserve
that authorization and the current queue in durable task state across compaction.

Persistence means useful, verified progress. When an item keeps failing verification, follow
`/visual-verification`: three repeats of one finding mean step back and try a different method from
the last known-good checkpoint. Park an item only when its reference blocks it (a missing or
contradictory view, a decision that is the user's) or when every method you can justify has been
stepped back from; then leave the evidence and a decision packet and continue with independent
work. Moving to the next asset of the same family does not reset a failing method: fix the method
on the exemplar first.

- **After every pass, ask: "if the user were here and said 'keep going', what would I do
  next?" — then do that.** Continue through coherent corrections, not through a fresh expensive
  asset in a family whose method is parked. A parked family's entry states what passed, what
  failed, and whether the method earned another pilot.
- **A passing gate, commit, commentary update, or assistant turn boundary is not a stopping
  condition by itself.** Continue to the next safe non-gated item. A user message redirects or
  augments the work only when its content says so; the mere fact that the user spoke does not end
  AFK mode.
- **An unanswered question is work, not automatically a blocker or a reason to fan out agents.**
  Investigate it cheaply; use independent work only when it materially advances
  a non-gated item. Leave a clear decision packet when the answer genuinely belongs to the user.
- **Rendered variants must visibly differ.** If an A/B comes back looking identical, that is a
  finding to push through — bigger deltas, a different lever, a different metric — not a result
  to file. Never present near-identical images as a choice.
- **Batch decisions rather than serialising the user's attention.** Finish every objective and
  non-gated item first. Investigate independent unknowns in parallel, generate all materially
  different subjective options, and leave one labelled decision packet. Do not stop the run at
  the first unanswered visual preference when other work or other choices can be prepared.
- **One blocked item never blocks a backlog.** Before pausing on an unanswered choice, enumerate
  the remaining queue and mark which entries the choice actually gates. Park only that cluster,
  restore it to its last known-good checkpoint, and take the next independent item. A blocker
  report naming one asset is invalid while another in-scope item can advance. When the user has
  explicitly delegated best judgement for reversible choices, select the strongest supported
  candidate, preserve materially different alternatives for the return packet, and keep going.
- **Count accepted assets, not study passes.** Clean topology and a full capture set are not
  acceptance. Prove a family's method on one exemplar first; if two assets in a family fail the
  same stage under one method, fix the method on the exemplar before trying a third asset with it.
- **Detect bounce before another iteration.** Compare the proposed pass with the last two accepted
  or rejected states. If work is alternating A → B → A (too dark/too light, flat/too proud,
  material/geometry), step back: write down the conflicting constraints, then run an isolated
  diagnostic or change implementation category from the last known-good checkpoint.
- **Regressions revert; new methods restart.** A change that makes the match worse reverts to the
  last known-good checkpoint; a new method starts from the last usable checkpoint, never on top of
  the failed state (`visual-iteration`, *Keep known-good checkpoints*).
- **Sweep the user's past complaints before finishing.** Anything they have ever flagged about
  the area you're touching (grep the docs, memory, and recent conversation) gets an explicit
  experiment or an explicit "not done because".
- Iterate cheaply on **scene instances**, then bake the converged result into the
  prefab/asset once per round — not one prefab write per nudge.

## While working

- **Commit at every checkpoint**, one coherent change per commit, with a message that says *why*
  and records anything a future reader would otherwise have to rediscover. These messages are a
  large part of the morning report's evidence.
- The Unity Editor is usually **open**, so drive it with `python Tools/editor.py` rather than
  `Tools/*.ps1` (see [docs/tooling.md](../../../docs/tooling.md) and `/unity-test`). Unity is a
  **single-writer resource**. For a batch, follow [fix-batch](../fix-batch/SKILL.md) to give one agent the
  Editor at a time. Other agents can investigate, review captures, and edit disjoint
  Unity-imported files during idle Edit Mode between test runs and rebuilds.
- Save every capture under `Captures/` (gitignored). Do not scatter one review packet across
  several roots.
- **Prefer a measurement to an opinion.** An orthographic plan render settles a "is it flush?"
  argument that eyeballing a 3/4 view will not.

## The return report

Lead with a **one-page status inventory**: accepted and verified, integrated but visually open,
uncommitted trials, intentionally unchanged, and untouched. State the numerator against the full
requested inventory (for example, "1 accepted of 57"), not the number of images or attempts.
Embed a small number of actual in-game three-quarter captures in that first page; put rejected
studies and the chronological log behind a separate link. Then cover what the user asked for, in
their order, and for each item say what changed and what evidence supports it. Then:

- **Decisions waiting on them** — the rendered A/Bs and anything you deliberately didn't guess.
- **Not done** — plainly, with the reason. No burying it at the bottom in soft language.
- **Anything you got wrong** during the night and how it was corrected.
- Test/validation state and the commit list.
- Confirmation that every `.agent-state/` file created by the run was either resolved and deleted
  or explicitly left active because the task itself remains in progress.

Link captures as clickable relative paths (`Captures/foo.png`) and files as `path/to/file.cs:42`.
Keep it skimmable — they're reading it with coffee, not reviewing a PR.
