---
slug: 002-survives-system-events
stage: research
status: approved
updated: 2026-11-28
---

# 002-survives-system-events — Research

## Summary

- The add-on sets `NonRudeHWND=1` once per WPF `Window`, on its `Loaded` event plus one sweep of `Application.Current.Windows` at construction. It keeps no per-window state, never removes the property, and never re-applies it after any system event (`src/ShowTaskbar/RevealFix.cs:23`, `src/ShowTaskbar/WindowWatcher.cs:18-20`).
- Microsoft documents `NonRudeHWND` as "call before showing a window". Secondary sources say Explorer reads it when the window is shown or resized, and that changing it on a visible window has no effect until Explorer next decides. Explorer's decision logic is undocumented, and two secondary sources disagree on which window changes trigger a re-check (Q2, Q11).
- `TaskbarCreated` is broadcast to all top-level windows when the taskbar is created. Microsoft's docs say nothing about window properties or full-screen state across an Explorer restart. A secondary summary of Raymond Chen's post says `MarkFullscreenWindow` state is lost on restart, but is silent on `NonRudeHWND` (Q3).
- Playnite 10.65 source (checked files only) has no handler for power, display-change, DPI-change or `TaskbarCreated`. It has `SessionEnding`, a `WM_HOTKEY` hook, and `LocationChanged` -> `UpdateScreenInformation`. The original "taskbar won't reveal when maximized" issue (#1106) was closed in 2020 without a root cause (Q6).
- `SystemEvents` runs on its own background thread and its own top-level hidden `WS_POPUP` window. In current dotnet/runtime source `PowerModeChanged` handles `PBT_APMRESUMESUSPEND` and does not handle `PBT_APMRESUMEAUTOMATIC` (Q4, Q10).
- Dev PC facts: `powercfg /a` reports S3 standby available, hibernation not enabled, Modern Standby (S0 low-power idle) not supported (Q12).

## Findings

### 1. How does the add-on currently find Playnite's windows and apply its window property (`NonRudeHWND`)? When does it run, which windows does it touch, what state does it keep, what does it log, and how does it handle errors and shutdown?

**Entry point and gating.**

- `ShowTaskbarPlugin` is a `GenericPlugin` (`src/ShowTaskbar/ShowTaskbarPlugin.cs:9`). All wiring happens in the constructor (`:17-37`), not in `OnApplicationStarted`.
- The constructor reads `api.ApplicationInfo.Mode` and logs `Show Taskbar: loaded in {mode} mode.` (`:21-22`).
- It returns without starting anything unless `ShouldActivate(mode)`, which is `mode == ApplicationMode.Desktop` (`:23`, `:39`).
- It also requires `Application.Current != null` and `Dispatcher.CheckAccess()` (i.e. on the UI thread). Otherwise it logs a warning, `not on the UI thread at load; reveal fix not started.`, and returns (`:24-29`).
- It then does `_watcher = new WindowWatcher(RevealFix.Apply); _watcher.Start();` (`:30-31`).

**Finding windows.** `WindowWatcher.Start()` (`src/ShowTaskbar/WindowWatcher.cs:14-21`):

- is guarded by a `_started` flag so it runs once (`:16-17`);
- registers a WPF class handler for `FrameworkElement.LoadedEvent` on `typeof(Window)` via `EventManager.RegisterClassHandler` (`:18-19`). This covers every `Window` (any subclass) whose `Loaded` fires after registration;
- then iterates `Application.Current.Windows` and calls `_apply(w)` on each, as a "safety-net sweep" (`:20`).

**Per-window trigger.** `OnLoaded` returns if `_stopped`, otherwise applies when `sender is Window` (`:25-29`). `Loaded` is the only trigger. There is no `SourceInitialized`, `StateChanged`, `IsVisibleChanged`, `HwndSource` hook, timer, or system-event subscription anywhere in `src/` (the source files are `AddonIdentity.cs`, `NativeMethods.cs`, `RevealFix.cs`, `ShowTaskbarPlugin.cs`, `WindowWatcher.cs`).

**Applying the property.** `RevealFix.Apply(Window)` (`src/ShowTaskbar/RevealFix.cs:13-34`):

- gets the HWND with `new WindowInteropHelper(window).Handle`. If it is `IntPtr.Zero`, it logs a warning (`has no HWND yet, skipped`) and returns (`:17-22`);
- calls `NativeMethods.SetProp(hwnd, "NonRudeHWND", (IntPtr)1)` (`:23`). On `false` it logs a warning including `Marshal.GetLastWin32Error()` and returns (`:23-27`);
- on success logs `reveal fix applied to {type} (0x{hwnd:X}, {WindowState}).` at Info (`:28`);
- wraps everything in `try/catch (Exception)` and logs at Error (`:30-33`).

**P/Invoke.** `SetProp` is `user32.dll`, `SetLastError = true`, `CharSet.Unicode` (`src/ShowTaskbar/NativeMethods.cs:8-10`). It is the only native method declared. There is no `RemoveProp`, `GetProp`, `RegisterWindowMessage`, or `SHAppBarMessage` declaration.

**State kept.**

- `ShowTaskbarPlugin._watcher` (`ShowTaskbarPlugin.cs:13`).
- `WindowWatcher._apply`, `_started`, and `_stopped` (a `volatile bool`) (`WindowWatcher.cs:8-10`).
- Nothing is remembered about which windows or HWNDs have been marked. Each `Loaded` applies again, regardless of earlier applications.

**Logging.**

- Info: load mode (`ShowTaskbarPlugin.cs:22`); `Show Taskbar {version} started.` in `OnApplicationStarted` (`:45-46`); apply success (`RevealFix.cs:28`).
- Warn: not on UI thread (`:27`); no HWND (`RevealFix.cs:20`); `SetProp` failed (`:25`).
- Error: load failure (`:35`), start-up failure (`:50`), shutdown failure (`:62`), apply failure (`RevealFix.cs:32`).
- The logger is `LogManager.GetLogger()` in each class.

**Shutdown.**

- `OnApplicationStopped` calls `_watcher?.Stop()` inside `try/catch` (`ShowTaskbarPlugin.cs:54-64`).
- `Stop()` only sets `_stopped = true`, with the comment "class handlers can't be unregistered (D2)" (`WindowWatcher.cs:23`).
- The property is not removed and nothing else is disposed.

### 2. On Windows 11, when and how does Explorer decide whether a top-level window is a "full-screen" or "rude" window for taskbar purposes? Which events or window changes make it re-check an existing window?

Explorer's rule is not documented by Microsoft. What exists:

**Official (Microsoft Learn).**

- `ITaskbarList2::MarkFullscreenWindow` remarks: with `fFullscreen=TRUE` "the Shell treats this window as a full-screen window, and the taskbar is moved to the bottom of the z-order when this window is active". With `FALSE` the Shell "depends on its automatic detection facility ... possibly still flagging the window as full-screen." "Since Windows 7, call `SetProp(hwnd, L"NonRudeHWND", ...TRUE)` before showing a window to indicate to the Shell that the window should not be treated as full-screen ... the Shell will not fall back to its automatic detection facility." https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow (page updated 2026-05-15).
- The Taskbar overview says a window can cover the taskbar "by explicitly setting the size of the window rectangle equal to the size of the screen". "For Windows 2000 systems or later, the window must lack either WS_CAPTION or WS_THICKFRAME, or else the window must be sized so that the client area covers the entire screen." https://learn.microsoft.com/en-us/windows/win32/shell/taskbar

**Secondary: Raymond Chen, "How can I create a window the size of the screen without it being treated as a fullscreen window?" (2025-05-22).**

- The fetch tool returned only a paraphrase, not verbatim text.
- Paraphrase: the Shell decides by checking whether the window covers the screen. `NonRudeHWND=1` declares a window definitely not full-screen. The property is read when the window is shown or when it might be treated as full-screen (e.g. it resizes to cover the screen). Changing it later has no effect until the next decision (e.g. hide then show).
- https://devblogs.microsoft.com/oldnewthing/20250522-00/ (body not directly verified).

**Secondary: dechamps/RudeWindowFixer README** (reverse-engineering on Windows 11 21H2 build 22000.434; author says details are guesswork and other versions may differ).

- The "Rude Window Manager" is `twinui!CGlobalRudeWindowManager` in `explorer.exe`.
- It listens to a narrow set of shell hook events: full-screen enter/exit (undocumented `wParam` values `0x35`/`0x36`) and window activation (`HSHELL_WINDOWACTIVATED`, `HSHELL_RUDEAPPACTIVATED`).
- On those it runs `RecalculateRudeWindowState()` per monitor.
- The README says "A change to window dimensions is not an event `CGlobalRudeWindowManager` reacts to."
- Window rects come from `GetWindowRect()` (client rect for bordered windows). A minimized window sits at (-32000,-32000) and overlaps no monitor.
- `NonRudeHWND` is described as an undocumented property the manager is "known to look for". The ALT+TAB window is exempt for that reason.
- https://github.com/dechamps/RudeWindowFixer

**Conflict between sources.** Raymond Chen (paraphrased): resize can cause a decision. RudeWindowFixer: dimension changes are not an event the manager reacts to, only activation and full-screen messages. Microsoft Learn doesn't resolve this.

**Secondary (unverified AI-generated comment).** A Firefox Bugzilla comment, labelled "From Claude", says Windows "only checks that property when a window is shown or resized". The page does not verify it. https://bugzilla.mozilla.org/show_bug.cgi?id=2085170

### 3. When Explorer restarts (crash, `taskkill`, or an update), what does it learn about windows that already exist, and how? Is a window property set before the restart still read afterwards? What does the `TaskbarCreated` registered message signal, and which windows receive it?

**`TaskbarCreated` (official).**

- "When the taskbar is created, it registers a message with the TaskbarCreated string and then broadcasts this message to all top-level windows. When your taskbar application receives this message, it should assume that any taskbar icons it added have been removed and add them again." The doc says it "generally applies only to services that are already running when the Shell launches".
- "On Windows 10, the taskbar also broadcasts this message when the DPI of the primary display changes."
- https://learn.microsoft.com/en-us/windows/win32/shell/taskbar (section "Taskbar Creation Notification", page updated 2025-03-11).
- The page's example uses `RegisterWindowMessage(TEXT("TaskbarCreated"))`.

**Window property across restart.**

- Microsoft Learn does not say what Explorer learns about existing windows after a restart, or whether `NonRudeHWND` is read again.
- `SetProp` docs: the property lives in the window's property list, and the app must remove entries before the window is destroyed (`WM_NCDESTROY`). `SetProp` is subject to UIPI (`GetLastError` 5 when blocked). https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setpropw
- The property is on the app's own window, not in Explorer's process. The docs imply this, but no source states directly that it survives an Explorer restart.
- The Raymond Chen paraphrase says `MarkFullscreenWindow` state "is lost when the window is hidden, and when Explorer restarts (listen for `TaskbarCreated` and reapply it)". It says nothing about `NonRudeHWND` in that respect.
- RudeWindowFixer's README does not address Explorer restarts. A web search for "NonRudeHWND ... Explorer restart" found no source discussing it.
- No source found on how Explorer enumerates existing windows at start-up. **Unknown** (see Unknowns).

### 4. What happens to a maximized top-level window and its properties across sleep and resume, Modern Standby, and hibernate? Which messages (e.g. `WM_POWERBROADCAST`) and .NET events (e.g. `SystemEvents.PowerModeChanged`) are delivered, in what order, and on which thread?

**Messages (official).** https://learn.microsoft.com/en-us/windows/win32/power/wm-powerbroadcast

- `PBT_APMSUSPEND` (4): system suspending. `PBT_APMRESUMEAUTOMATIC` (0x12): "sent every time the system resumes". `PBT_APMRESUMESUSPEND` (7): "sent after PBT_APMRESUMEAUTOMATIC if the resume is triggered by user input, such as pressing a key".
- `WM_POWERBROADCAST` "do[es] not distinguish between different low-power states".
- A window gets it through its `WindowProc`.

**Power states (official).** https://learn.microsoft.com/en-us/windows/win32/power/system-power-states

- On hibernate "the user session is closed and the user state is saved." On resume "drivers and services are notified but aren't restarted."
- The page does not say what happens to window state, properties, or app notifications for desktop apps in a hibernate cycle. For S1-S3, "Applications need to be prepared for this" only for critical transitions that skip notification.

**Modern Standby (official).**

- On entry, a "Desktop Activity Moderator" phase "suspends desktop applications". "Windows prevents desktop applications from running during any part of modern standby after completing the DAM phase." https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/prepare-software-for-modern-standby
- On resume "the display is immediately turned on ... desktop applications resume". https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/modern-standby
- The docs fetched do not say whether `WM_POWERBROADCAST` suspend/resume messages are delivered to desktop apps in Modern Standby. **Unknown**.

**`SystemEvents.PowerModeChanged` (.NET).**

- "Occurs when the user suspends or resumes the system." "This event is only raised if the message pump is running." Because it is static "you must detach your event handlers ... or memory leaks will result." https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.powermodechanged?view=netframework-4.6.2 (page lists netframework-4.6.2 among monikers; body shown is shared).
- Class remarks: "any delegates attached to the event are called using the thread that monitors for system events. Therefore, you should make any calls from your event handlers thread-safe." https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents?view=netframework-4.6.2
- Current dotnet/runtime source (`main`, **not** the .NET Framework 4.6.2 source) maps `PBT_APMSUSPEND` and `PBT_APMSTANDBY` to `PowerModes.Suspend`, and `PBT_APMRESUMECRITICAL`, `PBT_APMRESUMESUSPEND`, `PBT_APMRESUMESTANDBY` to `PowerModes.Resume`. `PBT_APMRESUMEAUTOMATIC` falls to `default: return`, so it raises nothing. https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/Microsoft.Win32.SystemEvents/src/Microsoft/Win32/SystemEvents.cs
- The same source says subscriptions capture `AsyncOperationManager.SynchronizationContext` at subscribe time. If non-null, the callback is invoked with `_syncContext.Send(...)`. If null, it runs on the events thread.
- Reported issue: `PowerModeChanged` Suspend/Resume not fired on Windows 11 when the user sleeps manually; reproduced on .NET 6 and 8; labelled `tracking-external-issue` and closed as external on 2025-02-10. https://github.com/dotnet/runtime/issues/78162

**Effect on the maximized window and its properties.** **Unknown**: no source found that documents it. Reports of auto-hide state breaking after sleep/monitor wake are in Q9.

### 5. What happens to a maximized WPF window when the screen resolution or display scaling changes, or when a full-screen game changes the resolution and exits? Which messages (`WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_SETTINGCHANGE`) and .NET events (`SystemEvents.DisplaySettingsChanged`) arrive, and does the window's maximized state or size change?

**Messages (official).**

- `WM_DISPLAYCHANGE`: "sent to all windows when the display resolution has changed"; "only sent to top-level windows. For all other windows it is posted." `wParam` = new bit depth, `lParam` low/high word = horizontal/vertical resolution. https://learn.microsoft.com/en-us/windows/win32/gdi/wm-displaychange
- `WM_DPICHANGED`: sent when the window moves to a monitor with different DPI, or the DPI of its monitor changes. "Only relevant for PROCESS_PER_MONITOR_DPI_AWARE applications or DPI_AWARENESS_PER_MONITOR_AWARE threads"; may be received but "can be safely ignored" for DPI-unaware or system-aware windows. `lParam` is a suggested `RECT` that apps are expected to apply with `SetWindowPos`. https://learn.microsoft.com/en-us/windows/win32/hidpi/wm-dpichanged
- `WM_SETTINGCHANGE`: sent to all top-level windows when `SystemParametersInfo` changes a system-wide setting or policy changes. `lParam` points to a string naming the area; it "does not usually indicate which specific system parameter changed." https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-settingchange
- Which of these a particular resolution or scaling change produces on Windows 11 (e.g. whether `SPI_SETWORKAREA` fires `WM_SETTINGCHANGE`) is **not stated** in the fetched docs.

**.NET.** `SystemEvents.DisplaySettingsChanging` and `DisplaySettingsChanged` exist ("Occurs when the user changes the display settings"). In current runtime source, `WM_DISPLAYCHANGE` is re-posted to the events window as `WM_REFLECT + msg`, which calls `OnDisplaySettingsChanging()` then `OnDisplaySettingsChanged()` (same source URL as Q4). Same threading rule as Q4.

**Maximized WPF window state/size.**

- A Telerik feedback item reports that for a maximized `RadWindow` opened at one resolution, changing to a larger resolution does not update the window size. Its suggested fix: in `SystemEvents.DisplaySettingsChanged`, set `WindowState` to `Normal` then back to `Maximized`. https://feedback.telerik.com/wpf/1512512-window-wrong-size-when-the-window-is-maximized-and-the-screen-resolution-is-changed (third-party control, not plain `Window`)
- A blog post describes a WPF bug where a maximized window doesn't cover the working area after a screen-setup change, worked around with a `WM_GETMINMAXINFO` hook. https://xyzzer.wordpress.com/2010/10/19/fixing-full-screen-wpf-windows/ (2010, not verified against Playnite).
- A forum thread says `SizeChanged` may not fire when a window is maximized; suggests `StateChanged`. https://social.msdn.microsoft.com/forums/vstudio/en-US/82054756-e5c9-4e79-96c4-48f9a0bb8cde/wpf-window-maximise-does-not-trigger-sizechange
- Playnite's own window is a custom-chrome WPF window (Q6). No source found for how it behaves on resolution change. For the full-screen-game-exits sequence: **Unknown**.

### 6. How does Playnite 10.65 itself react to sleep/resume, display changes and Explorer restarts? Does it recreate, re-show or re-maximize its windows?

Source checked at tag `10.65` (latest tag; GitHub tags page lists 10.65 as 2026-11-18). Files read through `raw.githubusercontent.com/JosefNemec/Playnite/10.65/source/...`. Fetched with a summarising tool, so "absent" means absent in the returned analysis, not a full-repo grep.

- `Playnite.DesktopApp/DesktopApplication.cs`: no `SystemEvents`, power, display, `TaskbarCreated`, `WndProc` or `HwndSource` handling. Has `Restore()`, `Minimize()`, `LoadTrayIcon()`, `ReleaseResources()`.
- `Playnite/App/PlayniteApplication.cs`: `CurrentNative.SessionEnding += Application_SessionEnding` (logs "Shutting down application because of session ending.", saves settings, releases resources, shuts down). `UpdateScreenInformation(Controls.WindowBase)` sets `DpiScale = VisualTreeHelper.GetDpi(window)` and `CurrentScreen = window.GetScreen()`. No `SystemEvents`, power, display-settings, or `TaskbarCreated`.
- `Playnite.DesktopApp/ViewModels/DesktopAppViewModel.cs`: `WindowState` setter hides the window (`Visibility = Hidden`) when minimizing with MinimizeToTray and EnableTray. `OpenView()` calls `Window.Show(this)` and `App.UpdateScreenInformation(...)`; `Window_LocationChanged` calls `App.UpdateScreenInformation(...)`. `RegisterSystemSearchHotkey()` uses `RegisterHotKeyHandler(1337, ...)`. No `SystemEvents`, power, display-settings, or `WM_` messages.
- `Playnite/Controls/WindowBase.cs`: `hwndSource.AddHook(HwndHook)` in `Loaded`, `RemoveHook` in `Closed`. The hook handles only `WM_HOTKEY`. `MaximizeButton_Click` toggles `WindowState` between `Normal` and `Maximized`. No `WindowChrome` class is used (it appears only in a comment: "custom WindowChrome (all Playnite windows)"). Not present: `WM_GETMINMAXINFO`, `WM_DPICHANGED`, `WM_DISPLAYCHANGE`, `SystemEvents`.
- `Playnite/Windows/WindowBase.cs`: 404. `Playnite.DesktopApp/Windows/MainWindow.xaml.cs`: only a `WindowPositionHandler(this, "Main_V2", ...)`.
- `Playnite/ObservablePowerStatus.cs`: polls battery every 10 s and posts `PropertyChanged`; subscribes to no system events.
- `Playnite/WindowsNotifyIconManager.cs`: uses `System.Windows.Forms.NotifyIcon`; no `TaskbarCreated` handling in that file.
- Tray icon in `DesktopApplication.LoadTrayIcon()`: Playnite's own tray class, not read in full. Whether it handles Explorer restart: **Unknown** (see Unknowns).

**Original taskbar issue.** JosefNemec/Playnite #1106 "Unable to access auto-hidden taskbar when Playnite is maximized" (opened April 2019). Maintainer, 2020-03-05: no working solution, partial fix left visual glitches, fixes from ControlzEx and MahApps.Metro didn't help. Closed 2020-10-09 as completed, with the statement that a reliable fix was "virtually impossible" for him and would need WPF-library support. Duplicates #2631, #3116 (Windows 11: "doesn't show up in the desktop app until the window is minimized"), #3345 ("shrinking the window below full screen makes the hidden taskbar work"). https://github.com/JosefNemec/Playnite/issues/1106

**Re-creation / re-show / re-maximize on system events.** No code path found in the files above. **Unknown** for the files not read (e.g. `GamesEditor`, theme/XAML code-behind).

### 7. How can a process read whether the taskbar's auto-hide setting is on (e.g. `SHAppBarMessage(ABM_GETSTATE)`), and is there a notification when it changes? What does Windows send to other windows when the user toggles it?

- `ABM_GETSTATE`: `SHAppBarMessage(ABM_GETSTATE, &appbardata)`. Only `cbSize` need be set. Returns 0 if neither state; otherwise `ABS_AUTOHIDE` and/or `ABS_ALWAYSONTOP`. "As of Windows 7, ABS_ALWAYSONTOP is no longer returned because the taskbar is always in that state." https://learn.microsoft.com/en-us/windows/win32/shell/abm-getstate. Function: https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage (min client Windows XP; `shell32.dll`).
- Notification: `ABN_STATECHANGE` "Notifies an appbar that the taskbar's autohide or always-on-top state has changed — that is, the user has selected or cleared the 'Always on top' or 'Auto hide' check box." No parameters. https://learn.microsoft.com/en-us/windows/win32/shell/abn-statechange. The Taskbar page says to "process the ABN_STATECHANGE notification message in your window procedure." https://learn.microsoft.com/en-us/windows/win32/shell/taskbar
- `ABN_STATECHANGE` is delivered to an _appbar_. The docs fetched don't show the registration step (`ABM_NEW` + `uCallbackMessage` is documented separately as "Registers a new appbar and specifies the message identifier that the system should use to send notification messages"). Whether Windows 11's taskbar still sends it, and to which windows, is **not confirmed** by any source found.
- Whether a `WM_SETTINGCHANGE` (or another broadcast) is sent when the user toggles auto-hide on Windows 11: **Unknown**. The `WM_SETTINGCHANGE` docs don't list a taskbar string. A search snippet (not a primary source) mentions the setting living in the `StuckRects3` registry key under `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer`.
- `ABM_SETSTATE` (the setter) takes the state in `lParam`, requires `cbSize` and `hWnd`, "Always returns TRUE". https://learn.microsoft.com/en-us/windows/win32/shell/abm-setstate

### 8. Does the taskbar's auto-hide setting change how Explorer treats a window that has `NonRudeHWND` set?

**Unknown.** No source found states that auto-hide changes how `NonRudeHWND` is treated. Related facts: the MarkFullscreenWindow docs describe `NonRudeHWND` independent of auto-hide ("ensures the taskbar does not adjust itself to be below the window in z-order"). Several third-party reports apply it to fix auto-hide reveal with maximized custom-frame windows (Q9). RudeWindowFixer's known-issue (Start-menu click while taskbar hide animation finishes, with auto-hide on) is described as unrelated to the Rude Window Manager.

### 9. What conditions are known to leave the Windows 11 auto-hide taskbar shown when it should be hidden, or hidden when it should show? Include reports tied to resume, Explorer restart, display changes or window properties.

All reports below are community or third-party, not Microsoft documentation.

**Window properties / frame (taskbar won't reveal under maximized window).**

- Playnite #1106 and duplicates (Q6): custom frame hypothesised to cover the 1-pixel reveal edge.
- dotnet/wpf #3344: a maximized, non-topmost WPF window stops the auto-hide taskbar from sliding open; Windows Forms and Notepad behave correctly; reproduced on .NET Framework 4.8, .NET Core 3.1 (Windows 10 build 19041.450) and .NET 9 (2025-01-15). A commenter's workaround adds `WS_THICKFRAME` via private reflection. Status open, "Future" milestone. No official cause. https://github.com/dotnet/wpf/issues/3344
- Web-search results list matching reports in Electron (#5990, #18321), Flutter `window_manager` #438 (suggested fix `SetProp(hWnd, L"NonRudeHWND", TRUE)`), and openai/codex #45369. Not opened individually, so only the search-result summary backs these.

**Resume / monitor wake.**

- Windhawk mods issue #7894 (opened 2026-11-23): Windows 11 25H2 (10.0.26200), dual monitors, occasionally after monitor wake, Explorer shows "A toolbar is already hidden on this side of your screen". The reporter's analysis (AI-assisted reverse engineering) says the secondary taskbar can remain registered as the primary's bottom auto-hide bar during sleep/wake. Mod maintainer says it is "a Windows auto-hide bug" that also occurs without the mod. https://github.com/ramensoftware/windhawk-mods/issues/7894
- Search results also report auto-hide being switched off after sleep (Microsoft Q&A 1689002) and a Tech Community report of build 26220 where hover reveal fails with maximized windows ~90% of the time while the Windows key still shows the taskbar. https://techcommunity.microsoft.com/discussions/windows11/taskbar-auto-hide-hover-trigger-buried-by-maximized-windows-dwm-z-order-bug---bu/4508187 (summary only, page not opened).

**Explorer restart.**

- One ElevenForum user reported restarting Explorer with the window maximized fixed it; the build 26220 report says it often persists after a shell restart (search-result summary). No source linking Explorer restart to a _new_ auto-hide failure was found.

**Display change.** No source specifically tying display/resolution changes to auto-hide failure on Windows 11 other than the multi-monitor wake report above.

**Click timing.** RudeWindowFixer issue #3 / README: with auto-hide on, clicking at the exact moment the taskbar finishes its hide animation leaves the taskbar not topmost (regression in build 22000.556, fixed around 22621.1105 per the author). https://github.com/dechamps/RudeWindowFixer

**Overlays.** An ElevenForum user reported turning off an "In-Game Overlay" restored the taskbar on top (search-result summary only).

### 10. In a WPF app on .NET Framework 4.6.2, what are the ways to receive system messages (an `HwndSource` hook on an existing window, a message-only window, `SystemEvents`)? What are their threading rules, and what do they cost while idle?

**`HwndSource.AddHook`.** https://learn.microsoft.com/en-us/dotnet/api/system.windows.interop.hwndsource.addhook?view=netframework-4.6.2

- "Adds an event handler that receives all window messages." All window messages that the HwndSource's main window procedure receives "are also forwarded to the HwndSourceHook delegates". Hooks run in the order added; a hook returning `handled=true` stops later hooks for that message.
- The page states no explicit threading rule. The hook is called from the window procedure, i.e. on the thread that owns the window (the WPF UI thread for a normal WPF `Window`). The page does not say this in words.
- Attribute: `[SecurityCritical]`, "not available in the Internet security zone".
- The Playnite `WindowBase` already uses this pattern (`HwndHook`, Q6).
- Messages arrive only if the window receives them. Per the docs: `WM_DISPLAYCHANGE` and `WM_SETTINGCHANGE` go to top-level windows; `TaskbarCreated` is broadcast to top-level windows; `WM_POWERBROADCAST` "A window receives this message through its WindowProc".

**Message-only window.** Win32 docs: "A message-only window enables you to send and receive messages. It is not visible, has no z-order, cannot be enumerated, and does not receive broadcast messages." https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features (section "Message-Only Windows"). It is created with `HWND_MESSAGE` as parent. The page fetched does not give a WPF `HwndSource` recipe. Whether it receives `WM_DISPLAYCHANGE` (documented as sent to "top-level windows") or `TaskbarCreated` (broadcast to top-level windows): not stated; **Unknown** for message-only windows.

**`SystemEvents`.**

- Remarks (above): handlers run on the thread that monitors for system events; keep them thread-safe; "Do not perform time-consuming processing on the thread that raises a system event handler because it might prevent other applications from functioning." Static events must be detached or they leak. https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents?view=netframework-4.6.2
- Current runtime source: dedicated background thread named ".NET System Events" (`IsBackground = true`), hidden `WS_POPUP` window with class `.NET-BroadcastEventWindow.<hash>.0`, parent `IntPtr.Zero` (so not message-only). Marshals to the subscriber's captured `SynchronizationContext` via `Send` if one was non-null at subscribe time. This is `main`, not Framework 4.6.2 source.
- Events listed: `DisplaySettingsChanged/Changing`, `PowerModeChanged`, `SessionSwitch`, `UserPreferenceChanged/Changing`, `TimeChanged`, `TimerElapsed`, etc.

**Idle cost.** No source quantifies idle cost for any of the three. Structural facts only: `SystemEvents` keeps one extra thread plus one hidden window; an `HwndSource` hook adds a delegate call on every message the window receives; a class handler (as the add-on uses) fires only on `Loaded`. **Unknown** beyond that.

### 11. Which window changes (e.g. maximize, restore, minimize, hide/show to tray, style or position changes) cause Windows to re-check a window's full-screen status, and what visible effect does each have on the window?

No Microsoft source enumerates these. Evidence by change:

- **Show (including hide then show):** `NonRudeHWND` must be set "before showing a window" (Microsoft Learn); Raymond Chen paraphrase: re-decision happens e.g. after hide and show.
- **Resize to cover the screen:** per Raymond Chen paraphrase, a resize that makes the window cover the screen is a decision point. RudeWindowFixer says dimension changes are not an event the manager reacts to (Q2).
- **Activation:** RudeWindowFixer: `HSHELL_WINDOWACTIVATED` / `HSHELL_RUDEAPPACTIVATED` trigger recalculation. Activation notifications race with `WM_WINDOWPOSCHANGING`, so stale dimensions can be read.
- **Minimize:** the window moves to (-32000,-32000), overlapping no monitor, so it is skipped (RudeWindowFixer). Playnite #3116 reports the taskbar "doesn't show up ... until the window is minimized."
- **Un-maximize / shrink:** Playnite #3345 reports shrinking below full screen makes the hidden taskbar work.
- **Style changes:** Taskbar docs: a window covers the taskbar only if it lacks `WS_CAPTION` or `WS_THICKFRAME`, or its client area covers the screen. A `WS_THICKFRAME` change is the workaround in dotnet/wpf #3344. The visible effect of a style change on rude status is not documented.
- **Visible effect on the window itself** of each (flicker, z-order, taskbar slide): not documented in any source found. Playnite #1106 maintainer notes a partial fix "sometimes left visual glitches at the top of the window". For tray hide/show, Playnite's `WindowState` setter sets `Visibility = Hidden` on minimize-to-tray (`DesktopAppViewModel`, Q6); no source on rude-status effect.

### 12. How can each event be reproduced on demand on a dev PC: sleep/resume, hibernate, Explorer restart, resolution change, scaling change, auto-hide toggle? Which can be scripted from the command line?

**This dev PC (`cmd /c "powercfg /a"`):** S3 Standby available; S1, S2, Hibernate ("Hibernation has not been enabled"), S0 Low Power Idle (Modern Standby; "The system firmware does not support this standby state"), Hybrid Sleep and Fast Startup not available. Playnite is installed at `C:\Users\alext\AppData\Local\Playnite`. Playnite version not read.

| Event             | Documented/reported method                                                                                                                                                                                                                         | Evidence                                                                                                                                                              |
| ----------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Sleep/resume      | `SetSuspendState(FALSE, ...)` in `PowrProf.dll` (needs `SE_SHUTDOWN_NAME`). Start menu / power button. Wake by key press (also sends `PBT_APMRESUMESUSPEND`).                                                                                      | https://learn.microsoft.com/en-us/windows/win32/api/powrprof/nf-powrprof-setsuspendstate. A `rundll32 powrprof.dll,SetSuspendState` wrapper was not verified here.    |
| Hibernate         | `shutdown /h` ("if hibernation is enabled"); `SetSuspendState(TRUE, ...)`. Hibernation is currently disabled on this PC; `powercfg /h on` enables it (powercfg doc page shown in system-power-states uses `powercfg /h /type ...`, `powercfg /a`). | https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/shutdown ; https://learn.microsoft.com/en-us/windows/win32/power/system-power-states |
| Modern Standby    | Not available on this PC (above).                                                                                                                                                                                                                  | `powercfg /a` output                                                                                                                                                  |
| Explorer restart  | `taskkill /f /im explorer.exe` then `start explorer.exe` (from a Microsoft Q&A search result); Task Manager "Restart".                                                                                                                             | https://learn.microsoft.com/en-us/answers/questions/915094/windows-11-taskbar-auto-hide-issue (snippet)                                                               |
| Resolution change | `ChangeDisplaySettingsEx` via P/Invoke from PowerShell, or Settings > Display.                                                                                                                                                                     | https://github.com/lust4life/display-resolution ; docs link in search result: `nf-winuser-changedisplaysettingsa`                                                     |
| Scaling change    | Settings > Display > Scale. Third-party `SetDPI.exe <scale> [monitor]` changes scale without reboot. Registry-only (`LogPixels` etc.) needs log off.                                                                                               | https://github.com/imniko/SetDPI (search-result summary)                                                                                                              |
| Auto-hide toggle  | Taskbar settings UI. `SHAppBarMessage(ABM_SETSTATE)` with `ABS_AUTOHIDE` in `lParam` (needs `cbSize`, `hWnd`). Registry `StuckRects3` mentioned in a search result.                                                                                | https://learn.microsoft.com/en-us/windows/win32/shell/abm-setstate                                                                                                    |

Scriptable from the command line, per the above: Explorer restart (`taskkill`), hibernate (`shutdown /h`, once enabled), sleep (via `SetSuspendState` P/Invoke), resolution (P/Invoke), auto-hide (P/Invoke `ABM_SETSTATE`), scaling (third-party tool). A full-screen game changing resolution and exiting has no source-backed recipe. No in-box command-line tool was found for resolution or scaling.

## Unknowns

| Question                                                                                                                                                                                                    | Where I looked                                                                                                                                                                                                                 |
| ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Whether `NonRudeHWND` is still read after an Explorer restart; what Explorer learns about existing windows and how (Q3)                                                                                     | Microsoft Learn (Taskbar, MarkFullscreenWindow, SetProp); Raymond Chen post (paraphrase only); RudeWindowFixer README; web search "NonRudeHWND explorer restart". No source addresses it.                                      |
| Explorer's exact rule and the list of events that re-check a window; conflict between "resize" and "dimensions are not an event" (Q2, Q11)                                                                  | Same sources, plus Firefox Bugzilla 2085170 (unverified AI-generated comment). Raymond Chen page body was not retrievable verbatim.                                                                                            |
| Whether `WM_POWERBROADCAST` suspend/resume reaches desktop apps in Modern Standby, and what happens to a maximized window or its properties across sleep, Modern Standby or hibernate (Q4)                  | Microsoft Learn power docs, Modern Standby docs, dotnet/runtime #78162. This PC has no Modern Standby, so it cannot be tested here.                                                                                            |
| .NET Framework 4.6.2 `SystemEvents` message mapping (e.g. whether `PBT_APMRESUMEAUTOMATIC` is handled) (Q4)                                                                                                 | Only dotnet/runtime `main` read; Framework reference source not fetched.                                                                                                                                                       |
| Window size/state on resolution change for a plain or Playnite maximized window; full-screen-game exit sequence; which of `WM_DISPLAYCHANGE`/`WM_DPICHANGED`/`WM_SETTINGCHANGE` arrive for each change (Q5) | Microsoft Learn message docs; Telerik feedback (third-party control); xyzzer blog (2010).                                                                                                                                      |
| Playnite's DPI awareness setting and `app.manifest` contents (Q5, Q6)                                                                                                                                       | Listed `Playnite.DesktopApp` directory (contains `app.manifest`); not opened.                                                                                                                                                  |
| Whether Playnite handles Explorer restart for its tray icon, or recreates/re-maximizes windows after power/display events (Q6)                                                                              | Files listed in Q6 only. Not read: tray class used by `LoadTrayIcon()`, `GamesEditor`, `DesktopCollectionView`, XAML code-behind. No full-repo code search was available (`gh` not installed; GitHub search API returned 401). |
| Whether a broadcast (e.g. `WM_SETTINGCHANGE`) is sent when auto-hide is toggled on Windows 11; whether `ABN_STATECHANGE` is still delivered and to which windows (Q7)                                       | Microsoft Learn `ABN_STATECHANGE`, `ABM_GETSTATE`, `ABM_SETSTATE`, `WM_SETTINGCHANGE`, Taskbar overview.                                                                                                                       |
| Whether auto-hide changes how `NonRudeHWND` is treated (Q8)                                                                                                                                                 | Microsoft Learn, RudeWindowFixer, web search.                                                                                                                                                                                  |
| Reports tying Explorer restart or display changes (alone) to new auto-hide failures on Windows 11 (Q9)                                                                                                      | Web search; Microsoft Q&A and Tech Community results not opened individually.                                                                                                                                                  |
| Idle cost of `HwndSource` hook, message-only window, `SystemEvents` (Q10); whether a message-only window receives `WM_DISPLAYCHANGE` / `TaskbarCreated`                                                     | Microsoft Learn `HwndSource.AddHook`, `SystemEvents`, Window Features; dotnet/runtime source.                                                                                                                                  |
| Visible effect on the window of each change that re-triggers a full-screen check (Q11)                                                                                                                      | RudeWindowFixer, Playnite issues, Raymond Chen paraphrase.                                                                                                                                                                     |
| Verified command-line syntax for sleep (`rundll32 powrprof.dll,SetSuspendState`) and a recipe for a full-screen game changing resolution (Q12)                                                              | Microsoft Learn `SetSuspendState`, `shutdown`; web search.                                                                                                                                                                     |

## Relevant files / sources index

**Repo**

- `src/ShowTaskbar/ShowTaskbarPlugin.cs`
- `src/ShowTaskbar/WindowWatcher.cs`
- `src/ShowTaskbar/RevealFix.cs`
- `src/ShowTaskbar/NativeMethods.cs`

**Microsoft Learn**

- https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow
- https://learn.microsoft.com/en-us/windows/win32/shell/taskbar
- https://learn.microsoft.com/en-us/windows/win32/shell/abm-getstate
- https://learn.microsoft.com/en-us/windows/win32/shell/abm-setstate
- https://learn.microsoft.com/en-us/windows/win32/shell/abn-statechange
- https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage
- https://learn.microsoft.com/en-us/windows/win32/power/wm-powerbroadcast
- https://learn.microsoft.com/en-us/windows/win32/power/system-power-states
- https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/modern-standby
- https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/prepare-software-for-modern-standby
- https://learn.microsoft.com/en-us/windows/win32/gdi/wm-displaychange
- https://learn.microsoft.com/en-us/windows/win32/hidpi/wm-dpichanged
- https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-settingchange
- https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setpropw
- https://learn.microsoft.com/en-us/windows/win32/api/powrprof/nf-powrprof-setsuspendstate
- https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/shutdown
- https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents?view=netframework-4.6.2
- https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.powermodechanged?view=netframework-4.6.2
- https://learn.microsoft.com/en-us/dotnet/api/system.windows.interop.hwndsource.addhook?view=netframework-4.6.2

**Other**

- https://devblogs.microsoft.com/oldnewthing/20250522-00/ (paraphrase only)
- https://github.com/dechamps/RudeWindowFixer
- https://bugzilla.mozilla.org/show_bug.cgi?id=2085170
- https://github.com/dotnet/runtime/issues/78162
- https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/Microsoft.Win32.SystemEvents/src/Microsoft/Win32/SystemEvents.cs
- https://github.com/dotnet/wpf/issues/3344
- https://github.com/ramensoftware/windhawk-mods/issues/7894
- https://github.com/JosefNemec/Playnite/issues/1106 (and #2631, #3116, #3345)
- Playnite 10.65 sources: `source/Playnite.DesktopApp/DesktopApplication.cs`, `source/Playnite/App/PlayniteApplication.cs`, `source/Playnite.DesktopApp/ViewModels/DesktopAppViewModel.cs`, `source/Playnite/Controls/WindowBase.cs`, `source/Playnite/ObservablePowerStatus.cs`, `source/Playnite/WindowsNotifyIconManager.cs`
- https://feedback.telerik.com/wpf/1512512-window-wrong-size-when-the-window-is-maximized-and-the-screen-resolution-is-changed
- https://xyzzer.wordpress.com/2010/10/19/fixing-full-screen-wpf-windows/
- https://github.com/imniko/SetDPI ; https://github.com/lust4life/display-resolution
