---
slug: 002-survives-system-events
stage: design
status: approved
updated: 2026-11-28
---

# 002-survives-system-events — Design

## Current state

- The add-on sets `NonRudeHWND=1` once on each Playnite WPF window, on `Loaded` plus one
  sweep at construction (`src/ShowTaskbar/WindowWatcher.cs:18-20`,
  `src/ShowTaskbar/RevealFix.cs:23`). It handles no system events, keeps no per-window
  state, never removes the property and logs nothing after start-up (research §1).
- The property lives on Playnite's own window, not in Explorer. No source says whether
  Explorer reads it again after a restart, a sleep or a display change (research §3,
  Unknowns).
- Explorer reads the property only when the window changes state. In 001's spike, setting
  it on an already-maximized window did nothing, and neither did the two invisible ways of
  making Explorer re-check (`SWP_FRAMECHANGED`, a 1 px resize). Only a visible
  restore → re-maximize worked (`thoughts/001-reveal-on-hover/plan.md:83-104`, TDD D-007).
  Q1 rules out any visible change.
- Playnite 10.65 handles none of these system events itself (research §6).

## Desired end state

Covers FR-7, PRD §8 Reliability, PRD §8 Failure mode.

- Each event in scope has a manual check on the shipped 0.3.0 build. Each ends as **pass**
  (the reveal works with no Playnite restart and no window change) or as a **known
  limitation** that names the window change that brings the fix back. The events are:
  - S3 sleep → resume, hibernate → resume (Q2), lock → unlock, sign out → sign in
    (Playnite starts again);
  - Explorer restart;
  - resolution change, scaling change, monitor off → on, HDR toggle, refresh-rate change,
    and a full-screen game that changes resolution and then exits (Q3);
  - maximized → restored → maximized, minimize → restore, and minimize-to-tray →
    restore if enabled (Q7);
  - auto-hide off → on and on → off while Playnite runs (Q5).
- With auto-hide off, the fix has no visible effect (FR-7).
- `extensions.log` gets one Info line per system event seen, with the event name and the
  auto-hide state at that moment. It also logs each recovery attempt and its result (Q6).
- After any error, while Playnite runs, after it exits or crashes, and over a game, the
  taskbar behaves at least as it would without the fix (Q4). No exception reaches
  Playnite.
- Version 0.3.0. The 2-week metric clock starts when the 0.3.0 `.pext` is installed (Q8).

## Decisions

### D1: Measure first, build only for failures

- **Options:** A) First phase: ship the logging (D3) on top of the 0.2.0 behaviour, run the
  event list, and write code only for events that fail. B) Build re-apply handlers for
  every event up front.
- **Chosen:** A. Re-applying a property that is still set changes nothing, so code
  written ahead of a measured failure would have nothing to fix.
- **Decided by:** suggested by Claude, approved by human

### D2: Recovery after a failed event: one invisible retry, then a documented limitation

- **Options:** A) After the event, call `SetWindowPos(SWP_FRAMECHANGED | SWP_NOMOVE |
SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)` on each marked window. If that doesn't
  restore the reveal, record a known limitation. B) Record the limitation with no code.
  C) Look for new invisible triggers, such as moving focus away and back (risks FR-5).
- **Chosen:** A. It costs one P/Invoke and is invisible. 001 tested it only on a window
  that had never been marked, so a marked window may behave differently. Ship it only for
  events where it is shown to work. Where it doesn't, remove it.
- **Conflict:** a known limitation leaves a PRD §8 Reliability Must partly unmet. If any
  event ends as a limitation, Claude proposes a PRD amendment, and the owner decides
  (Q1's answer anticipated this).
- **Decided by:** suggested by Claude, approved by human

### D3: Watch system events with a message hook on Playnite's main window

- **Options:** A) `HwndSource.AddHook` on `Application.Current.MainWindow`, plus
  `WTSRegisterSessionNotification` for lock/unlock. B) `Microsoft.Win32.SystemEvents`.
  C) A hidden top-level window of our own.
- **Chosen:** A. It runs on the UI thread with no extra thread, it is the same pattern
  Playnite's `WindowBase` uses, and a top-level window receives every message we need.
  B adds a background thread, needs handlers removed by hand, ignores
  `PBT_APMRESUMEAUTOMATIC`, and is reported not to fire on manual sleep on Windows 11
  (research §4).
- **Messages:** `TaskbarCreated` (registered), `WM_POWERBROADCAST` (suspend, resume
  automatic, resume suspend), `WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_SETTINGCHANGE`
  (logged with its `lParam` area string), `WM_WTSSESSION_CHANGE` (lock/unlock).
- **Rules:** the hook never sets `handled = true`; it only observes. It is attached when
  the main window gets its HWND and removed at `WM_NCDESTROY` (session notification is
  unregistered there too). Each event is logged together with the auto-hide state
  (`SHAppBarMessage(ABM_GETSTATE)`). Any D2 action is deferred with
  `Dispatcher.BeginInvoke`, never done inside the hook. Everything is in `try/catch`.
- **Testable off-desktop:** a pure function that maps (msg, wParam) to an event name or
  `null`, with NUnit tests written first.
- **Decided by:** suggested by Claude, approved by human

### D4: FR-7: always set the property, whatever the auto-hide setting

- **Options:** A) Always set it, and confirm by hand that it has no visible effect with
  auto-hide off. B) Set it only when `ABM_GETSTATE` reports auto-hide on.
- **Chosen:** A. Under B, turning auto-hide on mid-session (Q5) would need a visible
  nudge, so the reveal would stay broken until the next window change.
- **Open condition (owner observation, unconfirmed):** the owner has seen the taskbar
  shown above a full-screen Playnite window and never dismissing. It isn't known whether
  auto-hide was on or off, or how to reproduce it. That would break FR-7 (auto-hide off)
  or FR-2 and the "never stuck visible" rule (auto-hide on). The measurement phase tries
  to reproduce it first, with auto-hide off and on, and records the auto-hide state in
  the log. **If it reproduces, stop.** Bring the options back to the owner (for example B
  with its Q5 limitation, or removing the property when auto-hide is off) before going
  further. A is not shipped while that sighting is unexplained.
- **Decided by:** suggested by Claude, approved by human with the condition above

### D5: Remove the property when the window is destroyed

- **Options:** A) `RemoveProp(hwnd, "NonRudeHWND")` at `WM_NCDESTROY` for each marked
  window. B) Leave it, as now.
- **Chosen:** A. The `SetProp` docs require it, it is cheap, and it keeps the clean-up
  story simple. This needs a per-window hook, or `Window.Closed` (where the HWND is still
  valid), on every marked window. The plan picks one, and the main-window hook from D3
  can be shared.
- **Decided by:** suggested by Claude, approved by human
- **Amended 2026-11-29 (Phase 2 testing):** `Window.Closed` is not always raised while
  the HWND is valid. ScreenshotHub's viewer is hidden, never closed, until Playnite shuts
  down; its `Closed` then ran after the HWND was destroyed (`RemoveProp` failed with
  1400). `RevealFix.Remove` checks `IsWindow` first and logs Info "already destroyed"
  instead of a Warn; the property was freed with the window. A hidden window keeps the
  property: it is not destroyed, and it needs the property again when re-shown.
  Approved by human (option A over a per-window `WM_NCDESTROY` hook or removing on hide).

### D6: The missing icon: fix TDD §7 now, add the icon in 003

- **Options:** A) Change TDD §7 to say there is no icon yet, and add one in 003, where the
  add-on browser needs it. B) Add an icon in 002.
- **Chosen:** A. An icon isn't part of 002's reliability scope.
- **Decided by:** suggested by Claude, approved by human

## Patterns to follow

- Every entry point catches, logs with a `Show Taskbar:` prefix and degrades
  (`src/ShowTaskbar/RevealFix.cs:15-33`, `ShowTaskbarPlugin.cs:19-36`).
- Win32 declarations only in `src/ShowTaskbar/NativeMethods.cs` (`SetLastError = true`,
  `CharSet.Unicode`).
- Pure logic in plain classes with no Playnite or WPF types, tested first (TDD §8).
- Spike code is marked `// SPIKE` and removed before the phase closes, as in 001.

## Patterns to avoid

- Visible window changes of any kind: state toggles, resizes, hide/show (Q1).
- Polling or timers (PRD §8 idle CPU, TDD §6).
- `SystemEvents` (D3).
- Touching Explorer's windows or taskbar settings, including `ABM_SETSTATE`
  (PRD §4, TDD §5). Auto-hide can be toggled for testing only by hand.
- Handling (swallowing) any message in the hook.

## Out of scope

- Remote Desktop, adding or removing a second monitor (Q3, PRD §4).
- Modern Standby: the dev PC doesn't support it, so it can't be tested (research §12).
- Fullscreen mode in Playnite (PRD §8 Platforms).
- Any settings, UI or notifications (FR-4, Q6).

## Risks

- **Unknown Explorer behaviour.** Any event may turn out to need a visible change. D2
  turns that into a documented limitation and a PRD amendment. It doesn't silently
  deviate.
- **D4 sighting.** If it reproduces, D4 has to be reopened, and FR-7 or Q5 may have to
  give.
- **Hook on the main window only.** Dialogs depend on the main window's hook for event
  notification. If the main window is replaced (unlikely in 10.65), logging and D2 stop.
  The log shows when the hook attaches and detaches.
- **Hibernate is off on the dev PC.** Testing needs `powercfg /h on` (research §12). The
  owner decides whether to leave it on afterwards.
- **No scripted repro for a game that changes resolution.** This needs a real game. The
  plan names one.
- **Intermittent failures** may not show up in one manual pass. The 2-week metric and the
  event log are the backstop (Q6, Q8).

## TDD impact

System-wide decisions, proposed for `docs/TDD.md`, applied only after the owner agrees:

1. **D-010 (new): watch system events through an observe-only `HwndSource` hook on the
   main window; no `SystemEvents`, no visible recovery** (from D1–D3). Context: PRD §8
   Reliability and Q1. Options: hook / `SystemEvents` / own hidden window. Consequences:
   recovery is limited to invisible actions, and events that can't be recovered become
   documented limitations.
2. **D-011 (new): the property is set whatever the auto-hide setting, and removed at
   `WM_NCDESTROY`** (from D4, D5). Consequences: FR-7 depends on the property having no
   effect when auto-hide is off. This entry gets updated if the D4 sighting reproduces.
3. **§2 Architecture:** add a `SystemEventWatcher` bullet (or whatever name the structure
   stage picks): an observe-only hook on the main window that logs events and runs any
   invisible recovery (D-010).
4. **§1 Context:** add one sentence: "As of `002` it logs system events and removes the
   property when a window is destroyed."
5. **§7 Code organisation:** change `icon.png` to "icon.png (added in 003)" (D6).
