---
title: <Product name> — Technical Design
status: draft
updated: YYYY-MM-DD
---

# <Product name> — Technical Design

> **How to use this doc.** This is the *living* description of how the system is
> built. Slice `000-foundation` creates the first real version; after that, each
> slice's Design stage proposes edits here only for decisions that affect the whole
> system. Slice-specific detail stays in `thoughts/<slug>/design.md`. Requirements
> live in `docs/PRD.md` — reference them by ID rather than restating them.

## 1. Context

<One paragraph linking to the PRD: what the system must do, in technical terms.>

## 2. Architecture overview

<The main components and how they talk to each other.>

```mermaid
flowchart LR
  user[User] --> app[App]
  app --> db[(Data store)]
```

## 3. Tech stack

| Layer | Choice | Why (decision ID) |
|---|---|---|
| Language / runtime | | |
| Framework | | |
| Data store | | |
| Hosting / deploy | | |
| Testing | | |

## 4. Data model

<Core entities, relationships, invariants. Keep it conceptual; the schema lives in code.>

## 5. Interfaces

<Public APIs, events, CLI, integrations with external services.>

## 6. Cross-cutting concerns

- **Auth & permissions:**
- **Errors & logging:**
- **Configuration & secrets:**
- **Security:**
- **Performance budgets:**

## 7. Code organisation & conventions

<Directory layout, module boundaries, naming, patterns to follow and patterns to avoid.>

## 8. Testing strategy

<What gets unit / integration / end-to-end tests, test data approach, the commands CI runs.>

## 9. Environments & deployment

## 10. Decision log

<Append-only. One entry per system-wide decision, usually added at the end of a
Design stage. Never edit an old entry — supersede it with a new one.>

### D-001: <title> — YYYY-MM-DD — slice `000-foundation`

- **Context:**
- **Options considered:**
- **Decision:**
- **Consequences:**

## 11. Open technical questions
