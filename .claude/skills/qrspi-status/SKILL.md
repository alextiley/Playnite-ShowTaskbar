---
name: qrspi-status
description: Shows where every QRSPI slice is, by reading artifact frontmatter in thoughts/. Use when the user asks about QRSPI progress, what's next, or runs /qrspi-status.
---

# QRSPI status

1. List the folders in `thoughts/`. For each, read the frontmatter of `questions.md`,
   `research-questions.md`, `research.md`, `design.md`, `outline.md` and `plan.md`
   (whichever exist). In `plan.md`, count ticked and unticked checkboxes per phase.
2. Compare with the Delivery slices table in `docs/PRD.md` to find slices not started yet.
3. Reply with one table — slug, current stage, status, plan progress — followed by the
   single command the user should run next. Read only; change nothing.
