---
slug: 002-survives-system-events
stage: questions
status: approved
updated: 2026-11-28
---

# Research questions

<!-- Neutral, fact-finding questions only. Must not reveal what we're building. -->

1. How does the add-on currently find Playnite's windows and apply its window property
   (`NonRudeHWND`)? When does it run, which windows does it touch, what state does it keep,
   what does it log, and how does it handle errors and shutdown?
2. On Windows 11, when and how does Explorer decide whether a top-level window is a
   "full-screen" or "rude" window for taskbar purposes? Which events or window changes make
   it re-check an existing window?
3. When Explorer restarts (crash, `taskkill`, or an update), what does it learn about
   windows that already exist, and how? Is a window property set before the restart still
   read afterwards? What does the `TaskbarCreated` registered message signal, and which
   windows receive it?
4. What happens to a maximized top-level window and its properties across sleep and
   resume, Modern Standby, and hibernate? Which messages (e.g. `WM_POWERBROADCAST`) and
   .NET events (e.g. `SystemEvents.PowerModeChanged`) are delivered, in what order, and on
   which thread?
5. What happens to a maximized WPF window when the screen resolution or display scaling
   changes, or when a full-screen game changes the resolution and exits? Which messages
   (`WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_SETTINGCHANGE`) and .NET events
   (`SystemEvents.DisplaySettingsChanged`) arrive, and does the window's maximized state or
   size change?
6. How does Playnite 10.65 itself react to sleep/resume, display changes and Explorer
   restarts? Does it recreate, re-show or re-maximize its windows?
7. How can a process read whether the taskbar's auto-hide setting is on (e.g.
   `SHAppBarMessage(ABM_GETSTATE)`), and is there a notification when it changes? What does
   Windows send to other windows when the user toggles it?
8. Does the taskbar's auto-hide setting change how Explorer treats a window that has
   `NonRudeHWND` set?
9. What conditions are known to leave the Windows 11 auto-hide taskbar shown when it
   should be hidden, or hidden when it should show? Include reports tied to resume, Explorer
   restart, display changes or window properties.
10. In a WPF app on .NET Framework 4.6.2, what are the ways to receive system messages
    (an `HwndSource` hook on an existing window, a message-only window, `SystemEvents`)?
    What are their threading rules, and what do they cost while idle?
11. Which window changes (e.g. maximize, restore, minimize, hide/show to tray, style or
    position changes) cause Windows to re-check a window's full-screen status, and what
    visible effect does each have on the window?
12. How can each event be reproduced on demand on a dev PC: sleep/resume, hibernate,
    Explorer restart, resolution change, scaling change, auto-hide toggle? Which can be
    scripted from the command line?
