---
name: qrspi-design
description: QRSPI stage S, part 1. A back-and-forth design discussion producing a short design.md and any system-wide updates to docs/TDD.md. Only when the user runs /qrspi-design.
argument-hint: "<slug>"
disable-model-invocation: true
---

# Stage S1 — Design discussion

Slug: **$ARGUMENTS**. This is the highest-leverage stage: the human resteers here cheaply,
before any code exists. Treat it as a conversation, not a document dump.

1. Check that `thoughts/$ARGUMENTS/questions.md` and `research.md` are `status: approved`.
   If not, stop and say which is missing.
2. Read `docs/PRD.md` (only the FRs this slice covers), `docs/TDD.md`, `questions.md`,
   `research.md`, and the code files that `research.md` cites.
3. **Before writing anything**, post in chat:
   - the current state in 2–4 sentences,
   - the desired end state in observable terms,
   - a numbered list of the real design decisions. For each: 2–3 options, the trade-offs,
     and your recommendation with one line of reasoning.
   Then ask the user to choose or push back. **Wait for the answer.**
4. Iterate until each decision is settled. If the user's choice conflicts with the PRD,
   the TDD, or the research, say so plainly.
5. Write `thoughts/$ARGUMENTS/design.md` from `template.md` in this skill's directory.
   Keep it **under ~200 lines**. If it won't fit, the slice is too big — propose a split.
6. Under "TDD impact", list which decisions are system-wide. For each, propose the exact
   edit to `docs/TDD.md` (a Decision log entry plus any section it changes). Apply only
   after the user agrees.
   For `000-foundation`, this stage *creates* the first real `docs/TDD.md`: stack,
   architecture sketch, code layout, testing strategy.
7. Stop. Tell the user to: read `design.md`, set `status: approved`, `/clear`, then run
   `/qrspi-structure $ARGUMENTS`.
