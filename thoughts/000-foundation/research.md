---
slug: 000-foundation
stage: research
status: approved
updated: 2026-11-28
---

# 000-foundation — Research

Repo state: the repo holds no source code, projects or build files (only `CLAUDE.md`, `.claude/`, `docs/`, `thoughts/`; checked by Glob of `**/*`). All answers come from external sources. Page contents were retrieved through a summarising fetch tool, so wording is paraphrased unless in quotes. Where a page did not state something, it is marked "not stated".

## Summary

- Playnite 10.65 (released 19 Nov 2026) extensions are .NET Framework 4.6.2 assemblies built against the `PlayniteSDK` NuGet package (latest 6.19.0, published 19 Nov 2026). Playnite's own source targets `net462`, x86, `LangVersion` 12 (https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Playnite/Playnite.csproj).
- The SDK does not expose Playnite's main window object or handle. `IMainViewAPI` exposes `UIDispatcher` and view/selection/filter members only (https://api.playnite.link/docs/api/Playnite.SDK.IMainViewAPI.html). No published extension doing it was found.
- A `.pext` is a ZIP with `extension.yaml` at the root. Install and uninstall are queued in a JSON file; uninstall deletes the extension folder only (ExtensionInstaller.cs, ExtensionFactory.cs).
- The official add-on database is currently closed to new submissions (https://github.com/JosefNemec/PlayniteAddonDatabase). The `AddonId` must match the extension ID.
- Microsoft docs say a window covers the taskbar only if it lacks `WS_CAPTION` or `WS_THICKFRAME`, or its client area covers the whole screen. dotnet/wpf#3344 documents a maximized WPF window hiding an auto-hide taskbar; it is open, with a `WS_THICKFRAME` workaround.

## Findings

### 1. What kinds of extensions does Playnite 10.65 support (e.g. generic plugins, library and metadata plugins, script extensions, themes), and what can each kind do and not do?

- Scripts: PowerShell; can add game and main menu entries and react to game events. PowerShell support "will be removed in Playnite version 11". Scripts can be reloaded at runtime (Tools -> Reload Scripts); plugins cannot (https://api.playnite.link/docs/tutorials/extensions/intro.html).
- Plugins: any .NET Framework-compatible language. They include everything scripts can do, plus UI elements, Play/Install/Uninstall game actions, library importers, metadata providers (same page).
- Plugin subtypes: Generic (same extensibility as scripts), Library (import games and metadata for them), Metadata (https://api.playnite.link/docs/tutorials/extensions/plugins.html). Manifest `Type` values: `Script`, `GenericPlugin`, `GameLibrary`, `MetadataProvider` (https://api.playnite.link/docs/tutorials/extensions/extensionsManifest.html).
- Themes: `DesktopTheme` and `FullscreenTheme`, packed as `.pthm` (https://api.playnite.link/docs/tutorials/toolbox.html).
- Restrictions: the SDK is not fully thread-safe; UI objects must be touched on the UI thread via `MainView.UIDispatcher`. Plugins must not reference `Playnite` or `Playnite.Common` assemblies (plugins.html).
- `GenericPlugin` members: the page lists game/application events, menus (`GetMainMenuItems`, `GetGameMenuItems`), `GetSidebarItems`, `GetTopPanelItems`, play/install/uninstall actions, settings and data helpers (https://api.playnite.link/docs/api/Playnite.SDK.Plugins.GenericPlugin.html).

### 2. How is the Playnite SDK distributed, which SDK version matches Playnite 10.65, and which .NET runtime / target framework and language versions must an extension use?

- Distribution: NuGet package `PlayniteSDK`, MIT licence, target `net462`, no dependencies, compatible net462 to net481. Latest 6.19.0, updated 11/19/2026; previous 6.18.0 (9/29/2026), 6.17.0 (9/10/2026) (https://www.nuget.org/packages/PlayniteSDK).
- Matching version: the SDK project in Playnite master has `<Version>6.19.0.0</Version>` (https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/PlayniteSDK/Playnite.SDK.csproj). Playnite 10.65 released 19 Nov, with the SDK item "Added StartGameAction method to run specific game actions" (https://github.com/JosefNemec/Playnite/releases). The same date as the 6.19.0 package. A statement that 6.19.0 is the SDK of the 10.65 release specifically was not found; the match is by date and `master` source.
- Compatibility rule in code: the extension's `Playnite.SDK` reference major version must equal the current SDK major, and its version must not exceed the current one; otherwise it fails with `AddonLoadError.SDKVersion` (https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Playnite/Plugins/ExtensionFactory.cs). Docs: versions in one major branch are backwards compatible (plugins.html).
- Target framework: .NET Framework 4.6.2 (plugins.html). Language version for extensions: not stated in the docs; the SDK csproj sets no `LangVersion`; Playnite's own project uses 12.
- NuGet dependencies of an extension must match versions Playnite already references (plugins.html).
- Playnite itself is built x86 (`<Platforms>x86</Platforms>`, `win-x86`, Playnite.csproj; also stated in https://github.com/Playnite/Docs/blob/main/docs/tutorials/extensions/vscodeWindows.md).

### 3. What is the structure of an extension package (`.pext`) and its manifest (`extension.yaml` or equivalent): required fields, ID format and uniqueness rules, versioning, and how the package is produced (e.g. Playnite's Toolbox)?

- Manifest `extension.yaml`, in the extension directory; without a valid one the extension is not loaded. Fields: `Id` (unique string, not shared with any other extension; no naming pattern given), `Name`, `Author`, `Version` (valid .NET version string, e.g. `1.0`), `Module` (`*.dll` for plugins), `Type`, optional `Icon`, `Links` (extensionsManifest.html). The page does not label Name/Author/Version/Module/Type as required or optional explicitly.
- Plugin GUID: `Plugin` has one abstract member, `public abstract Guid Id { get; }`; its string form names the plugin data folder (https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/PlayniteSDK/Plugins/Plugin.cs). A plugin with no ID/GUID is rejected; a plugin whose GUID is already loaded is skipped with a warning (ExtensionFactory.cs). The manifest `Id` and the plugin class `Guid` are separate values.
- Package: ZIP archive with the manifest at the root (ExtensionInstaller.cs). Toolbox `pack` zips all files recursively, minus an ignore list, with `CompressionLevel.Optimal`; file name is `<Id with spaces to underscores>_<version with dots to underscores>` plus a constant not visible in the snippet (https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Tools/Playnite.Toolbox/Extensions.cs). The `.pext` extension is stated in intro.html; the toolbox.html example only shows `.pthm`.
- Packing fails if the manifest is missing, the ID is empty, or `VerifyManifest()` fails (checks not visible). Install rejects packages with a `.sln` file or containing `Playnite.dll`, `Playnite.Common.dll` or `Playnite.SDK.dll` (ExtensionInstaller.cs).
- Toolbox: ships in Playnite's install directory. `Toolbox.exe new GenericPlugin "<name>" "<folder>"` generates a C# project and `.sln`; `Toolbox.exe pack <extensionfolder> <targetfolder>`; for plugins the folder must contain built binaries (https://api.playnite.link/docs/tutorials/toolbox.html).

### 4. How are extensions installed, enabled, disabled and uninstalled in Playnite 10.65? Which of these need a restart, and what files or folders remain on disk after uninstalling?

- Install locations: `%AppData%\Playnite\Extensions` (installed version) or inside the install folder (portable) (intro.html). Installed extensions go to `<ExtensionsUserDataPath>/<Id>`, folder name from `Paths.GetSafePathName(Id)`; an existing folder with the same ID is replaced (ExtensionInstaller.cs).
- Install and uninstall requests are held in a queue persisted as JSON at `ExtensionQueueFilePath`; `InstallExtensionQueue()` processes and deletes the queue file. What calls it, and when, is not shown in that file (ExtensionInstaller.cs). Add-on READMEs say to restart after installing (e.g. https://github.com/hikaps/playnite-overlay, via search result); no official page stating the restart rule was retrieved.
- Disable/uninstall UI: Main menu > Add-ons > Installed, pick a sub-section, select the extension, click the button at the right (https://github.com/Playnite/Docs/blob/main/docs/manual/features/extensionsSupport/faq.md). The FAQ does not mention restart. The installation page (`installingExtensions.md`) was linked but not retrieved.
- Uninstall: recursively deletes the queued extension directory; nothing else is removed in that code. The license-agreement record (`AddonLicenseAgreementsFilePath`) is not touched (ExtensionInstaller.cs).
- Data directory: plugin data and settings live under `Paths.ExtensionsDataPath\<plugin Id>` (`GetPluginUserDataPath`, Plugin.cs), separate from the install directory, which "gets purged during extension installation or update" (https://api.playnite.link/docs/tutorials/extensions/dataDirectory.html). The docs do not state whether the data folder is removed on uninstall; the uninstall code retrieved does not delete it.
- Updates for add-ons from the add-on database are offered through a notification prompt (faq.md).

### 5. What lifecycle events and APIs does the SDK expose to a generic extension (start-up, shutdown, application/window events, logging), and where does extension log output go?

- Events (events.html): `OnApplicationStarted` ("Playnite was started"), `OnApplicationStopped` ("Playnite is shutting down"), `OnGameStarting` (cancellable), `OnGameStarted`, `OnGameStopped`, `OnGameStartupCancelled`, `OnGameInstalled`, `OnGameUninstalled`, `OnGameSelected`, `OnLibraryUpdated`. GenericPlugin page also lists `OnGameInstallationCancelled`, controller events, `OnFullscreenViewChanged`. All are `override` methods taking an args type. There is no window-level event (move, resize, activate) in the lists retrieved.
- Plugin constructor receives `IPlayniteAPI`; also `Playnite.SDK.API.Instance` statically (plugins.html). `IPlayniteAPI` properties: `Addons`, `ApplicationInfo`, `ApplicationSettings`, `Database`, `Dialogs`, `Emulation`, `MainView`, `Notifications`, `Paths`, `Resources`, `UriHandler`, `WebViews` (https://api.playnite.link/docs/api/Playnite.SDK.IPlayniteAPI.html). Members of `ApplicationInfo`, `Paths`, `ApplicationSettings` were not retrieved.
- Logging: `LogManager.GetLogger()` returns `ILogger` (named after calling class). Output goes to `extensions.log` in `%AppData%\Playnite` (installed) or the install directory (portable). Trace messages are written only if enabled under Settings "For developers" (https://api.playnite.link/docs/tutorials/extensions/logging.html).
- Reported behaviour: `Application.Current.MainWindow` can be null in an extension constructor in Fullscreen mode (https://github.com/snrgarb/xbox-series-theme/issues/113, as summarised by search).

### 6. Can an extension get at Playnite's own main application window (WPF window object or native window handle) and observe its state, and are there examples of published extensions doing so?

- `IMainViewAPI` members (full list retrieved): `ActiveDesktopView`, `ActiveFullscreenView`, `FilteredGames`, `Grouping`, `SelectedGames`, `SortOrder`, `SortOrderDirection`, `UIDispatcher`, filter/search/edit-dialog/selection/view-switch methods. None returns a `Window` or handle (https://api.playnite.link/docs/api/Playnite.SDK.IMainViewAPI.html).
- The SDK has no documented window accessor. The plugin runs in-process as a .NET Framework assembly (ExtensionFactory.cs), so standard WPF/Win32 types such as `Application.Current` are reachable in principle; no Playnite doc addresses this. Playnite's `ExtensionFactory` rejects only references to `Playnite`/`Playnite.Common`.
- Examples of published extensions obtaining the main window or its handle: **Unknown**. Searched: web search for `Application.Current.MainWindow` / `WindowInteropHelper` with Playnite plugins; the xbox-series-theme issue mentions `Application.Current.MainWindow` and `SourceInitialized` but that is a theme extension, not verified by source. Not searched: code search inside darklinkpower/PlayniteExtensionsCollection and other repos (GitHub code search was unavailable).

### 7. What is the usual development loop for Playnite extensions: can one be loaded from a development folder without packaging, and how is it debugged?

- Yes: Settings > "For developers" > "External extensions", add the build output folder (e.g. `bin\Debug\`) (plugins.html). External paths can be a directory with a manifest or a text file listing directories; they take priority over the user and program folders (ExtensionFactory.cs). Plugins cannot be reloaded at runtime (intro.html), so Playnite is restarted after rebuilding (https://github.com/rommapp/playnite-plugin/blob/main/DEVELOPMENT.md says restart; copies output to `%AppData%\Playnite\Extensions\<id>\`).
- Debugging: Visual Studio "Attach to process" or Debug "Start external program" pointing at Playnite's executable (plugins.html; DEVELOPMENT.md names `Playnite.DesktopApp.exe`). VS Code is not recommended in plugins.html; the VS Code guide says its own steps are out of date and that VS Code cannot debug x86 so an x64 Playnite build is needed (vscodeWindows.md).
- Build output notes from a community project: keep `Playnite.SDK.dll` out of the extension folder (`ExcludeAssets=runtime`), as reported in search results for zsyou/GameMover (not opened directly).

### 8. Can a Playnite extension be built, packaged and unit-tested entirely from the command line on Windows (`dotnet` CLI / MSBuild without the Visual Studio IDE)? What SDKs or targeting packs are needed, and what are the known pitfalls?

- Build: the SDK itself is an SDK-style `net462` project with `UseWPF` (Playnite.SDK.csproj). The official VS Code guide's csproj uses `Microsoft.NET.Sdk`, `TargetFramework net4.6.2`, `UseWPF true`, `PackageReference PlayniteSDK`, and copies `extension.yaml` and `icon.png` to output (vscodeWindows.md; it pins SDK 6.2.0 and is flagged out of date). RomM plugin documents `dotnet restore` then `msbuild RomM.csproj /p:Configuration=Release /p:Platform=AnyCPU /p:RestorePackages=false` (DEVELOPMENT.md).
- Targeting pack: the .NET Framework 4.6.2 Developer Pack is required (vscodeWindows.md), or reference assemblies via NuGet `Microsoft.NETFramework.ReferenceAssemblies` (included by default in SDK-style projects; latest stable 1.0.3). Without either, error MSB3644 (https://learn.microsoft.com/en-us/dotnet/framework/migration-guide/reference-assemblies; https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies/).
- vscodeWindows.md also lists Visual Studio 2015 Build Tools and NuGet CLI as requirements; it is marked not up to date, so their current necessity is unverified.
- Packaging: `Toolbox.exe pack` is a command-line tool in Playnite's install directory (toolbox.html); needs a Playnite installation present.
- Pitfalls reported: do not place `Playnite.SDK.dll` in the package (install validation rejects it, ExtensionInstaller.cs); packages with `.sln` are rejected; the install directory is purged on update.
- Unit testing from the command line: see Q9.

### 9. Which unit-test frameworks and runners work with the target framework found in Q2 from the command line, and how do existing open-source Playnite extensions structure their tests (if at all)?

- Playnite's own repo: `Playnite.Tests` references NUnit 3.13.2 plus the SDK and Playnite projects (https://github.com/JosefNemec/Playnite/blob/master/source/Tests/Playnite.Tests/Playnite.Tests.csproj, via search summary).
- xUnit.net v3: supports .NET 8+ and .NET Framework 4.7.2+ per its getting-started guide (https://xunit.net/docs/getting-started/v3/getting-started), so not net462. v2 minimum framework: not stated on the page retrieved. `dotnet test` uses Microsoft Testing Platform by default in v3.
- NUnit and MSTest framework support for net462: **Unknown** from retrieved sources beyond the NUnit 3.13.2 use above.
- Extension repos: tests found in none. RomM plugin documents no tests (DEVELOPMENT.md); erri120/Playnite.Extensions page shows no test mention; JosefNemec/PlayniteExtensions and darklinkpower/PlayniteExtensionsCollection top-level listings show no test folder (project directories inside `source/` not inspected). A test project targeting a different framework than net462 (for example, one that links source files) was not documented anywhere retrieved.

### 10. How do established open-source Playnite extensions lay out their repositories (solution and project structure, build scripts, packaging scripts, licences)?

- JosefNemec/PlayniteExtensions: `source/`, `build/`, `manifests/`, `screenshots/`, `.github/ISSUE_TEMPLATE/`, git submodules `PlayniteRepo` and `PlayniteBackendRepo`, `LICENSE.md` (MIT), `.editorconfig`, `.gitignore`. Archived; moved to Codeberg (https://github.com/JosefNemec/PlayniteExtensions).
- darklinkpower/PlayniteExtensionsCollection: `.github/`, `manifests/`, `references/`, `screenshots/`, `source/{Generic,Library,Metadata}/<ext>/`, `LICENSE` (MIT), `crowdin.yml`; contribution style guide (4-space indent, PascalCase public, `_camelCase` private fields) (https://github.com/darklinkpower/PlayniteExtensionsCollection).
- erri120/Playnite.Extensions: `src/`, `scripts/`, `manifests/`, `.github/workflows/`, `requirements.txt`, `CHANGELOG.md`, `LICENSE` (GPL-3.0), `.editorconfig`; archived 3 Mar 2023 (https://github.com/erri120/Playnite.Extensions).
- rommapp/playnite-plugin: root `RomM.csproj`, `extension.yaml`, `.github/workflows/build.yml` and `pr-build.yml` (DEVELOPMENT.md).
- Contents of the build/packaging scripts and `.sln` files were not shown on these pages: **Unknown** (not opened below top-level).

### 11. What are the requirements and process for listing an extension in Playnite's add-on browser (manifest repository, required metadata, review, update mechanism), and does the ID chosen at first install affect later listing or updates?

- Repository: https://github.com/JosefNemec/PlayniteAddonDatabase. Status: submissions are on hold; a new database/portal is planned for Playnite 11, backported to 10; trusted long-standing members may be accepted via the maintainer on Discord.
- Process when open: add a `.yaml` manifest under `addons/`, open a PR, maintainers review; appears after merge (~1 minute). Toolbox can validate a manifest.
- Addon manifest: mandatory `AddonId`, `Type` (GameLibrary, MetadataProvider, Generic, ThemeDesktop, ThemeFullscreen), `Name`, `Author`, `ShortDescription`, `InstallerManifestUrl`, `SourceUrl` (not for themes). Optional `Description`, `Tags`, `Links`, `Screenshots`, `IconUrl`, `UserAgreement`, `FaqTopics`.
- Installer manifest: `AddonId` (must match), `Packages[]` with `Version`, `PackageUrl` (`.pext`/`.pthm`), `RequiredApiVersion`, `ReleaseDate`, `Changelog`.
- ID: `AddonId` must be unique and "must match the ID used by the actual extension"; used in `playnite://playnite/installaddon/<AddonId>` links. Auto-update only works for add-ons in the database. The install folder is keyed by manifest `Id` (ExtensionInstaller.cs). Whether an ID chosen earlier but never listed carries restrictions: not stated.

### 12. How does the Windows 11 taskbar's "Automatically hide the taskbar" mode decide when to show and hide itself, and which properties or messages of the foreground window influence that decision?

- **Unknown** for Windows 11 specifically; Microsoft has no retrieved page describing the reveal algorithm.
- Documented (Win32 "The Taskbar", https://learn.microsoft.com/en-us/windows/win32/shell/taskbar): the Auto-Hide state is read with `ABM_GETSTATE` and changed with `ABM_SETSTATE`, with `ABN_STATECHANGE` notifying. A window can cover the taskbar by being sized to the screen; "For Windows 2000 systems or later, the window must lack either WS_CAPTION or WS_THICKFRAME, or else the window must be sized so that the client area covers the entire screen." The page predates Windows 11 (ms.date 2018, updated 2025).
- `ITaskbarList2::MarkFullscreenWindow(TRUE)`: the Shell treats the window as full-screen and the taskbar moves to the bottom of the z-order while it is active. With FALSE, automatic detection may still treat it as full-screen. Since Windows 7, `SetProp(hwnd, L"NonRudeHWND", TRUE)` before showing the window tells the Shell not to treat it as full-screen (https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow).
- Community report (not Microsoft): leaving a 1 px gap at the taskbar edge makes Windows not treat a maximized custom window as full-screen, so the taskbar slides over it (https://github.com/Nikolai558/FE-BUDDY/pull/221, via search summary; not opened).

### 13. What known causes are there for an auto-hidden Windows 11 taskbar not appearing when the cursor reaches the screen edge while a particular application's maximized window is in front? Include any documented cases involving WPF applications or custom window chrome.

- dotnet/wpf#3344, "Maximized window hides automatically hiding taskbar" (opened 17 Aug 2020; open, milestone Future; confirmed again on .NET 9 on 15 Jan 2025). Reproduced on .NET Core 3.1 and .NET Framework 4.8 on Windows 10 2004/1909. Not seen in WinForms, Notepad, UWP, Win32 apps, or on the secondary screen of a dual-screen setup. Workaround posted 5 Feb 2025: add `WS_THICKFRAME` (0x00040000) via the private `_Style` property and `SetWindowLongPtrWrapper` from `PresentationNative_cor3.dll` (https://github.com/dotnet/wpf/issues/3344). The issue concerns Windows 10; a Windows 11 reproduction is not stated in the retrieved text.
- WPF `WindowStyle=None` / `WindowChrome` maximized windows cover the full monitor including the taskbar unless `WM_GETMINMAXINFO` is hooked and the monitor work area used; with auto-hide the work area is the whole monitor (search summary citing https://engy.us/blog/2020/01/01/implementing-a-custom-window-title-bar-in-wpf/ and FE-BUDDY PR #221; neither opened).
- Windows 11 general reports (Microsoft Q&A, elevenforum): taskbar not appearing with a full-screen window; fixes reported were restarting Explorer or changing the main display (https://learn.microsoft.com/en-us/answers/questions/915094/windows-11-taskbar-auto-hide-issue, https://www.elevenforum.com/t/taskbars-get-hidden-when-i-maximise-windows.3885/; only seen in search summaries).
- Documented Shell mechanism relevant to the cause: full-screen detection by Shell (MarkFullscreenWindow remarks above).

### 14. What documented Win32 / shell APIs exist for interacting with the taskbar and app bars (e.g. `SHAppBarMessage`, `ITaskbarList2`), and what does each do and require?

- `SHAppBarMessage(DWORD dwMessage, PAPPBARDATA pData)` returns `UINT_PTR`; header `shellapi.h`, `Shell32.lib`, min client Windows XP, desktop apps only (https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage). Messages: `ABM_NEW` (0), `ABM_REMOVE` (1), `ABM_QUERYPOS` (2), `ABM_SETPOS` (3), `ABM_GETSTATE` (4, autohide and always-on-top state), `ABM_GETTASKBARPOS` (5, taskbar rectangle; applies to system taskbar only; use `GetMonitorInfo` for work area), `ABM_ACTIVATE` (6), `ABM_GETAUTOHIDEBAR` (7), `ABM_SETAUTOHIDEBAR` (8), `ABM_WINDOWPOSCHANGED` (9), `ABM_SETSTATE` (0xA, XP+), `ABM_GETAUTOHIDEBAREX` (0xB, per monitor), `ABM_SETAUTOHIDEBAREX` (0xC).
- `ITaskbarList2::MarkFullscreenWindow(HWND, BOOL)` returns `HRESULT`; `shobjidl_core.h`, `Shell32.dll`, Windows XP+ (page above). Also `NonRudeHWND` window property (Windows 7+).
- `ITaskbarList` (COM, `CLSID_TaskbarList`, call `HrInit` first): add/remove/activate taskbar buttons. `Shell_NotifyIcon` with `NIM_ADD/MODIFY/DELETE/SETFOCUS/SETVERSION` manages notification-area icons. `SystemParametersInfo(SPI_GETWORKAREA)` returns the work area. `WS_EX_APPWINDOW` / `WS_EX_TOOLWINDOW` control whether an unowned window gets a taskbar button. `TaskbarCreated` registered message is broadcast when the taskbar is (re)created (https://learn.microsoft.com/en-us/windows/win32/shell/taskbar).
- `ITaskbarList3`/`4` ("Taskbar Extensions", Windows 7+) are referenced by that page but their pages were not retrieved.
- `ABM_*` per-message pages (APPBARDATA field requirements) were not retrieved (appbar overview URL returned 404).

### 15. How can a program find out whether the taskbar's auto-hide setting is on (per monitor, where that applies), and how can it be told when the setting changes? Does this work the same on Windows 11?

Reading the setting:
- `SHAppBarMessage(ABM_GETSTATE, pabd)`: only `cbSize` is used, all other members ignored. Returns 0, or `ABS_AUTOHIDE` and/or `ABS_ALWAYSONTOP`. Since Windows 7 `ABS_ALWAYSONTOP` is no longer returned because the taskbar is always in that state. No monitor parameter (https://learn.microsoft.com/en-us/windows/win32/shell/abm-getstate). Min client Windows XP.
- `ABM_GETAUTOHIDEBAR`: returns the HWND of the auto-hide appbar on a given edge; per a search summary of the docs it checks only the monitor holding the primary taskbar (https://learn.microsoft.com/en-us/windows/win32/shell/abm-getautohidebar, summary only).
- `ABM_GETAUTOHIDEBAREX`: per-monitor variant. `cbSize`, `uEdge` and `rc` (the monitor rectangle) must be set, other members ignored. Returns the HWND, or NULL on error or if no auto-hide appbar is on that edge of that monitor (https://learn.microsoft.com/en-us/windows/win32/shell/abm-getautohidebarex). The fetched page's code snippet shows `ABM_GETAUTOHIDEBAR` rather than `...EX`; the page has no minimum-OS row.
- Reported reliability: Chromium's source comments that `ABM_GETAUTOHIDEBAREX` appears not to work at least some of the time (erroneously returning NULL), and it falls back to `ABM_GETAUTOHIDEBAR` per edge, then `ABM_GETSTATE` for `ABS_AUTOHIDE` (https://chromium.googlesource.com/chromium/src/+/refs/heads/main/chrome/browser/ui/views/chrome_views_delegate_win.cc, via search summary; file not opened).
- Registry: the setting persists in `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3`, binary value `Settings`, byte index 8; `0x02` = always show, `0x03` = auto-hide (flags `ALWAYSONTOP | AUTOHIDE`) (https://github.com/Fantin66/TaskbarAutoHideToggle, tested on Windows 11 24H2 build 26100). Other guides disagree on values and offsets (one reverses 02/03; one cites 0x22; one cites index 4) (search summaries). The registry value is not a documented API.
- Per monitor: one `Settings` value exists in `StuckRects3`; the toggle tool changes only the primary entry and does not toggle `Shell_SecondaryTrayWnd` (same repo). A guide says to enable "Show my taskbar on all displays" first so auto-hide applies to every monitor (search summary, low quality). Whether Windows 11 stores a separate per-monitor auto-hide flag: not found. A Windhawk issue describes `Shell_TrayWnd` and `Shell_SecondaryTrayWnd` each registering as an auto-hide appbar on an edge, and `GetAutoHideFlags() & 1` as the internal read (https://github.com/ramensoftware/windhawk-mods/issues/7894; reverse-engineered by the reporter, not Microsoft).

Being told of changes:
- `ABN_STATECHANGE`: notifies an appbar that the autohide or always-on-top state changed, "that is, the user has selected or cleared the 'Always on top' or 'Auto hide' check box on the taskbar's property sheet". No parameters. Remarks: an appbar can use it to conform to the taskbar state (https://learn.microsoft.com/en-us/windows/win32/shell/abn-statechange). It is delivered as the application-defined callback message given in `ABM_NEW`.
- `ABM_NEW`: registers an appbar; `cbSize`, `hWnd`, `uCallbackMessage` required, others ignored. Returns FALSE on error or if already registered. An appbar should send it before other appbar messages (https://learn.microsoft.com/en-us/windows/win32/shell/abm-new). The callback message is the channel for `ABN_*` notifications (https://learn.microsoft.com/en-us/windows/win32/shell/abn-fullscreenapp).
- Not found: whether `ABN_STATECHANGE` is sent when the setting changes through the Windows 11 Settings app, the registry or the private message (the docs word it as the legacy property sheet); whether any program uses registry change notification for this. The Fantin66 README describes no change-detection mechanism.
- Windows 11: the Microsoft pages above are dated 2018-2021 and say nothing about Windows 11. `ABM_GETSTATE` and `ABM_SETSTATE` are used on Windows 11 24H2 by the toggle tool (same repo); `ABM_GETAUTOHIDEBAREX` and `ABM_GETTASKBARPOS` are used against the Windows 11 taskbar in the Windhawk issue above. No source compares Windows 10 and 11 behaviour side by side.

### 16. Can a program make an auto-hidden taskbar slide into view, or hide again, without changing the auto-hide setting? List every method reported, documented or undocumented. For each, say what it needs (window handles, messages, privileges, COM interfaces), what it does on Windows 11, and any side effects or limits reported (focus changes, z-order, multiple monitors, the taskbar staying visible).

Microsoft Q&A (2024-05-17), Microsoft external staff: "There is no document about Windows Taskbar API"; says `SHAppBarMessage` and `ITaskbarList3::SetTabActive` were tested, results not stated as successful (https://learn.microsoft.com/en-ie/answers/questions/1669229/how-to-programmatically-display-the-windows-taskba). No Microsoft page documenting a reveal or hide call was found. None of the methods below were run by the researcher.

1. `SetWindowPos` on `Shell_TrayWnd`. Needs the HWND from `FindWindow("Shell_TrayWnd", null)`; flags `SWP_NOZORDER | SWP_NOMOVE | SWP_NOSIZE | SWP_FRAMECHANGED | SWP_SHOWWINDOW`; no privilege stated. Accepted answer: "On Windows 10, this test shows the Taskbar when it is hidden (AutoHide)"; the asker confirmed it worked. Windows 11: no report found (same Q&A page). Side effects not stated. Windhawk mods that hook `ShowWindow`, `SetWindowPos` and `SetForegroundWindow` inside explorer.exe suggest Explorer itself calls those on the taskbar window (https://github.com/Dszae/taskbar-fixer, https://github.com/lrfbranco/windows11-app-specific-taskbar-hider; search summaries, not opened). How to hide again with this method: not stated.
2. `ShowWindow` on `Shell_TrayWnd` / `Shell_SecondaryTrayWnd` (`SW_HIDE`, `SW_SHOW`, `SW_RESTORE`, `SW_SHOWNA`), seen in AutoHotkey, C and Python snippets (https://www.autohotkey.com/boards/viewtopic.php?t=60866, https://sourceforge.net/p/dxwnd/discussion/general/thread/5a40f03fc1/; search summaries). These hide or show the window itself, not the slide; one source says `SW_SHOW` does not work and `SW_RESTORE` is needed. An AutoHotkey example also resets the work area with `SPI_SETWORKAREA`. Windows 11 behaviour: not stated.
3. Keyboard: the Windows key reveals the taskbar temporarily and also opens Start; Win+T "brings the taskbar back" per one guide (search summaries of end-user guides, not Microsoft documentation). Programmatic injection of these keys (`SendInput`, `keybd_event`): no source found. The Windhawk mod "Taskbar auto-hide fine tuning" has its own Win-key options, including "Show taskbar" without opening Start, and a "Never" mode that blocks reveals from hover, Win key, notifications and flashing buttons (https://windhawk.net/mods/taskbar-auto-hide-keyboard-only, via search summary; page body not retrievable).
4. Cursor at the screen edge: end-user guides say moving the pointer to the edge reveals the taskbar. `SetCursorPos` or injected mouse input as a trigger: no source found. A Windhawk issue titled "Mouse activation is sometimes missed and the taskbar doesn't appear" exists for that mod (https://github.com/ramensoftware/windhawk-mods/issues/4959, title only).
5. Taskbar flash: Windows reveals the taskbar on a flashing button; a Windhawk mod detects this with `RegisterShellHookWindow` (`HSHELL_FLASH`) (https://github.com/ramensoftware/windhawk-mods/pull/5497). Whether a program can trigger the reveal with `FlashWindowEx`: not stated.
6. In-process calls inside `explorer.exe` (Windhawk mod; needs code injection into Explorer; same PR 5497): calls `TrayUI::Unhide` or `CSecondaryTray::_Unhide` plus `ViewCoordinator::HandleIsPointerOverTaskbarFrameChanged(true)` to reveal; blocks `TrayUI::_Hide` and `CSecondaryTray::_AutoHide`, forces `ViewCoordinator::ShouldTaskbarBeExpanded` to true and swallows the hide `WM_TIMER` (id 2) to hold it; release sends pointer-leave and restarts Explorer's hide timer. Manually tested on Windows 11 25H2 build 26200.9445 in an earlier revision; multi-monitor, full-screen and other builds not manually tested; a reviewer notes it does not check for full-screen state, so a flash during a game or video could show the taskbar over it; targets the x64 Windows 11 taskbar. These are private Explorer functions located by symbol, so build-specific.
7. Undocumented window messages to `Shell_TrayWnd`: `WM_USER + 0x1CA` turns auto-hide on (changes the setting, saved in `StuckRects3`) (https://github.com/ramensoftware/windhawk-mods/pull/7580); `WM_USER + 0x153` is posted internally on an auto-hide edge collision, disabling auto-hide and showing a dialog; `WM_SIZE` with `SIZE_RESTORED` forces `TrayUI::_HandleSize` to retry auto-hide appbar registration (Windhawk issue 7894). None is reported as a reveal or hide that leaves the setting alone.
8. Documented but changing the setting (listed for completeness): `ABM_SETSTATE` with `cbSize` and `hWnd`, state in `lParam` (0, `ABS_ALWAYSONTOP`, `ABS_AUTOHIDE`, or both); always returns TRUE (https://learn.microsoft.com/en-us/windows/win32/shell/abm-setstate). Registry edit of `StuckRects3` followed by `ABM_SETSTATE` applies without restart per the Fantin66 README; other guides say an Explorer restart is needed (search summaries disagree).
9. Documented but not a reveal: `ABM_ACTIVATE` is ignored for auto-hide appbars because the system sets their z-order (https://learn.microsoft.com/en-us/windows/win32/shell/abm-activate, via search summary). `ITaskbarList2::MarkFullscreenWindow` and `NonRudeHWND` affect full-screen detection and taskbar z-order, not reveal (see Q12). `ABM_SETAUTOHIDEBAREX` registers or clears an auto-hide appbar on an edge (Windhawk issue 7894), used there to clear a stale registration.

Hiding again: no source describes a call that hides a revealed auto-hide taskbar apart from the in-Explorer hook (method 6, where releasing the hold lets Explorer's own hide timer run) and the `ShowWindow(SW_HIDE)` snippets (method 2, which hide it outright). Reported Windows 11 side effects of methods 1-5 (focus, z-order, multiple monitors): not stated in any retrieved source.

## Unknowns

| Question                                                                                     | Where I looked                                                                               |
| -------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------- |
| 2 (language version for extensions)                                                          | Plugins docs, SDK csproj (no `LangVersion`), Playnite.csproj (12, for Playnite itself)       |
| 2 (explicit statement that SDK 6.19.0 = Playnite 10.65)                                      | NuGet page, GitHub releases page, SDK csproj on master                                       |
| 4 (restart requirement in official docs; whether plugin data folder is removed on uninstall) | Docs FAQ, dataDirectory.html, ExtensionInstaller.cs; `installingExtensions.md` not retrieved |
| 6 (published extensions accessing main window/handle)                                        | Web search; code search unavailable (no `gh`); plugin repos not grepped                      |
| 9 (NUnit/MSTest/xUnit v2 net462 support; extension test structure)                           | NuGet/xunit.net getting-started; extension repo top-level pages                              |
| 10 (contents of build/packaging scripts, `.sln` layout)                                      | Top-level GitHub listings only                                                               |
| 12 (Windows 11 auto-hide reveal algorithm)                                                   | Microsoft Learn Taskbar and ITaskbarList2 pages; no Microsoft doc on reveal logic found      |
| 13 (Windows 11-specific WPF cause)                                                           | dotnet/wpf#3344 (Windows 10 reports), Q&A search summaries                                   |
| 14 (per-message ABM pages, ITaskbarList3/4)                                                  | SHAppBarMessage page; appbar overview 404                                                    |
| 15 (ABN_STATECHANGE for Settings-app changes; per-monitor flag on Windows 11) | ABM_*/ABN_* Microsoft pages (2018-2021), Fantin66 README, Windhawk issue 7894 |
| 16 (Windows 11 results for SetWindowPos/key/cursor methods; side effects; programmatic hide) | Microsoft Q&A, Windhawk PRs/issues, AutoHotkey threads; none run on Windows 11 |

## Relevant files / sources index

- https://api.playnite.link/docs/tutorials/extensions/intro.html
- https://api.playnite.link/docs/tutorials/extensions/plugins.html
- https://api.playnite.link/docs/tutorials/extensions/extensionsManifest.html
- https://api.playnite.link/docs/tutorials/extensions/events.html
- https://api.playnite.link/docs/tutorials/extensions/logging.html
- https://api.playnite.link/docs/tutorials/extensions/dataDirectory.html
- https://api.playnite.link/docs/tutorials/toolbox.html
- https://api.playnite.link/docs/api/Playnite.SDK.IPlayniteAPI.html
- https://api.playnite.link/docs/api/Playnite.SDK.IMainViewAPI.html
- https://api.playnite.link/docs/api/Playnite.SDK.Plugins.GenericPlugin.html
- https://github.com/Playnite/Docs/blob/main/docs/tutorials/extensions/vscodeWindows.md
- https://github.com/Playnite/Docs/blob/main/docs/manual/features/extensionsSupport/faq.md
- https://www.nuget.org/packages/PlayniteSDK
- https://github.com/JosefNemec/Playnite/releases
- https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Playnite/Plugins/ExtensionFactory.cs
- https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Playnite/Plugins/ExtensionInstaller.cs
- https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Tools/Playnite.Toolbox/Extensions.cs
- https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/PlayniteSDK/Plugins/Plugin.cs
- https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/PlayniteSDK/Playnite.SDK.csproj
- https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Playnite/Playnite.csproj
- https://github.com/JosefNemec/PlayniteAddonDatabase
- https://github.com/rommapp/playnite-plugin/blob/main/DEVELOPMENT.md
- https://github.com/erri120/Playnite.Extensions, https://github.com/JosefNemec/PlayniteExtensions, https://github.com/darklinkpower/PlayniteExtensionsCollection
- https://xunit.net/docs/getting-started/v3/getting-started
- https://learn.microsoft.com/en-us/dotnet/framework/migration-guide/reference-assemblies
- https://learn.microsoft.com/en-us/windows/win32/shell/taskbar
- https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shappbarmessage
- https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow
- https://github.com/dotnet/wpf/issues/3344
- https://learn.microsoft.com/en-us/windows/win32/shell/abm-getstate, abm-setstate, abm-new, abm-getautohidebarex, abn-statechange, abn-fullscreenapp
- https://learn.microsoft.com/en-ie/answers/questions/1669229/how-to-programmatically-display-the-windows-taskba
- https://github.com/Fantin66/TaskbarAutoHideToggle
- https://github.com/ramensoftware/windhawk-mods/issues/7894, /pull/5497, /pull/7580
