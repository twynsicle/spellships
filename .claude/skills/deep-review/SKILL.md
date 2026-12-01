---
name: deep-review
description: Comprehensive multi-agent code review for the Spellships Unity project. Fans out parallel subagents — style/idiom (wrapping unity-code-review), Unity/NGO gotchas, architecture & reusability, test coverage, documentation sync, and correctness/silent-failures — then synthesizes one ranked report. Use this whenever asked to review a PR, review a branch/diff/changes, do a thorough or "deep" code review, check test coverage / architecture / docs before merging, or look for project-specific traps. Prefer this over the lighter unity-code-review when the user wants more than a style pass.
argument-hint: "[--diff | <branch> | <PR_URL>]"
---

# Deep Review — Spellships

A project-aware review orchestrator. It does **not** re-implement review rules; it gathers the
change once, then runs several focused reviewers **in parallel** (each an independent subagent so
they don't crowd each other's context or bias each other), and merges their findings into one
prioritized report. This is **read-only** — review and report, never edit the code under review.

Why parallel subagents instead of one pass: each dimension (style, networking traps, tests, docs,
correctness…) wants a different lens and a full read of the diff. Splitting them keeps each reviewer
deep and undistracted, and lets the canonical rule sources (the `unity-code-review` skill,
`CLAUDE.md`, `docs/overview.md`) stay the single source of truth — the reviewers read them rather
than copying their contents here, so this skill can't rot out of sync with the project guide.

## 1. Determine the target and gather the change once

Pick the target from the argument (mirrors `unity-code-review`):

- **PR URL** (`https://github.com/.../pull/N`): use `gh`.
  ```bash
  gh pr view <N|URL> --json title,body,state,headRefName,baseRefName,additions,deletions,changedFiles
  gh pr diff <N|URL> > "$TMP/deep-review.diff"
  gh pr diff <N|URL> --name-only > "$TMP/deep-review.files"
  ```
  Beware: `git diff main...branch` can include commits from a stale local `main`. For a PR, prefer
  `gh pr diff`; for a local branch, diff against the **merge-base**:
  ```bash
  base=$(git merge-base origin/main HEAD)
  git diff "$base"..HEAD > "$TMP/deep-review.diff"
  git diff "$base"..HEAD --name-only > "$TMP/deep-review.files"
  ```
- **A branch name**: diff that branch against its merge-base with `origin/main` as above.
- **`--diff` or no argument**: review the working tree (`git diff HEAD`). If it's clean, fall back to
  the current branch vs its merge-base with `origin/main`.

Write the diff to a scratch file (use the session scratchpad dir) and keep the changed-file list.

**Then produce a code-only diff and hand reviewers that.** Spellships PRs are dominated by binary/scene/
prefab/`.meta` YAML churn, so the full diff routinely blows past the Read tool's size limit — every
reviewer then wastes calls re-deriving the change from individual files. Filter the saved diff down to
the reviewable extensions once, here, so the reviewers get a small focused diff:

```bash
awk '/^diff --git / { keep = ($0 ~ /\.(cs|uxml|uss|asmdef|asset)( |$)/) && ($0 !~ /\.meta( |$)/) } keep' \
  "$TMP/deep-review.diff" > "$TMP/deep-review.code.diff"
```

Hand every reviewer the **`deep-review.code.diff`** (the small one) *plus* the full changed-file list
(so they can see the asset/scene churn for context and open whole files as needed) — so they all judge
the same target without fighting the size limit.

## 2. Triage scope

Spellships PRs are often mostly **binary/asset** churn (`.fbx`, `.unity`, `.prefab`, `.png`, `.mat`,
`.meta`). Reviewers should focus on what's actually reviewable as text: `.cs`, `.uxml`, `.uss`,
`.asmdef`, and ScriptableObject `.asset` YAML. Scene/prefab/`.meta` **wiring is GUID-linked and can't
be judged from a diff** — note it for human/Unity verification rather than reviewing it line-by-line
(see the closed-loop trap in the correctness dimension). If the change is *entirely* assets with no
reviewable code, say so and stop — there's nothing for these reviewers to do.

## 3. Fan out one reviewer per dimension (in parallel)

Read `.claude/skills/deep-review/references/dimensions.md` — it holds the brief and the finding
format for each dimension. Then, **in a single message, launch all six reviewers at once** as
subagents (general-purpose / Explore-style read-only agents). Give each one:

- its dimension name and the path to `references/dimensions.md` (tell it to follow *only* its section),
- the path to the **code-only** diff (`deep-review.code.diff`) and the full changed-file list from step 1,
- the reminder that `CLAUDE.md` and `docs/overview.md` are the project's source of truth to check against.

The six dimensions:

| Dimension | Lens |
| --- | --- |
| **Style & idiom** | Applies the `unity-code-review` skill's rubric (its SKILL.md is the canonical style ruleset). |
| **Unity/NGO gotchas** | The silent traps in `docs/gotchas/` (fake-null via generics, domain-reload statics, per-frame allocs, NGO id density, host `IsOwner`, shadowed tallies, `RequireReference`). |
| **Architecture & reusability** | Right abstractions, no needless duplication, data-driven SOs, SRP, the math→`Core`+tests rule, not hemming in future work. |
| **Test coverage** | Is testable/pure logic extracted and covered; EditMode vs PlayMode fit; edge cases. |
| **Documentation & comments** | `docs/` matches the code; new traps logged in the matching `docs/gotchas/` file; and every comment in the diff judged against `CLAUDE.md`'s comment convention — session narration, change history, rot, oversized rationale. |
| **Correctness & silent failures** | Real bugs, swallowed errors, NGO authority/replication misuse, and the prefab closed-loop trap. |

Keep the same parallel set even on small diffs — a dimension with nothing to say returns "No
findings" cheaply, and you'd rather know than guess. Only the style reviewer needs to read another
skill; the rest read `CLAUDE.md`/`docs` directly.

## 4. Synthesize one ranked report

Collect every reviewer's findings, then:

- **Deduplicate.** Several lenses often flag the same line (e.g. a per-frame allocation is both a
  gotcha and a perf bug). Merge into one entry, keeping the clearest "why" and the strongest fix.
- **Rank by severity**, not by dimension. The reader wants "what must I fix" first, not six siloed lists.
- **Cite `file:line`** as clickable links and give a concrete fix (a short code sketch where it helps).
- **Don't pad.** A few true, well-argued findings beat a long list with filler. If a reviewer
  invented borderline nits, drop them.

Use this structure:

```
# Deep Review: <target>
<one-line verdict> — <N reviewable files, dimensions run>

## Critical          ← bugs / data loss / will break a match; fix before merge
## Important          ← should fix: real issues, missing tests, doc drift
## Minor / nits       ← polish, naming, small cleanups
## Needs a human      ← game-feel, VFX, lighting, layout, "is it fun" — flag, don't grade (per CLAUDE.md)
## What's done well    ← reinforce the patterns worth repeating (brief)
## Verification         ← read-only review: didn't compile or run tests. Recommend /unity-validate
                          and /unity-test (EditMode) before merge; call out any prefab/scene wiring
                          that needs checking on the saved asset in the Editor.
```

End by offering next steps (e.g. apply a specific fix, or post findings to the PR with `gh pr comment`
— only if the user asks; default to a local report).

## Notes

- This skill is read-only. If the user wants the fixes applied, do that as a separate, explicit step
  after they've seen the report.
- **Unity is a single-writer resource.** Reviewers are read-only, so they can inspect the diff and
  saved evidence in parallel. If the user also requests fixes, follow
  [fix-batch](../fix-batch/SKILL.md) to give the live Editor to one agent at a time, and tell each
  fix agent explicitly whether it may use it. The coordinator selects the combined verification
  scope from the actual changes, reuses the fix agents' focused results, and runs the full EditMode
  suite once after integrating (`python Tools/editor.py test --all editmode`). Nobody closes the
  Editor to run the headless scripts.
- The standalone `/unity-code-review` still exists for a quick style-only pass; `deep-review` is the
  full sweep that includes it.
- If `gh` isn't authenticated for a PR URL, say so and offer the local-branch path instead.
