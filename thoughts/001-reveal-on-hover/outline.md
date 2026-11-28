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

## Phase 2: Main window fix, Desktop mode only

- **Goal:** The production fix on the main window: start Playnite in Desktop mode, maximize,
  and the taskbar reveals; Fullscreen mode is untouched.
- **Touches:** `src/ShowTaskbar/RevealFix.cs` (new), `src/ShowTaskbar/ShowTaskbarPlugin.cs`
  (existing), `src/ShowTaskbar/NativeMethods.cs` (existing, trimmed to what is used),
  `tests/ShowTaskbar.Tests/ModeGateTests.cs` (new).
- **Shape:**

  ```
  internal static class RevealFix
      void Apply(Window window);                 // HWND via WindowInteropHelper; NonRudeHWND,
                                                 // plus the reassess step if the spike needed it;
                                                 // catches and logs, never throws

  public class ShowTaskbarPlugin : GenericPlugin
      internal static bool ShouldActivate(ApplicationMode mode);   // Desktop only (D4)
      public override void OnApplicationStarted(OnApplicationStartedEventArgs args);
                                                 // mode gate -> RevealFix.Apply(Application.Current.MainWindow)
  ```

- **Test checkpoint:**
  - Automated: `ModeGateTests` — Desktop → true, Fullscreen → false. `dotnet build` 0 warnings.
  - Manual: the Q8 ten-reveal check on the maximized main window; restart Playnite in
    Fullscreen mode and confirm no `extensions.log` line from the fix.

## Phase 3: Every Playnite window, plus no-regression checks

- **Goal:** Dialogs and plugin windows get the fix as they load, and every "Desktop state"
  criterion holds, including FR-8 with games in front.
- **Touches:** `src/ShowTaskbar/WindowWatcher.cs` (new), `src/ShowTaskbar/ShowTaskbarPlugin.cs`
  (existing), `docs/TDD.md` (existing: the agreed edits from design "TDD impact", with D-007
  updated with the spike outcome).
- **Shape:**
  ```
  internal sealed class WindowWatcher
      WindowWatcher(Action<Window> apply);
      void Start();        // RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, ...)
                           // + sweep of Application.Current.Windows; idempotent
      void Stop();         // sets a flag; class handlers can't be unregistered (D2)
  ```
  `ShowTaskbarPlugin.OnApplicationStarted` creates the watcher with `RevealFix.Apply` in place
  of the direct main-window call; `OnApplicationStopped` calls `Stop()`.
- **Test checkpoint:**
  - Automated: `dotnet build` 0 warnings; all tests pass.
  - Manual: Q8 check on a dialog that opens maximized and on a plugin-created window.
    FR-8: a windowed game and a full-screen game in front — taskbar behaves as without the
    add-on. Q1: no gap or border change; maximize, restore, minimize, Aero Snap and game
    launch unchanged. Q6: Task Manager shows ~0% CPU with Playnite in front and the cursor
    still.
