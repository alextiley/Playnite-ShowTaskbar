# CLAUDE.md

## Project

A Playnite add-on that lets the auto-hidden Windows 11 taskbar reveal when Playnite's
Desktop mode window is maximized. The full picture lives in `docs/PRD.md`.

- **Stack:** C#, .NET Framework 4.6.2, PlayniteSDK 6.19.0 (see `docs/TDD.md`)
- **Install:** `dotnet restore`
- **Test:** `dotnet test`
- **Lint / typecheck:** `dotnet build` (no separate linter; expect 0 warnings)
- **Run locally:** dev loop via External extensions (`docs/TDD.md` §9); package with
  `scripts/pack.sh`

## How we work: QRSPI

All non-trivial work moves through five stages. Each stage produces artifacts in
`thoughts/<slug>/`, and the human approves them before the next stage starts.

| Stage | Command | Produces | The human's job |
|---|---|---|---|
| Q — Questions | `/qrspi-questions <slug>` | `questions.md`, `research-questions.md` | Answer open questions; check research questions don't leak the goal |
| R — Research | `/qrspi-research <slug>` | `research.md` | Skim for accuracy; facts only |
| S — Spec (Design + Structure) | `/qrspi-design <slug>` then `/qrspi-structure <slug>` | `design.md`, `outline.md` | **Main leverage point.** Argue, resteer, choose options, approve phase order |
| P — Plan | `/qrspi-plan <slug>` | `plan.md` | Light review; it should hold no surprises |
| I — Implement | `/qrspi-implement <slug> [phase]` | code + ticked `plan.md` | **Read the code**, one phase at a time |

`/prd` helps fill in `docs/PRD.md`. `/qrspi-status` shows where every slice is.

### Rules

1. **Don't skip stages.** If asked to write code and `thoughts/<slug>/plan.md` isn't
   `status: approved`, stop and say which stage is missing. Exception: trivial changes
   (typos, one-line fixes, config tweaks). Say "skipping QRSPI: trivial" when you use it.
2. **One stage per session.** The human runs `/clear` between stages. Artifacts are the
   handoff, not chat history. Never rely on something that was only said in chat — write it
   into the artifact.
3. **Research is facts, not opinions.** No recommendations in `research.md`.
4. **Design is where we argue.** Present options with trade-offs and let the human choose.
   Don't silently make decisions that belong in `design.md`.
5. **Ask, don't assume.** When an artifact is ambiguous or contradicts the code, stop and ask.
6. **Approved artifacts are contracts.** If implementation shows one is wrong, stop, explain
   the mismatch, and propose an amendment. Don't quietly deviate.
7. **Only the human sets `status: approved`.**

## Documents

- `docs/PRD.md` — **what and why**. Owned by the human. Claude proposes edits, never makes
  them unasked.
- `docs/TDD.md` — **how the system is built**: architecture, data model, conventions, and the
  decision log. Updated at the end of a Design stage when a decision affects the whole system.
- `thoughts/<slug>/` — per-slice working artifacts. Committed to git.

Slugs are `NNN-short-name` (e.g. `001-user-signup`). `000-foundation` is reserved for the
first slice: picking the stack and building a walking skeleton.

Every artifact starts with:

```yaml
---
slug: 001-user-signup
stage: questions | research | design | structure | plan
status: draft | approved
updated: YYYY-MM-DD
---
```

## Code conventions

<Fill in as they emerge. Promote decisions from docs/TDD.md here only when Claude needs
them on every task.>

- Tests where they earn their keep: when logic can be tested without a running Playnite/Windows
  desktop, write the failing test first. Behaviour that can only be checked by hand (taskbar
  reveal, window focus) is verified manually against the PRD acceptance criteria, and the plan
  says how.
- Stay inside the current plan phase. No drive-by refactors — log them under
  "Follow-ups" in `plan.md`.
- Prefer boring, explicit code over clever abstractions until a pattern has appeared 3 times.
