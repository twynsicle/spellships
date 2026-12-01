---
name: visual-verification
description: The one acceptance-verification procedure for Spellships visual work — ships, props, terrain, water, sky and mood, lighting, materials, HUD and UI, VFX. Covers when verification may run, the evidence packet, the blind-read and acceptance reviewer briefs, and how to act on a verdict. Use it only when the implementer believes a stage of visual work is finished and ready to show the user. Never use it to find out whether work is correct.
---

# Visual verification

**The implementer owns correctness.** Verification is a double-check by a fresh agent on work the
implementer would already hand to the user. It catches what someone too close to the work cannot
see. It is not a diagnostic, a second opinion on a direction, or a way to decide what to do next.

Workflow skills (visual-iteration, AFK) define *what* a stage must achieve and which views
prove it. This skill owns the procedure around every verification, so improve it
here rather than restating it in those skills.

## When to run it

Run it at the end of each stage — and again only after an `ITERATE` has been addressed — when
**all** of these are true:

- you have compared the current saved state with the reference yourself, side by side in the
  stage's fixed views, and run the objective self-checks the workflow names;
- you can name no remaining mismatch you would fix if the user looked now;
- the state is a known-good checkpoint (saved, recoverable, recorded).

Stage boundaries come from the calling workflow. The default for a 3D asset is:

1. **Shape** — the finished form, before any material or finish work;
2. **Look** — materials and finish in the real lighting context, before integration or rollout;
3. **In context** — the user-facing result where the user will meet it.

Never verify mid-stage, after each edit or batch, to choose between candidates you can judge
yourself, or to confirm a defect you already know about. If you are unsure whether a stage is
finished, it is not: keep working. A reviewer's list is not a substitute for your own comparison,
and spending reviewers early makes the work reactive to whichever complaint was listed first.

## The evidence packet

Give the reviewer only:

- the authoritative reference images, unmodified;
- fresh captures of the **current saved state** from the stage's fixed views, at matched scale and
  framing, plus one wider in-context view where the workflow has a context;
- the recorded finish line: identity traits, explicit exclusions, the style contract, and any
  measurements the reviewer needs to compare proportions;
- any limit the build cannot pass (a clearance floor, a host the reference contradicts), stated
  with its measured numbers so the reviewer can check them, and an instruction to check every
  reference view that shows a part before calling a difference blocking;
- the stage scope (a shape-stage reviewer ignores materials and lighting);
- for a resubmission, the previous blocking findings and the accepted traits that must not regress.

Leave out effort spent, history, your self-score, arguments for the implementation, and leading
questions. Copy the packet to an immutable per-submission folder before the reviewer reads it
(default `Captures/verification/<asset>/<stage>-<n>/`), so a later recapture cannot mix states.
Blind-read images go in a separate folder whose path does not name the asset, renamed `view-1.png`,
`view-2.png` and so on.

## Two questions, in order

**1. Blind read** — at the shape stage of any new form, and whenever a later change alters its
silhouette. A fresh reviewer gets
only the unlabelled captures: no filename, asset name, caption or intended function. Ask what
physical object or function it appears to be and how sure they are. Score the answer against the
recorded intended category only after it returns. Someone told what an object is cannot test
whether a player would recognise it.

**2. Acceptance** — a separate fresh reviewer gets the full packet and returns:

1. `PASS` or `ITERATE` against the finish line;
2. the remaining differences ranked by impact, each marked **blocking** or **non-blocking** and each
   located on the reference (which view, which part);
3. for a resubmission, whether each previous finding is improving, unchanged, regressed or
   oscillating.

A **blocking** mismatch changes the intended read or function, violates an explicit requirement or
user complaint, or dominates a perceptual category (silhouette, proportion, material, lighting,
detail density). Pixel identity is not required; intentional style adaptation, out-of-scope
differences and microscopic polish are non-blocking. `PASS` means zero blocking mismatches.
Ask the reviewer to be strict and to default to `ITERATE` when a material mismatch is uncertain.

Run reviewers as fresh background subagents that do not inherit the implementation conversation.
Put the repository's shell rules from `CLAUDE.md` in every brief. If your environment cannot run a
fresh agent, put the packet in the handoff for the user instead of reviewing your own work.

## Acting on the verdict

**`PASS`** closes the stage for the agent. Record the packet path and verdict, and continue to the
next stage. For work that is a human call (look, lighting, layout, feel; see `CLAUDE.md`), a `PASS`
means it is ready to show the user, not accepted: present it, and never report it as accepted.

**`ITERATE`** is a veto on the stage, but its findings are not a to-do list. For each blocking
finding, find it on the reference first, **in every reference view that shows that part**, not just
the crop the reviewer cited. A finding judged from one view can send the fix the wrong way. Tucking
a part to suit a lone side view can wreck the front and rear views, which drew it otherwise. Then
sort the finding:

- **supported by the reference** — the build departs from it: fix it;
- **not supported by the reference** — the reviewer wants something the reference does not show:
  do not build it. If it exposes that the reference is ambiguous or inadequate, that is an input
  question for the user, recorded in the decision packet;
- **contradicted by a measurement** — contest it with that evidence on resubmission, never with
  argument.

Then return to the implementer loop and resubmit only when you again believe the stage is finished.
If the finding shows the current direction is wrong rather than unfinished, restart from the last
known-good checkpoint (see the calling workflow), not from the rejected state.

**The same blocking finding on three consecutive submissions** means the spec, the method or the
reference is wrong, not the latest adjustment. Step back: re-derive the affected part of the spec
from the reference, or restart from the last known-good checkpoint with a different construction
method. If the reference itself cannot settle it, park that item with a decision packet and move to
other work. Do not stop the whole run for one parked item.

## Record

In the task state, log each submission: number, stage, packet path, verdict, and how each blocking
finding was resolved (fixed, rejected as unsupported with the reason, contested with evidence, or
escalated). The verdict belongs to the reviewer; remediation, scope and the final report belong to
the implementer.
