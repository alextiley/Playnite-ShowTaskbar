---
slug: 001-reveal-on-hover
stage: research
status: approved
updated: 2026-11-28
---

# 001-reveal-on-hover — Research

Conventions. "PN@10.65" means a file at tag `10.65` of https://github.com/JosefNemec/Playnite
(tag commit `8c08a305`, dated 2026-11-18), read from a local blobless clone. Paths are given as
`PN@10.65:path:line`. "WPF@main" means https://github.com/dotnet/wpf at commit `997187874fe5`
(2026-11-27). Repo-local code is cited with repo-relative paths.

The repo-local add-on contains only a stub plugin that logs on start
(`src/ShowTaskbar/ShowTaskbarPlugin.cs:8-28`); it contains no window or taskbar code. Almost all
answers therefore come from the Playnite source and external documentation.

## Summary

- Playnite 10.65's Desktop main window is a `WindowBase : Window` with no explicit `WindowStyle`,
  `ResizeMode` or `AllowsTransparency`. Its look comes from a `WindowChrome` set in
  `MainWindowStyle` (CaptionHeight 25, ResizeBorderThickness 4, NonClientFrameEdges None,
  GlassFrameThickness 0). A trigger adds `Padding=8` to the border when maximized
  (`PN@10.65:source/Playnite.DesktopApp/Themes/Desktop/Default/DerivedStyles/MainWindowStyle.xaml:10-15,45`).
- That style block was unchanged between tags 10.17 and 10.65. Playnite issue #1106 (the taskbar
  issue) was closed 2020-10-09 as "virtually impossible" to implement reliably without a WPF
  fix. dotnet/wpf#3344 is still open.
- Microsoft documents two window-level knobs that affect full-screen classification:
  `ITaskbarList2::MarkFullscreenWindow` and the `NonRudeHWND` window property. Raymond Chen (2025-05-22)
  says the automatic rule is "If the client area covers the entire screen, then it is a fullscreen
  window." Community reverse engineering (Windows 11 build 22000.434) reports that Explorer uses
  `GetClientRect` instead of `GetWindowRect` when a window has `WS_THICKFRAME` or `WS_CAPTION`.
- Techniques seen in the wild: add `WS_THICKFRAME` (reflection hack, dotnet/wpf#3344), inset the
  client area by 1-2 px on the auto-hide edge (MahApps PR #1761, Chromium, a 2026 Hikari PR), and
  `NonRudeHWND` / `MarkFullscreenWindow(FALSE)`.
- `OnApplicationStarted` is raised from inside `DesktopAppViewModel.InitializeView`, after the main
  window has been shown (`PN@10.65:source/Playnite.DesktopApp/ViewModels/DesktopAppViewModel.cs:385,451,1068,1081`).
  Playnite sets `Application.MainWindow` explicitly only after `OpenView()` returns
  (`PN@10.65:source/Playnite.DesktopApp/DesktopApplication.cs:226-227`).
- Not found anywhere: official documentation of the auto-hide reveal trigger inside Explorer, CPU
  cost figures for `SetWinEventHook`, and a measurement of whether Playnite's main HWND is
  classified as "rude" on a running Windows 11 system (see Unknowns).

## Findings

### 1. How does Windows 11 Explorer decide when an auto-hide taskbar shows and hides? Which inputs (cursor position, foreground window, window bounds, window styles, messages) does it consider, and what is documented versus observed by the community?

**Documented (Microsoft)**

- The only official statement on auto-hide behaviour is about covering the taskbar. "It is possible
  to cover the taskbar by explicitly setting the size of the window rectangle equal to the size of the
  screen with SetWindowPos. For Windows 2000 systems or later, the window must lack either WS_CAPTION or
  WS_THICKFRAME, or else the window must be sized so that the client area covers the entire screen.
  Also particular to those systems, if the taskbar is set to Always On Top, it will remain hidden only
  while the application is the foreground application."
  https://learn.microsoft.com/en-us/windows/win32/shell/taskbar (page `updated_at` 2025-03-11).
- Auto-hide and always-on-top state are read with `ABM_GETSTATE`; the page says "as of Windows 7 the
  taskbar is always in Always On Top mode". Same URL.
- Official docs describe no cursor-position rule, no reveal hot zone and no animation trigger for the
  auto-hide taskbar. **Unknown** (searched: Win32 taskbar page above, `SHAppBarMessage` page, the
  `ABM_*` pages, Old New Thing post below).

**Observed by the community**

- Playnite #1106, comment by namandixit, 2019-06-23: with auto-hide the taskbar shrinks to a 1-pixel
  line that reveals it on hover, and Playnite's window covers that line. https://github.com/JosefNemec/Playnite/issues/1106
- Reverse engineering of Explorer on Windows 11 21H2 build 22000.434 (RudeWindowFixer README):
  `twinui!CGlobalRudeWindowManager::RecalculateRudeWindowState()` examines each monitor. Taskbar z-order
  changes flow `Explorer!CTray::OnRudeWindowStateChange()` -> `Taskbar!TrayUI::RudenessChanged()` ->
  `Taskbar!TrayUI::_ResetZorder()`, which sets or clears `WS_EX_TOPMOST` on the `Shell_TrayWnd` window.
  The Rude Window Manager only keeps the taskbar "always on top" on a monitor if the top window on
  that monitor is not a full-screen window. Inputs it lists: shell hook messages (undocumented
  `wParam` 0x35 "full screen enter", 0x36 "full screen exit", apparently generated from window
  dimension changes), `HSHELL_WINDOWACTIVATED` / `HSHELL_RUDEAPPACTIVATED`, window rectangles, z-order,
  and whether a window overlaps a monitor. The author states the findings may not be exact and apply only to that build.
  https://github.com/dechamps/RudeWindowFixer (README, "Taskbar 'always on top' behavior" and
  "What makes a monitor rude?").
- Same README: a regression in build 22000.556 (KB5011493) appears fixed around 22621.1105 (22H2).
- Playnite #3116 (Windows 11), comment by 0-Hex 2022-09-30: said to be "resolved/mitigated by taskbar
  changes introduced in Windows 11 recent 22h2 update"; the owner replied only "#1106". Not
  corroborated elsewhere in the sources read. https://github.com/JosefNemec/Playnite/issues/3116
- How the reveal itself is triggered (cursor hit-testing by Explorer) is not described in any source
  read. **Unknown**.

### 2. How does Windows decide that a window is "full-screen" (sometimes called a "rude" window), and how does that classification change taskbar behaviour? Which window styles, bounds and properties feed into it on Windows 11?

- Raymond Chen, The Old New Thing, 2025-05-22: "The autodetection algorithm works fairly well most of the
  time: If the client area covers the entire screen, then it is a fullscreen window." A caption is
  nonclient, "and the fullscreen calculations look only at the client area." The `NonRudeHWND`
  property is "consulted when the window is shown or when the system detects that your window might be a
  fullscreen window (like when it changes size to cover the screen)". "The window still has to meet some
  basic criteria like ... actually covering the screen."
  https://devblogs.microsoft.com/oldnewthing/20250522-00/ (text retrieved via the site's WordPress API).
- Effect on the taskbar: `MarkFullscreenWindow(TRUE)` makes the Shell treat the window as full-screen,
  "and the taskbar is moved to the bottom of the z-order when this window is active".
  https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow
  (page `updated_at` 2026-05-15).
- Community reverse engineering (build 22000.434): `RudeWindowWin32Functions::GetWindowRectForFullscreenCheck()`
  uses `GetWindowRect()`; "If the window has any of the WS_THICKFRAME or WS_CAPTION style bits, i.e. it has a
  border, then GetClientRect() is used instead" and mapped to screen coordinates. A window is "on" a
  monitor if its rectangle overlaps it; the highest such window in z-order is that monitor's top
  window; if it is in the set of full-screen windows the monitor is "rude". Minimized windows are
  not "located on" any monitor. `WS_EX_LAYERED` transparent screen-size windows are counted. The
  Alt+Tab window is reported as full-screen but exempt through `NonRudeHWND`.
  https://github.com/dechamps/RudeWindowFixer
- Note on the two sources: Chen speaks of the client area; RudeWindowFixer says the window rect is used
  for windows without those two styles. The Win32 taskbar page above states the same split
  (lacks `WS_CAPTION` or `WS_THICKFRAME`, or client area covers the screen).
- Windows 11 status: the Chen post (2025) and the Microsoft pages (updated 2025-2026) describe the
  rule without Windows 11 caveats. The only build-specific reverse engineering found is 22000.434
  plus the regression note above. Whether the rule changed in 22H2/23H2/24H2/25H2 is **Unknown**
  (searched: Microsoft Learn pages above, RudeWindowFixer README, Old New Thing).

### 3. What window styles, extended styles and bounds does a WPF `Window` end up with when maximized, for each combination of `WindowStyle`, `ResizeMode`, `AllowsTransparency` and `WindowChrome`? How do these compare with a standard Win32 maximized window?

Source is `dotnet/wpf@main`; the .NET Framework 4.6.2 build of PresentationFramework was not read
(referencesource not opened), so equivalence to 4.6.2 is **not verified**.

Style bits (`WPF@main:src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Window.cs`):

| Input                                        | Resulting bits                                                                                                                                | Line                                                                                            |
| -------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- | ----------------------- | --------- |
| base                                         | `WS_CLIPCHILDREN                                                                                                                              | WS_SYSMENU`; comment "we don't need to set to WS_OVERLAPPEDWINDOW since all the styles are set" | `CreateAllStyle`, ~2400 |
| `WindowStyle.None`                           | `WS_CAPTION` cleared                                                                                                                          | 2961                                                                                            |
| `SingleBorderWindow`                         | `WS_CAPTION` set                                                                                                                              | 2965                                                                                            |
| `ThreeDBorderWindow`                         | `WS_CAPTION` + `WS_EX_CLIENTEDGE`                                                                                                             | 2969-2971                                                                                       |
| `ToolWindow`                                 | `WS_CAPTION` + `WS_EX_TOOLWINDOW`                                                                                                             | 2974-2976                                                                                       |
| `ResizeMode.NoResize`                        | none of `WS_THICKFRAME`, `WS_MAXIMIZEBOX`, `WS_MINIMIZEBOX`                                                                                   | 4028-4033                                                                                       |
| `ResizeMode.CanMinimize`                     | `WS_MINIMIZEBOX`                                                                                                                              | 4034-4037                                                                                       |
| `ResizeMode.CanResize` / `CanResizeWithGrip` | `WS_THICKFRAME                                                                                                                                | WS_MAXIMIZEBOX                                                                                  | WS_MINIMIZEBOX`         | 4038-4041 |
| `WindowState.Maximized`                      | `WS_MAXIMIZE`; shown with `SW_SHOWMAXIMIZED`                                                                                                  | 3992, 5594                                                                                      |
| `AllowsTransparency=true`                    | requires `WindowStyle.None`, else `InvalidOperationException`; `UsesPerPixelOpacity = AllowsTransparency` is passed to `HwndSourceParameters` | 6920-6934, 2615                                                                                 |

- Defaults: `WindowStyle` is `SingleBorderWindow`, `ResizeMode` is `CanResize`, `AllowsTransparency` is
  `FalseBox` (`Window.cs` property registrations; defaults seen for `ResizeMode` and `AllowsTransparency`
  directly, `WindowStyle` default not re-read).
- Mapping of `UsesPerPixelOpacity` to `WS_EX_LAYERED`: not located in `HwndSource.cs` (grep for
  `WS_EX_LAYERED` found no match). **Unknown** (searched: `Window.cs`, `HwndSource.cs`).
- `WindowChrome` (`WPF@main:.../Shell/WindowChromeWorker.cs`): the only style write is
  `_ModifyStyle(WS.VISIBLE, 0)`; `WS_CAPTION`/`WS_SYSMENU` do not appear; `WS_THICKFRAME`,
  `WS_MINIMIZEBOX`, `WS_MAXIMIZEBOX` are only read (system menu enablement). `WM_NCCALCSIZE` is handled
  at line 389-439: when `NonClientFrameEdges == None` the rectangle is left as received, the message is
  marked handled and returns `WVR_REDRAW` if `wParam != 0`. There is no maximized-state check in that
  handler. Net effect: the client rect equals the window rect, so non-client area is zero.
  `WM_GETMINMAXINFO` is not in WindowChromeWorker's message table. `_SetRoundingRegion` reads the monitor
  work area (`rcWork`) when `showCmd == SW_SHOWMAXIMIZED`.
- Docs: "WindowStyle.None ... Another side effect is that the window will cover the Windows taskbar when
  it is maximized." `WindowChrome` "extend[s] the client area to cover the non-client area" while keeping
  the resize border and caption as invisible areas.
  https://learn.microsoft.com/en-us/dotnet/api/system.windows.shell.windowchrome (versions 3.0 through 11.0,
  includes .NET Framework 4.6.2).
- WPF `WM_GETMINMAXINFO` (`Window.cs:4250`, `WmGetMinMaxInfo` at 4839-4905): stores the OS-provided
  `ptMaxSize` and track sizes, then writes back only `ptMinTrackSize` and `ptMaxTrackSize`. It does not
  write `ptMaxSize` or `ptMaxPosition`.
- Standard Win32 maximized window: `WM_GETMINMAXINFO` carries "the default maximized position and
  dimensions" (https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-getminmaxinfo). Raymond Chen
  (2012-03-26): a maximized window is positioned with its resize borders hanging off the screen edges, so its
  window rectangle is larger than the screen; DWM hides the overhang visually.
  https://devblogs.microsoft.com/oldnewthing/20120326-00/?p=8003 (known from search result summary;
  page body not read directly). Chromium's code comment agrees: "Windows automatically adds a standard width
  border to all sides when a window is maximized." (`chromium@main:ui/views/win/hwnd_message_handler.cc`,
  `GetClientAreaInsets`).
- Per-combination measured HWND styles and rectangles on a running window were not measured in this
  research. **Unknown** for any value beyond the code reading above.

### 4. How is Playnite 10.65's Desktop-mode main window defined (WindowStyle, WindowChrome, custom maximize handling, window state persistence)? Where in the Playnite source is this, and has it changed across 10.x?

- Class and XAML: `<c:WindowBase x:Class="Playnite.DesktopApp.Windows.MainWindow" ... Title="Playnite"
ShowTitle="False" Width="1460" Height="950" MinWidth="640" MinHeight="480"
WindowStartupLocation="CenterScreen" Visibility="{Binding Visibility, Mode=TwoWay}"
WindowState="{Binding WindowState, Mode=TwoWay}" Style="{StaticResource MainWindowStyle}"`
  (`PN@10.65:source/Playnite.DesktopApp/Windows/MainWindow.xaml:1-23`). No `WindowStyle`, `ResizeMode` or
  `AllowsTransparency` attribute, so WPF defaults apply (see Q3).
- Base class: `WindowBase : Window` (`PN@10.65:source/Playnite/Controls/WindowBase.cs:51`); its own default
  template is a plain `Border` + `AdornerDecorator` + `ContentPresenter`
  (`PN@10.65:source/Playnite.DesktopApp/Themes/Desktop/Default/CustomControls/WindowBase.xaml:4-17`).
- Chrome: `MainWindowStyle` sets `BorderThickness=1` and
  `<WindowChrome CaptionHeight="25" CornerRadius="0" ResizeBorderThickness="4" NonClientFrameEdges="None" UseAeroCaptionButtons="False" GlassFrameThickness="0"/>`
  (`PN@10.65:.../DerivedStyles/MainWindowStyle.xaml:5-15`). `StandardWindowStyle` (used by secondary windows) has the
  identical `WindowChrome` (`PN@10.65:.../DerivedStyles/StandardWindowStyle.xaml:10-20`).
- Custom maximize handling: the template trigger `Trigger Property="WindowState" Value="Maximized"` sets the
  maximize button glyph and `Padding="8"` on `WindowBorder` (`MainWindowStyle.xaml:43-46`). The buttons are
  XAML `Button`s (`PART_ButtonMinimize/Maximize/Close`, lines 33-35) wired in `WindowBase.OnApplyTemplate`
  (`WindowBase.cs:304-337`); `MaximizeButton_Click` toggles `WindowState` (`WindowBase.cs:349-359`).
  No `WM_GETMINMAXINFO`, `WM_NCCALCSIZE`, `NonRudeHWND`, `MarkFullscreenWindow` or `SHAppBarMessage`
  code in `source/Playnite*` at 10.65 (grep for `taskbar|NonRude|MinMaxInfo|GETMINMAXINFO|THICKFRAME` found only
  `ShowInTaskbar` attributes, a tray icon, an SDL flag and the `MINMAXINFO` struct definition at
  `PN@10.65:source/Playnite/Native/winuser.cs:360`).
- HWND hook: `WindowBase` adds one `HwndSource` hook on `Loaded`; it handles only `WM_HOTKEY`
  (`WindowBase.cs:249-256, 402-415`).
- State persistence: `MainWindow` creates `new WindowPositionHandler(this, "Main_V2", AppSettings.WindowPositions)`
  (`PN@10.65:source/Playnite.DesktopApp/Windows/MainWindow.xaml.cs:26`). The handler subscribes to
  `SizeChanged`, `LocationChanged`, `StateChanged`, `Loaded`, `Closed`
  (`PN@10.65:source/Playnite/Windows/WindowPositionHandler.cs:30-34`); saves `WindowState` except `Minimized`
  (85-101); skips saving size unless `Normal` (115-120); on `Loaded` restores position, size and
  `window.WindowState = data.State` (47-51, 182-227). Startup: `OpenView()` shows the window, then sets
  `WindowState = Minimized` if `StartMinimized`, else calls `Window.RestoreWindow()`
  (`PN@10.65:source/Playnite.DesktopApp/ViewModels/DesktopAppViewModel.cs:1061-1081`); the tray option can set
  `Visibility = Hidden` first (1063-1066).
- History: comparing tag 10.17 to 10.65, `MainWindowStyle.xaml` and `CustomControls/WindowBase.xaml` have
  no diff; `MainWindow.xaml` differs in default size (1360x900 -> 1460x950) and the removal of one
  `XInputBinding` line (`git diff 10.17 10.65`). Older tags than 10.17 were not compared. `git log` on these files
  shows window-related commits such as `7ef24281` "Random crash when closing a window" (2023-04-26), `3bc01f39`
  "Increased default Desktop window size" (2022-09-22), `03ee20f8` "Playnite window offscreen if monitor
  disconnected #1024" (2019-10-21). Earlier history: commit `2c4ffddc` "Maximized window is behind taskbar"
  (2017-11-21) removed `AllowsTransparency=True` and `WindowStyle=None` from the generic `WindowBase`
  style (`source/PlayniteUI/Themes/Generic.xaml`); `NonClientFrameEdges` first appears in a theme file in
  `c62ca49b` (2019-03-27, "Project and theming refactoring done").
- Fullscreen mode is a separate `MainWindow` (`PN@10.65:source/Playnite.FullscreenApp/Windows/MainWindow.xaml`);
  its secondary windows use `WindowStyle="None"`, e.g.
  `PN@10.65:source/Playnite.FullscreenApp/Windows/MainMenuWindow.xaml:14`.

### 5. What do the GitHub issue JosefNemec/Playnite#1106, its duplicates, and dotnet/wpf#3344 record about cause, attempted fixes and outcomes?

Playnite #1106 "Unable to access auto-hidden taskbar when Playnite is maximized"
(https://github.com/JosefNemec/Playnite/issues/1106; comments via the GitHub REST API):

- Opened 2019-04-08 by the owner (label `bug`) linking a Reddit thread.
- 2019-06-23 namandixit: taskbar auto-hide leaves a 1-pixel line; Playnite covers it; suspects the custom window frame.
- 2020-02-09 owner: planned for a 7.x update; "It's surprisingly not an easy fix."
- 2020-03-05 owner: about two days of work; a partial fix worked but "the top of the window sometimes rendered
  incorrectly"; fixes used by ControlzEx and MahApps.Metro (same problem) did not work.
- 2020-03-06: commit `d4520079` "Interop definitions for #1106" referenced it. That commit adds
  `source/Playnite.Common/InteropMethods.cs` and `WindowsEnvironment.cs` with `SHAppBarMessage`,
  `APPBARDATA`, `GetTaskbarState()` (`FindWindow("Shell_TrayWnd")` then `ABM_GETSTATE`) and `MONITORINFO`
  definitions (`git show d4520079`). No such code exists at 10.65 (see Q4).
- 2020-10-09 owner closed: "virtually impossible for me to implement this reliably, it would need support/fix in
  WPF library." State: closed (completed).
- Cross-referenced issues (timeline API), all closed: #2100 (2020-11-06, owner comment "Please use search next time
  #1106"), #2185, #2631, #3109 (owner comment "#1106"), #3116 (Windows 11; comment by 0-Hex, reply "#1106"),
  #3345 ("Auto hidden taskbar won't appear in full screen mode"). None records a different cause or fix.
- Two commits titled "Interop definitions" appear in a fork (`Khoviai2k/Playnite`, 2026-06-12) referencing the issue;
  not linked to a PR in the upstream issue.

dotnet/wpf #3344 "Maximized window hides automatically hiding taskbar"
(https://github.com/dotnet/wpf/issues/3344):

- Opened 2020-08-17 by jonasnordlund; .NET Core 3.1 and .NET Framework 4.8; Windows 10 2004 (19041.450) and 1909.
  WinForms apps, Notepad, and a secondary monitor behave correctly; independent of DPI.
- 2020-08-19: jtbrower asked about topmost kiosk-style full-screen apps; reporter said the problem is
  non-topmost windows; jtbrower agreed.
- 2020-08-24: assigned to the "Future" milestone by ryalanms.
- 2025-01-15: jacobh12349 confirms still present on .NET 9.
- 2025-02-05: jacobh12349 reports that adding `WS_THICKFRAME` (0x00040000) makes the taskbar appear. Code posted
  verbatim: reads the private `_Style` property of `Window` by reflection, ORs `0x00040000`, then calls
  `SetWindowLongPtrWrapper` exported by `PresentationNative_cor3.dll` with `GWL_STYLE` (-16) on the HWND.
  The reporter notes it relies on WPF internals.
- Status: open, no assignee, no linked PR, milestone Future. No root cause is stated in the issue.

Related MahApps.Metro report (same symptom): #4070, opened 2021-03-16, closed "not planned" 2026-09-30; the
maintainer was unable to reproduce it; one commenter saw it only when started from Visual Studio; another on
Windows 11 primary screen only (https://github.com/MahApps/MahApps.Metro/issues/4070).

### 6. What are the documented behaviour, requirements and Windows 11 status of: the `NonRudeHWND` window property, `ITaskbarList2::MarkFullscreenWindow`, and the `WS_CAPTION` / `WS_THICKFRAME` guidance in the Win32 taskbar documentation?

- `MarkFullscreenWindow(HWND hwnd, BOOL fFullscreen)`: TRUE makes the Shell treat the window as full-screen
  and moves the taskbar "to the bottom of the z-order when this window is active". FALSE "removes the full-screen
  marking, but does not cause the Shell to treat the window as though it were definitely not full-screen".
  Minimum client "Windows XP [desktop apps only]"; Shell32.dll.
  https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow
- `NonRudeHWND` (same page, remarks): "Since Windows 7, call `SetProp(hwnd, L"NonRudeHWND", reinterpret_cast<HANDLE>(TRUE))`
  before showing a window to indicate to the Shell that the window should not be treated as full-screen. This
  ensures the taskbar does not adjust itself to be below the window in z-order. This is similar to
  `MarkFullscreenWindow(FALSE)` except the Shell will not fall back to its automatic detection facility."
- Chen 2025-05-22 (https://devblogs.microsoft.com/oldnewthing/20250522-00/): `MarkFullscreenWindow` can be called before
  showing or while shown (effective immediately), is lost when the window is hidden and when Explorer crashes
  (listen for `TaskbarCreated`); `NonRudeHWND` once is enough, changes while visible have no effect until the
  next decision; setting 1 means "definitely not a fullscreen window"; removing it means normal detection.
  The window must still actually cover the screen.
- Win32 taskbar page guidance (quoted in Q1): window must lack `WS_CAPTION` or `WS_THICKFRAME`, or its client area must
  cover the screen, to cover the taskbar (https://learn.microsoft.com/en-us/windows/win32/shell/taskbar).
- Windows 11 status: no Windows 11-specific statement in these pages. Reported by search-result summaries (pages not
  read in full): Firefox's `nsWindowTaskbarConcealer.cpp` notes that timing differs by Windows version and that bug
  1952284 showed `NonRudeHWND` alone was insufficient
  (https://searchfox.org/firefox-main/source/widget/windows/nsWindowTaskbarConcealer.cpp); Windows Terminal issue
  #16476 and Tauri issue #7328 discuss related behaviour. These were not opened, so details are **Unknown**.

### 7. What other techniques have WPF or Win32 applications used so an auto-hide taskbar behaves normally over their maximized window (e.g. adjusted bounds, `WM_GETMINMAXINFO` handling, `SHAppBarMessage` queries)? What side effects are reported for each?

| Technique                                                                                                                                                                                                                                                                | Where                                                                                                                | Reported side effects                                                                                                                                                                                                                                                                                 |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| Add `WS_THICKFRAME` by reflection plus a native `SetWindowLongPtr`                                                                                                                                                                                                       | dotnet/wpf#3344 comment 2025-02-05                                                                                   | Relies on private WPF member and native export "so it may break"; no other effects reported                                                                                                                                                                                                           |
| Inset client area 2 px on the auto-hide edge, inside `WM_NCCALCSIZE`; detect with `FindWindow("Shell_TrayWnd")`, `MonitorFromWindow`, `SHAppBarMessage(ABM_GETTASKBARPOS)` then `ABM_GETSTATE`; earlier version used `WM_GETMINMAXINFO` (`AdjustWorkingAreaForAutoHide`) | MahApps.Metro PR #1761 (merged 2015-01-19), https://github.com/MahApps/MahApps.Metro/pull/1761                       | Same PR changed style removal from `WS.CAPTION` to `WS.DLGFRAME`; code comment says removing the border causes a "1 off error" on the client rect with Aero Snap maximize (black border). MahApps #4070 (2021) later reports the taskbar still not showing and a gap showing the app behind/wallpaper |
| 1 px gap tip: "taking one pixel off the height in SetWindowPos"                                                                                                                                                                                                          | MahApps #220 (2012) via search summary, https://github.com/MahApps/MahApps.Metro/issues/220 (not read directly)      | Not described                                                                                                                                                                                                                                                                                         |
| Inset 2 px (`kAutoHideTaskbarThicknessPx = 2`) on maximized windows; cache auto-hide edges; `OnAppbarAutohideEdgesChanged` re-runs `WM_NCCALCSIZE` via `SetWindowPos` with `SWP_NOZORDER                                                                                 | SWP_NOACTIVATE`                                                                                                      | Chromium `ui/views/win/hwnd_message_handler.cc` (main; first 100,000 characters read)                                                                                                                                                                                                                 | Code comments: `SWP_NOZORDER`/`SWP_NOACTIVATE` needed "to preserve the correct Z-order after restarting maximized browsers" |
| Per monitor `ABM_GETAUTOHIDEBAREX` for each edge, with `rc = monitor.rcMonitor`; leave 1 px on edges with an auto-hide bar                                                                                                                                               | `altqx/hikari` PR #292, https://github.com/altqx/hikari/pull/292                                                     | PR text reports tested on Windows 11 25H2 with two monitors, client 1 px short of the bottom edge; no side effects stated; earlier code found only the primary `Shell_TrayWnd` via `FindWindowW`                                                                                                      |
| `NonRudeHWND` property / `MarkFullscreenWindow(FALSE)`                                                                                                                                                                                                                   | Microsoft docs and Chen (Q6)                                                                                         | Documented caveats: property must be set before showing for early decisions; marking lost on hide / Explorer restart                                                                                                                                                                                  |
| Playnite's attempt (partial fix plus ControlzEx/MahApps methods)                                                                                                                                                                                                         | Playnite #1106                                                                                                       | "top of the window sometimes rendered incorrectly"; abandoned                                                                                                                                                                                                                                         |
| Remove `WindowStyle=None` + `AllowsTransparency=True`                                                                                                                                                                                                                    | Playnite commit `2c4ffddc` (2017)                                                                                    | Not stated                                                                                                                                                                                                                                                                                            |
| User-side tools (outside the app): RudeWindowFixer; Windhawk "Taskbar Smart Auto-Hide" mod (hooks `SetWindowPos`/`DeferWindowPos` in Explorer, uses `IsZoomed`)                                                                                                          | https://github.com/dechamps/RudeWindowFixer, https://github.com/ramensoftware/windhawk-mods/pull/6842 (summary only) | Not applicable to in-app techniques                                                                                                                                                                                                                                                                   |

- Windows 11 reports about frameless/custom-chrome apps with the same symptom: Codex issue #45369, Flutter
  `window_manager` #438, Electron/Tauri (search-result titles only; not opened).
- WPF's own `WM_GETMINMAXINFO` handling is described in Q3; the `ptMaxSize`/`ptMaxPosition` fields are not written by WPF.

### 8. What does `SHAppBarMessage` expose about the taskbar (`ABM_GETSTATE`, `ABM_GETTASKBARPOS`, `ABM_GETAUTOHIDEBAREX`), and which taskbar window classes (`Shell_TrayWnd`, `Shell_SecondaryTrayWnd`) exist on Windows 11?

- `SHAppBarMessage(DWORD dwMessage, PAPPBARDATA pData)` returns `UINT_PTR`; minimum client Windows XP; Shell32.dll.
  https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage (updated 2025-07-01).
- `ABM_GETSTATE` (0x4): "Retrieves the autohide and always-on-top states of the Windows taskbar." Only `cbSize` is read from
  `APPBARDATA`. Returns 0, or `ABS_AUTOHIDE` and/or `ABS_ALWAYSONTOP`; "As of Windows 7, ABS_ALWAYSONTOP is no longer returned".
  https://learn.microsoft.com/en-us/windows/win32/shell/abm-getstate
- `ABM_GETTASKBARPOS` (0x5): fills `rc` with the taskbar bounding rectangle in screen coordinates; returns TRUE/FALSE.
  Applies only to the system taskbar; for the usable work area use `GetMonitorInfo`.
  https://learn.microsoft.com/en-us/windows/win32/shell/abm-gettaskbarpos
- `ABM_GETAUTOHIDEBAREX` (0xB): "Retrieves the handle to the autohide appbar associated with an edge of the screen",
  extending `ABM_GETAUTOHIDEBAR` with a specific monitor. Caller supplies `cbSize`, `uEdge` and `rc`; returns the
  HWND, or NULL on error or when none is on that edge of that monitor.
  https://learn.microsoft.com/en-us/windows/win32/shell/abm-getautohidebarex (updated 2021-03-22).
- The `SHAppBarMessage` page also lists `ABM_GETAUTOHIDEBAR` (0x7): handle of the autohide appbar for an edge, using
  the monitor that holds the primary taskbar (per search-result summary of the ABM_GETAUTOHIDEBAR page; page itself not read).
- Window classes: no official Microsoft page naming `Shell_TrayWnd` / `Shell_SecondaryTrayWnd` was found.
  Secondary sources: `Shell_TrayWnd` is the primary taskbar (RudeWindowFixer README: part of `explorer.exe`,
  `WS_EX_TOPMOST`); Hikari PR #292 states that `FindWindowW(L"Shell_TrayWnd")` finds only the primary and that
  `ABM_GETAUTOHIDEBAREX` returns `Shell_SecondaryTrayWnd` for secondary monitors; Windhawk issue #7894 discusses
  `Shell_SecondaryTrayWnd` registration as an auto-hide bar and says native `ABS_AUTOHIDE` "only supports the bottom edge"
  (search-result summary; not opened). Taskbar edge options on Windows 11 builds are therefore **Unknown** from official sources.
- Playnite's 2020 code queried `Shell_TrayWnd` (and `System_TrayWnd`) and `ABM_GETSTATE` only (`git show d4520079:source/Playnite.Common/WindowsEnvironment.cs`).

### 9. From inside a Playnite 10.x `GenericPlugin`, how can code reach the main window and its HWND (`Application.Current.MainWindow`, `HwndSource`)? On which thread do plugin lifecycle events run, and when during startup does the main window exist?

- Repo-local plugin: `ShowTaskbarPlugin : GenericPlugin`, constructor takes `IPlayniteAPI`, overrides
  `OnApplicationStarted(OnApplicationStartedEventArgs)` (`src/ShowTaskbar/ShowTaskbarPlugin.cs:8-17`). SDK package
  reference `PlayniteSDK 6.19.0`, `ExcludeAssets="runtime"` (`src/ShowTaskbar/ShowTaskbar.csproj:14`).
  Mapping of SDK 6.19.0 to Playnite 10.65: **Unknown** (not looked up).
- WPF: `Application.MainWindow` "is automatically set with a reference to the first Window object to be instantiated in the
  AppDomain" and "is available only from the thread that created the Application object".
  https://learn.microsoft.com/en-us/dotnet/api/system.windows.application.mainwindow (includes .NET Framework 4.6.2).
- Playnite startup order (`PN@10.65:source/Playnite.DesktopApp/DesktopApplication.cs`): `Startup()` runs `InstantiateApp()`
  (the `MainWindowFactory` is created but no window yet, 151-176) then `OpenMainViewAsync(isFirstStart)` (100, async void,
  201-228). Inside it: plugins are loaded (`Extensions.LoadPlugins`, 205-209) and `OnExtensionsLoaded()` runs (215)
  before `MainModel.OpenView()` (226) and `CurrentNative.MainWindow = MainModel.Window.Window` (227). A `SplashScreen` field
  exists (44, 64); it is a WPF `SplashScreen`, which is not a `Window` (assumption not checked).
- `OpenView()` (`PN@10.65:.../DesktopAppViewModel.cs:1061-1081`): `Window.Show(this)`, then `RestoreWindow()` (or minimized),
  then `InitializeView()`. `InitializeView` (385) ends with `RunStartupScript(); Extensions.NotifiyOnApplicationStarted();`
  (450-451), which calls each plugin's `OnApplicationStarted` in `try/catch`
  (`PN@10.65:source/Playnite/Plugins/ExtensionFactory.cs:789-814`). So at `OnApplicationStarted` the main window has been shown
  and `RestoreWindow` run, but the explicit `CurrentNative.MainWindow` assignment has not yet executed. `InitializeView` returns early
  (before the notification) when the database fails to open (`DesktopAppViewModel.cs:~402-413`).
- Window access inside Playnite: `MainWindowFactory.CreateNewWindowInstance()` returns `new MainWindow()`
  (`PN@10.65:.../Windows/MainWindow.xaml.cs:6-12`); `WindowFactory.Window` is a `WindowBase` with `Handle` set on `Loaded`
  (`WindowBase.cs:213,249-256`). `WindowManager.CurrentWindow` / `LastActiveWindow` are internal to the Playnite assembly's public
  static class (`PN@10.65:source/Playnite/Windows/WindowManager.cs:32-50`); whether plugin assemblies can call it was not checked.
- Thread: `OpenMainViewAsync` runs on the thread that called `Startup()`; `WindowFactory` captures
  `SynchronizationContext.Current ?? PlayniteApplication.Current.SyncContext` (`PN@10.65:source/Playnite/Windows/WindowFactory.cs:49-52`).
  The SDK docs page for extensions says nothing about threading (https://api.playnite.link/docs/tutorials/extensions/intro.html;
  the plugin intro page was not opened). A statement from official docs that plugin events run on the UI thread: **Unknown**
  (looked in: api.playnite.link extension intro; source reading above shows the lifecycle call happens inside the UI-thread startup path).
- `HwndSource` for the main window: `HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)` is what Playnite does
  (`WindowBase.cs:251-253`); `HwndSource.AddHook` forwards "all window messages" to hooks in the order added, and stops at the first
  hook that sets `handled=true` (https://learn.microsoft.com/en-us/dotnet/api/system.windows.interop.hwndsource.addhook).

### 10. What mechanisms exist to observe foreground-window changes and window-state changes (`SetWinEventHook` with `EVENT_SYSTEM_FOREGROUND`, `HwndSource.AddHook`, WPF `StateChanged` / `Activated`), and what are their threading and CPU costs when nothing is happening?

- `SetWinEventHook(eventMin, eventMax, hmod, pfn, idProcess, idThread, dwFlags)`: "The client thread that calls SetWinEventHook must have a message
  loop in order to receive events." For out-of-context events (`WINEVENT_OUTOFCONTEXT`) "the event is delivered on the same thread that called
  SetWinEventHook"; the system "must queue events" and they are asynchronous but "guaranteed to be in sequential order". Flags
  `WINEVENT_SKIPOWNPROCESS` / `WINEVENT_SKIPOWNTHREAD`; zero for process/thread means all processes on the desktop. For managed callbacks use `GCHandle`.
  Reentrancy is possible. Minimum client Windows 2000. https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook
  The page does not name `EVENT_SYSTEM_FOREGROUND` (it appears in the event constants list, not opened).
- `HwndSource.AddHook`: described in Q9; runs on the window's dispatcher thread and sees every message to that window.
- WPF events: `StateChanged` is raised by `Window` when handling `WM_SIZE` with `SIZE_MAXIMIZED` / `SIZE_MINIMIZED` / `SIZE_RESTORED`
  (`WPF@main:.../Window.cs` around 4690-4725, `OnStateChanged(EventArgs.Empty)`). `Activated` is a standard `Window` event; Playnite already wraps it as
  `ActivatedRoutedEvent` (`PN@10.65:source/Playnite/Controls/WindowBase.cs:258-261`) and `WindowPositionHandler` already subscribes to `StateChanged`
  (`PN@10.65:source/Playnite/Windows/WindowPositionHandler.cs:32`).
- CPU cost when idle: no official figures found for any of the three mechanisms. **Unknown** (looked in: the Microsoft pages above, Win32 "Out-of-Context Hook
  Functions" page not opened). The only stated mechanics are: event-driven delivery for `SetWinEventHook` and `AddHook` (no polling interval in either doc),
  cross-process queuing for out-of-context hooks.

### 11. What does the Playnite 10.x SDK tell plugins about game launches and running games (`OnGameStarting`, `OnGameStarted`, `OnGameStopped`), and what timing do those events have relative to the game's window appearing?

- SDK XML docs (`PN@10.65:source/PlayniteSDK/Plugins/Plugin.cs:219-236`): `OnGameStarting` "Called before game is started."; `OnGameStarted`
  "Called when game has started."; `OnGameStopped` "Called when game stopped running." Event args (`PN@10.65:source/PlayniteSDK/Events/ApplicationEvents.cs`):
  `OnGameStartingEventArgs` has `Game`, `SourceAction`, `SelectedRomFile`, `CancelStartup` (129-153); `OnGameStartedEventArgs` has `Game`,
  `SourceAction`, `SelectedRomFile`, `StartedProcessId` (155-); `OnGameStoppedEventArgs` has `Game` and session length (192-).
- `OnGameStarting`: raised in `GamesEditor` before the game action runs, after the play controller is registered and the game flagged as running
  (`PN@10.65:source/Playnite/GamesEditor.cs:313-331`); dispatch loops over scripts then plugins and stops if `CancelStartup`
  (`PN@10.65:source/Playnite/Plugins/ExtensionFactory.cs:617-651`).
- `OnGameStarted`: raised by the controller after the process has been started, with the started process id. Examples:
  `InvokeOnStarted(... StartedProcessId = proc.Id)` right after `ProcessStarter.StartProcess` for file actions with process tracking
  (`PN@10.65:source/Playnite/Controllers/GenericGameController.cs:520-522, 566-568, 600-602`); for directory/default tracking it is raised after a polling
  `startupCheck` finds a running process id, after an optional `trackingStartDelay` (`GenericGameController.cs:684-720`). No wait for a window
  of the game is in this code; none of the cited call sites inspects window handles. The first call sites were read, not every tracking mode (e.g. URL, script,
  emulator paths partially read).
- Threading: `InvokeOnStarted` / `InvokeOnStopped` call `execContext.Send(...)`, a synchronous send to the `SynchronizationContext` captured at controller
  construction (`PN@10.65:source/PlayniteSDK/Plugins/Actions.cs:226-231`, `GenericGameController.cs:61`). Therefore plugin `OnGameStarted`
  runs on that context's thread even when the tracking loop runs in `Task.Run`.
- Dispatch of `OnGameStarted` / `OnGameStopped` to plugins: `ExtensionFactory.cs:656-690` and `556-590`; per-plugin exceptions are caught and logged.
- Timing of the game's window relative to these events: **Unknown** (no code in Playnite that observes it; depends on the game).

### 12. How do Playnite 10.65's own secondary windows (settings, edit game, dialogs) relate to the main window: owner/owned relationship, separate top-level HWNDs, and which becomes the foreground window? Which of them can be maximized, how are they created (a shared window base class or factory, or each on its own), and what window styles and chrome do they use?

- Creation: all Desktop windows derive from `WindowBase` and are created through subclasses of the abstract `WindowFactory` (`CreateNewWindowInstance()`)
  (`PN@10.65:source/Playnite/Windows/WindowFactory.cs:33-47`; e.g. `MainWindowFactory` at `MainWindow.xaml.cs:6-12`). Several factories exist for
  progress/crash/update/license/item-selection dialogs (`PN@10.65:source/Playnite/Windows/*WindowFactory.cs`, registered at
  `DesktopApplication.cs:~71-78`). Whether every secondary window (including plugin-created windows via SDK dialogs APIs) uses a `WindowFactory`
  was not exhaustively checked.
- Ownership: `CreateAndOpenDialog` computes `WindowManager.CurrentWindow` (the topmost `IsActive` window in `Application.Windows`, falling back to
  `MainWindow`, `WindowManager.cs:34-50`); if it is a shown `WindowBase`, `Window.Owner = currentWindow` (`WindowFactory.cs:65-72`), then `ShowDialog()`
  (82). With no owner the window gets `WindowStartupLocation.CenterScreen` and `ShowInTaskbar = true` (74-78). `Show(dataContext)` (89-114) does not
  set an owner. WPF passes the owner handle as `ParentWindow` to the HWND (`WPF@main:Window.cs:2612`), so owned windows are separate top-level HWNDs
  with an owner relationship (owned windows are not child windows).
- Visual coupling: `HasChildWindow` (`OwnedWindows.Count > 0`, `WindowManager.cs:52-55`) triggers `Opacity=0.4` and a different border brush on the
  owner (`MainWindowStyle.xaml:47-50`). A deadlock workaround waits for owned windows to close before closing the owner (`WindowFactory.cs:149-160`).
- Foreground: `WindowUtils.RestoreWindow` calls `Show`, `Activate`, and falls back to `Topmost` toggling plus `AttachThreadInput`/`SetWindowPos`
  (`WindowFactory.cs:189-253`). Which HWND is foreground while a secondary window is open was not measured. **Unknown**.
- Secondary window styles (`PN@10.65:source/Playnite.DesktopApp/Windows/*.xaml`): all but `SearchWindow` use `Style="{DynamicResource StandardWindowStyle}"`
  (`SearchWindow` uses `SearchWindowStyle`), with the same `WindowChrome` as the main window (see Q4). Maximize-related attributes found:
  `ResizeMode="NoResize"` (no maximize/thickframe per Q3) on `AboutWindow`, `MessageBoxWindow`, `ProgressWindow`, `SearchWindow`;
  `ShowMaximizeButton="False"` (hides the button only, `WindowBase.cs:317-322`; `ResizeMode` left default) on `AboutWindow`, `ActionSelectionWindow`,
  `FirstTimeStartupWindow`, `MessageBoxWindow`, `MultiItemSelectionWindow`, `ProgressWindow`, `RandomGameSelectWindow`, `SearchWindow`,
  `SingleItemSelectionWindow`, `ToolsConfigWindow`, `UpdateWindow`. Windows with neither attribute (maximize button visible, `ResizeMode` default `CanResize`),
  among those read: `AddonsWindow`, `CategoryConfigWindow`, `ControlGallery`, `CrashHandlerWindow`, `DatabaseFieldsManagerWindow`, `EmulatedGameImportWindow`,
  `EmulatorDownloadWindow`, `EmulatorImportWindow`, `EmulatorsWindow`, `ExtensionCrashHandlerWindow`, `GameEditWindow`, `GoogleImageDownloadWindow`,
  `ImageSelectionWindow`, `InstalledGamesWindow`, `ItemSelectionWithSearchWindow`, `LibraryIntegrationsWindow`, `LicenseAgreementWindow`, `MetadataComparisonWindow`,
  `MetadataDownloadWindow`, `PluginSettingsWindow`, `SettingsWindow`. `SizeToContent` appears on several windows (e.g. `ActionSelectionWindow`, `CrashHandlerWindow`).
  Extraction was by regex over the XAML; attributes inside nested styles may be missed.
- Example: `GameEditWindow.xaml:1-25` (`Style="{DynamicResource StandardWindowStyle}"`, `Height="720" Width="850"`, `WindowStartupLocation="CenterOwner"`).

### 13. What does a maximized WPF window do with Aero Snap, drag-to-restore and the window border when its styles or bounds differ from the defaults?

- Playnite's chrome keeps standard behaviours through `WindowChrome`'s invisible caption and resize areas (docs: caption area enables "click and drag to
  move the window, double-click to maximize the window, and right-click to show the system menu"); `WindowStyle.None` "lose[s] the system features and behaviors
  ... such as caption buttons and window resizing" (https://learn.microsoft.com/en-us/dotnet/api/system.windows.shell.windowchrome).
- Aero Snap and style bits: reports from Stack Overflow mirrors (search-result summary; pages not opened) say Aero Snap does not snap a window with
  `ResizeMode.NoResize`, and that removing `WS_THICKFRAME` from a borderless window disables snap; `DragMove` on a `WindowStyle.None` window does not restore from
  maximized. These are community statements, not official documentation. Official documentation of Aero Snap's style requirements: **Unknown**
  (searched: Microsoft Learn WindowChrome page and the search results above).
- Border and overhang: a maximized `WS_THICKFRAME` window overhangs the monitor (Chen 2012, see Q3). Playnite compensates with `Padding=8` while maximized
  (`MainWindowStyle.xaml:45`). `WindowPositionHandler.ConstrainWindow` comments that dragging to the top of the screen sets position "with -8,-8 pixel offset"
  (`PN@10.65:source/Playnite/Windows/WindowPositionHandler.cs:164-172`).
- MahApps PR #1761 code comments: removing the whole border (`WS_CAPTION`) "will cause a 1 off error on the client rect size" when maximizing via Aero Snap; they remove only
  `WS_DLGFRAME` instead (summary of the PR's code; page body partly unavailable).
- Telegram and EdenExplorer issues (search results) report an ~8 px clipping on each edge when a custom-frame window returns 0 from `WM_NCCALCSIZE` and does not inset on maximize
  (not opened; summary only).
- `WindowChromeWorker` does not branch on maximized state in `WM_NCCALCSIZE` (Q3); it does clip a rounding region to `rcWork` when `showCmd == SW_SHOWMAXIMIZED`.
- Behaviour of Playnite's own window under Aero Snap (snap to half, snap to top maximize, drag-to-restore) on Windows 11 was not tested. **Unknown**.

## Unknowns

| Question                                                                                                                                              | Where I looked                                                                                                            |
| ----------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| Q1: how Explorer decides to reveal the auto-hide taskbar (cursor rule, hot zone), Windows 11 specifics                                                | Win32 taskbar page, `SHAppBarMessage` and `ABM_*` pages, Old New Thing 2025-05-22, RudeWindowFixer README, Playnite #1106 |
| Q2: whether the "rude" rule differs on Windows 11 builds after 22621                                                                                  | Same sources; only build 22000.434 reverse engineering found                                                              |
| Q2/Q3: whether Playnite 10.65's maximized HWND is classified full-screen on Windows 11 (actual style bits and `GetWindowRect`/`GetClientRect` values) | Not measurable by reading; no running instance inspected                                                                  |
| Q3: `UsesPerPixelOpacity` to `WS_EX_LAYERED` mapping; .NET Framework 4.6.2 `Window.cs` equivalence to `dotnet/wpf@main`                               | `Window.cs`, `HwndSource.cs` on dotnet/wpf main; referencesource not opened                                               |
| Q6: current Windows 11 status of `NonRudeHWND` (Firefox bug 1952284, Windows Terminal #16476, Tauri #7328)                                            | Search-result summaries only; pages not opened                                                                            |
| Q8: official docs for `Shell_TrayWnd` / `Shell_SecondaryTrayWnd`; Windows 11 taskbar edge support                                                     | Microsoft Learn shell pages; secondary sources only                                                                       |
| Q9: SDK 6.19.0 to Playnite 10.65 mapping; official statement of the thread plugin events run on; whether plugins can call `WindowManager`             | `api.playnite.link` extension intro, Playnite source                                                                      |
| Q10: idle CPU cost of `SetWinEventHook`, `HwndSource.AddHook`, `StateChanged`                                                                         | Microsoft docs for `SetWinEventHook`, `AddHook`                                                                           |
| Q11: timing of the game's window vs `OnGameStarted`; behaviour for all tracking modes                                                                 | `GenericGameController.cs` partial read                                                                                   |
| Q12: foreground HWND while Playnite dialogs are open; whether all plugin windows use `WindowFactory`                                                  | `WindowFactory.cs`, `WindowManager.cs`                                                                                    |
| Q13: official Aero Snap requirements; Playnite window's snap behaviour                                                                                | Microsoft WindowChrome docs; community summaries only                                                                     |

## Relevant files / sources index

- `src/ShowTaskbar/ShowTaskbarPlugin.cs`, `src/ShowTaskbar/ShowTaskbar.csproj`
- Playnite 10.65 (https://github.com/JosefNemec/Playnite/tree/10.65): `source/Playnite/Controls/WindowBase.cs`;
  `source/Playnite.DesktopApp/Windows/MainWindow.xaml`, `MainWindow.xaml.cs`;
  `source/Playnite.DesktopApp/Themes/Desktop/Default/DerivedStyles/MainWindowStyle.xaml`, `StandardWindowStyle.xaml`;
  `.../CustomControls/WindowBase.xaml`; `source/Playnite/Windows/WindowFactory.cs`, `WindowManager.cs`, `WindowPositionHandler.cs`;
  `source/Playnite.DesktopApp/DesktopApplication.cs`, `ViewModels/DesktopAppViewModel.cs`;
  `source/Playnite/Plugins/ExtensionFactory.cs`; `source/Playnite/GamesEditor.cs`; `source/Playnite/Controllers/GenericGameController.cs`;
  `source/PlayniteSDK/Plugins/Plugin.cs`, `Plugins/Actions.cs`, `Events/ApplicationEvents.cs`
- Playnite commits: `d4520079` (2020-03-05), `2c4ffddc` (2017-11-21), `c62ca49b` (2019-03-27)
- Playnite issues: https://github.com/JosefNemec/Playnite/issues/1106 (+ #2100, #2185, #2631, #3109, #3116, #3345)
- https://github.com/dotnet/wpf/issues/3344; WPF source `Window.cs`, `Shell/WindowChromeWorker.cs` (dotnet/wpf main)
- https://github.com/MahApps/MahApps.Metro/issues/4070, https://github.com/MahApps/MahApps.Metro/pull/1761
- https://learn.microsoft.com/en-us/windows/win32/shell/taskbar
- https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow
- https://devblogs.microsoft.com/oldnewthing/20250522-00/ ; https://devblogs.microsoft.com/oldnewthing/20120326-00/?p=8003
- https://github.com/dechamps/RudeWindowFixer (README)
- https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage and `abm-getstate`, `abm-gettaskbarpos`, `abm-getautohidebarex`
- https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-getminmaxinfo
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook
- https://learn.microsoft.com/en-us/dotnet/api/system.windows.shell.windowchrome, `...application.mainwindow`, `...hwndsource.addhook`
- https://github.com/altqx/hikari/pull/292; `chromium/ui/views/win/hwnd_message_handler.cc` (main)
