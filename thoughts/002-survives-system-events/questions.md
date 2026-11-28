---
slug: 002-survives-system-events
stage: questions
status: approved
updated: 2026-11-28
---

# 002-survives-system-events — Questions

## Scope

Make the reveal fix from `001-reveal-on-hover` reliable over time, with no Playnite
restart. It must keep working after Windows sleep and resume, an Explorer restart, a
screen resolution or scaling change, and Playnite going maximized → restored → maximized
(PRD §8 Reliability, all Must). When the fix hits an error, Playnite keeps running, the
worst outcome is the original bug, and the taskbar is never left stuck visible (PRD §8
Failure mode). With auto-hide off, the fix has no visible effect (FR-7, Should). The
2-week success metric (PRD §10) starts once this slice ships. Single monitor, Windows 11,
Playnite 10.65 Desktop mode only. Covers: FR-7, §8 Reliability, §8 Failure mode.

Known context from 001 (TDD D-007): the mechanism only takes effect if applied before a
window maximizes. On an already-maximized window, Windows ignores it until the next state
change, and a visible re-maximize "nudge" was rejected in 001.

## Open questions for the human

### Q1: If an event (e.g. Explorer restart) can only be recovered with a visible window change, is that acceptable?

- **Why it matters:** 001 rejected a visible re-maximize nudge at start-up. If research
  shows Explorer forgets the window's status after a restart and only a state change makes
  it re-check, the choice is between a brief visible flicker of Playnite's window and
  leaving the bug in place until the user restores and re-maximizes by hand.
- **Suggested default:** A brief visible change is acceptable **only** as recovery after a
  rare system event (Explorer restart, display change), never during normal use, and only
  if Playnite is the foreground window at that moment. Design brings the options back for
  a decision.
- **Answer:** No. No visible change to Playnite's window, even as recovery after a rare
  system event. If an event can only be recovered with a visible change, the fix stays
  inactive until the window's state next changes for another reason (for example, the user
  restores and re-maximizes it), and Design must say so.

### Q2: Which "sleep" variants count?

- **Why it matters:** Windows 11 PCs may use Modern Standby (S0) or classic S3 sleep, and
  hibernate and Fast Startup behave differently again. Testing each costs time, and some
  may not be available on the owner's PC.
- **Suggested default:** Whatever "Sleep" does on the owner's PC, plus hibernate if it's
  enabled. Lock screen / sign-out-and-back-in are covered only if they come for free.
- **Answer:** In scope: whatever Sleep does on the owner's PC, hibernate, lock screen and
  unlock, and sign out and back in. (Sign-out ends Playnite, so that case is covered by
  Playnite starting again in the new session.)

### Q3: Do other display events count as a "resolution or scaling change"?

- **Why it matters:** The PRD names resolution and scaling. Similar events — monitor
  turned off and on, HDR toggle, refresh-rate change, a game changing resolution and
  exiting, Remote Desktop connect/disconnect — also resize the desktop and may disturb the
  fix. A game that changes resolution and then exits is likely the most common in daily use.
- **Suggested default:** In scope: resolution change, scaling change, and a full-screen
  game that changes resolution then exits. Out of scope: Remote Desktop, adding or removing
  a monitor (PRD §4 single monitor).
- **Answer:** All the listed events except Remote Desktop: resolution change, scaling
  change, monitor turned off and on, HDR toggle, refresh-rate change, and a full-screen
  game that changes resolution then exits. Remote Desktop is out of scope. Adding or
  removing a second monitor stays out of scope (PRD §4).

### Q4: What exactly does "never leaves the taskbar stuck visible" mean?

- **Why it matters:** Stuck visible could mean the taskbar stays shown over Playnite when
  the cursor isn't at the bottom edge, or stays shown after the add-on is disabled or
  Playnite exits, or stays over a game (FR-8). Each needs a different check.
- **Suggested default:** All three: after any error, while Playnite runs, after Playnite
  exits or crashes, and over a game, the taskbar behaves at least as it would without the
  fix. A taskbar that won't reveal (the original bug) is the acceptable worst case.
- **Answer:** Default accepted.

### Q5: Should auto-hide being turned on or off while Playnite is running be handled?

- **Why it matters:** FR-7 says the fix is inert with auto-hide off. The user could toggle
  auto-hide mid-session. If the fix only takes effect when a window maximizes (D-007),
  turning auto-hide on mid-session might leave the bug in place until the next maximize.
- **Suggested default:** Yes, a mid-session toggle in either direction is in scope: off →
  no visible effect; on → the reveal works, accepting the same recovery rules as Q1.
- **Answer:** Default accepted.

### Q6: When the fix degrades, how should it be visible to the owner?

- **Why it matters:** The 2-week metric relies on the owner noticing failures. A silent
  failure that only shows in `extensions.log` makes it hard to tell "fix broke after an
  event" from "Windows changed".
- **Suggested default:** Log only (`extensions.log`), with a line for each system event
  seen and each recovery attempt and its result. No UI, notifications or settings (FR-4).
- **Answer:** Default accepted.

### Q7: Is maximized → restored → maximized already done?

- **Why it matters:** 001's design relies on Windows re-checking the window on each state
  change, so this case may already work. If it does, 002 only needs to verify it, not build
  anything.
- **Suggested default:** Treat it as verify-only: a manual check in 002's plan, with code
  only if the check fails. Also check minimize → restore and Playnite's own
  minimize-to-tray if it's enabled.
- **Answer:** Default accepted.

### Q8: How should the 2-week metric period be handled?

- **Why it matters:** The PRD says it starts once this slice ships. A fix needed mid-period
  (say, after a Windows update, R3) raises whether the clock restarts.
- **Suggested default:** The clock starts when the 002 `.pext` is installed. Any failure
  restarts it after the fix ships. Record the start date in the PRD §10 or `plan.md`.
- **Answer:** Default accepted.

## Assumptions (apply if a question stays unanswered)

- Single monitor only; multi-monitor and monitor hot-plug stay out of scope (PRD §4).
- No settings, UI or notifications are added (FR-4).
- No polling loops; any recovery is driven by events (PRD §8 idle CPU, TDD §6).
- Taskbar settings and Explorer's windows are never changed (PRD §4, TDD §5).
- Every event handler catches and logs; nothing escapes into Playnite (TDD §6).
- Each reliability case gets a manual check in the plan; logic that can run off-desktop
  gets unit tests first.
- Version bumps to 0.3.0 when the slice ships.
- Q4–Q8 use their suggested defaults (accepted by the owner, 2026-11-28).
