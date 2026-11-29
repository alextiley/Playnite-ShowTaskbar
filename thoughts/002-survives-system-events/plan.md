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

- [ ] Test: `tests/ShowTaskbar.Tests/SystemEventClassifierTests.cs` (new, plain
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

- [ ] Change: `src/ShowTaskbar/SystemEventClassifier.cs` (new) — `internal static class
SystemEventClassifier`, no WPF or Playnite usings. Private `const`s for every
      message and `wParam` value above, plus `ABS_AUTOHIDE = 0x1`. `Classify` checks
      `taskbarCreatedMsg != 0 && msg == taskbarCreatedMsg` first, then a `switch` on `msg`
      (inner `switch` on `wParam.ToInt64()` for power and session); returns the names
      exactly as in the outline. `IsAutoHide(uint s) => (s & ABS_AUTOHIDE) != 0`.
- [ ] Change: `src/ShowTaskbar/NativeMethods.cs` — add, keeping existing conventions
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
- [ ] Change: `src/ShowTaskbar/SystemEventWatcher.cs` (new) — `internal sealed class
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
- [ ] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — add field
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

- [ ] Build, run the tests, then do the manual measurement below and fill in the results
      table. Don't change behaviour in this phase (0.2.0 reveal behaviour + logging only).

### Success criteria

- Automated:
  - [ ] `dotnet test` — all tests pass, including `SystemEventClassifierTests`.
  - [ ] `dotnet build` — 0 warnings, 0 errors.
- Manual (dev loop build, single monitor):
  - [ ] Start Playnite: the log has `system event hook attached (…, auto-hide on)` once,
        after the main window's `reveal fix applied` line.
  - [ ] Each row of the results table below run as an event check, with the log line
        found and the result written in. The table is part of this phase's output.
  - [ ] Stop rule checked: no row reproduced the D4 sighting (or, if one did, Phase 1
        stops here and the owner is told).
  - [ ] Exit Playnite: `system event hook detached.` appears; no Error lines from Show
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

| Event                                   | Log line(s) seen | Result | Notes |
| --------------------------------------- | ---------------- | ------ | ----- |
| Sleep → resume                          |                  |        |       |
| Hibernate → resume                      |                  |        |       |
| Lock → unlock                           |                  |        |       |
| Sign out → sign in                      |                  |        |       |
| Explorer restart                        |                  |        |       |
| Resolution change (lower, then back)    |                  |        |       |
| Scaling change (next, then back)        |                  |        |       |
| Monitor off → on                        |                  |        |       |
| HDR on / off                            |                  |        |       |
| Refresh-rate change                     |                  |        |       |
| Game (BQ1) changes resolution and exits |                  |        |       |
| Maximized → restored → maximized        |                  |        |       |
| Minimize → restore                      |                  |        |       |
| Minimize-to-tray → restore              |                  |        |       |
| Auto-hide off → on                      |                  |        |       |
| Auto-hide on → off                      |                  |        |       |
| D4 sighting attempt, auto-hide off      |                  |        |       |
| D4 sighting attempt, auto-hide on       |                  |        |       |

## Phase 2: Remove the property when a window closes

### Steps

- [ ] Test: `tests/ShowTaskbar.Tests/TestNativeMethods.cs` — no change needed (`GetProp`
      already there).
- [ ] Test: `tests/ShowTaskbar.Tests/RevealFixTests.cs` (existing; the outline lists it
      as new) — add, written first:
  - `Apply_returns_true_when_property_set`: `EnsureHandle`, `Apply` returns `true`.
  - `Apply_returns_false_without_handle`: no handle, `Apply` returns `false`.
  - `Remove_clears_property`: `EnsureHandle`, `Apply`, `RevealFix.Remove(hwnd)`, then
    `GetProp(hwnd, "NonRudeHWND")` is `IntPtr.Zero`.
  - `Remove_on_zero_handle_does_not_throw`: `Assert.DoesNotThrow(() =>
RevealFix.Remove(IntPtr.Zero))`.
- [ ] Test: `tests/ShowTaskbar.Tests/MarkedWindowsTests.cs` (new) —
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
- [ ] Change: `src/ShowTaskbar/NativeMethods.cs` — add `user32.dll`
      `IntPtr RemoveProp(IntPtr hWnd, string lpString)` (`SetLastError = true`,
      `CharSet.Unicode`).
- [ ] Change: `src/ShowTaskbar/RevealFix.cs` — `Apply` returns `bool`: `true` only after
      `SetProp` succeeds; `false` on no HWND, `SetProp` failure, or exception. Add
      `public static void Remove(IntPtr hwnd)`: `try/catch` (Error log); return if zero;
      `RemoveProp(hwnd, "NonRudeHWND")`; log
      `Show Taskbar: property removed (0x<hwnd>).` (Info), or a Warn with
      `Marshal.GetLastWin32Error()` if it returns `IntPtr.Zero` (property not found).
- [ ] Change: `src/ShowTaskbar/MarkedWindows.cs` (new) — `internal sealed class
MarkedWindows`, holding a `List<Entry>` where `Entry` is `(Window Window, IntPtr
Handle)`:
  - `Add(Window window)`: `try/catch`. Get the HWND; return if zero or already listed
    (by `Window` reference). Append the entry, then `window.Closed += OnClosed`.
  - `OnClosed(object sender, EventArgs e)`: `try/catch`. Find the entry for `sender`,
    unsubscribe, `RevealFix.Remove(entry.Handle)`, remove the entry.
  - `IReadOnlyList<IntPtr> Handles` returns a new list of the handles (a snapshot, so
    Phase 3 can iterate it safely).
  - All UI-thread; no locking (all Playnite windows run on the UI dispatcher).
- [ ] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — add field
      `private readonly MarkedWindows _marked = new MarkedWindows();` and change
      `OnWindow` to `if (RevealFix.Apply(window)) _marked.Add(window);` before the
      main-window `Attach` line.

### Success criteria

- Automated:
  - [ ] `dotnet test` — all pass, including the new `RevealFixTests` and
        `MarkedWindowsTests`.
  - [ ] `dotnet build` — 0 warnings.
- Manual (dev loop build):
  - [ ] Open a dialog (e.g. a game's Edit window), close it: one `property removed
(0x…)` line for that HWND (it matches the earlier `reveal fix applied` HWND).
  - [ ] Exit Playnite: a `property removed` line for every window still open, including
        the main window; no Warn/Error lines from Show Taskbar. Afterwards the taskbar
        auto-hides and reveals normally over the desktop and another maximized app.
  - [ ] Reveal check still passes with Playnite maximized (no regression from Phase 1).

## Phase 3: Invisible recovery for events that failed (conditional)

If every Phase 1 row passed: tick the first step as "no code", skip the rest, and mark
this phase done. Its manual checks are covered by Phase 4.

### Steps

- [ ] Decide applicability: list the failed Phase 1 rows here, with the event name(s) each
      produced in the log. These names are the **candidate set**. (A failed row with no
      event line — e.g. maximize/restore or the auto-hide toggle if no `SettingChange`
      arrives — can't be recovered by this mechanism; it goes straight to a known
      limitation in the last step.)
- [ ] Test: `tests/ShowTaskbar.Tests/RecoveryPolicyTests.cs` (new, plain fixture) —
      written first. `[TestCase]` per candidate name → `ShouldReassess` true. False for
      every other name the classifier can return, for `"Unknown"`, `""` and `null`.
- [ ] Change: `src/ShowTaskbar/RecoveryPolicy.cs` (new) — `internal static class
RecoveryPolicy` with a `private static readonly HashSet<string>` (ordinal) holding
      the candidate set; `ShouldReassess(string name) => name != null &&
Set.Contains(name)`.
- [ ] Change: `src/ShowTaskbar/NativeMethods.cs` — add `user32.dll` `bool
SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy,
uint uFlags)` (`SetLastError = true`, `[return: MarshalAs(UnmanagedType.Bool)]`)
      and constants `SWP_NOSIZE = 0x0001`, `SWP_NOMOVE = 0x0002`, `SWP_NOZORDER = 0x0004`,
      `SWP_NOACTIVATE = 0x0010`, `SWP_FRAMECHANGED = 0x0020`.
- [ ] Change: `src/ShowTaskbar/Recovery.cs` (new) — `internal static class Recovery`.
      `Reassess(IReadOnlyList<IntPtr> hwnds, string eventName)`: outer `try/catch`; log
      `Show Taskbar: recovery after <event> on <n> window(s).`; for each HWND, its own
      `try/catch`, `SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMECHANGED |
SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)`, then log
      `Show Taskbar: recovery 0x<hwnd> ok` or a Warn `… failed (<Win32 error>)`.
- [ ] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — replace the no-op `onEvent` with
      `name => { if (RecoveryPolicy.ShouldReassess(name)) Recovery.Reassess(_marked.Handles,
name); }`. (The watcher already defers it with `Dispatcher.BeginInvoke`, per D3.)
- [ ] Manual trial, then prune: rerun each failed row as an event check. Record the result
      in the table below. For each event where the reveal is still broken, remove its
      name from the set **and** from `RecoveryPolicyTests` together, rebuild, and re-run
      the tests. If the set ends up empty, keep the classes with an empty set (outline:
      an empty set is valid).
- [ ] Known limitations: for each row still failing, add an entry under "Known
      limitations" below that names the window change that brings the reveal back
      (check by hand which works: restore → maximize, or minimize → restore). Then draft
      the PRD §8 Reliability amendment as a proposal in chat for the owner (Claude doesn't
      edit `docs/PRD.md`).

### Success criteria

- Automated:
  - [ ] `dotnet test` — all pass, including `RecoveryPolicyTests` for the final set.
  - [ ] `dotnet build` — 0 warnings.
- Manual (dev loop build):
  - [ ] Every row in the set passes after its event, and its log shows `recovery after
<event>` plus one `ok` line per marked window.
  - [ ] Q1: no visible flicker, resize, focus change or z-order change in Playnite when
        recovery runs (watch the window during each kept event).
  - [ ] Auto-hide off: the kept events still look like the baseline (FR-7).

#### Recovery results

| Event | Candidate name(s) | Result with recovery | Kept in set? | Notes |
| ----- | ----------------- | -------------------- | ------------ | ----- |
|       |                   |                      |              |       |

#### Known limitations

<One entry per event that still fails: event, what the owner sees, the window change that
fixes it.>

## Phase 4: Ship 0.3.0

### Steps

- [ ] Change: `src/ShowTaskbar/ShowTaskbar.csproj` — `<Version>0.3.0</Version>`.
- [ ] Change: `src/ShowTaskbar/extension.yaml` — `Version: 0.3.0`. (`ManifestTests`
      fails if only one of the two is changed.)
- [ ] Docs: draft the five design "TDD impact" changes for `docs/TDD.md` and show them to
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
- [ ] Package: `scripts/pack.sh`, then install `dist/*.pext` in Playnite (double-click or
      drag onto Playnite) after removing the dev-loop External extensions path, so only
      the packaged build loads. Confirm the log says `Show Taskbar 0.3.0 started.`

### Success criteria

- Automated:
  - [ ] `dotnet test` — all pass (incl. `ManifestTests.Version_matches_assembly_version`).
  - [ ] `dotnet build` — 0 warnings.
  - [ ] `scripts/pack.sh` — exits 0 and leaves exactly one `.pext` in `dist/`.
- Manual (installed `.pext`):
  - [ ] Every Phase 1 row once more as an event check; each ends as pass or as a listed
        known limitation. Record it in the table below.
  - [ ] FR-7: auto-hide off for a whole session (start, maximize, a dialog, a game,
        exit): nothing looks different from Playnite without the add-on.
  - [ ] Q4: with Playnite maximized, kill it from Task Manager (End task on Playnite);
        the taskbar then auto-hides and reveals normally over the desktop and another
        maximized app. Also over a running game: the taskbar doesn't stay up.
  - [ ] Q6: Playnite idle in the background for a minute; Task Manager shows Playnite at
        ~0% CPU, as with 0.2.0.
  - [ ] The log for the session has one line per system event, with the auto-hide
        state, and no Error lines from Show Taskbar.
  - [ ] Metric start: install date recorded here: `<YYYY-MM-DD>`. The 2-week period runs
        from that date (Q8).

#### Final results (0.3.0 `.pext`)

| Event | Result (pass / known limitation) | Notes |
| ----- | -------------------------------- | ----- |
|       |                                  |       |

## Follow-ups

- `SystemEventWatcher` and `MarkedWindows` have only the tests the outline lists; the
  watcher's attach/detach is checked by hand. If the main window turns out to be
  replaced at runtime (design Risks), a test for re-attaching would earn its keep.
