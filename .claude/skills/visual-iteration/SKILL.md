---
name: visual-iteration
description: Run a controlled multi-pass visual implementation loop for Spellships without premature fine-tuning, review churn, or lost issue state. Use for mood and lighting passes, terrain and water look, HUD and UI, VFX, generated or imported art, or other work held to a reference or a stated look and expected to need several visual passes. Do not use for a one-step objective fix with no visual judgement.
---

# Controlled visual iteration

Visual work fails when every review expands the task, accepted traits are forgotten, and small
parameter changes masquerade as convergence. Work in explicit phases and coherent issue batches.
**The implementer owns correctness**: you judge your own work against the reference until you
believe a phase is finished, and only then verify it once with `/visual-verification`. A reviewer
is never the inner development loop.

For work likely to span multiple passes, compaction, or unattended time, read
[`references/work-state.md`](references/work-state.md) and create its gitignored task-state file.

## Establish the review contract first

Before implementation, record:

- the authoritative references and explicit exclusions;
- literal reproduction versus style-adapted interpretation, selected traits to retain/translate,
  and representative shipped assets that define palette and detail density (the aesthetic is
  described in [docs/overview.md](../../../docs/overview.md#aesthetic-gritty-northern-fjord));
- for reference-driven 3D work, a written reading of the reference: what each silhouette edge,
  opening, layer and light/dark boundary is taken to be. Rows that cannot be settled from the
  reference remain P1 blockers rather than being guessed during implementation;
- whether the current mode is **broad strokes** or **fine-tuning**;
- the current phase and its exit criteria;
- a small named screenshot manifest with exact stable locations, camera/FOV or deterministic menu
  command, scene state, subject, and known out-of-scope distractions;
- the initial issue backlog, grouped by dependency and shared cause.

In an attended task, show the screenshot manifest to the user before a long iteration run. In an
unattended continuation, reuse an already accepted manifest or record the smallest defensible one.
Showing or recording the manifest is not a confirmation pause when the accepted reference and
scope already determine it. Do not silently add viewpoints because a new area happens to expose
unrelated known defects. Look-and-feel captures come from the `Sandbox` scene and HUD captures
from `HudSandbox` ([docs/gotchas/rendering.md](../../../docs/gotchas/rendering.md)).

Prefer stable endpoint states. For doors and similar mechanisms, capture closed and fully open
states unless motion itself is the reported problem. Do not spend review budget sampling animation
frames that have no evidence of a transition-only failure.

For runtime environments with player-relative activation, record both camera pose and activation
probe/player pose in the screenshot manifest. Before judging a dark or apparently unlit area,
verify that its authored lights and the scene's sky Volume are active.

If a gameplay/free-fly controller owns the main camera transform, do not use that camera as a
positionable inspection rig: the next frame can overwrite the requested pose and produce a valid
but unrelated capture. Copy its rendering settings onto a separate controller-free camera, keep
that camera disabled outside the explicit render, and name it in the manifest. The player/main
camera remains the authority for final player-view acceptance; the inspection camera is for
repeatable diagnostics and must not be mistaken for player evidence.

**The agreed art-direction contract is the acceptance test at every gate.** Reference fidelity
alone cannot pass an asset that clashes with the shipped assets around it.
A gate comparison is the fresh
manifest capture side-by-side with the authoritative reference - never with the previous
pass's capture. Comparing successive captures certifies drift: each pass inherits the last
pass's errors and the reference silently stops being consulted. Sample the reference's pixels
for any value explicitly selected for matching (proportion, colour, weight) instead of recalling numbers from
earlier notes, and record in the pass log which reference each capture was judged against.

Classify each visual issue as either **implementation drift** from an accepted reference or an
**unresolved design question**. Fix drift against the reference. When no accepted reference can
decide a visually prominent shape or composition, stop inventing production detail from generic
style rules: put the question in the decision packet (with a concept comparison when your
environment can generate one), batch it with the other unresolved choices, and resume that item
only after the direction is selected.

## Work from foundations upward

Classify issues by the earliest stable layer that can solve them:

1. **P0 integrity:** holes, overlaps, z-fighting, clipping, invalid bounds, broken interaction,
   missing collision, unsafe joins.
2. **P1 broad structure:** silhouette, proportion, layout rhythm, construction hierarchy,
   composition, major spacing.
3. **P2 broad visual balance:** value hierarchy, palette families, material responsibility,
   neutral-light readability.
4. **P3 surface and lighting:** texture scale, roughness, wear logic, practical-light balance,
   shadows and atmosphere.
5. **P4 polish:** small colour shifts, localized variation, minor variants and presentation aids.

Do not fine-tune a later layer to compensate for an unresolved earlier one. Fixing a colour while
the structural read is wrong is churn, even when the colour change is individually reasonable.

For a newly designed world dressing, prop, or entity, P1 also has two explicit exit criteria:

- **authored complexity** (your own check): at matched projected size, the object has a clear
  primary/secondary/tertiary construction hierarchy and functional junction detail comparable to
  its accepted concept and the surrounding asset style; a primitive assembly or surface-greeble
  substitute fails regardless of triangle count;
- **unlabelled parseability** (the blind read in the phase's `/visual-verification`): someone not
  shown the filename, asset name, caption, or intended noun can identify the object's everyday
  category or function from the image alone.

Treat phase boundaries as artifact-scope boundaries, not only review labels. While a P1 likeness or
construction-hierarchy blocker remains, limit work to source geometry, disposable diagnostic
exports, and the fixed comparison views needed to decide it. Do not create or tune production
materials, lighting, colliders, final prefabs, animation/controller wiring, scene integration, or a
full evidence packet. Objective integrity checks can reject a candidate, but they cannot promote it
past an unresolved visual gate. If the implementer can name an obvious broad-stroke miss in the
side-by-side, the candidate is still P1 regardless of how many downstream checks are green.

When no accepted image fixes a new form, obtain one before production work: request it in the
decision or handoff packet. Generating a concept image spends the user's credits and needs their
explicit request (`CLAUDE.md`). Never draw, render or infer a substitute concept, and do not use
later geometry, materials, or explanatory labels to rationalise an unresolved visual identity.

For 3D work, P0/P1 and P2/P3 normally require separate render modes on the same locked cameras:

- **geometry diagnostic:** light/high-key value-separated materials and neutral lighting chosen to
  expose topology, returns, borders, joins, coplanarity, and shadow-producing depth;
- **production look:** real materials and the accepted lighting context for value, palette,
  roughness, wear, and atmosphere.

Name the mode in every capture and issue entry. Dark-theme accuracy is not an acceptance criterion
for the geometry diagnostic, and an attractive production-look render cannot close a geometry
issue that the diagnostic/section view still fails.

### Broad strokes

Judge the whole composition at normal gameplay size or thumbnail size. Ask binary questions about
the major read. A pass must produce an obvious intended change in the named comparison view.
Texture microvariation, small hue shifts, and minor bevel tuning are out of scope while a major
region still fails its broad read.

### Fine-tuning

Enter fine-tuning only when every major region passes broad review simultaneously and no P0/P1
issue remains in the phase. Smaller deltas are then valid, but each batch must name the narrow
regression envelope it is allowed to touch.

## Build one coherent batch

A batch is a cluster of issues with a shared cause and manageable regression surface. Record:

- selected issue IDs and acceptance criteria;
- explicit non-goals;
- the hypothesis and expected visible delta;
- files/assets/materials/lights it may touch;
- locked traits that those resources could regress;
- the subset of screenshot views and objective checks required.

Changing a shared resource expands the regression set to all of its meaningful consumers. If one
material serves unrelated roles that need independent tuning, split the responsibilities instead
of repeatedly balancing incompatible consumers.

Do not try to fix every finding from a broad review in one batch. New non-critical findings enter
the backlog. A newly discovered P0 integrity failure may fail the current batch immediately.

## Validate at the right cost

The visual inner loop does **not** run the Unity Test Runner by default. Measure test cost
end-to-end, including asset refresh, runner startup, domain reload, result polling, and retries—not
only the duration printed for the test body. A targeted automated test belongs in an inner batch
only when it directly decides the selected issue and the whole invocation is reliably sub-second.
If startup dominates, the runner stalls once, or the result may be stale, defer that test rather
than retrying it during the visual phase.

Use three levels:

1. **Implementer self-check — every batch.** Cheap static/source checks, compile validation only
   when C# changed, objective measurements, and the manifest views the batch needs, judged side by
   side with the reference. For mesh, material, texture, prefab, lighting, and composition changes
   this is the complete inner-loop validation. A geometry batch also reopens the original reference
   and checks the selected interpretation-ledger rows in front, three-quarter, or grazing/section
   evidence as applicable. There is no round quota: keep iterating until you believe the phase is
   finished.
2. **Stage verification — at the workflow's stage boundaries, when you believe the stage is
   finished.** The default boundaries are shape (end of P1), look (end of P3) and in context; not
   every P-layer. Before submitting,
   do a consolidation self-review over the complete frozen manifest and resolve every broad
   discrepancy you can name. Then follow `/visual-verification`. Never use it to diagnose a known
   failure or to find out whether a batch worked.
3. **Final acceptance:** after every phase passes, run the integration/test/build gates appropriate
   to the handoff or PR, and verify the in-context result.

An `ITERATE` verdict returns the phase to the implementer loop; `/visual-verification` says how to
filter its findings through the reference. It never ends the task by itself: park a stalled item
with a decision packet and continue other work rather than stopping the run.

Writing or updating a regression test does not require running it after every small adjustment.
Once the broad visual structure is stable, run the relevant targeted group once at the phase gate;
reserve broad suites for final integration, pre-PR, or an explicit request. Run focused **direct**
validation during iteration. Do not regenerate a full evidence packet, recapture every view, or
emit the complete passing-test list for a candidate that has not cleared its current visual gate.
A side-by-side contact sheet is preferred over repeatedly reopening unchanged images.

When the requested deliverable is a catalogue or family review, derive the screenshot manifest
from the production inventory and account for every item explicitly. A beautifully framed sample
of one item does not prove the rest of the catalogue exists or is reviewable. Multiple compact
front/grazing plates are acceptable, but their documented union must equal the full inventory and
must use the current production adapters/materials rather than raw source assets.

## Keep known-good checkpoints

A **known-good checkpoint** is a saved, recoverable state you compared with the reference and
judged better than every earlier state: a commit, or a numbered saved source file plus its
captures. Record each in the task state with its evidence.

- A batch that makes the match worse is reverted to the last checkpoint, not patched forward.
- A new method starts from the last checkpoint it can use, never on top of a failed state.
- When verification shows a direction is wrong rather than unfinished, restart from the checkpoint
  taken before that direction.

## Track convergence rather than activity

Progress is measured against the reference, not against the previous capture. Step back — re-derive
the spec from the reference, change the method from the last usable checkpoint, or park the item —
when any of these happens:

- the same blocking finding survives three consecutive verification submissions;
- your own batches alternate A -> B -> A on the same trait;
- the same defect survives about three of your own batches, or several batches in a row make no
  net progress against the reference.

Stepping back changes the category of the fix: geometry instead of parameter tuning, material-role
separation, authored maps, a different lighting architecture, a diagnostic rig, or a revised
reading of the reference. Another small adjustment to the same parameter is not a new method.
Parking freezes that item only; continue independent work and leave the exact choice in the
decision packet.

For a **multi-asset visual family**, prove the method on one exemplar before starting the rest,
and track yield: accepted forms against attempted forms, and the construction method shared by
failures. When two assets fail the same phase under one method, fix the method on the exemplar
before attempting a third asset with it.

## Preserve accepted work

Passing an issue makes it **locked**, not forgotten. Keep its acceptance criterion, evidence, and
the resources capable of regressing it. Later batches run the implicated regression checks. If it
fails, reopen it as `REGRESSED` and record which batch caused the regression. Only final acceptance
closes the whole visual task.

## Finish and clean up

Before handoff, merge durable decisions into the relevant specification or acceptance ledger,
delete the temporary state file, leave Unity out of Play Mode, and report phase status honestly.
Do not call a broad-strokes candidate complete because focused tests pass or because it improved
over the previous candidate.
