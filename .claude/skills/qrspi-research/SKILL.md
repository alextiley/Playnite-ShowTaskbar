---
name: qrspi-research
description: QRSPI stage R. Answers the approved research questions with facts and evidence, in an isolated context. Only when the user runs /qrspi-research.
argument-hint: "<slug>"
disable-model-invocation: true
context: fork
agent: qrspi-researcher
---

# Stage R — Research

Slug: **$ARGUMENTS**.

1. Read `thoughts/$ARGUMENTS/research-questions.md`. If it doesn't exist, or its
   frontmatter isn't `status: approved`, stop and report that.
2. That file is your entire brief. Do not open any other file under `thoughts/`, or
   `docs/PRD.md` / `docs/TDD.md`.
3. Answer every question. For each one, search widely first (Grep/Glob across the repo;
   official docs on the web), then read the most relevant sources closely.
   For an empty or near-empty repo, say so once and answer from external sources.
4. Write `thoughts/$ARGUMENTS/research.md` using `.claude/skills/qrspi-research/template.md`.
   Facts and evidence only — no recommendations.
5. Return a summary of at most 8 lines: questions answered, questions left Unknown, and
   anything surprising.
