---
slug: 001-reveal-on-hover
stage: design
status: approved
updated: 2026-11-28
---

# 001-reveal-on-hover — Design

## Current state

- The add-on is a stub that logs one line on start (`src/ShowTaskbar/ShowTaskbarPlugin.cs:8-28`).
  It has no window or taskbar code.
- Every Playnite 10.65 Desktop window uses a `WindowChrome` with `NonClientFrameEdges="None"`:
  the main window through `MainWindowStyle` and the dialogs through `StandardWindowStyle`
  (research §4, §12). `WindowChromeWorker` handles `WM_NCCALCSIZE` so that the client rect equals
  the window rect (research §3).
- None of these windows sets `ResizeMode`, so they already have `WS_THICKFRAME` (research §3, §4).
  The `WS_THICKFRAME` hack from dotnet/wpf#3344 is therefore not expected to help.
- A maximized window hangs about 8 px off each screen edge (research §3, §13). Its client area
  covers the whole screen, which is Explorer's rule for a "full-screen" window (Chen 2025,
  research §2). When that window is on top, the taskbar goes below it in z-order and the 1 px
  auto-hide trigger line is covered (research §1, §2).
- No one has measured whether Playnite's maximized HWND is actually classed as full-screen
  on Windows 11 (research, Unknowns).
- `OnApplicationStarted` runs after the main window has been shown and restored (research §9).
  `WindowPositionHandler` restores a saved maximized state in each window's `Loaded` handler
  (research §4).

## Desired end state

Covers FR-1, FR-2, FR-3, FR-5 and FR-8, on Windows 11, single monitor, Playnite 10.65 Desktop
mode, with auto-hide on:

- With any maximized Playnite window in the foreground (main window or dialog), moving the
  cursor to the bottom edge reveals the taskbar. Ten side-by-side reveals against the bare
  desktop, done with the same mouse movement, can't be told apart (Q8). The check also includes
  the JoyXoff cursor (Q5).
- The taskbar hides when the cursor leaves it, and stays hidden otherwise.
- With any other window in the foreground, including a game, taskbar behaviour is exactly
  what it is without the add-on.
- Nothing visible or behavioural about Playnite changes: no gap, no border change, the same
  maximize, restore, minimize, Aero Snap, game launch and focus behaviour (Q1).
- Task Manager shows about 0% CPU for Playnite when it is in front and the cursor is still (Q6).
- In Fullscreen mode, the add-on does nothing.

## Decisions

### D1: Mechanism, decided by a spike first

- **Options:**
  - A) Set the `NonRudeHWND` window property on each Playnite window. This is the documented
    way to mark a window as never full-screen, and it changes nothing visible. It is read only
    when the window is shown or resized to cover the screen. Firefox reports it was
    "insufficient alone" (not verified).
  - B) Inset the client area by 1 px on the bottom edge while the window is maximized, through
    `WM_NCCALCSIZE` or `WM_GETMINMAXINFO`. This is proven in Chromium, MahApps and Hikari, but
    it may leave a visible 1 px strip, which Q1 rules out. It must also win against
    `WindowChrome`'s own `WM_NCCALCSIZE` handler, so it may need a native subclass.
  - C) `ITaskbarList2::MarkFullscreenWindow(FALSE)`. Its documentation says it does not make
    the Shell treat the window as not full-screen. Rejected.
  - D) Force `Shell_TrayWnd` to be topmost. This fights Explorer and is the likeliest way to
    show the taskbar over a game (R1). Rejected.
- **Chosen:** the first plan phase is a time-boxed, throwaway spike that tries A, then B.
  For each window it logs the style bits, `GetWindowRect` and `GetClientRect`, then runs the
  ten-reveal check.
  - If A passes every criterion in "Desired end state", ship A.
  - If only B works, the spike stops and brings the trade-off back to the human, with
    screenshots of the bottom edge (Q2). B is not adopted silently.
  - If neither works, go back to the PRD (A2, PRD Q3).
  - The spike first confirms the premise: the main window really has `WS_THICKFRAME`, and its
    client rect really covers the screen.
- **Decided by:** suggested by Claude, approved by human

### D2: Which windows get the fix, and how they are found

- **Options:**
  - A) A class handler on `Window.Loaded` (`EventManager.RegisterClassHandler`), plus a sweep
    of `Application.Current.Windows` at start-up.
  - B) `SetWinEventHook(EVENT_OBJECT_SHOW)`, scoped to Playnite's process.
  - C) The main window only.
- **Chosen:** A. It applies to every top-level WPF `Window` in Playnite's process, with no
  filtering by type: Playnite's own dialogs and windows created by other plugins alike (Q3).
  It is event-driven and needs no native hook. C fails FR-1 after Q3, and B adds native
  plumbing that A doesn't need.
- **For the spike to measure:** `Loaded` runs after the window is shown, and Playnite's own
  `Loaded` handler can maximize the window. The spike checks that the mechanism works for the
  main window (already maximized when `OnApplicationStarted` runs) and for a dialog that
  reopens maximized. If either fails, the spike tries prompting Windows to reassess the window,
  for example with `SetWindowPos(SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER |
SWP_NOACTIVATE)`. Whatever works is recorded in `plan.md`.
- **Decided by:** suggested by Claude, approved by human

### D3: A static fix, with no foreground tracking

- **Options:**
  - A) Static: mark each window once and let Explorer's own foreground and z-order logic do
    the rest.
  - B) Track the foreground window with `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` and switch
    the fix on and off.
- **Chosen:** A. The fix changes only how Playnite's own windows are classified. When another
  window is in front, Playnite isn't the top window, so FR-8 and Q4 hold by construction.
  There are no timers or hooks, so idle CPU stays at about 0% (Q6). B is reconsidered only if
  the spike shows the fix affects the taskbar while another window is in front.
- **Decided by:** suggested by Claude, approved by human

### D4: Inert outside Desktop mode

- **Options:** A) Do nothing unless `PlayniteApi.ApplicationInfo.Mode == ApplicationMode.Desktop`.
  B) Apply in every mode.
- **Chosen:** A. Fullscreen mode is a PRD non-goal, and FR-5 says nothing else should change.
- **Decided by:** suggested by Claude, approved by human

### D5: Code shape

- **Options:** A) Three pieces: `ShowTaskbarPlugin` (lifecycle and the mode check),
  `WindowWatcher` (the WPF glue from D2), and `NativeMethods` (P/Invoke). Any pure decision
  logic goes in a plain class with NUnit tests. B) Everything in the plugin class.
- **Chosen:** A, kept small. With mechanism A there is little pure logic, so there may be few
  unit tests. That is acceptable under CLAUDE.md ("tests where they earn their keep").
- **Decided by:** suggested by Claude, approved by human

## Patterns to follow

- Catch, log and degrade in every handler. No exception may escape into Playnite
  (TDD §6, as in `ShowTaskbarPlugin.OnApplicationStarted`).
- Use `LogManager.GetLogger()` for logging (`ShowTaskbarPlugin.cs:10`). The spike's
  diagnostic logs go to `extensions.log`.
- Get an HWND with `new WindowInteropHelper(window).Handle`, as Playnite does
  (`PN@10.65:source/Playnite/Controls/WindowBase.cs:251-253`).
- Reference only `Playnite.SDK`, never `Playnite` or `Playnite.Common` (TDD §7). Reach windows
  through WPF's `Application.Current`, not Playnite's internal `WindowManager`.
- Manual checks follow Q8: ten reveals over the bare desktop and ten over maximized Playnite.

## Patterns to avoid

- Polling or timers (TDD §6, Q6).
- Reflection into WPF internals, such as the dotnet/wpf#3344 `_Style` hack.
- Changing taskbar settings or Explorer's windows (PRD §4, D1-D).
- Changing Playnite window styles, sizes or templates beyond what the chosen mechanism needs.

## Out of scope

- Slice 002: sleep and resume, Explorer restart, resolution or scaling changes, robustness of
  maximize → restore → maximize, FR-7 (auto-hide off) and the error fallback. The spike may
  note what it sees about these, but 001 does not fix them.
- Multiple monitors, a taskbar at any edge other than the bottom (Q7), touch input (Q5), and
  Fullscreen mode.

## Risks

- **A fails, B leaves a gap.** If so, we have to choose between a visible strip and no fix
  (handled by D1's stop rule).
- **Timing of `NonRudeHWND`:** it may be ignored on windows that are already shown (D2's
  reassess step).
- **R1, the taskbar over a game:** reduced by D3, which leaves Explorer's foreground logic
  alone. FR-8 is checked by hand with a windowed game and a full-screen game in front.
- **Windows 11 build drift:** the "rude window" rule is reverse engineered only on build 22000. Record the owner's build in the spike results.
- **Hook order** (if B is needed): `WindowChrome` marks `WM_NCCALCSIZE` as handled. Our
  `HwndSource` hook may never see it, so B may need a native subclass.

## TDD impact

System-wide decisions. The exact edits to `docs/TDD.md` are listed below and are applied
only after the human agrees.

1. **§2 Architecture overview:** replace the line "The window and taskbar mechanism is decided
   in `001-reveal-on-hover`." with:
   > - **WindowWatcher** finds every top-level WPF window in Playnite's process, through a
   >   `Window.Loaded` class handler plus a start-up sweep, and applies the reveal mechanism
   >   to it once (D-007, D-008, D-009). Desktop mode only.
2. **§5 Interfaces, Windows:** replace "none yet (001)." with "window properties or messages
   on Playnite's own HWNDs, as chosen by D-007. Never on Explorer's windows, never taskbar
   settings."
3. **§11:** remove both open questions; they are answered by D-007 and D-009.
4. **§10 Decision log:** add
   - **D-007: The reveal mechanism is decided by a spike: `NonRudeHWND` first, then a bottom
     client inset only with the human's approval** (2026-11-28, `001-reveal-on-hover`).
     Context: research §2–§7. Options: `NonRudeHWND`, a client inset, `MarkFullscreenWindow`,
     `Shell_TrayWnd` z-order. Consequences: any visible trade-off goes back to the human. This
     entry is updated with the spike's outcome.
   - **D-008: Find windows with a `Window.Loaded` class handler plus a start-up sweep; every
     WPF window in the process; Desktop mode only** (2026-11-28, `001-reveal-on-hover`).
     Consequences: plugin-created windows are covered, and there is no native window hook.
   - **D-009: The fix is static, with no foreground tracking or polling** (2026-11-28,
     `001-reveal-on-hover`). Consequences: FR-8 relies on Explorer's own z-order logic. This
     is reconsidered only if the spike shows leakage.
