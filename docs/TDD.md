---
title: Show Taskbar — Technical Design
status: draft
updated: 2026-11-28
---

# Show Taskbar — Technical Design

> **How to use this doc.** This is the *living* description of how the system is
> built. Slice `000-foundation` creates the first real version; after that, each
> slice's Design stage proposes edits here only for decisions that affect the whole
> system. Slice-specific detail stays in `thoughts/<slug>/design.md`. Requirements
> live in `docs/PRD.md` — reference them by ID rather than restating them.

## 1. Context

Show Taskbar is a Playnite 10.65 generic plugin (an in-process .NET Framework assembly)
that will make the Windows 11 auto-hide taskbar reveal over a maximized, foreground Playnite
Desktop-mode window (PRD FR-1 to FR-8). It must never change the user's taskbar settings
(PRD §4), and it runs only while Playnite runs (PRD §9). As of `000-foundation` it is a
walking skeleton: it loads, logs one line and does nothing else.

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
- The window and taskbar mechanism is decided in `001-reveal-on-hover`.

## 3. Tech stack

| Layer | Choice | Why (decision ID) |
|---|---|---|
| Language / runtime | C# (LangVersion 12), .NET Framework 4.6.2, AnyCPU (Playnite runs x86) | D-001 |
| Framework | PlayniteSDK 6.19.0 (NuGet, `ExcludeAssets=runtime`), `GenericPlugin`, WPF | D-001 |
| Data store | None. The add-on stores no data or settings | PRD FR-4, FR-6 |
| Build | SDK-style `.csproj`, `dotnet build` (.NET SDK 9.x, 4.6.2 targeting pack) | D-001 |
| Packaging | `Toolbox.exe pack` from the local Playnite install, via `scripts/pack.sh` | D-002 |
| Testing | NUnit 3 on net462 via `dotnet test`; manual checks for desktop behaviour | D-003 |

## 4. Data model

None. The plugin GUID and manifest `Id` (D-004) are the only identifiers.

## 5. Interfaces

- **Playnite:** `extension.yaml` (`Id`, `Name`, `Author`, `Version`, `Module`,
  `Type: GenericPlugin`) and the `GenericPlugin` overrides. No menus, settings, sidebar
  or top-panel items.
- **Windows:** none yet (001).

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
src/ShowTaskbar/            plugin project: ShowTaskbarPlugin.cs, extension.yaml, icon.png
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

## 11. Open technical questions

- **PRD Q3 / A2:** which mechanism makes the reveal work. Candidates are in
  `thoughts/000-foundation/design.md` D8; 001 starts with a spike.
- Does the reveal fix need to follow Playnite's window state (maximize, restore, monitor
  changes) through `HwndSource` hooks or WPF events? Decided in 001.
