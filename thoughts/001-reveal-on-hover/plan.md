---
slug: 001-reveal-on-hover
stage: plan
status: approved
updated: 2026-11-28
---

# 001-reveal-on-hover — Implementation plan

Follows `outline.md` (approved) and `design.md` (approved). All commands run from Git Bash
at the repo root. Every new text file is LF. Dev loop as in `docs/TDD.md` §9: close
Playnite, `dotnet build`, start Playnite (External extensions points at
`src/ShowTaskbar/bin/Debug/net462`). The log is `extensions.log` in `$PLAYNITE_DIR`
(default `%LOCALAPPDATA%\Playnite`).

**Q8 reveal check** (used by every phase): auto-hide on, single monitor. Ten times over
the bare desktop (Win+D), then ten times over the window under test, each time moving the
mouse down to the bottom edge the same way and back up. Pass if the owner can't tell the
two sets apart. Where a step says "incl. JoyXoff", repeat the ten over Playnite with the
JoyXoff cursor.

**D1 stop rule:** Phases 2 and 3 run only if Phase 1 ends with outcome **A**. With
outcome B or "neither", implementation stops after Phase 1 and `outline.md` is amended
first.

## Blocking questions

None.

## Phase 1: Spike — prove the mechanism on the main window (throwaway)

### Steps

- [x] Change: `src/ShowTaskbar/NativeMethods.cs` (new) — `internal static class
NativeMethods` holding exactly the outline's entries (`user32.dll`,
      `SetLastError = true`, `CharSet = CharSet.Unicode` on `SetProp`):
      `SetProp`, `GetWindowLong`, `GetWindowRect`, `GetClientRect`, `SetWindowPos`,
      `struct RECT`, plus the constants used: `GWL_STYLE = -16`,
      `WS_THICKFRAME = 0x00040000`, `WS_CAPTION = 0x00C00000`,
      `SWP_NOSIZE = 0x0001`, `SWP_NOMOVE = 0x0002`, `SWP_NOZORDER = 0x0004`,
      `SWP_NOACTIVATE = 0x0010`, `SWP_FRAMECHANGED = 0x0020`.
      Add `IsZoomed(IntPtr)` only if `TryBottomInset` is built (see below).
- [x] Change: `src/ShowTaskbar/Spike/SpikeProbe.cs` (new, throwaway) — `internal static
    class SpikeProbe`:
  - `enum Variant { Baseline, NonRude, NonRudeReassess, BottomInset }` and a
    `const Variant Current`. To switch variant, edit the const and rebuild (one run per
    variant).
  - `LogWindow(Window w, string label)`: logs at Info, prefixed `[spike]`: label,
    `w.GetType().FullName`, `w.WindowState`, HWND in hex, `WS_THICKFRAME` and `WS_CAPTION`
    set or not, `GetWindowRect`, `GetClientRect`, and whether the client size equals the
    window size.
  - `TryNonRude(Window w, bool reassess)`: `SetProp(hwnd, "NonRudeHWND", (IntPtr)1)`, and
    log the result (and `Marshal.GetLastWin32Error()` on failure). If `reassess`, then
    `SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMECHANGED | SWP_NOMOVE |
SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)` and log the result.
    Call `LogWindow` before and after.
  - `TryBottomInset(Window w)`: **build only if `NonRude` and `NonRudeReassess` both fail.**
    Add an `HwndSource` hook (`HwndSource.FromHwnd(hwnd).AddHook`) that handles
    `WM_GETMINMAXINFO` (0x0024) while `IsZoomed`. It moves `MINMAXINFO.ptMaxSize.y` up by
    1 px, so the window's bottom edge is 1 px above the screen bottom, and logs once that
    the hook ran. If the hook never runs or the rect doesn't change, try `WM_NCCALCSIZE`
    the same way. If neither is reached (`WindowChrome` hook order, design "Risks"), log
    that and stop. Don't build a native subclass in the spike.
  - `Run(Window mainWindow)`: logs `Application.Current.Dispatcher.CheckAccess()`, every
    window in `Application.Current.Windows` (type name, and whether it is
    `Application.Current.MainWindow`) and `Environment.OSVersion`. Then it calls
    `LogWindow`, followed by the action for `Current` (Baseline: log only). Then it
    registers a temporary `EventManager.RegisterClassHandler(typeof(Window),
FrameworkElement.LoadedEvent, ...)`, which calls `LogWindow` and the same action on
    each window that loads later (needed for the dialog check, D2). Wrap everything in
    try/catch and log; nothing may throw into Playnite.
- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — in `OnApplicationStarted`, after
      the existing log line and inside the same `try`, add a temporary
      `SpikeProbe.Run(Application.Current.MainWindow);` marked `// SPIKE: remove`.
- [x] Run **Baseline**: confirm the premise in the log. The main window has
      `WS_THICKFRAME`, and its client rect equals its window rect and covers the screen
      (about −8 px each side) when maximized. Run Q8 to confirm the bug reproduces (no
      reveal). Also confirm `CheckAccess` is `True` and `MainWindow` is Playnite's
      `MainWindow` type. If the premise is false, or `CheckAccess`/`MainWindow` differ, stop
      and report (outline mismatch).
- [x] Run **NonRude** on the maximized main window: Q8 incl. JoyXoff. Then restore and
      maximize again and repeat Q8 once (a note only; slice 002 owns robustness).
- [x] Run **NonRudeReassess** (only if NonRude failed on the already-shown main window):
      Q8 incl. JoyXoff.
- [x] **Amendment 2026-11-28 (owner chose this in session):** NonRude and
      NonRudeReassess both fail from a cold start but work after a window-state change.
      Before BottomInset, try a nudge. Two more variants:
  - `NonRudeNudgeSize`: SetProp, then once the main window is rendered
    (`ContentRendered`, or `Dispatcher.BeginInvoke` at `ApplicationIdle` if it already
    is), `SetWindowPos` its height 1 px smaller and straight back
    (`SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE`).
  - `NonRudeNudgeState`: the same, but set `WindowState` from `Maximized` to `Normal` and
    back to `Maximized` (only if it is maximized).

  Only the main window is nudged; later windows get a plain SetProp. This isolates
  whether one nudge fixes children too, as the manual nudge did. Run Size first; run
  State only if Size fails. Each run: cold start, Q8 incl. JoyXoff with no manual
  window change, then a dialog. Note any visible flicker.
  **Amendment 2 (2026-11-28, owner chose this in session):** NonRudeNudgeState passes but
  animates visibly. Try to hide it: `NonRudeNudgeQuiet` is the same toggle with
  `DWMWA_TRANSITIONS_FORCEDISABLED` set during it (re-enabled at `ApplicationIdle`).
  `NonRudeNudgeQuietNoRedraw` adds `WM_SETREDRAW` off/on plus `RedrawWindow`; run it
  only if a restored frame still shows. Spike-only P/Invokes, in `SpikeProbe`.
  **Amendment 3 (2026-11-28, owner chose this in session):** NonRudeNudgeQuiet passes but
  the shrink and re-maximize is still visible. Every pass so far needed a state change,
  so the shell probably reads the property when a window becomes maximized or shown.
  `NonRudeEarly` calls `SpikeProbe.Early()` from the plugin constructor (`// SPIKE`).
  It logs the thread and which windows exist, sets the property on each existing window
  (or at `SourceInitialized` if it has no HWND yet), and registers the `Loaded` handler.
  There is no nudge. The log shows whether the main window was already visible or
  maximized when the property arrived. If it fails, run `NonRudeNudgeQuietNoRedraw`.
  If one passes, the outcome is
  **A-with-nudge**: amend `design.md` (visible start-up behaviour) before Phase 2. If both
  fail, continue with BottomInset.

- [x] Dialog check, with whichever NonRude variant passed: open a Playnite dialog (for
      example Edit game details), maximize it, close it, and reopen it so that Playnite
      restores it maximized. Run Q8 on it. Note from the log whether our class handler ran
      before the window became maximized (`WindowState` in `LogWindow`).
- [x] With the passing variant, bring a windowed game, then a full-screen game, to the
      front. The taskbar must behave as it does without the add-on (D3 leakage check).
- [x] ~~Run **BottomInset** only if both NonRude variants failed.~~ Skipped: NonRudeEarly passed. Take screenshots of the
      bottom edge of the maximized window (Q2), then run Q8.
- [x] Record everything in "Spike results" below: the Windows build (`winver`), each
      variant's Q8 result, whether reassess is needed and for which windows, the dialog
      result, the game check, and the outcome **A / B / neither**.
- [x] Clean-up: delete `src/ShowTaskbar/Spike/` and the `// SPIKE` line in
      `ShowTaskbarPlugin.cs`. In `NativeMethods.cs` keep only `SetProp` (and
      `SetWindowPos` plus its `SWP_*` constants if reassess is needed). Delete the rest.

### Success criteria

- Automated:
  - [x] `dotnet build` — 0 warnings, 0 errors (with the probe, and again after clean-up)
  - [x] `dotnet test` — existing tests pass
- Manual:
  - [x] Premise confirmed in `extensions.log` (`WS_THICKFRAME` set; client rect covers the
        screen when maximized)
  - [x] Q8 over the maximized main window, incl. JoyXoff, with the variant that passed
  - [x] Q8 over a dialog that reopens maximized
  - [x] Windows build number recorded
  - [x] Outcome A / B / neither written under "Spike results"

### Spike results

<Filled in during Phase 1.>

- Windows build: 10.0.26320 (`Environment.OSVersion` in the log)
- Premise (style bits, rects): **confirmed.** In `extensions.log` before SetProp, the
  maximized `MainWindow` has style `0x17CF0000`: `WS_THICKFRAME` and `WS_CAPTION` set.
  Window rect is `(-13,-13)-(3853,2173)`, 3866x2186, and the client rect is the same size,
  so it covers the screen and overhangs each edge by 13 px. That's more than the ~8 px
  the plan expected, probably because of display scaling.
- `CheckAccess` / `MainWindow` type: `True` / `Playnite.DesktopApp.Windows.MainWindow`, as
  expected. The plugin constructor also runs on the UI thread (thread 1), with
  `MainWindow=null` and no windows open yet.
- Baseline Q8: **bug reproduces.** The owner ran Baseline before any fix: no reveal over
  the maximized main window. The log was cleared afterwards, so the remaining
  `extensions.log` has no `variant=Baseline` lines.
- NonRude Q8 (main window, incl. JoyXoff): **fails from cold start-up.** No reveal on the
  main window, or on a child window opened afterwards. Pressing Win twice (open and close
  Start) doesn't fix it. After any window-state change (minimize → restore → maximize) it
  works every time, child windows included. Conclusion: setting the property alone isn't
  enough on a window that's already shown; the shell needs a state change before it
  re-reads it.
- NonRudeReassess Q8 (if run): **same as NonRude.** Fails from cold start-up (main window
  and child windows). Works after a minimize → restore → maximize. A `SWP_FRAMECHANGED`
  reassess doesn't make the shell re-read the property.
- NonRudeNudgeSize Q8 (main, incl. JoyXoff; dialog; flicker): **same as NonRude.** Fails
  from a cold start. A 1 px shrink and restore in the same dispatcher callback doesn't
  trigger a re-read.
- NonRudeNudgeState Q8 (if run; flicker): **fixes it.** But the window visibly animates:
  it looks like a quick minimize or restore, then animates back to maximized. Owner: "not
  very user friendly".
- NonRudeNudgeQuiet Q8: **fixes it, with no animation.** But the window still visibly
  shrinks to its restored size and then maximizes. Animation comes back for later manual
  restore/maximize. Owner: ideally no visible window change at all.
- NonRudeEarly Q8 (main incl. JoyXoff; dialog; what the log says about timing): **passes
  from a cold start**, with mouse and JoyXoff. There is no visible window change and
  child windows work too.
  - Timing from the log: the `Loaded` handler, registered from the constructor, set the
    property on `MainWindow` at 20:32:18.798. The window was then `state=Normal`,
    `visible=True`, at its restored rect 2920x1900.
  - By `OnApplicationStarted` (20:32:20.420) it was `Maximized`. So Playnite maximizes
    the main window _after_ `Loaded`, and the property is in place before that.
  - `SourceInitialized` wasn't needed: no window existed at construction.
  - Conclusion: the shell reads `NonRudeHWND` when the window maximizes. The property
    has to be set before that, which `OnApplicationStarted` is too late for.
- NonRudeNudgeQuietNoRedraw Q8 (if run): not run (NonRudeEarly passed).
- Restore → maximize again (note only): passes (see NonRude above).
- Dialog reopened maximized: **passes** under NonRudeEarly. `GameEditWindow` was already
  `state=Maximized` at `Loaded` (20:33:06.631), so our handler ran _after_ it maximized,
  yet the reveal still works. Unlike the main window under plain NonRude, a window that
  is already maximized when it's first shown seems to be read correctly.
- Game in front (windowed / full-screen): **passes** under NonRudeEarly, with Playnite
  maximized directly behind the game. Full-screen game: the taskbar doesn't show, as
  without the add-on. Windowed game (switched with Ctrl+Enter): the taskbar reveals
  normally. No D3 leakage.
- BottomInset (if run; screenshots): not run.
- Reassess needed: **no.**
- **Outcome: A**, with a timing condition. The `Window.Loaded` class handler must be
  registered in the plugin **constructor**, not in `OnApplicationStarted`. The approved
  Phase 2 and Phase 3 steps apply the fix from `OnApplicationStarted`, which the spike
  shows fails for the main window. Amend `design.md` and `plan.md` before Phase 2.

## Phase 2: Fix from start-up, Desktop mode only

_Amended 2026-11-28 (design Amendment 1, outline amended to match)._ The fix is now
started from the plugin constructor through `WindowWatcher`. Applying it from
`OnApplicationStarted` was too late (see Spike results).

### Steps

- [x] Change: `tests/ShowTaskbar.Tests/ShowTaskbar.Tests.csproj` — add
      `<PackageReference Include="PlayniteSDK" Version="6.19.0" />`. Without it,
      `Playnite.SDK.dll` isn't in the test output, because the plugin excludes runtime
      assets. Loading `ShowTaskbarPlugin` (base `GenericPlugin`) or `ApplicationMode`
      would then fail. This affects the test project only; the plugin still doesn't ship
      the SDK.
- [x] Change: `src/ShowTaskbar/ShowTaskbar.csproj` — add
      `<ItemGroup><InternalsVisibleTo Include="ShowTaskbar.Tests" /></ItemGroup>`.
- [x] Test: `tests/ShowTaskbar.Tests/ModeGateTests.cs` (new) — `[TestFixture] public class
ModeGateTests` with two tests:
      `Desktop_mode_activates` asserts `ShowTaskbarPlugin.ShouldActivate(ApplicationMode.Desktop)`
      is true, and `Fullscreen_mode_does_not_activate` asserts
      `ShouldActivate(ApplicationMode.Fullscreen)` is false. Run `dotnet test` and see it
      fail (compile error: `ShouldActivate` is missing).
- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — add
      `internal static bool ShouldActivate(ApplicationMode mode) => mode == ApplicationMode.Desktop;`
      Tests go green.
- [x] Change: `src/ShowTaskbar/RevealFix.cs` (new). No reassess (Spike results: not
      needed). The success log line includes `WindowState`, which detects the start-up
      order risk (design, Risks).

  ```csharp
  internal static class RevealFix
  {
      private static readonly ILogger _logger = LogManager.GetLogger();

      public static void Apply(Window window)
      {
          try
          {
              var hwnd = new WindowInteropHelper(window).Handle;
              if (hwnd == IntPtr.Zero) { _logger.Warn($"Show Taskbar: {window.GetType().FullName} has no HWND yet, skipped."); return; }
              if (!NativeMethods.SetProp(hwnd, "NonRudeHWND", (IntPtr)1))
              { _logger.Warn($"Show Taskbar: SetProp failed on {window.GetType().FullName} ({Marshal.GetLastWin32Error()})."); return; }
              _logger.Info($"Show Taskbar: reveal fix applied to {window.GetType().FullName} (0x{hwnd.ToInt64():X}, {window.WindowState}).");
          }
          catch (Exception ex) { _logger.Error(ex, "Show Taskbar: reveal fix failed."); }
      }
  }
  ```

  Calling `Apply` twice on the same window is harmless.

- [x] Change: `src/ShowTaskbar/WindowWatcher.cs` (new). The code is unchanged from the old
      Phase 3:

  ```csharp
  internal sealed class WindowWatcher
  {
      private readonly Action<Window> _apply;
      private bool _started;
      private volatile bool _stopped;

      public WindowWatcher(Action<Window> apply) { _apply = apply; }

      public void Start()
      {
          if (_started) return;
          _started = true;
          EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
              new RoutedEventHandler(OnLoaded));
          foreach (Window w in Application.Current.Windows) _apply(w);   // safety-net sweep (design D2)
      }

      public void Stop() { _stopped = true; }   // class handlers can't be unregistered (D2)

      private void OnLoaded(object sender, RoutedEventArgs e)
      {
          if (_stopped) return;
          if (sender is Window w) _apply(w);
      }
  }
  ```

  `_apply` is `RevealFix.Apply`, which never throws, so no extra try/catch is needed here.

- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs`
  - Add the field `private WindowWatcher _watcher;`.
  - Replace the empty constructor body with the code below. `OnApplicationStarted` stays
    as it is (the version log line only).

  ```csharp
  public ShowTaskbarPlugin(IPlayniteAPI api) : base(api)
  {
      try
      {
          var mode = api.ApplicationInfo.Mode;
          _logger.Info($"Show Taskbar: loaded in {mode} mode.");
          if (!ShouldActivate(mode)) return;
          var app = Application.Current;
          if (app == null || !app.Dispatcher.CheckAccess())
          {
              _logger.Warn("Show Taskbar: not on the UI thread at load; reveal fix not started.");
              return;
          }
          _watcher = new WindowWatcher(RevealFix.Apply);
          _watcher.Start();
      }
      catch (Exception ex) { _logger.Error(ex, "Show Taskbar failed during load."); }
  }
  ```

  The UI-thread guard is there because the spike saw thread 1, but no document guarantees
  it (research §9). If the warning ever appears, stop and go back to design. Don't fall back
  to `OnApplicationStarted`.

### Success criteria

- Automated:
  - [x] `dotnet test` — `ModeGateTests` (2) and `ManifestTests` pass
  - [x] `dotnet build` — 0 warnings
- Manual (close Playnite before `dotnet build`):
  - [x] Desktop mode, cold start with the main window maximized: Q8 incl. JoyXoff passes,
        with no visible change to the window
  - [x] `extensions.log` shows `loaded in Desktop mode`, then one
        `reveal fix applied to Playnite.DesktopApp.Windows.MainWindow (..., Normal)`. If it
        says `Maximized`, stop: the start-up order assumption is broken.
  - [x] Restart Playnite in Fullscreen mode: `loaded in Fullscreen mode` and no "reveal fix"
        line. The taskbar behaves as it does without the add-on. If the mode line says
        `Desktop` in Fullscreen mode, stop (design D4).

## Phase 2b: Behaviour tests for RevealFix

_Amendment 2026-11-28 (owner chose this in code review of Phase 2)._ The Phase 2 tests
cover only the mode gate. Add tests that check `RevealFix.Apply` really sets the property
on a real HWND. A window handle can be created without showing the window
(`WindowInteropHelper.EnsureHandle`), so these need Windows but not Playnite or a visible
window. `InternalsVisibleTo` stays (owner agreed). `WindowWatcher` and the constructor
stay untested by unit tests (owner chose: too costly; the manual checks cover them).
No production code changes in this phase.

### Steps

- [x] Change: `tests/ShowTaskbar.Tests/ShowTaskbar.Tests.csproj` — add
      `<UseWPF>true</UseWPF>` to the `PropertyGroup` so the tests can use `Window` and
      `WindowInteropHelper`.
- [x] Change: `tests/ShowTaskbar.Tests/TestNativeMethods.cs` (new) — `internal static
class TestNativeMethods` with
      `[DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] internal
    static extern IntPtr GetProp(IntPtr hWnd, string lpString);`. It lives in the test
      project because production code doesn't need it.
- [x] Test: `tests/ShowTaskbar.Tests/RevealFixTests.cs` (new) — `[TestFixture,
Apartment(ApartmentState.STA)] public class RevealFixTests`. Each test creates a
      `new Window()` and closes it in `finally` (or `[TearDown]`). The window is never shown.
  - `Apply_sets_NonRudeHWND_on_window_with_handle`: `EnsureHandle()`, `RevealFix.Apply(w)`,
    assert `GetProp(hwnd, "NonRudeHWND") == (IntPtr)1`.
  - `Apply_twice_leaves_property_set`: as above, calling `Apply` twice; the property is
    still `1`.
  - `Apply_on_window_without_handle_does_not_throw`: no `EnsureHandle`; assert
    `Assert.DoesNotThrow(() => RevealFix.Apply(w))` and that
    `new WindowInteropHelper(w).Handle` is still `IntPtr.Zero` (Apply must not create
    a handle).

  Seeing these fail first: these tests describe code that already exists. To confirm
  they can fail, temporarily change the property name in `RevealFix.cs` (e.g. to
  `"NonRudeHWNDx"`), run `dotnet test`, and see the first two fail on the `GetProp`
  assertion. Then revert. Don't commit the temporary change.

- [x] If `LogManager.GetLogger()` returns null or throws outside Playnite (so `Apply`
      fails for reasons that aren't the code under test), stop and report. Don't add a
      logging seam to production code without an amendment.

### Success criteria

- Automated:
  - [x] `dotnet test` — `RevealFixTests` (3), `ModeGateTests` (2) and `ManifestTests` (3)
        pass; no window appears on screen during the run
  - [x] `dotnet build` — 0 warnings
- Manual: none.

## Phase 3: Every Playnite window, plus no-regression checks

_Amended 2026-11-28._ `WindowWatcher` already exists after Phase 2.

### Steps

- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` — add an
      `OnApplicationStopped(OnApplicationStoppedEventArgs)` override that calls
      `_watcher?.Stop()` in try/catch with logging.
- [x] Change: `docs/TDD.md`:
  - **§10 D-007**, under Decision/Consequences: outcome A (`NonRudeHWND`), no reassess,
    Windows 11 build 26320. It works only if set before the window maximizes; the visible
    re-maximize nudge was rejected under Q1.
  - **§10 D-008:** the class handler is registered in the plugin constructor, before
    Playnite shows the main window. Consequence: depends on Playnite's start-up order
    (research §9; design, Risks).
  - **§2:** the WindowWatcher bullet gains "started from the plugin constructor".
  - Check the other edits from design "TDD impact" items 1–4 (already in `docs/TDD.md`) and
    change nothing else.

### Success criteria

- Automated:
  - [x] `dotnet build` — 0 warnings
  - [x] `dotnet test` — all tests pass
- Manual:
  - [x] `extensions.log`: one "reveal fix applied" line for the main window at start, and
        one more for each dialog opened
  - [x] Q8 over a Playnite dialog that opens maximized
  - [x] Q8 over a window created by another installed plugin, maximized. If no installed
        plugin opens a window, note that here.
  - [x] FR-8: a windowed game in front, then a full-screen game in front. The taskbar
        behaves as it does without the add-on (doesn't show over the game; reveals over a
        windowed game as normal)
  - [x] Q1: no gap or border change at any edge of the maximized main window; maximize,
        restore, minimize, Aero Snap (Win+arrows and drag) and game launch work as before
  - [x] Q6: Task Manager shows Playnite at ~0% CPU with Playnite in front and the cursor
        still, for about 30 s
  - [x] Main window Q8 incl. JoyXoff still passes (no regression from Phase 2)

## Follow-ups

- ~~`docs/TDD.md` §1 still says "As of `000-foundation` it is a walking skeleton".~~
  Done 2026-11-28 (owner approved): §1 now describes the 001 behaviour.
- ~~Version bump (`extension.yaml` + `<Version>`, D-006) for a 001 release.~~ Done
  2026-11-28 (owner approved): 0.1.0 → 0.2.0.
- No `icon.png` in `src/ShowTaskbar/`, so the `.pext` ships without one (the csproj copies
  it only if it exists) and Playnite shows a default icon. `docs/TDD.md` §7 lists it as
  present. Owner agreed: carry into 002 (add an icon, or fix §7).
