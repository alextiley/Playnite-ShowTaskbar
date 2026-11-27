---
name: qrspi-structure
description: QRSPI stage S, part 2. Turns the approved design into a short outline of vertical phases with test checkpoints. Only when the user runs /qrspi-structure.
argument-hint: "<slug>"
disable-model-invocation: true
---

# Stage S2 — Structure outline

Slug: **$ARGUMENTS**. Think of this as the C header file for the change: shape and order,
not bodies.

1. Check that `thoughts/$ARGUMENTS/design.md` is `status: approved`. If not, stop.
2. Read `design.md`, `research.md`, and `docs/TDD.md` §7–8 (conventions, testing strategy).
3. Break the work into **vertical phases**. Each phase ends with the system working and
   something new testable end to end. Not horizontal layers ("all the DB, then all the API").
   Usually 2–5 phases.
4. For each phase, write:
   - **Goal** — one sentence.
   - **Touches** — files and modules, marked new or existing.
   - **Shape** — key types, function signatures and interfaces. Signatures only, no bodies.
   - **Test checkpoint** — which tests prove it works, and one manual check a human can do.
5. Write `thoughts/$ARGUMENTS/outline.md` from `template.md` in this skill's directory.
   Aim for under two pages.
6. Post the phase list in chat and ask whether the order and the cut points are right.
   Revise until the user is happy.
7. Stop. Tell the user to: set `status: approved`, `/clear`, then `/qrspi-plan $ARGUMENTS`.
