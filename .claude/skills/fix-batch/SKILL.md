---
name: fix-batch
description: Work through a batch of Spellships bugs or playtest findings, coordinating independent fixes and selecting proportionate Unity verification.
---

# Fix a bug batch

Group the requested issues by shared code, assets and reproduction steps. For each group,
identify the player action that demonstrates the fault and the observation that would
show the fix worked. Keep a report that fails to reproduce distinct from a repaired defect.

Give independent groups to separate implementers when each can make meaningful progress.
Keep a small fix, its reproduction and its focused retest with the same agent. One agent
can handle several closely related issues. The coordinator owns scope, integration and
the final handoff. Give an independent reviewer only the acceptance question and evidence
when the user requests a fresh read or the visual workflow calls for one.

Give one named agent control of the live Editor at a time. Hand it over once a run has
finished and the scene is saved. Other agents may inspect code and review evidence in
parallel. With the Editor open, schedule Unity-imported edits in idle Edit Mode, between
test runs and rebuilds, so a script change cannot interrupt someone else's Play session.
Keep automated play muted unless listening
is part of the acceptance check.

Each implementer runs only the fixtures of the code it touched
([unity-test](../unity-test/SKILL.md)). A changed scoring rule can be proved with its EditMode
fixture. A reported missed interaction needs the affected PlayMode case or the actual player
interaction. A visual adjustment needs the changed view in game. The coordinator runs the full
EditMode suite once, after integrating the fixes and before the commit; no implementer runs it
and no brief asks for it. On an order-dependent failure, run the
smallest sequence that reproduces it and widen once the repair passes that sequence.

Record which cases actually ran, relevant measurements, and what still needs the player's
judgment. When the owner accepts a fix and explicitly defers a different design question,
record that question under *Not done yet* in [docs/overview.md](../../../docs/overview.md) so
the original can complete its normal review and merge. Give the owner a short retest through
the normal controls for each changed behaviour.
