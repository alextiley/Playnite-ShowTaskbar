---
slug: 000-foundation
stage: questions
status: approved
updated: 2026-11-28
---

# 000-foundation — Questions

## Scope

Choose the stack and build a walking skeleton: a locally built add-on package (`.pext`)
that the owner installs manually into Playnite 10.65 (Desktop mode, Windows 11), that loads
and does nothing visible, and that can be turned off and removed so Playnite behaves exactly
as before. It sets up the build, packaging and (where useful) test commands that later slices
use, and fills in the stack lines of `CLAUDE.md` and the first real version of `docs/TDD.md`.
Covers: FR-4 (install with zero configuration), FR-6 (clean removal), and the §9 constraints
"Delivered as a Playnite add-on", "Playnite 10" and "Distribution" (slices 000–002 part).
Out of scope: any taskbar behaviour (001), system-event resilience (002), publishing (003).

## Open questions for the human

### Q1: Should 000's research also try to answer PRD Q3 (is A2 feasible)?

- **Why it matters:** Q3 is the biggest risk in the PRD and blocks 001. If a fix can't be
  done from inside an add-on without touching taskbar settings, the skeleton is wasted and
  the PRD needs rework. Answering it now costs a few extra research questions; answering it
  in 001 risks building 000 for nothing. The skeleton itself would still contain no taskbar
  code either way.
- **Suggested default:** Yes. Add neutral fact-finding questions about how the Windows 11
  auto-hide taskbar decides to reveal, and known causes of it not revealing, to this slice's
  research. The 000 design then records whether A2 looks feasible.
- **Answer:** Default accepted (2026-11-28).

### Q2: What development tooling do you have, or want to rely on?

- **Why it matters:** It decides the Install/Test/Build commands in `CLAUDE.md` and whether
  Claude can build and test from the terminal unaided. Playnite add-ons traditionally target
  .NET Framework and are often built in Visual Studio.
- **Suggested default:** Everything must build, test and package from the command line
  (Git Bash / `dotnet` CLI) with VS Code as the editor; Visual Studio optional, not required.
- **Answer:** Default accepted (2026-11-28).

### Q3: How should "does nothing visible" be checked in the skeleton?

- **Why it matters:** With no UI, we need some evidence the add-on actually loaded, or the
  install acceptance check proves nothing. FR-4 also says there's nothing to configure, so a
  settings page would be wrong.
- **Suggested default:** Proof of life is (a) the add-on is listed as installed and enabled
  in Playnite's add-ons list and (b) one line in Playnite's log on start-up. No settings page,
  no menu items, no notifications.
- **Answer:** Default accepted (2026-11-28).

### Q4: Is a Playnite restart acceptable when turning the add-on off or removing it?

- **Why it matters:** FR-6 says Playnite must behave "exactly as before" after turning off or
  removal, but doesn't say whether that may need a restart. Playnite's own add-on mechanism
  may require one; if not acceptable, design gets harder.
- **Suggested default:** Yes. A restart after disable/uninstall (and install) is fine, as
  long as Playnite's own add-on mechanism is all the user uses.
- **Answer:** Default accepted (2026-11-28).

### Q5: Does "clean removal" mean no files left on disk?

- **Why it matters:** Playnite may keep a per-add-on data folder after uninstall. If FR-6
  includes the file system, the add-on must avoid writing anything, or we must check what
  Playnite deletes.
- **Suggested default:** FR-6 is about behaviour, not files. The skeleton writes nothing of
  its own to disk anyway (logs go to Playnite's log), so nothing should be left behind.
- **Answer:** Default accepted (2026-11-28).

### Q6: What is the add-on's name, ID, author and licence?

- **Why it matters:** The add-on's ID is hard to change later: changing it after 003 would
  make it a different add-on to Playnite and its add-on browser, breaking upgrades. The
  licence matters before anything is published.
- **Suggested default:** Name "Show Taskbar", ID derived from that (e.g.
  `ShowTaskbar_<suffix>` per Playnite's conventions, to be confirmed by research), author
  "Alex Tiley", MIT licence, version `0.1.0`.
- **Answer:** Default accepted (2026-11-28).

### Q7: Should 000 include an automated test project?

- **Why it matters:** `CLAUDE.md` asks for test-first where logic can be tested off-desktop,
  and needs a `Test:` command. The PRD dropped CI from 000. A test project set up now is
  cheap; adding one later is also cheap but leaves `Test:` empty until then.
- **Suggested default:** Yes, a unit test project with one trivial passing test, run from the
  command line. No CI.
- **Answer:** Default accepted (2026-11-28).

### Q8: Repo hygiene: add `.gitattributes` / `.editorconfig` for LF line endings?

- **Why it matters:** Your global standard is LF everywhere. The repo has neither file yet
  (all current files are LF). Adding them before any source files avoids later churn.
- **Suggested default:** Yes, the skeleton adds both (`* text=auto eol=lf`, binaries marked;
  `.editorconfig` limited to line endings and final newline).
- **Answer:** Default accepted (2026-11-28).

## Assumptions (apply if a question stays unanswered)

- 000 research includes neutral questions on the taskbar reveal mechanism so Q3 can be judged
  early; the skeleton contains no taskbar code.
- Build, test and packaging all run from the command line; Visual Studio is not required.
- Proof of life = listed in Playnite's add-ons, plus one start-up log line. No UI at all.
- A Playnite restart after install, disable or uninstall is acceptable.
- FR-6 is about behaviour; the add-on writes no files of its own.
- Name "Show Taskbar", author Alex Tiley, MIT licence, version 0.1.0; exact ID format follows
  Playnite conventions found in research.
- A unit test project with one trivial test exists; no CI.
- `.gitattributes` and `.editorconfig` (LF) are added before source files.
- Only Playnite 10.65 is targeted; nothing is done for Playnite 11.
