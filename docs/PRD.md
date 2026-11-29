---
title: Taskbar reveal over maximized Playnite
owner: Alex Tiley
status: approved # draft | in review | approved
updated: 2026-11-29
---

# Taskbar reveal over maximized Playnite — Product Requirements

> **How to use this doc.** Describe outcomes, not implementation. This is the
> _destination_; how we get there is decided in `docs/TDD.md` and the per-slice
> `design.md` files. If you catch yourself naming a database or framework here, ask
> whether it's a real constraint (keep it, under Constraints) or a design choice
> (leave it out). Leave sections empty rather than padding them — `/prd` will
> interview you about the gaps.

## 1. Problem statement

On **Windows 11**, when Playnite's **Desktop mode** window is maximized and the taskbar is set to **auto-hide**, moving the mouse cursor to the bottom edge of the screen does not reveal the taskbar. This happens consistently in daily use. It was reported on Playnite's GitHub several years ago ([issue #1106](https://github.com/JosefNemec/Playnite/issues/1106), with linked duplicates from other affected users). The maintainer could not find a fix and closed it as "Won't fix", so it is not expected to be fixed in Playnite itself.

## 2. Why now / background

The bug was reported in issue #1106 and closed as "Won't fix", so no upstream fix is coming. Nothing external has changed. The motivation is that it's a daily frustration.

It only happens when Playnite itself is the foreground window. With another maximized window in front (e.g. Google Chrome), the taskbar reveals normally.

**Today's workarounds:** on a keyboard, press the Windows key. On a gamepad, use a button combo mapped in JoyXoff that opens the Alt+Tab switcher. Both work, but both are a detour: the user has to stop and remember the workaround instead of reaching for the taskbar as they do everywhere else.

## 3. Goals

- **G1:** With Playnite maximized in Desktop mode, moving the cursor to the bottom edge reveals the taskbar with no perceptible difference from doing the same over the bare desktop, judged by a side-by-side check by eye.
- **G2:** The taskbar stays hidden until the cursor reaches the bottom edge, and hides again when the cursor leaves it, as Windows normally does.
- **G3:** Nothing else about Playnite changes. Maximize, restore, game launches and window focus behave as before.

## 4. Non-goals

- **Playnite Fullscreen mode.** Only Desktop mode is in scope.
- **Windows 10 and earlier.** Not tested and not supported.
- **Playnite 11.** It is not yet supported, so compatibility with it is out of scope until it is.
- **Fixing Playnite itself.** No upstream patch and no fork of Playnite.
- **Other applications.** This product does not fix taskbar auto-hide bugs in other apps, including the opposite bug in WhatsApp Beta, where a maximized window stops the taskbar from hiding.
- **Changing the user's taskbar settings.** Auto-hide stays on. The product must not turn it off, even temporarily, as a workaround.
- **Multiple monitors (for now).** Only single-monitor setups are tested. Whether the bug and the fix apply to a secondary monitor's taskbar is unknown (see §12).

## 5. Users

| Persona                          | Who they are                                                                                          | What they're trying to get done                                                           | What they care about most                                                                                      |
| -------------------------------- | ----------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| **The owner (v1)**               | Uses Playnite in Desktop mode, maximized, on a single-monitor Windows 11 PC with an auto-hide taskbar | Reach the taskbar (Start, tray, other apps) with the mouse without un-maximizing Playnite | The taskbar behaves exactly as it does over any other window, and nothing else in Playnite changes             |
| **Other affected users (later)** | People from issue #1106 and its duplicates                                                            | Same as above                                                                             | Served by the public release (003), not by v1. They need to find it, install it and have it work without help. |

## 6. User journeys

### J1: Reach the taskbar while browsing the library

Playnite is maximized in Desktop mode. The owner moves the cursor to the bottom edge, the taskbar appears, and they click Start, the tray or another app. When the cursor moves away, the taskbar hides again.

## 7. Functional requirements

| ID   | Requirement                                                        | Priority | Acceptance criteria                                                                                                                                                                                                                                                                                                         |
| ---- | ------------------------------------------------------------------ | -------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| FR-1 | Taskbar reveals at the bottom edge over maximized Playnite windows | Must     | **Given** Windows 11 with auto-hide on and any Playnite window maximized in Desktop mode as the foreground window, **when** the cursor reaches the bottom edge, **then** the taskbar appears with no perceptible difference from the bare desktop (G1)                                                                      |
| FR-2 | Taskbar hides again normally                                       | Must     | **Given** the taskbar was revealed via FR-1, **when** the cursor leaves the taskbar, **then** it hides as it does over any other window                                                                                                                                                                                     |
| FR-3 | Taskbar stays hidden otherwise                                     | Must     | **Given** Playnite is maximized, **when** the cursor is anywhere except the bottom edge, **then** the taskbar stays hidden (G2)                                                                                                                                                                                             |
| FR-4 | Works with zero configuration                                      | Must     | **Given** the fix is newly installed, **then** FR-1 to FR-3 hold without the user changing any setting. The fix has nothing for the user to configure.                                                                                                                                                                      |
| FR-5 | No other change to Playnite                                        | Must     | Maximize, restore, minimize, game launch and window focus behave the same with the fix active and inactive (G3)                                                                                                                                                                                                             |
| FR-6 | Clean removal                                                      | Must     | **Given** the fix is turned off or removed, **then** Playnite and the taskbar behave exactly as they did before it was installed                                                                                                                                                                                            |
| FR-7 | Inert when auto-hide is off                                        | Should   | **Given** auto-hide is off, **then** the fix has no visible effect                                                                                                                                                                                                                                                          |
| FR-8 | No effect when another window is in front                          | Must     | **Given** Playnite is maximized and another window (a game, fullscreen or windowed, or any other app) is in the foreground, **when** the cursor reaches the bottom edge, **then** taskbar behaviour is exactly what it would be without the fix. In particular, the fix never makes the taskbar appear over a running game. |

## 8. Non-functional requirements

- **Performance:** No noticeable effect on Playnite's responsiveness, and no measurable CPU use while idle (Task Manager shows ~0% for Playnite when you're not touching it, same as without the fix).
- **Reliability (all Must):** Keeps working, with no Playnite restart, after:
  - Windows **sleep and resume**
  - **Explorer restarting**, which happens when the taskbar crashes or after some Windows updates
  - **Screen resolution or scaling changes**
  - Playnite going **maximized → restored → maximized** again
- **Failure mode:** If the fix hits an error, Playnite keeps running, and the worst outcome is that the original bug returns. It never crashes Playnite and never leaves the taskbar stuck visible.
- **Logging (public release):** The fix writes one line to Playnite's log at start-up, naming its version. After that it writes only when something goes wrong or looks likely to (for example, a sign that a Playnite update has broken the fix, R4), with enough detail to report the problem. Normal operation, including every event in Reliability above, adds nothing more. Verbose diagnostics are allowed only in the owner's trial builds (000–002) and never ship publicly.
- **Security & privacy:** It handles no user data and makes no network calls.
- **Platforms / environments:** Windows 11, single monitor, Playnite 10.65 Desktop mode.
- **Scale / accessibility:** Not applicable.

## 9. Constraints & assumptions

- **Constraints** (fixed — budget, deadlines, mandated tech, team skills):
  - **Delivered as a Playnite add-on.** Users install it through Playnite's add-on mechanism, and it runs only while Playnite is running. A fix in any other form, such as a standalone background tool, is out of scope.
  - **Playnite 10.** Must work on Playnite 10.65, the current stable release. Earlier 10.x releases are not tested.
  - **Distribution.** Slices 000–002: a locally built add-on package (`.pext`) that the owner installs manually. Final deliverable (003): each release is published both on GitHub Releases and in Playnite's add-on browser.
- **Assumptions** (each one is a risk until verified):
  - **A1:** The bug occurs only when Playnite is the foreground, maximized Desktop-mode window. This is observed: it doesn't occur with Chrome in front.
  - **A2:** **Verified (001, 2026-11-28).** It can be fixed from inside a Playnite add-on **without** changing the user's taskbar settings. Auto-hide stayed on throughout, and no taskbar setting was touched. Tested on Windows 11 build 26320 with Playnite 10.65 only.
  - **A3:** **Verified (001, 2026-11-28).** Cursor movement from a gamepad-to-mouse mapping (JoyXoff) triggers the reveal the same way a physical mouse does.

## 10. Success metrics

| Metric                                                                          | Current baseline | Target                          | How we'll measure         |
| ------------------------------------------------------------------------------- | ---------------- | ------------------------------- | ------------------------- |
| Times the owner has to work around a hidden taskbar while Playnite is maximized | Daily            | Zero over 2 weeks of normal use | The owner's own daily use |

## 11. Delivery slices

| Slug                       | Slice                                                                                                                                                                                                                                                                                                                                                                                                                          | Covers                                | Status      |
| -------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------- | ----------- |
| 000-foundation             | Stack choice and walking skeleton: a locally built package that installs into Playnite 10.65, does nothing visible, and can be turned off and removed cleanly.                                                                                                                                                                                                                                                                 | FR-4 (install), FR-6                  | completed   |
| 001-reveal-on-hover        | The core fix. The taskbar reveals at the bottom edge and hides again over maximized, foreground Playnite. No effect when a game or any other window is in front. Confirmed A2 and closed R1.                                                                                                                                                                                                                                   | FR-1, FR-2, FR-3, FR-5, FR-8          | completed   |
| 002-survives-system-events | Keeps working after sleep/resume, an Explorer restart, a resolution or scaling change, and maximize→restore→maximize. Errors fall back to the original bug and never leave the taskbar stuck visible. Inert when auto-hide is off. The 2-week success metric starts once this ships. Like 000 and 001, this build logs routine events for the trial; they don't ship publicly (see 003).                                       | FR-7, §8 Reliability, §8 Failure mode | in trial    |
| 003-public-release         | Publish the finished fix through both channels in §9 Distribution, offering the same version on each, as a production release: no trial or development-only behaviour, and logging as §8 Logging describes. Starts after 002's 2-week success metric is met. Before each release, the reveal check (FR-1, FR-8) is re-run on the then-current Windows 11 and Playnite 10.x, and the release doesn't ship if it fails (R3, R4). | §9 Distribution, §8 Logging, R3, R4   | not started |

## 12. Risks & open questions

| #   | Question / risk                                                                                                                                                                      | Owner          | Resolved?                                                                                                                   |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------- | --------------------------------------------------------------------------------------------------------------------------- |
| Q1  | Does the bug occur on Windows 10?                                                                                                                                                    | Owner          | No (not blocking)                                                                                                           |
| Q2  | Does the bug, and the fix, apply to a secondary monitor's taskbar?                                                                                                                   | Owner          | No (not blocking)                                                                                                           |
| Q3  | Is A2 true: can this be fixed within the §9 constraints without touching taskbar settings?                                                                                           | Research stage | Yes (001, 2026-11-28): see A2                                                                                               |
| Q4  | Will it work on Playnite 11 once that's supported?                                                                                                                                   | Owner          | No (not blocking)                                                                                                           |
| R1  | The fix makes the taskbar appear over a running game, breaking FR-8                                                                                                                  | Design stage   | Yes (001, 2026-11-28). With a windowed game or a full-screen game in front, the taskbar behaved as it does without the fix. |
| R2  | A listing in Playnite's add-on browser depends on its maintainers accepting it. 003 can't finish until they do.                                                                      | Owner          | No                                                                                                                          |
| R3  | A Windows update brings the bug back. The fix relies on Windows behaviour that isn't documented and was tested on one build (26320).                                                 | Owner          | No                                                                                                                          |
| R4  | A Playnite update brings the bug back. The fix depends on the order in which Playnite opens and maximizes its main window at start-up. A later 10.x release could change that order. | Owner          | No                                                                                                                          |

## 13. Glossary

| Term              | Meaning                                                                      |
| ----------------- | ---------------------------------------------------------------------------- |
| Desktop mode      | Playnite's standard windowed library view, as opposed to Fullscreen mode     |
| Fullscreen mode   | Playnite's TV/gamepad-oriented interface. Out of scope.                      |
| Auto-hide taskbar | The Windows 11 setting "Automatically hide the taskbar"                      |
| Foreground window | The window that currently has focus and receives input                       |
| Reveal            | The taskbar sliding into view when the cursor reaches the bottom screen edge |

## Revision history

| Date       | Change                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| ---------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 2026-11-27 | First draft, completed via `/prd` interview: all sections filled, delivery slices 000–002                                                                                                                                                                                                                                                                                                                                                 |
| 2026-11-28 | Back to draft. Dropped CI/test mention from 000; added public release (slice 003, distribution constraint); renamed to a solution-neutral title; removed install journeys (covered by FR-4, FR-6, §9 Distribution); FR-4 to FR-8 reworded to say "the fix" instead of "the add-on"; §5 persona no longer names the add-on browser; §11 slices 000/003 and §12 Q3 reworded without naming the add-on; added R2 (add-on browser acceptance) |
| 2026-11-28 | Explicitly outlined that the bug affects any maximized Playnite window, and not only the main window.                                                                                                                                                                                                                                                                                                                                     |
| 2026-11-28 | Back to draft. Updated after the 001 spike and implementation: A2 and A3 verified; Q3 and R1 resolved; added R3 (Windows update) and R4 (Playnite update); 001 marked completed; 003 re-runs the reveal check before each release                                                                                                                                                                                                         |
| 2026-11-29 | Back to draft. Added §8 Logging (public release logs one start-up line, then failures and warning signs only); trial builds 000–002 may log routine events; 003 ships as a production release; 002 marked in trial                                                                                                                                                                                                                        |
