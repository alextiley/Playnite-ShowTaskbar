---
slug: 002-survives-system-events
stage: plan
status: approved
updated: 2026-11-29
---

# 002-survives-system-events — Implementation plan

Follows `outline.md` (approved) and `design.md` (approved). All commands run from Git Bash
at the repo root. Every new text file is LF. Dev loop as in `docs/TDD.md` §9: close
Playnite, `dotnet build`, start Playnite (External extensions points at
`src/ShowTaskbar/bin/Debug/net462`). The log is `extensions.log` in `$PLAYNITE_DIR`
(default `%LOCALAPPDATA%\Playnite`). Every log line this slice adds starts with
`Show Taskbar:` and is Info unless a step says otherwise.

**Reveal check** (used by every manual step; 001's Q8 check, shortened): single monitor,
Playnite in Desktop mode and maximized, Playnite in the foreground. Move the mouse to the
bottom edge five times.

- Auto-hide **on**: **pass** if the taskbar slides up each time and hides again when the
  mouse leaves, with no Playnite restart and no window change. **Fail** otherwise.
- Auto-hide **off**: **pass** if the taskbar is always visible, Playnite fills the space
  above it and nothing looks different from Playnite without the add-on (FR-7). **Fail**
  if the taskbar covers Playnite, flickers, or behaves differently from that baseline.

**Event check** (one row of the Phase 1 results table): do the reveal check before the
event (it must pass, or the row is invalid), trigger the event, wait until the desktop
is settled, check that the matching log line(s) appeared, then do the reveal check again.
That second check is the row's result.

**Stop rule (design D4):** if any Phase 1 row reproduces the owner's sighting (the
taskbar shown over a maximized Playnite window and never dismissing), stop after Phase 1.
Record what was done and the auto-hide state, and bring D4 back to the owner. Phases 2–4
don't start until `design.md` is amended.

**Phase 3 rule:** Phase 3 has code only if a Phase 1 row fails. If every row passes,
Phase 3 is marked "no code" and its manual list is covered by Phase 4.

## Blocking questions

- **BQ1: Which installed full-screen game changes the display resolution and then exits?**
  The outline says the plan names it (design Risks: no scripted repro). Only the owner
  knows what is installed. It must run exclusive full-screen at a resolution other than
  the desktop's (set that in its own video options if needed). Answer: PEAK.

## Phase 1: Observe and log system events, then measure

### Steps

- [x] Test: `tests/ShowTaskbar.Tests/SystemEventClassifierTests.cs` (new, plain
      `[TestFixture]`, no STA) — written first, fails to build until the class exists.
      Uses `const int TaskbarCreated = 0xC0F1` as the registered message id. Asserts
      `SystemEventClassifier.Classify(msg, (IntPtr)wParam, TaskbarCreated)` returns:
  - `(0xC0F1, 0)` → `"TaskbarCreated"`
  - `(0x0218 WM_POWERBROADCAST, 4 PBT_APMSUSPEND)` → `"Suspend"`
  - `(0x0218, 0x12 PBT_APMRESUMEAUTOMATIC)` → `"ResumeAutomatic"`
  - `(0x0218, 7 PBT_APMRESUMESUSPEND)` → `"ResumeSuspend"`
  - `(0x0218, 0xA PBT_POWERSETTINGCHANGE)` → `null` (other power codes are ignored)
  - `(0x007E WM_DISPLAYCHANGE, 32)` → `"DisplayChange"`
  - `(0x02E0 WM_DPICHANGED, 0x00900090)` → `"DpiChanged"`
  - `(0x001A WM_SETTINGCHANGE, 0)` → `"SettingChange"`
  - `(0x02B1 WM_WTSSESSION_CHANGE, 7 WTS_SESSION_LOCK)` → `"SessionLock"`
  - `(0x02B1, 8 WTS_SESSION_UNLOCK)` → `"SessionUnlock"`
  - `(0x02B1, 5 WTS_SESSION_LOGON)` → `null`
  - unknown messages `(0x000F WM_PAINT, 0)` and `(0x0200 WM_MOUSEMOVE, 0)` → `null`
  - `Classify(0, IntPtr.Zero, 0)` → `null` (a failed `RegisterWindowMessage` returns 0;
    it must not match `WM_NULL`)

  And `SystemEventClassifier.IsAutoHide(abmState)`: `1` → true, `3` (autohide +
  always-on-top) → true, `0` → false, `2` (always-on-top only) → false.

- [x] Change: `src/ShowTaskbar/SystemEventClassifier.cs` (new) — `internal static class
SystemEventClassifier`, no WPF or Playnite usings. Private `const`s for every
      message and `wParam` value above, plus `ABS_AUTOHIDE = 0x1`. `Classify` checks
      `taskbarCreatedMsg != 0 && msg == taskbarCreatedMsg` first, then a `switch` on `msg`
      (inner `switch` on `wParam.ToInt64()` for power and session); returns the names
      exactly as in the outline. `IsAutoHide(uint s) => (s & ABS_AUTOHIDE) != 0`.
- [x] Change: `src/ShowTaskbar/NativeMethods.cs` — add, keeping existing conventions
      (`SetLastError = true`; `CharSet.Unicode` where a string is passed):
  - `user32.dll`: `uint RegisterWindowMessage(string lpString)`.
  - `shell32.dll`: `UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData)`.
  - `wtsapi32.dll`: `bool WTSRegisterSessionNotification(IntPtr hWnd, int dwFlags)` and
    `bool WTSUnRegisterSessionNotification(IntPtr hWnd)`, both
    `[return: MarshalAs(UnmanagedType.Bool)]`.
  - `[StructLayout(LayoutKind.Sequential)] internal struct APPBARDATA { public uint
cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public
RECT rc; public IntPtr lParam; }` and `internal struct RECT { public int Left, Top,
Right, Bottom; }`.
  - Constants: `ABM_GETSTATE = 0x4`, `NOTIFY_FOR_THIS_SESSION = 0`,
    `WM_SETTINGCHANGE = 0x001A`, `WM_NCDESTROY = 0x0082`.
- [x] Change: `src/ShowTaskbar/SystemEventWatcher.cs` (new) — `internal sealed class
    SystemEventWatcher`, shape as in the outline:
  - Ctor stores `Action<string> onEvent`; calls `RegisterWindowMessage("TaskbarCreated")`
    once and stores the id (logs a Warn with the Win32 error if it returns 0; `Classify`
    then just never reports `TaskbarCreated`).
  - `Attach(Window main)`: whole body in `try/catch` (Error log, no rethrow). Return if
    already attached. Get the HWND (`WindowInteropHelper.Handle`); if zero, Warn and
    return. `HwndSource.FromHwnd(hwnd)`; if null, Warn and return. `AddHook(WndProc)`,
    then `WTSRegisterSessionNotification(hwnd, NOTIFY_FOR_THIS_SESSION)` (on failure Warn
    with the Win32 error and keep the hook — only lock/unlock is lost). Store source and
    hwnd. Log `Show Taskbar: system event hook attached (0x<hwnd>, auto-hide <on|off>).`
  - `Detach()`: `try/catch`. Return if not attached. `RemoveHook`, then
    `WTSUnRegisterSessionNotification` if it was registered. Clear state. Log
    `Show Taskbar: system event hook detached.`
  - `WndProc`: whole body in `try/catch` (Error log). Never sets `handled`; always returns
    `IntPtr.Zero`. If `msg == WM_NCDESTROY`, call `Detach()` and return. Otherwise
    `Classify`; on `null` return. Read auto-hide with `ReadAutoHide()`. For
    `SettingChange` add the area: `lParam == IntPtr.Zero ? "(none)" :
Marshal.PtrToStringUni(lParam)`. Log
    `Show Taskbar: event <Name>[ (area=<area>)], auto-hide <on|off|unknown>.`
    Then `main.Dispatcher.BeginInvoke(new Action(() => SafeInvoke(name)))`, where
    `SafeInvoke` calls `onEvent` in its own `try/catch`.
  - `private static string ReadAutoHide()`: `APPBARDATA` with
    `cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA))`;
    `IsAutoHide((uint)SHAppBarMessage(ABM_GETSTATE, ref data).ToUInt64()) ? "on" : "off"`;
    `"unknown"` if it throws.
- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — add field
      `private SystemEventWatcher _systemEvents;`. In the ctor, create it with a no-op
      `onEvent` (`_ => { }`; Phase 3 wires it) before the `WindowWatcher`, and pass a new
      private method `OnWindow` instead of `RevealFix.Apply`:

      ```csharp
      private void OnWindow(Window window)
      {
          RevealFix.Apply(window);
          if (window == Application.Current?.MainWindow) _systemEvents.Attach(window);
      }
      ```

      (`RevealFix.Apply` and `Attach` each catch their own errors.) No change to
      `OnApplicationStopped`: the hook detaches at `WM_NCDESTROY`.

- [x] Build, run the tests, then do the manual measurement below and fill in the results
      table. Don't change behaviour in this phase (0.2.0 reveal behaviour + logging only).

### Success criteria

- Automated:
  - [x] `dotnet test` — all tests pass, including `SystemEventClassifierTests`.
  - [x] `dotnet build` — 0 warnings, 0 errors.
- Manual (dev loop build, single monitor):
  - [x] Start Playnite: the log has `system event hook attached (…, auto-hide on)` once,
        after the main window's `reveal fix applied` line.
  - [x] Each row of the results table below run as an event check, with the log line
        found and the result written in. The table is part of this phase's output.
  - [x] Stop rule checked: no row reproduced the D4 sighting (or, if one did, Phase 1
        stops here and the owner is told).
  - [x] Exit Playnite: `system event hook detached.` appears; no Error lines from Show
        Taskbar anywhere in the session.

#### How to trigger each event

- **Sleep:** Start → Power → Sleep. Wake with a key press. Expect `Suspend`, then
  `ResumeAutomatic`, `ResumeSuspend`.
- **Hibernate:** once, in an admin terminal, `powercfg /h on`. Then Start → Power →
  Hibernate (or `shutdown /h`). Wake with the power button. Expect the same three lines.
  Afterwards the owner decides whether to run `powercfg /h off` (design Risks).
- **Lock → unlock:** Win+L, then sign back in. Expect `SessionLock`, `SessionUnlock`.
- **Sign out → sign in:** Start → account → Sign out, sign in, start Playnite. Expect a
  fresh `hook attached` line; this row tests start-up, not an event line.
- **Explorer restart:** Task Manager → Windows Explorer → Restart (or
  `taskkill //f //im explorer.exe; explorer.exe &`). Expect `TaskbarCreated`.
- **Resolution change:** Settings → System → Display → Display resolution → one step
  lower → Keep changes; then back to native. Check after each. Expect `DisplayChange`
  (and maybe `SettingChange`).
- **Scaling change:** Settings → System → Display → Scale → next value; then back. Expect
  `DpiChanged` and/or `SettingChange`/`DisplayChange` (research §5: unknown which).
- **Monitor off → on:** monitor's power button off, wait 10 s, on.
- **HDR toggle:** Win+Alt+B (or Settings → Display → Use HDR) on, check; off, check. Mark
  "n/a" if the monitor has no HDR.
- **Refresh-rate change:** Settings → Display → Advanced display → Choose a refresh rate
  → another value; then back. "n/a" if only one rate.
- **Game changes resolution and exits:** launch the BQ1 game from Playnite, wait for its
  menu at the lower resolution, quit it normally, return to the maximized Playnite.
- **Maximized → restored → maximized:** title-bar double-click twice.
- **Minimize → restore:** minimize button, then click Playnite on the taskbar.
- **Minimize-to-tray → restore:** only if Playnite Settings → General has the tray icon
  and "Minimize to tray" enabled; minimize, restore from the tray icon. Else "n/a".
- **Auto-hide off → on / on → off:** Settings → Personalization → Taskbar → Taskbar
  behaviors → "Automatically hide the taskbar". Note any `SettingChange` line and its
  area (research §7: unknown whether one is sent). Do the reveal check for the new
  state.
- **D4 sighting attempt (auto-hide off, then on):** with Playnite maximized, try what
  could leave the taskbar showing over Playnite: press Win and Esc; open and close the
  notification centre (Win+N) and quick settings (Win+A); hover the taskbar and click a
  pinned app, then click back on Playnite; Alt+Tab away and back; a toast notification
  (e.g. from a game launcher). After each, the taskbar must hide again (auto-hide on) or
  look like the baseline (auto-hide off). Write what was tried in the Notes column.

#### Results (0.2.0 behaviour + logging)

Auto-hide on for every row except where the row says otherwise.

Run 2026-11-29, 12:25–12:39 (hibernate, sleep, the auto-hide toggle, lock/unlock and the PEAK game each re-run alone at 12:55–12:56, 12:57, 12:58–12:59, 12:59–13:00 and 13:00–13:01), single monitor, dev loop build of 0.2.0. Source:
`extensions.log`. Every row except sign-out (n/a) passed the reveal check (or, with auto-hide off, looked like
the baseline). The session had no Warn or Error lines from Show Taskbar. Exit logged
`system event hook detached.` (12:38:24). **Result: no row failed, so Phase 3 has no
candidate set.**

| Event | Log line(s) seen | Result | Notes |
| --- | --- | --- | --- |
| Sleep → resume | Separate clean run (log cleared, Playnite already running): 12:57:37 `Suspend`, `SettingChange (area=ImmersiveColorSet)` ×2, `SessionLock` ×2; 12:57:45 `ResumeSuspend`, `ResumeAutomatic`; 12:57:49 `SessionUnlock` ×2 | Pass | Sleep also locks the session, so lock/unlock lines arrive too. Unlike hibernate, `Suspend` comes before the lock, and resume brought no `DisplayChange`/`SettingChange`. The two resume lines can arrive in either order (same ms). No Warn/Error lines. |
| Hibernate → resume | Separate clean run (fresh log, Playnite started 12:55:07, `hook attached (0xB0B54, auto-hide on)`): 12:55:21 `SettingChange (area=ImmersiveColorSet)` ×2, `SessionLock` ×2, `Suspend`; 12:56:05 `ResumeAutomatic`, `ResumeSuspend`; 12:56:06 `DisplayChange`, `SettingChange (area=(none))`; 12:56:10 `SessionUnlock` ×2 | Pass | Same lines as sleep, but before suspending the session locks first. No Warn/Error lines. |
| Lock → unlock | 12:31:42 `SettingChange (area=ImmersiveColorSet)` ×2, `SessionLock` ×2; 12:31:44 `SessionUnlock` ×2. Clean re-run (log cleared, Playnite open): 12:59:58 `SettingChange (area=ImmersiveColorSet)` ×2, `SessionLock` ×2; 13:00:01 `SessionUnlock` ×2 | Pass | Same lines both runs. No Warn/Error lines in the re-run. |
| Sign out → sign in | n/a | n/a | Not possible: this PC has no sign-out option. The 12:38:24 detach and 12:38:34 attach are a Playnite restart. Start-up attach is still covered by that restart. |
| Explorer restart | 12:32:19–20 `SettingChange` areas `(none)`, `WindowsThemeElement`, `WindowMetrics` ×2, empty ×3; 12:32:21 `TaskbarCreated` | Pass | |
| Resolution change (lower, then back) | 12:32:54 `DisplayChange`; 12:33:00 `DisplayChange` | Pass | No `SettingChange`. |
| Scaling change (next, then back) | 12:33:19 `SettingChange (area=(none))`, `DisplayChange`; 12:33:22 the same pair | Pass | No `DpiChanged` arrived. This answers research §5: scaling arrives as `SettingChange` + `DisplayChange`. |
| Monitor off → on | 12:34:42 `DisplayChange`; 12:34:47 `DisplayChange` | Pass | |
| HDR on / off | 12:34:57 `DisplayChange`; 12:34:58 `DisplayChange` | Pass | |
| Refresh-rate change | 12:35:16 `DisplayChange`; 12:35:20 `DisplayChange` | Pass | |
| Game (BQ1) changes resolution and exits | Clean re-run (log cleared, Playnite open; PEAK ran 13:00:36–13:01:38): `DisplayChange` ×9 between 13:01:17 and 13:01:32 (13:01:17 ×2, 13:01:23 ×2, 13:01:24, 13:01:28, 13:01:28, 13:01:29, 13:01:32); nothing at exit | Pass | Steps: PEAK starts 2560×1440 borderless → exclusive fullscreen → 3840×2160 → 2560×1440 → 3840×2160 → borderless, then quit. Each mode or resolution switch sends 1–3 `DisplayChange`, so the lines can't be matched one-to-one to steps. The game was back in borderless before quitting, so the exit itself sent nothing. Exit-at-lower-resolution run (PEAK ran 13:03:50–13:05:07: exclusive fullscreen → 2560×1440 → quit): `DisplayChange` 13:04:57 ×2, 13:05:00 ×2, 13:05:01; then 13:05:06 `DisplayChange` as the game quit and the desktop returned to its own resolution. The reveal check passed after both runs. The first run (12:35) logged no lines because the game never left borderless. No Warn/Error lines. |
| Maximized → restored → maximized | none | Pass | No event line expected. |
| Minimize → restore | none | Pass | No event line expected. |
| Minimize-to-tray → restore | none | Pass | |
| Auto-hide off → on | 12:37:53 `SettingChange (area=(none)), auto-hide on`; also 12:39:37 after the restart. Clean re-run (log cleared, Playnite open): 12:59:11 `SettingChange (area=(none)), auto-hide on` | Pass | This answers research §7: the toggle sends `SettingChange` with a null area, and the logged auto-hide state is already the new one. One line per toggle. |
| Auto-hide on → off | 12:37:36 `SettingChange (area=(none)), auto-hide off`. Clean re-run: 12:58:52 the same line | Pass | Works after switching either way while Playnite is open. No Warn/Error lines in the re-run. |
| D4 sighting attempt, auto-hide off | none | Pass | Tried the plan's list (Win/Esc, Win+N, Win+A, taskbar click and back, Alt+Tab, toast). Looked like the baseline. |
| D4 sighting attempt, auto-hide on | none | Pass | Same list; the taskbar hid again each time. The D4 sighting that prompted this row was not reproduced. It was a misread: auto-hide had been switched off by mistake. |

## Phase 2: Remove the property when a window closes

### Steps

- [x] Test: `tests/ShowTaskbar.Tests/TestNativeMethods.cs` — no change needed (`GetProp`
      already there).
- [x] Test: `tests/ShowTaskbar.Tests/RevealFixTests.cs` (existing; the outline lists it
      as new) — add, written first:
  - `Apply_returns_true_when_property_set`: `EnsureHandle`, `Apply` returns `true`.
  - `Apply_returns_false_without_handle`: no handle, `Apply` returns `false`.
  - `Remove_clears_property`: `EnsureHandle`, `Apply`, `RevealFix.Remove(hwnd)`, then
    `GetProp(hwnd, "NonRudeHWND")` is `IntPtr.Zero`.
  - `Remove_on_zero_handle_does_not_throw`: `Assert.DoesNotThrow(() =>
RevealFix.Remove(IntPtr.Zero))`.
- [x] Test: `tests/ShowTaskbar.Tests/MarkedWindowsTests.cs` (new) —
      `[TestFixture, Apartment(ApartmentState.STA)]`, unshown `Window` per test as in
      `RevealFixTests`. Written first:
  - `Add_lists_handle`: `EnsureHandle`, `Apply`, `Add` → `Handles` equals `[hwnd]`.
  - `Add_twice_lists_handle_once`.
  - `Close_removes_property_and_entry`: `EnsureHandle`, `Apply`, `marked.Add(window)`,
    **then** subscribe the test's own `window.Closed` handler (it runs after
    `MarkedWindows`'s, so the HWND is still valid). In it, record
    `GetProp(hwnd, "NonRudeHWND")` and `marked.Handles.Count`. `window.Close()`. Assert
    the recorded values are `IntPtr.Zero` and `0`. (Checking `GetProp` after `Close`
    returns would prove nothing: the HWND is gone.)
- [x] Change: `src/ShowTaskbar/NativeMethods.cs` — add `user32.dll`
      `IntPtr RemoveProp(IntPtr hWnd, string lpString)` (`SetLastError = true`,
      `CharSet.Unicode`).
- [x] Change: `src/ShowTaskbar/RevealFix.cs` — `Apply` returns `bool`: `true` only after
      `SetProp` succeeds; `false` on no HWND, `SetProp` failure, or exception. Add
      `public static void Remove(IntPtr hwnd)`: `try/catch` (Error log); return if zero;
      `RemoveProp(hwnd, "NonRudeHWND")`; log
      `Show Taskbar: property removed (0x<hwnd>).` (Info), or a Warn with
      `Marshal.GetLastWin32Error()` if it returns `IntPtr.Zero` (property not found).
- [x] Change: `src/ShowTaskbar/MarkedWindows.cs` (new) — `internal sealed class
MarkedWindows`, holding a `List<Entry>` where `Entry` is `(Window Window, IntPtr
Handle)`:
  - `Add(Window window)`: `try/catch`. Get the HWND; return if zero or already listed
    (by `Window` reference). Append the entry, then `window.Closed += OnClosed`.
  - `OnClosed(object sender, EventArgs e)`: `try/catch`. Find the entry for `sender`,
    unsubscribe, `RevealFix.Remove(entry.Handle)`, remove the entry.
  - `IReadOnlyList<IntPtr> Handles` returns a new list of the handles (a snapshot, so
    Phase 3 can iterate it safely).
  - All UI-thread; no locking (all Playnite windows run on the UI dispatcher).
- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — add field
      `private readonly MarkedWindows _marked = new MarkedWindows();` and change
      `OnWindow` to `if (RevealFix.Apply(window)) _marked.Add(window);` before the
      main-window `Attach` line.
- [x] Amendment (design D5, 2026-11-29): `Remove_on_destroyed_window_does_not_throw` in
      `RevealFixTests` (`EnsureHandle`, `Apply`, `Close`, then `Remove(hwnd)`; a
      regression guard: it passed before the change, since `Remove` already catches).
      `NativeMethods`: `user32.dll` `bool IsWindow(IntPtr hWnd)`. `RevealFix.Remove`:
      after the zero check, if `!IsWindow(hwnd)` log Info
      `Show Taskbar: window 0x<hwnd> already destroyed; nothing to remove.` and return.

### Success criteria

- Automated:
  - [x] `dotnet test` — all pass, including the new `RevealFixTests` and
        `MarkedWindowsTests`.
  - [x] `dotnet build` — 0 warnings.
- Manual (dev loop build):
  - [x] Open a dialog (e.g. a game's Edit window), close it: one `property removed
(0x…)` line for that HWND (it matches the earlier `reveal fix applied` HWND).
  - [x] Exit Playnite: a `property removed` or `already destroyed` line for every window
        still open, including the main window (a hidden reused window, such as
        ScreenshotHub's viewer, shows up here, not when it is dismissed); no Warn/Error
        lines from Show Taskbar. Afterwards the taskbar
        auto-hides and reveals normally over the desktop and another maximized app.
  - [x] Reveal check still passes with Playnite maximized (no regression from Phase 1).

## Phase 3: Invisible recovery for events that failed (conditional)

If every Phase 1 row passed: tick the first step as "no code", skip the rest, and mark
this phase done. Its manual checks are covered by Phase 4.

**Outcome (2026-11-29): no code.** No Phase 1 row failed (see the Phase 1 results), so
the candidate set is empty and there are no known limitations. The steps below were not
done. They are ticked as "Skipped" only so status tools see the phase as done.
`RecoveryPolicy`, `Recovery` and `SetWindowPos` were not added. The watcher's `onEvent`
stays the no-op from Phase 1. Phase 4 covers the manual checks. `dotnet build` (0
warnings) and `dotnet test` (34/34) were re-run on the unchanged tree.

### Steps

- [x] Decide applicability: **no code.** No Phase 1 row failed, so there is no candidate
      set and nothing goes to known limitations. List the failed Phase 1 rows here, with the event name(s) each
      produced in the log. These names are the **candidate set**. (A failed row with no
      event line — e.g. maximize/restore or the auto-hide toggle if no `SettingChange`
      arrives — can't be recovered by this mechanism; it goes straight to a known
      limitation in the last step.)
- [x] Skipped (no code). Test: `tests/ShowTaskbar.Tests/RecoveryPolicyTests.cs` (new, plain fixture) —
      written first. `[TestCase]` per candidate name → `ShouldReassess` true. False for
      every other name the classifier can return, for `"Unknown"`, `""` and `null`.
- [x] Skipped (no code). Change: `src/ShowTaskbar/RecoveryPolicy.cs` (new) — `internal static class
RecoveryPolicy` with a `private static readonly HashSet<string>` (ordinal) holding
      the candidate set; `ShouldReassess(string name) => name != null &&
Set.Contains(name)`.
- [x] Skipped (no code). Change: `src/ShowTaskbar/NativeMethods.cs` — add `user32.dll` `bool
SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy,
uint uFlags)` (`SetLastError = true`, `[return: MarshalAs(UnmanagedType.Bool)]`)
      and constants `SWP_NOSIZE = 0x0001`, `SWP_NOMOVE = 0x0002`, `SWP_NOZORDER = 0x0004`,
      `SWP_NOACTIVATE = 0x0010`, `SWP_FRAMECHANGED = 0x0020`.
- [x] Skipped (no code). Change: `src/ShowTaskbar/Recovery.cs` (new) — `internal static class Recovery`.
      `Reassess(IReadOnlyList<IntPtr> hwnds, string eventName)`: outer `try/catch`; log
      `Show Taskbar: recovery after <event> on <n> window(s).`; for each HWND, its own
      `try/catch`, `SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMECHANGED |
SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)`, then log
      `Show Taskbar: recovery 0x<hwnd> ok` or a Warn `… failed (<Win32 error>)`.
- [x] Skipped (no code). Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — replace the no-op `onEvent` with
      `name => { if (RecoveryPolicy.ShouldReassess(name)) Recovery.Reassess(_marked.Handles,
name); }`. (The watcher already defers it with `Dispatcher.BeginInvoke`, per D3.)
- [x] Skipped (no code). Manual trial, then prune: rerun each failed row as an event check. Record the result
      in the table below. For each event where the reveal is still broken, remove its
      name from the set **and** from `RecoveryPolicyTests` together, rebuild, and re-run
      the tests. If the set ends up empty, keep the classes with an empty set (outline:
      an empty set is valid).
- [x] Skipped (none). Known limitations: for each row still failing, add an entry under "Known
      limitations" below that names the window change that brings the reveal back
      (check by hand which works: restore → maximize, or minimize → restore). Then draft
      the PRD §8 Reliability amendment as a proposal in chat for the owner (Claude doesn't
      edit `docs/PRD.md`).

### Success criteria

- Automated:
  - [x] Skipped: no `RecoveryPolicyTests`; `dotnet test` 34/34 on the unchanged tree. `dotnet test` — all pass, including `RecoveryPolicyTests` for the final set.
  - [x] `dotnet build` — 0 warnings.
- Manual (dev loop build):
  - [x] Skipped (empty set). Every row in the set passes after its event, and its log shows `recovery after
<event>` plus one `ok` line per marked window.
  - [x] Skipped (no recovery runs). Q1: no visible flicker, resize, focus change or z-order change in Playnite when
        recovery runs (watch the window during each kept event).
  - [x] Skipped (no kept events; FR-7 is checked in Phase 4). Auto-hide off: the kept events still look like the baseline (FR-7).

#### Recovery results

| Event | Candidate name(s) | Result with recovery | Kept in set? | Notes |
| ----- | ----------------- | -------------------- | ------------ | ----- |
| (none) | — | — | — | No Phase 1 row failed. |

#### Known limitations

None: no Phase 1 row failed.

## Phase 4: Ship 0.3.0

### Steps

- [x] Change: `src/ShowTaskbar/ShowTaskbar.csproj` — `<Version>0.3.0</Version>`.
- [x] Change: `src/ShowTaskbar/extension.yaml` — `Version: 0.3.0`. (`ManifestTests`
      fails if only one of the two is changed.)
- [x] Docs: draft the five design "TDD impact" changes for `docs/TDD.md` and show them to
      the owner. Apply only after they agree:
  1. §10: new `D-010` (observe-only `HwndSource` hook on the main window; no
     `SystemEvents`; recovery limited to invisible actions; failed events become known
     limitations), dated, slice `002-survives-system-events`, in the existing D-00x
     format.
  2. §10: new `D-011` (property set whatever the auto-hide setting; removed when the
     window closes — note it is done at `Window.Closed`, per the outline). If D4 was
     reopened, write the amended decision instead.
  3. §2: a `SystemEventWatcher` bullet (and one for `MarkedWindows`/`Recovery` as they
     ended up).
  4. §1: "As of `002` it logs system events and removes the property when a window is
     destroyed."
  5. §7: `icon.png` → "icon.png (added in 003)".
- [x] Package: `scripts/pack.sh`, then install `dist/*.pext` in Playnite (double-click or
      drag onto Playnite) after removing the dev-loop External extensions path, so only
      the packaged build loads. Confirm the log says `Show Taskbar 0.3.0 started.`

### Success criteria

- Automated:
  - [x] `dotnet test` — all pass (incl. `ManifestTests.Version_matches_assembly_version`).
  - [x] `dotnet build` — 0 warnings.
  - [x] `scripts/pack.sh` — exits 0 and leaves exactly one `.pext` in `dist/`.
- Manual (installed `.pext`):
  - [x] Every Phase 1 row once more as an event check; each ends as pass or as a listed
        known limitation. Record it in the table below.
  - [x] FR-7: auto-hide off for a whole session (start, maximize, a dialog, a game,
        exit): nothing looks different from Playnite without the add-on.
  - [x] Q4: with Playnite maximized, kill it from Task Manager (End task on Playnite);
        the taskbar then auto-hides and reveals normally over the desktop and another
        maximized app. Also over a running game: the taskbar doesn't stay up.
  - [x] Q6: Playnite idle in the background for a minute; Task Manager shows Playnite at
        ~0% CPU, as with 0.2.0.
  - [x] The log for the session has one line per system event, with the auto-hide
        state, and no Error lines from Show Taskbar.
  - [x] Metric start: install date recorded here: `2026-11-29`. The 2-week period runs
        from that date (Q8).

#### Final results (0.3.0 `.pext`)

| Event | Result (pass / known limitation) | Notes |
| ----- | -------------------------------- | ----- |
| Sleep → resume | Pass | |
| Hibernate → resume | Pass | |
| Lock → unlock | Pass | |
| Sign out → sign in | n/a | Not possible on this PC (no sign-out option), as in Phase 1. Sign-out closes Playnite anyway, so start-up is what matters, and every run above covers it. |
| Explorer restart | Pass | |
| Resolution change | Pass | |
| Scaling change | Pass | |
| Monitor off → on | Pass | |
| HDR on / off | Pass | |
| Refresh-rate change | Pass | |
| Game (BQ1, PEAK) changes resolution and exits | Pass | |
| Maximized → restored → maximized | Pass | |
| Minimize → restore | Pass | |
| Minimize-to-tray → restore | n/a | Not run on 0.3.0. Passed in Phase 1. No code in 002 touches this path. |
| Auto-hide off → on / on → off | Pass | |
| D4 sighting attempt | n/a | Not repeated: Phase 1 found the sighting was a misread (auto-hide had been switched off by mistake). |

Other manual checks on the installed 0.3.0 `.pext` (2026-11-29): FR-7 session with
auto-hide off, Q4 (End task), Q6 (idle CPU) and the log check all passed. No known
limitations.

## Follow-ups

- `SystemEventWatcher` and `MarkedWindows` have only the tests the outline lists; the
  watcher's attach/detach is checked by hand. If the main window turns out to be
  replaced at runtime (design Risks), a test for re-attaching would earn its keep.
- Phase 1 results: every `SessionLock`, `SessionUnlock` and `ImmersiveColorSet` line is
  logged twice, a few ms apart. Not investigated. A likely cause is that the main window
  is registered for WTS session notifications twice (by Show Taskbar and by Playnite or
  another add-on). This is harmless for logging. It matters only if Phase 3 ever acts on
  these events.
