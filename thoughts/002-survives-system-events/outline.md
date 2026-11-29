---
slug: 002-survives-system-events
stage: structure
status: approved
updated: 2026-11-28
---

# 002-survives-system-events — Structure outline

Phase 1 measures (design D1). Phase 3 exists only for events that fail in Phase 1. If every
event passes, Phase 3 shrinks to "no code" and its manual list moves to Phase 4.

**Stop rule (design D4):** if Phase 1 reproduces the owner's "taskbar stuck visible over
full-screen Playnite" sighting, implementation stops there and D4 goes back to the owner.

## Phase 1: Observe and log system events, then measure

- **Goal:** `extensions.log` gets one Info line per system event, with the auto-hide state,
  and the owner runs the full event list against the 0.2.0 behaviour and records pass/fail.
- **Touches:**
  - `src/ShowTaskbar/SystemEventClassifier.cs` (new, pure)
  - `src/ShowTaskbar/SystemEventWatcher.cs` (new)
  - `src/ShowTaskbar/NativeMethods.cs` (existing)
  - `src/ShowTaskbar/ShowTaskbarPlugin.cs` (existing): attaches the watcher to the main window
  - `tests/ShowTaskbar.Tests/SystemEventClassifierTests.cs` (new, written first)
  - `thoughts/002-survives-system-events/plan.md` (measurement results table)
- **Shape:**

  ```
  internal static class SystemEventClassifier          // no WPF, no Playnite types
      string Classify(int msg, IntPtr wParam, int taskbarCreatedMsg);
          // -> "TaskbarCreated" | "Suspend" | "ResumeAutomatic" | "ResumeSuspend"
          //    | "DisplayChange" | "DpiChanged" | "SettingChange" | "SessionLock"
          //    | "SessionUnlock" | null (everything else)
      bool IsAutoHide(uint abmState);                  // ABS_AUTOHIDE bit

  internal sealed class SystemEventWatcher
      SystemEventWatcher(Action<string> onEvent);      // onEvent: no-op until Phase 3
      void Attach(Window main);   // HwndSource.AddHook + WTSRegisterSessionNotification;
                                  // logs "hook attached"; idempotent; try/catch
      void Detach();              // at WM_NCDESTROY: RemoveHook + WTSUnRegister...; logs "detached"
      private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled);
          // never sets handled; Classify -> log name (+ WM_SETTINGCHANGE area string)
          // + auto-hide state; onEvent deferred via Dispatcher.BeginInvoke

  internal static class NativeMethods                  // additions
      uint   RegisterWindowMessage(string name);       // "TaskbarCreated"
      UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);   // ABM_GETSTATE only
      bool   WTSRegisterSessionNotification(IntPtr hwnd, int flags);
      bool   WTSUnRegisterSessionNotification(IntPtr hwnd);
      struct APPBARDATA { ... }
  ```

  The plugin attaches the watcher from `WindowWatcher`'s callback when the window is
  `Application.Current.MainWindow`, so no new start-up path is added.

- **Test checkpoint:**
  - Automated: `SystemEventClassifierTests` (each message/wParam pair, unknown → `null`,
    `IsAutoHide` both ways). `dotnet build` 0 warnings; all tests pass.
  - Manual: run every event in design "Desired end state" (auto-hide on), plus auto-hide
    off → on / on → off, plus the D4 sighting attempt with auto-hide off and on. For each,
    a log line appears and the result (pass / fail) goes into `plan.md`. Hibernate needs
    `powercfg /h on`; the plan names the resolution-changing game.

## Phase 2: Remove the property when a window closes

- **Goal:** every marked window has `NonRudeHWND` removed as it closes (D5), and the add-on
  keeps the list of marked windows that Phase 3 needs.
- **Touches:**
  - `src/ShowTaskbar/RevealFix.cs` (existing)
  - `src/ShowTaskbar/MarkedWindows.cs` (new)
  - `src/ShowTaskbar/NativeMethods.cs` (existing: `RemoveProp`)
  - `src/ShowTaskbar/ShowTaskbarPlugin.cs` (existing: wiring)
  - `tests/ShowTaskbar.Tests/RevealFixTests.cs`, `MarkedWindowsTests.cs` (new; STA, unshown
    `Window`, as in 001)
- **Shape:**

  ```
  internal static class RevealFix
      bool Apply(Window window);     // now returns true when the property was set
      void Remove(IntPtr hwnd);      // RemoveProp "NonRudeHWND"; logs; never throws

  internal sealed class MarkedWindows
      void Add(Window window);       // after a successful Apply; subscribes Window.Closed
                                     // (HWND still valid there) -> RevealFix.Remove, drop entry
      IReadOnlyList<IntPtr> Handles { get; }
  ```

  Uses `Window.Closed` rather than a per-window hook (design D5 left this to us): no extra
  hooks, and the HWND is still valid in `Closed`.

- **Test checkpoint:**
  - Automated: `Remove` clears the property (`GetProp` returns zero); `MarkedWindows`
    drops a window and removes its property when it closes. 0 warnings; all tests pass.
  - Manual: open and close a dialog → "property removed" line. Exit Playnite → lines for
    every remaining window, taskbar behaves normally afterwards.

## Phase 3: Invisible recovery for events that failed (conditional)

- **Goal:** for each event that failed in Phase 1, try one deferred `SWP_FRAMECHANGED` on
  every marked window (D2). Keep it only where it restores the reveal; otherwise record a
  known limitation and propose a PRD amendment.
- **Touches:**
  - `src/ShowTaskbar/RecoveryPolicy.cs` (new, pure)
  - `src/ShowTaskbar/Recovery.cs` (new)
  - `src/ShowTaskbar/NativeMethods.cs` (existing: `SetWindowPos`)
  - `src/ShowTaskbar/ShowTaskbarPlugin.cs` (existing: `onEvent` wiring)
  - `tests/ShowTaskbar.Tests/RecoveryPolicyTests.cs` (new, written first)
- **Shape:**

  ```
  internal static class RecoveryPolicy
      bool ShouldReassess(string eventName);   // fixed set: Phase 1 failures where Reassess
                                               // was shown to work; empty set is valid

  internal static class Recovery
      void Reassess(IReadOnlyList<IntPtr> hwnds, string eventName);
          // SetWindowPos(FRAMECHANGED|NOMOVE|NOSIZE|NOZORDER|NOACTIVATE) per window;
          // logs attempt + Win32 result per window; never throws
  ```

- **Test checkpoint:**
  - Automated: `RecoveryPolicyTests` (listed events → true; others and `null` → false).
  - Manual: rerun each failed event. Pass → keep in the set. Still fails → remove it from
    the set, add a known limitation (naming the window change that fixes it) to `plan.md`,
    and draft the PRD amendment for the owner. Q1: no visible flicker on recovery.

## Phase 4: Ship 0.3.0

- **Goal:** the packaged 0.3.0 `.pext` passes the full event list, the docs match, and the
  2-week metric clock starts.
- **Touches:** `src/ShowTaskbar/ShowTaskbar.csproj`, `src/ShowTaskbar/extension.yaml`
  (version 0.3.0); `docs/TDD.md` (design "TDD impact" items 1–5, once the owner agrees).
- **Shape:** no new types.
- **Test checkpoint:**
  - Automated: `ManifestTests` (version match), full `dotnet test`, 0 warnings,
    `scripts/pack.sh` succeeds.
  - Manual, on the installed `.pext`: the whole event list once more, each ending as pass or
    a documented limitation. FR-7: auto-hide off, no visible effect. Q4: kill Playnite from
    Task Manager → taskbar normal. Q6: ~0% idle CPU. Install date recorded as the metric
    start.
