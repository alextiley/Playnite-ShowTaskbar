---
slug: 001-reveal-on-hover
stage: questions
status: approved
updated: 2026-11-28
---

# 001-reveal-on-hover — Questions

## Scope

The core fix. On Windows 11 with the taskbar on auto-hide, when Playnite's Desktop-mode
window is maximized and in the foreground, moving the cursor to the bottom screen edge
reveals the taskbar with no perceptible difference from the bare desktop (FR-1). This also
applies when a maximized Playnite dialog is in front (Q3 answer). The
taskbar hides again when the cursor leaves it (FR-2) and stays hidden otherwise (FR-3).
Nothing else about Playnite changes: maximize, restore, minimize, game launch and focus
behave as before (FR-5). When a game or any other window is in front, taskbar behaviour is
exactly what it would be without the fix, and the taskbar never appears over a running game
(FR-8, risk R1). Research must first resolve PRD Q3 / assumption A2: whether this can be done
from inside the add-on without touching taskbar settings. Single monitor, Playnite 10.65.
Covers: FR-1, FR-2, FR-3, FR-5, FR-8.

Out of scope here (slice 002): sleep/resume, Explorer restart, resolution/scaling changes,
maximize→restore→maximize robustness, FR-7 (auto-hide off), and the error fallback.

## Open questions for the human

### Q1: What counts as a "change to Playnite" under FR-5 / G3?

- **Why it matters:** Some candidate mechanisms (TDD §11, 000 design D8) alter Playnite's
  window: a 1 px gap at the screen edge, a resize border style, or a different "maximized"
  shape. These may change things the user can see or feel: a visible 1 px strip of desktop,
  Aero Snap / drag-to-restore behaviour, the window's border, or the Alt+Tab thumbnail.
  Design needs to know which of these rule a mechanism out.
- **Suggested default:** Anything visible or behaviourally different to the user is a
  change and rules the mechanism out (including a 1 px gap). Invisible changes to window
  styles or properties are fine if every FR-5 action behaves the same.
- **Answer:** Default.

### Q2: If the only mechanism that works has a small visible side effect, what then?

- **Why it matters:** The spike may find that only an imperfect option works (e.g. the
  1 px gap). PRD A2 says to come back to the PRD if no mechanism works, but not what to do
  if one works with a trade-off.
- **Suggested default:** Stop and bring the trade-off back to the human at Design, with
  evidence. Don't quietly accept it.
- **Answer:** Default.

### Q3: Do Playnite's own secondary windows count as "Playnite in the foreground"?

- **Why it matters:** Playnite opens other windows on top of the maximized main window:
  Settings, Edit game, add-on dialogs, message boxes, context menus. FR-1 and FR-8 don't
  say whether the reveal should work while one of these has focus.
- **Suggested default:** The reveal must work when the main window is the foreground
  window. With a Playnite dialog in front, either outcome is acceptable (no requirement).
- **Answer:** Playnite's dialogs can also be maximized (full-screen), and the bug must be
  fixed for them too. When a maximized Playnite dialog is the foreground window, FR-1 to
  FR-3 apply to it just as they do to the main window. _(Scope change: FR-1 to FR-3 cover
  any maximized Playnite Desktop-mode window, not only the main window. PRD FR-1 updated
  by the owner on 2026-11-28 to say "any Playnite window".)_

### Q4: What should happen in the gap between clicking Play and the game's window appearing?

- **Why it matters:** During a game launch Playnite often stays in the foreground for a few
  seconds (launchers, splash screens). FR-8 says the fix never makes the taskbar appear over
  a running game, but during this gap no game window is in front yet. It also matters for
  games that run in the background while Playnite is brought back to the front.
- **Suggested default:** Foreground window decides, not "is a game running". If maximized
  Playnite is the foreground window, the reveal works, even while a game is starting or
  running behind it. As soon as any other window (game or launcher) is in front, the fix
  has no effect.
- **Answer:** Default.

### Q5: Which triggers are in scope: mouse only, or also touch and the gamepad-to-mouse mapping?

- **Why it matters:** PRD A3 assumes gamepad-driven cursor movement (JoyXoff) behaves like
  a physical mouse. Touch screens reveal the taskbar by swiping up from the bottom edge, a
  different path.
- **Suggested default:** Mouse cursor only, and the manual check includes the JoyXoff
  cursor to confirm A3. Touch is out of scope.
- **Answer:** Default.

### Q6: Does "no measurable CPU while idle" allow periodic work while Playnite is in the foreground?

- **Why it matters:** Some approaches react to events; others check state on a timer. PRD
  §8 says ~0% CPU "when you're not touching it", and TDD §6 says no polling without a
  justification in a design. Design needs to know whether "idle" means "Playnite in the
  background" or also "Playnite in front but the cursor is still".
- **Suggested default:** Idle covers both. Any timer must be justified in design and must
  show ~0% in Task Manager with Playnite in front and the cursor still.
- **Answer:** Default.

### Q7: Is the taskbar always at the bottom of the screen?

- **Why it matters:** Windows 11 officially only puts the taskbar at the bottom, but
  third-party tweaks move it to the top or sides. FR-1 names the bottom edge.
- **Suggested default:** Bottom only. Other positions are unsupported and untested.
- **Answer:** Default.

### Q8: How should the FR-1 "side-by-side check by eye" be run?

- **Why it matters:** The plan needs a concrete manual test. Without one, "no perceptible
  difference" is open to interpretation (reveal delay, animation, how far down the cursor
  must go).
- **Suggested default:** Compare reveal over the bare desktop and over maximized Playnite,
  ten times each, with the same mouse movement. Pass if the owner can't tell them apart.
- **Answer:** Default.

## Assumptions (apply if a question stays unanswered)

- Q1: any user-visible or behavioural change to Playnite's window rules a mechanism out;
  invisible style/property changes are allowed.
- Q2: a mechanism with a trade-off goes back to the human at Design.
- Q3 (answered): the requirement applies to any maximized Playnite window in front, main
  window or dialog.
- Q4: the foreground window alone decides; launch state doesn't.
- Q5: mouse only; JoyXoff cursor included in the manual check; touch out of scope.
- Q6: idle includes "Playnite in front, cursor still"; no unjustified timers.
- Q7: bottom taskbar only.
- Q8: ten side-by-side reveals, judged by the owner.
- Single monitor, Windows 11, Playnite 10.65 Desktop mode only (PRD §4, §8).
