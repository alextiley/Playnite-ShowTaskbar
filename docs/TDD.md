---
title: Show Taskbar — Technical Design
status: approved
updated: 2026-11-29
---

# Show Taskbar — Technical Design

> **How to use this doc.** This is the _living_ description of how the system is
> built. Slice `000-foundation` creates the first real version; after that, each
> slice's Design stage proposes edits here only for decisions that affect the whole
> system. Slice-specific detail stays in `thoughts/<slug>/design.md`. Requirements
> live in `docs/PRD.md` — reference them by ID rather than restating them.

## 1. Context

Show Taskbar is a Playnite 10.65 generic plugin (an in-process .NET Framework assembly)
that makes the Windows 11 auto-hide taskbar reveal over a maximized, foreground Playnite
Desktop-mode window (PRD FR-1 to FR-8). It must never change the user's taskbar settings
(PRD §4), and it runs only while Playnite runs (PRD §9). As of `001-reveal-on-hover` it
marks every Playnite Desktop-mode window with the `NonRudeHWND` property as the window
loads (D-007, D-008). As of `002-survives-system-events` it logs system events and
removes the property when a window closes (D-010, D-011).

## 2. Architecture overview

```mermaid
flowchart LR
  playnite[Playnite.DesktopApp.exe] -- loads, calls events --> plugin[ShowTaskbarPlugin : GenericPlugin]
  plugin -- ILogger --> log[(extensions.log)]
  plugin -. "001+: Win32 / WPF window access" .-> windows[Playnite main window / Shell_TrayWnd]
```

- **ShowTaskbarPlugin** is the only Playnite-facing class. It receives `IPlayniteAPI`
  and lifecycle events (`OnApplicationStarted`, `OnApplicationStopped`).
- Logic that can be tested off-desktop goes in plain classes with no Playnite or WPF
  references (§8).
- **WindowWatcher** finds every top-level WPF window in Playnite's process, through a
  `Window.Loaded` class handler plus a start-up sweep, started from the plugin
  constructor, and applies the reveal mechanism to it once (D-007, D-008, D-009).
  Desktop mode only.
- **SystemEventWatcher** attaches an observe-only hook to Playnite's main window and logs
  each system event with the auto-hide state (D-010). `SystemEventClassifier` is the pure
  (msg, wParam) → event-name mapping, unit-tested off-desktop.
- **MarkedWindows** tracks every window that carries the property and removes it when that
  window closes (D-011). No recovery code was needed in 002.

## 3. Tech stack

| Layer              | Choice                                                                    | Why (decision ID) |
| ------------------ | ------------------------------------------------------------------------- | ----------------- |
| Language / runtime | C# (LangVersion 12), .NET Framework 4.6.2, AnyCPU (Playnite runs x86)     | D-001             |
| Framework          | PlayniteSDK 6.19.0 (NuGet, `ExcludeAssets=runtime`), `GenericPlugin`, WPF | D-001             |
| Data store         | None. The add-on stores no data or settings                               | PRD FR-4, FR-6    |
| Build              | SDK-style `.csproj`, `dotnet build` (.NET SDK 9.x, 4.6.2 targeting pack)  | D-001             |
| Packaging          | `Toolbox.exe pack` from the local Playnite install, via `scripts/pack.sh` | D-002             |
| Testing            | NUnit 3 on net462 via `dotnet test`; manual checks for desktop behaviour  | D-003             |

## 4. Data model

None. The plugin GUID and manifest `Id` (D-004) are the only identifiers.

## 5. Interfaces

- **Playnite:** `extension.yaml` (`Id`, `Name`, `Author`, `Version`, `Module`,
  `Type: GenericPlugin`) and the `GenericPlugin` overrides. No menus, settings, sidebar
  or top-panel items.
- **Windows:** window properties or messages on Playnite's own HWNDs, as chosen by D-007.
  Never on Explorer's windows, never taskbar settings.

## 6. Cross-cutting concerns

- **Auth & permissions:** none. Runs as the user, inside Playnite.
- **Errors & logging:** `LogManager.GetLogger()` writes to Playnite's `extensions.log`.
  No exception may escape into Playnite (PRD §8 Failure mode); event handlers catch, log
  and degrade.
- **Configuration & secrets:** none (PRD FR-4).
- **Security:** no network, no user data (PRD §8).
- **Performance budgets:** ~0% CPU while idle; no polling loops without justification
  in a design (PRD §8).

## 7. Code organisation & conventions

```
ShowTaskbar.sln
src/ShowTaskbar/            plugin project: ShowTaskbarPlugin.cs, extension.yaml, icon.png (added in 003)
tests/ShowTaskbar.Tests/    NUnit project (net462)
scripts/pack.sh             Release build + Toolbox pack -> dist/
dist/                       build output (git-ignored)
```

- 4-space indent, PascalCase public members, `_camelCase` private fields.
- Never reference `Playnite` or `Playnite.Common`; never ship `Playnite.SDK.dll`.
- Plugin project has no NuGet dependencies beyond PlayniteSDK unless a design justifies one
  (and it must match a version Playnite already ships).
- LF line endings everywhere (`.gitattributes`, `.editorconfig`).

## 8. Testing strategy

- **Unit (NUnit, `dotnet test`):** anything that runs without a Playnite or Windows
  desktop session. Examples: manifest/version consistency (D-006), and in later slices,
  pure decision logic separated from Win32 calls.
- **Manual:** taskbar reveal, focus, install, disable and uninstall, checked against PRD
  acceptance criteria. Each plan lists its manual steps.
- **No CI** until 003 decides otherwise.

## 9. Environments & deployment

- **Dev loop:** Playnite → Settings → For developers → External extensions →
  `src/ShowTaskbar/bin/Debug/net462`. Close Playnite, rebuild, then start it again: while
  it runs, Playnite locks the loaded `ShowTaskbar.dll` (so a Debug build or `dotnet test`
  fails with MSB3027), and plugins can't reload at runtime.
- **Local install (slices 000–002):** `scripts/pack.sh` → `dist/*.pext` → open it with
  Playnite → restart.
- **Playnite location:** `$PLAYNITE_DIR`, default `%LOCALAPPDATA%\Playnite`; logs are in
  that folder.
- **Public release:** decided in 003.

## 10. Decision log

### D-001: Stack — C# on .NET Framework 4.6.2, SDK-style project, PlayniteSDK 6.19.0 — 2026-11-28 — slice `000-foundation`

- **Context:** PRD §9 requires a Playnite 10.65 add-on, and the owner wants CLI-only builds.
- **Options considered:** SDK-style project with `dotnet build`; old-style project from
  Toolbox with MSBuild or Visual Studio; a PowerShell script extension (removed in
  Playnite 11, limited).
- **Decision:** SDK-style `net462` C# `GenericPlugin`, LangVersion 12, PlayniteSDK 6.19.0
  with `ExcludeAssets=runtime`.
- **Consequences:** builds with the .NET SDK alone. Bumping the SDK past what the target
  Playnite ships breaks loading (`AddonLoadError.SDKVersion`).

### D-002: Package with Playnite's Toolbox — 2026-11-28 — slice `000-foundation`

- **Context:** A `.pext` needs a valid manifest and must exclude SDK assemblies and `.sln`.
- **Options considered:** `Toolbox.exe pack`; a custom ZIP step.
- **Decision:** `scripts/pack.sh` wraps `Toolbox.exe pack` from `$PLAYNITE_DIR`.
- **Consequences:** packaging needs a local Playnite install. 003 revisits this if CI
  packaging is wanted.

### D-003: NUnit 3 for off-desktop tests; manual checks for desktop behaviour — 2026-11-28 — slice `000-foundation`

- **Context:** CLAUDE.md wants test-first where logic runs off-desktop. xUnit v3 needs 4.7.2
  or later.
- **Options considered:** NUnit 3, MSTest, xUnit.
- **Decision:** NUnit 3 on net462 via `dotnet test`. Fall back to MSTest if NUnit proves
  unworkable in 000.
- **Consequences:** test projects target net462 and can reference the plugin project
  directly.

### D-004: Permanent add-on ID `ShowTaskbar_<guid>` — 2026-11-28 — slice `000-foundation`

- **Context:** The ID keys the install folder and the add-on database entry. Changing it
  breaks upgrades.
- **Options considered:** `ShowTaskbar_<guid>`; plain `ShowTaskbar`.
- **Decision:** manifest `Id` = `ShowTaskbar_<guid>`, with the same GUID as the plugin's
  `Guid Id`. Generated once and never changed.
- **Consequences:** the database `AddonId` in 003 must use this exact string.

### D-005: Repo layout src/ tests/ scripts/ — 2026-11-28 — slice `000-foundation`

- **Context:** One plugin plus tests, packed from build output.
- **Options considered:** solution with `src/` and `tests/`; a single root project.
- **Decision:** layout as in §7.
- **Consequences:** the root `.sln` never enters the `.pext`, because only the build output
  is packed.

### D-006: `extension.yaml` is the version source, guarded by a test — 2026-11-28 — slice `000-foundation`

- **Context:** The manifest version and the assembly version can drift.
- **Options considered:** hand-edited manifest plus a test; a manifest generated at build;
  manual sync.
- **Decision:** edit `extension.yaml` and the assembly version together. A unit test fails
  if `Version` or `Id`/GUID disagree.
- **Consequences:** a release bump touches two files, and the test catches a miss.

### D-007: The reveal mechanism is decided by a spike: `NonRudeHWND` first, then a bottom client inset only with the human's approval — 2026-11-28 — slice `001-reveal-on-hover`

- **Context:** A maximized Playnite window's client area covers the whole screen, so
  Explorer treats it as full-screen and covers the auto-hide trigger line
  (`thoughts/001-reveal-on-hover/research.md` §2–§7).
- **Options considered:** the `NonRudeHWND` property; a 1 px bottom client inset;
  `ITaskbarList2::MarkFullscreenWindow(FALSE)`; forcing `Shell_TrayWnd` topmost.
- **Decision:** 001's first phase is a spike that tries `NonRudeHWND`, then the inset.
  `MarkFullscreenWindow` and changes to `Shell_TrayWnd` are rejected.
- **Consequences:** any visible trade-off, such as an inset gap, goes back to the human. If
  neither option works, the PRD is revisited (A2). This entry is updated with the spike's
  outcome.
- **Outcome (spike, 2026-11-28):** **A** — `NonRudeHWND` (`SetProp(hwnd, "NonRudeHWND", 1)`),
  with no `SWP_FRAMECHANGED` reassess. Tested on Windows 11 build 26320. It works only if
  the property is set before the window maximizes; on an already-maximized main window the
  shell ignores it until the next state change. A visible re-maximize nudge would also work
  but was rejected under Q1 (no visible window change). The bottom inset was not needed.

### D-008: Find windows with a `Window.Loaded` class handler plus a start-up sweep; every WPF window in the process; Desktop mode only — 2026-11-28 — slice `001-reveal-on-hover`

- **Context:** FR-1 covers any maximized Playnite window, including dialogs, and the SDK does
  not expose windows.
- **Options considered:** a `Window.Loaded` class handler; `SetWinEventHook(EVENT_OBJECT_SHOW)`;
  the main window only.
- **Decision:** `EventManager.RegisterClassHandler` for `Window.Loaded`, plus a sweep of
  `Application.Current.Windows` at start-up. No filtering by window type. Inert unless
  `ApplicationMode.Desktop`.
- **Consequences:** windows created by other plugins are covered too, and there is no native
  window hook. Windows that are already shown may need a nudge so Windows reassesses them
  (measured in the spike).
- **Amendment (2026-11-28, after the spike):** the class handler is registered in the plugin
  **constructor**, before Playnite shows and maximizes the main window, not in
  `OnApplicationStarted` (too late, see D-007 outcome). Consequence: the fix depends on
  Playnite's start-up order — plugins load on the UI thread before the main window is
  shown (`thoughts/001-reveal-on-hover/research.md` §9; design, Risks). The constructor
  logs a warning and does nothing if it is not on the UI thread.

### D-009: The fix is static, with no foreground tracking or polling — 2026-11-28 — slice `001-reveal-on-hover`

- **Context:** FR-8 and the PRD §8 idle-CPU budget.
- **Options considered:** mark each window once; switch the fix on and off by tracking the
  foreground window with `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`.
- **Decision:** mark each window once and leave the rest to Explorer's own z-order logic.
- **Consequences:** idle CPU stays at about 0%, and FR-8 holds because other windows are
  classified as before. This is reconsidered only if the spike shows the fix affects the
  taskbar while another window is in front.

### D-010: Watch system events with an observe-only `HwndSource` hook on the main window; recovery only through invisible actions — 2026-11-29 — slice `002-survives-system-events`

- **Context:** PRD §8 Reliability: the reveal must survive system events (sleep/resume,
  lock/unlock, display and DPI changes, Explorer restart, setting changes).
- **Options considered:** `HwndSource.AddHook` on `Application.Current.MainWindow` plus
  `WTSRegisterSessionNotification`; `Microsoft.Win32.SystemEvents`; a hidden top-level
  window of our own.
- **Decision:** the main-window hook. It runs on the UI thread with no extra thread, the
  same pattern as Playnite's `WindowBase`. It only observes: it never sets `handled`, and
  any action is deferred with `Dispatcher.BeginInvoke`. It is attached when the main window
  gets its HWND and removed at `WM_NCDESTROY`. Each event is logged with the auto-hide
  state. Code is written only for events measured to break the reveal. Recovery is limited
  to invisible actions (`SetWindowPos(SWP_FRAMECHANGED | …)`); an event that can't be
  recovered that way becomes a documented known limitation.
- **Consequences:** in 002 every measured event passed, so the hook only logs and there is
  no recovery code. Lock/unlock and `ImmersiveColorSet` are logged twice (see
  `thoughts/002-survives-system-events/plan.md` Follow-ups).

### D-011: Set the property whatever the auto-hide setting; remove it when the window closes — 2026-11-29 — slice `002-survives-system-events`

- **Context:** FR-7 (no visible change with auto-hide off), Q5 (auto-hide turned on
  mid-session), and the `SetProp` docs (properties must be removed before the window is
  destroyed).
- **Options considered:** always set it, or only when `ABM_GETSTATE` reports auto-hide on;
  remove it at `Window.Closed`, at a per-window `WM_NCDESTROY` hook, or not at all.
- **Decision:** always set it, and remove it at `Window.Closed` for each marked window
  (`MarkedWindows`). If the HWND is already gone (`IsWindow` false), removal logs Info and
  skips the call. A hidden window keeps the property.
- **Consequences:** FR-7 depends on the property having no effect when auto-hide is off,
  checked by hand in 002. Turning auto-hide on mid-session needs no nudge. A window that is
  hidden and never closed keeps the property until it is destroyed, when it is freed with
  the window.

## 11. Open technical questions

None. The two questions previously listed here (the reveal mechanism, and whether to track
window state) are answered by D-007 and D-009.
