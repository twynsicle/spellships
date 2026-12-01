# Visual iteration work state

Create `.agent-state/<task-id>.md` for a visual task expected to span several passes, compaction,
or unattended work. The directory is gitignored. This file is operational memory, not product
documentation and not the sole record of an accepted decision.

Use this compact structure:

```markdown
# <task name>

- Status: active | strategy-review | blocked | ready-for-final | complete
- Branch: <branch>
- Starting commit: <sha>
- Phase: P0 integrity | P1 structure | P2 balance | P3 surface-lighting | P4 polish
- Mode: broad-strokes | fine-tuning
- Authoritative target: <path>
- Run limits (if the user set any): <duration or usage>
- Portfolio yield: <accepted forms / attempted forms>
- Last known-good checkpoint: <commit or saved file + evidence>

## Screenshot manifest

| ID | Exact location / command | Camera/FOV | Required state | Proves | Known exclusions |
| --- | --- | --- | --- | --- | --- |

## Locked requirements

| ID | Criterion | Passing evidence | Resources that can regress it |
| --- | --- | --- | --- |

## Backlog

| ID | Priority/phase | Cluster | Status | Repeat count at verification | Last direction | Criterion |
| --- | --- | --- | --- | --- | --- | --- |

## Active batch

- Selected issues:
- Non-goals:
- Shared cause / hypothesis:
- Expected visible delta:
- Resources allowed to change:
- Regression checks:
- Required screenshot IDs:
- Required objective checks:

## Batch history

| Batch | Selected issues | Method | Self-check result | Net progress vs reference | Regressions | Evidence |
| --- | --- | --- | --- | --- | --- | --- |

## Checkpoints

| Checkpoint | Phase | Commit or saved file | Evidence | Why it beats the previous one |
| --- | --- | --- | --- | --- |

## Verification submissions

| # | Phase | Packet path | Verdict | Blocking findings and how each was resolved |
| --- | --- | --- | --- | --- |

## Decisions and strategy reviews

- <why a method changed, an issue was deferred, or a target interpretation was resolved>
```

## Screenshot-manifest rules

- Declare views before a long run and keep their IDs stable.
- Use exact deterministic camera placement where possible, not hand-recreated approximations.
- Name which issue each view can decide. A view with no decision purpose is omitted.
- Record known distractions that reviewers must ignore, such as an intentionally unfinished area
  outside the task. Do not choose a location dominated by such distractions when a stable location
  exists.
- A side-by-side or contact sheet derived from an existing capture is evidence packaging, not an
  additional camera view.
- Add or replace a view only when the current manifest cannot prove a selected criterion. Record
  the reason so later passes do not drift back to the old angle.
- Stable mechanism endpoints are the default. Add a transition capture only for a demonstrated
  transition-only defect.

## State lifecycle

Update the state after each batch and each verification verdict, before context compaction can erase the result. On
resume, compare the recorded branch and starting state with the current repository before trusting
it. At final handoff, copy durable decisions to project documentation and delete the task-state
file. AFK completion, branch handoff, or merge preparation must not leave an active state file.
