---
name: qrspi-questions
description: QRSPI stage Q. Turns one PRD slice into open questions for the human and neutral research questions. Only when the user runs /qrspi-questions.
argument-hint: "<slug>"
disable-model-invocation: true
---

# Stage Q — Questions

Slug: **$ARGUMENTS**. Artifacts go in `thoughts/$ARGUMENTS/`.

Your job is to surface what we don't know. You are **not** designing or solving anything.
Do **not** read source code in this stage — questions should come from the requirements,
not from whatever happens to be in the code.

1. Read `docs/PRD.md` and, if present, `docs/TDD.md`. Find this slug in PRD
   §11 Delivery slices. If it isn't there, ask the user which FR IDs it covers and stop.
2. Write `thoughts/$ARGUMENTS/questions.md` from `template-questions.md` in this skill's
   directory:
   - **Scope** — the slice restated in one paragraph, with FR IDs.
   - **Open questions for the human** — product ambiguities, edge cases, conflicts between
     requirements, choices only a human can make. Each with *why it matters* and a
     *suggested default*.
   - **Assumptions** — what you'd assume if a question goes unanswered.
3. Write `thoughts/$ARGUMENTS/research-questions.md` from `template-research-questions.md`:
   5–15 questions about how things **are**, never how they **should be**. A researcher who
   reads only this file must not be able to tell what we plan to build.
   - Good: "How is configuration loaded at startup, and where are defaults defined?"
   - Bad: "Where should the rate-limit setting go?" — leaks the plan.
   - For greenfield work, ask about libraries, platform limits, APIs and prior art
     ("What session-storage options does <framework> support, and what are their limits?").
4. Show the user the open questions in chat. Record their answers in `questions.md`;
   anything unanswered stays listed with its default.
5. Stop. Tell the user to: check `research-questions.md` for leaks, set `status: approved`
   on both files, `/clear`, then run `/qrspi-research $ARGUMENTS`.
