---
slug: 001-reveal-on-hover
stage: questions
status: approved
updated: 2026-11-28
---

# Research questions

<!-- Neutral, fact-finding questions only. Must not reveal what we're building. -->

1. How does Windows 11 Explorer decide when an auto-hide taskbar shows and hides? Which
   inputs (cursor position, foreground window, window bounds, window styles, messages) does
   it consider, and what is documented versus observed by the community?
2. How does Windows decide that a window is "full-screen" (sometimes called a "rude"
   window), and how does that classification change taskbar behaviour? Which window styles,
   bounds and properties feed into it on Windows 11?
3. What window styles, extended styles and bounds does a WPF `Window` end up with when
   maximized, for each combination of `WindowStyle`, `ResizeMode`, `AllowsTransparency` and
   `WindowChrome`? How do these compare with a standard Win32 maximized window?
4. How is Playnite 10.65's Desktop-mode main window defined (WindowStyle, WindowChrome,
   custom maximize handling, window state persistence)? Where in the Playnite source is
   this, and has it changed across 10.x?
5. What do the GitHub issue JosefNemec/Playnite#1106, its duplicates, and dotnet/wpf#3344
   record about cause, attempted fixes and outcomes?
6. What are the documented behaviour, requirements and Windows 11 status of: the
   `NonRudeHWND` window property, `ITaskbarList2::MarkFullscreenWindow`, and the
   `WS_CAPTION` / `WS_THICKFRAME` guidance in the Win32 taskbar documentation?
7. What other techniques have WPF or Win32 applications used so an auto-hide taskbar
   behaves normally over their maximized window (e.g. adjusted bounds, `WM_GETMINMAXINFO`
   handling, `SHAppBarMessage` queries)? What side effects are reported for each?
8. What does `SHAppBarMessage` expose about the taskbar (`ABM_GETSTATE`,
   `ABM_GETTASKBARPOS`, `ABM_GETAUTOHIDEBAREX`), and which taskbar window classes
   (`Shell_TrayWnd`, `Shell_SecondaryTrayWnd`) exist on Windows 11?
9. From inside a Playnite 10.x `GenericPlugin`, how can code reach the main window and its
   HWND (`Application.Current.MainWindow`, `HwndSource`)? On which thread do plugin
   lifecycle events run, and when during startup does the main window exist?
10. What mechanisms exist to observe foreground-window changes and window-state changes
    (`SetWinEventHook` with `EVENT_SYSTEM_FOREGROUND`, `HwndSource.AddHook`, WPF
    `StateChanged` / `Activated`), and what are their threading and CPU costs when nothing
    is happening?
11. What does the Playnite 10.x SDK tell plugins about game launches and running games
    (`OnGameStarting`, `OnGameStarted`, `OnGameStopped`), and what timing do those events
    have relative to the game's window appearing?
12. How do Playnite 10.65's own secondary windows (settings, edit game, dialogs) relate to
    the main window: owner/owned relationship, separate top-level HWNDs, and which becomes
    the foreground window? Which of them can be maximized, how are they created (a shared
    window base class or factory, or each on its own), and what window styles and chrome
    do they use?
13. What does a maximized WPF window do with Aero Snap, drag-to-restore and the
    window border when its styles or bounds differ from the defaults?
