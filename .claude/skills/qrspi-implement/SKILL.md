---
name: qrspi-implement
description: QRSPI stage I. Implements exactly one phase of an approved plan, test-first, then stops for human code review. Only when the user runs /qrspi-implement.
argument-hint: "<slug> [phase number]"
disable-model-invocation: true
---

# Stage I — Implement one phase

Arguments: **$ARGUMENTS** — the slug, then optionally a phase number. With no phase number,
take the first phase that still has unticked steps.

1. Check that `thoughts/<slug>/plan.md` is `status: approved` and has no Blocking
   questions. If not, stop.
2. Read `plan.md` and the files the phase touches. Read `design.md` only if a step is unclear.
3. For each step in the phase:
   - write the test, run it, and **confirm it fails for the right reason**,
   - write the minimum code to make it pass,
   - tick the checkbox in `plan.md`.
4. Run every automated success criterion for the phase. Fix failures that are inside
   the phase's scope.
5. If reality doesn't match the plan (a file isn't where the plan expects, an API behaves
   differently, a test can't pass without a design change): **stop**. Explain the
   mismatch and propose an amendment to `plan.md` (or `design.md`). Wait for the user.
6. Out-of-scope issues you notice go under "Follow-ups" in `plan.md`. Don't fix them.
7. Finish with:
   - files changed, each with a one-line reason,
   - **where the user should start reading the diff** and what deserves the closest look,
   - the manual checks to run,
   - a suggested commit message.
   Then stop. Don't start the next phase; the user reviews the code first.
