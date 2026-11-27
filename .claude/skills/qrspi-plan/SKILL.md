---
name: qrspi-plan
description: QRSPI stage P. Expands the approved outline into a step-by-step, test-first implementation plan. Only when the user runs /qrspi-plan.
argument-hint: "<slug>"
disable-model-invocation: true
---

# Stage P — Plan

Slug: **$ARGUMENTS**. By now every decision is made. The plan is mechanical — it should
hold no surprises for the human.

1. Check that `thoughts/$ARGUMENTS/outline.md` is `status: approved`. If not, stop.
2. Read `outline.md`, `design.md`, and the existing files the outline says it touches.
3. For each outline phase, in order, write checkbox steps:
   - the failing test(s) to write first, and what they assert,
   - the exact file changes, with short code sketches only where an instruction would be
     ambiguous without one,
   - **Success criteria**, split into *Automated* (exact commands from CLAUDE.md) and
     *Manual* (what a human clicks or runs, and what they should see).
4. If a step needs a decision that `design.md` doesn't cover, **don't make it in the plan**.
   List it under "Blocking questions" and stop. Any answer that's system-wide goes back
   into `design.md` first.
5. Write `thoughts/$ARGUMENTS/plan.md` from `template.md` in this skill's directory.
6. Stop. Tell the user to: skim the plan, set `status: approved`, `/clear`, then
   `/qrspi-implement $ARGUMENTS`.
