---
slug: 001-reveal-on-hover
stage: structure
status: approved
updated: 2026-11-28
---

# 001-reveal-on-hover — Structure outline

Phases 2 and 3 assume the spike picks mechanism A (`NonRudeHWND`, D1). If the spike ends
with "only B works" or "neither works", implementation stops after Phase 1 and this outline
is amended before anything else is built (D1 stop rule).

## Phase 1: Spike — prove the mechanism on the main window (throwaway)

- **Goal:** Find out, on the owner's machine, whether `NonRudeHWND` (then, if needed, a 1 px
  bottom inset) makes the taskbar reveal over the maximized main window, and record the
  answer.
- **Touches:** `src/ShowTaskbar/Spike/SpikeProbe.cs` (new, deleted at the end of the phase),
  `src/ShowTaskbar/NativeMethods.cs` (new, kept), `src/ShowTaskbar/ShowTaskbarPlugin.cs`
  (existing, temporary call to the probe), `thoughts/001-reveal-on-hover/plan.md` (spike
  results section).
- **Shape:**

  ```
  internal static class NativeMethods            // kept; only the entries the spike used survive
      bool   SetProp(IntPtr hWnd, string lpString, IntPtr hData);
      int    GetWindowLong(IntPtr hWnd, int nIndex);          // GWL_STYLE, WS_THICKFRAME, WS_CAPTION
      bool   GetWindowRect(IntPtr hWnd, out RECT r);
      bool   GetClientRect(IntPtr hWnd, out RECT r);
      bool   SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
      struct RECT { int Left, Top, Right, Bottom; }

  internal static class SpikeProbe               // throwaway
      void LogWindow(Window w, string label);    // style bits, window rect, client rect -> extensions.log
      void TryNonRude(Window w, bool reassess);  // SetProp, optionally SWP_FRAMECHANGED reassess
      void TryBottomInset(Window w);             // only if NonRudeHWND fails
  ```

- **Test checkpoint:**
  - Automated: `dotnet build` with 0 warnings; existing tests pass.
  - Manual: premise confirmed in the log (`WS_THICKFRAME` set; client rect covers the screen
    when maximized). Ten reveals over maximized Playnite vs ten over the bare desktop (Q8),
    including JoyXoff. One maximized dialog reopened maximized. Windows build number
    recorded. Outcome A / B / neither written into `plan.md`.

## Phase 2: Fix from start-up, Desktop mode only

_Amended 2026-11-28 (design Amendment 1)._ The old Phase 2 applied the fix to the main
window from `OnApplicationStarted`. The spike showed that is too late. The only way to
reach the main window in time is the `Window.Loaded` class handler registered in the
constructor, so `WindowWatcher` moves here from Phase 3.

- **Goal:** start Playnite in Desktop mode with the main window maximized, and the taskbar
  reveals with no visible change to the window. Fullscreen mode is untouched.
- **Touches:**
  - `src/ShowTaskbar/RevealFix.cs` (new)
  - `src/ShowTaskbar/WindowWatcher.cs` (new)
  - `src/ShowTaskbar/ShowTaskbarPlugin.cs` (existing)
  - `src/ShowTaskbar/NativeMethods.cs` (existing, `SetProp` only after Phase 1)
  - `src/ShowTaskbar/ShowTaskbar.csproj` (`InternalsVisibleTo`)
  - `tests/ShowTaskbar.Tests/ShowTaskbar.Tests.csproj` (PlayniteSDK reference)
  - `tests/ShowTaskbar.Tests/ModeGateTests.cs` (new)
- **Shape:**

  ```
  internal static class RevealFix
      void Apply(Window window);   // HWND via WindowInteropHelper; SetProp NonRudeHWND; no reassess;
                                   // logs type, HWND and WindowState; catches and logs, never throws

  internal sealed class WindowWatcher
      WindowWatcher(Action<Window> apply);
      void Start();    // RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, ...)
                       // + sweep of Application.Current.Windows (safety net); idempotent
      void Stop();     // sets a flag; class handlers can't be unregistered (D2)

  public class ShowTaskbarPlugin : GenericPlugin
      internal static bool ShouldActivate(ApplicationMode mode);   // Desktop only (D4)
      ShowTaskbarPlugin(IPlayniteAPI api);   // logs the mode; mode gate -> new WindowWatcher(RevealFix.Apply).Start();
                                             // try/catch, never throws (design, Patterns to follow)
  ```

- **Test checkpoint:**
  - Automated: `ModeGateTests` (Desktop → true, Fullscreen → false). `dotnet build` 0 warnings.
  - Manual, from a cold start:
    - Q8 incl. JoyXoff on the maximized main window, with no visible change to the window.
    - The log line for `MainWindow` shows `WindowState=Normal`.
    - The constructor's mode line reads `Desktop`.
    - Restart in Fullscreen mode: the mode line reads `Fullscreen`, there is no
      "reveal fix" line, and the taskbar behaves as it does without the add-on.

## Phase 3: Every Playnite window, plus no-regression checks

_Amended 2026-11-28._ The watcher already exists after Phase 2. This phase adds the stop
hook and the TDD edits, and checks everything beyond the main window.

- **Goal:** confirm that dialogs and plugin windows get the fix as they load, and that
  every "Desired end state" criterion holds, including FR-8 with games in front.
- **Touches:**
  - `src/ShowTaskbar/ShowTaskbarPlugin.cs` (existing): `OnApplicationStopped` calls
    `Stop()`.
  - `docs/TDD.md` (existing): D-007 outcome, the D-008 wording and the §2 tweak from design
    "TDD impact" item 5.
- **Shape:**
  ```
  public class ShowTaskbarPlugin : GenericPlugin
      public override void OnApplicationStopped(OnApplicationStoppedEventArgs args);   // _watcher?.Stop(), try/catch
  ```
- **Test checkpoint:**
  - Automated: `dotnet build` 0 warnings; all tests pass.
  - Manual:
    - Q8 on a dialog that opens maximized, and on a window created by another plugin.
    - FR-8: a windowed game, then a full-screen game, in front. The taskbar behaves as it
      does without the add-on.
    - Q1: no gap or border change. Maximize, restore, minimize, Aero Snap and game launch
      work as before.
    - Q6: Task Manager shows ~0% CPU with Playnite in front and the cursor still.
