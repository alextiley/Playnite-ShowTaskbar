---
slug: 000-foundation
stage: design
status: approved
updated: 2026-11-28
---

# 000-foundation — Design

## Current state

- The repo has no source, projects or build files, only `CLAUDE.md`, `.claude/`, `docs/` and
  `thoughts/` (research.md, intro).
- Playnite 10.65 add-ons are .NET Framework 4.6.2 assemblies built against the NuGet package
  `PlayniteSDK`. The extension's SDK major version must equal Playnite's, and its version must
  not be higher (research §2). The local install at `%LOCALAPPDATA%\Playnite` ships
  `Playnite.SDK.dll` **6.19.0.0** (checked on 2026-11-28), so the target is SDK 6.19.0.
- A `.pext` is a ZIP with `extension.yaml` at its root. Install rejects a package that
  contains a `.sln`, `Playnite.dll`, `Playnite.Common.dll` or `Playnite.SDK.dll`. Uninstall
  deletes only `Extensions\<Id>` (research §3, §4).
- `Toolbox.exe pack <folder> <target>` ships with Playnite and is present locally
  (research §3; checked locally).
- The local install keeps its logs in its own folder: `%LOCALAPPDATA%\Playnite\extensions.log`.
  Installed add-ons use IDs of the form `Name_<guid>`, for example
  `ExtraMetadataLoader_705fdbca-…` (checked locally).
- Local tooling: .NET SDK 9.0.321, the .NET Framework 4.6.2 targeting pack, no MSBuild on
  PATH, no Visual Studio required (Q2).

## Desired end state

Covers FR-4 (install), FR-6, and the §9 constraints "Delivered as a Playnite add-on",
"Playnite 10" and "Distribution" (slices 000–002).

1. On a clean clone, `dotnet build` and `dotnet test` succeed from Git Bash. `scripts/pack.sh`
   produces `ShowTaskbar_<guid>_0_1_0.pext` (exact name per Toolbox) in `dist/`.
2. The `.pext` contains `extension.yaml`, `ShowTaskbar.dll` and `icon.png` if present. It
   contains no `Playnite.SDK.dll` and no `.sln`.
3. After the owner installs the `.pext` and restarts Playnite:
   - "Show Taskbar" is listed as installed and enabled under Add-ons → Installed → Generic.
   - `extensions.log` has exactly one start-up line from the add-on, with its version.
   - There is no settings page, menu item, sidebar item or notification (FR-4, Q3).
4. Disabling the add-on, then uninstalling it, each followed by a restart, leaves Playnite
   behaving as before. The add-on writes no files of its own (FR-6, Q4, Q5).
5. `.gitattributes`, `.editorconfig`, `LICENSE` (MIT), the stack lines in `CLAUDE.md` and the
   first real `docs/TDD.md` exist.

## Decisions

### D1: Project format and build tool

- **Options:** A) SDK-style `.csproj`, `net462`, built with `dotnet build`. B) The old-style
  project that `Toolbox.exe new` generates, built with MSBuild or Visual Studio.
- **Chosen:** A. It builds from the CLI with the tools already installed (Q2), and the
  project file stays short. `LangVersion` is fixed at 12 to match Playnite's own project.
  `PlayniteSDK` 6.19.0 is referenced with `ExcludeAssets="runtime"` so `Playnite.SDK.dll`
  never reaches the output.
- **Decided by:** suggested by Claude, approved by human

### D2: Packaging

- **Options:** A) A script that wraps `Toolbox.exe pack` from the local Playnite install.
  B) Our own ZIP step.
- **Chosen:** A. It applies Playnite's own manifest checks and file naming. The script finds
  Toolbox at `$PLAYNITE_DIR`, defaulting to `%LOCALAPPDATA%\Playnite`. If 003 needs CI
  packaging without Playnite installed, it revisits this choice.
- **Decided by:** suggested by Claude, approved by human

### D3: Test framework

- **Options:** A) NUnit 3, `net462`, run with `dotnet test`. B) MSTest. C) xUnit (v3 needs
  4.7.2 or later; v2 is unverified).
- **Chosen:** A. It's what Playnite's own tests use. Research marked its `net462` support as
  unknown, so the plan's first phase proves it with a real test run. If that fails, fall back
  to B and say so.
- **Decided by:** suggested by Claude, approved by human

### D4: Add-on ID and plugin GUID

- **Options:** A) `Id: ShowTaskbar_<guid>`, with the plugin's `Guid Id` set to the same
  GUID. B) A plain `ShowTaskbar` ID with a separate GUID.
- **Chosen:** A. It matches the convention of the installed add-ons and is globally unique.
  The GUID is generated once in the implement stage and never changes; it is permanent
  (Q6, research §11).
- **Decided by:** suggested by Claude, approved by human

### D5: Repo layout

- **Options:** A) `ShowTaskbar.sln` at the root, with `src/ShowTaskbar/`,
  `tests/ShowTaskbar.Tests/` and `scripts/`. B) A single project at the root.
- **Chosen:** A. The tests are cleanly separated. Only the build output folder is packed,
  so the root `.sln` never reaches the `.pext`.
- **Decided by:** suggested by Claude, approved by human

### D6: Dev loop versus acceptance check

- **Options:** A) Development uses Playnite's "External extensions" setting pointed at
  `src/ShowTaskbar/bin/Debug/net462`, with a restart after each build; acceptance uses the
  real `.pext`. B) Always install the `.pext`.
- **Chosen:** A. It gives a faster loop, and FR-4 and FR-6 are still checked through the real
  install path.
- **Decided by:** suggested by Claude, approved by human

### D7: Keeping the version in one place

- **Options:** A) Edit `extension.yaml` by hand, plus a unit test that checks its `Version`
  matches the assembly version and its `Id` matches the plugin GUID. B) Generate the
  manifest at build time. C) Sync manually with no check.
- **Chosen:** A. It needs no build magic and gives the first test a real job. The test reads
  `extension.yaml` with a plain line parser, not a YAML library (see "Patterns to avoid").
- **Decided by:** suggested by Claude, approved by human

### D8: Is a fix from inside the add-on feasible (PRD Q3/A2)?

- **Options:** A) Record "plausible, unproven", and make 001's first plan phase a throwaway
  spike. B) Add a spike to 000.
- **Chosen:** A. 000 stays a clean skeleton that does nothing visible.
- **Record of the evidence:** the likely cause is Windows treating a maximized WPF window as
  full-screen (dotnet/wpf#3344; Win32 Taskbar doc on `WS_CAPTION`/`WS_THICKFRAME`). The
  candidates found act on Playnite's own window or on the taskbar window, and none touches
  the auto-hide setting:
  - add `WS_THICKFRAME`
  - set the `NonRudeHWND` property
  - call `ITaskbarList2::MarkFullscreenWindow(FALSE)`
  - leave a 1 px gap at the edge
  - call `SetWindowPos` on `Shell_TrayWnd`

  The add-on runs in Playnite's process, so `Application.Current.MainWindow` is reachable in
  principle even though the SDK doesn't expose the window (research §6, §12–§16). None of
  these was tested on Windows 11. **A2 is not yet disproven.** 001 must test the candidates
  before designing the fix, and come back to the PRD if all of them fail.

- **Decided by:** suggested by Claude, approved by human

## Patterns to follow

- The `.csproj` follows the shape of the official VS Code guide (`Microsoft.NET.Sdk`,
  `UseWPF`, `PackageReference PlayniteSDK`, copy `extension.yaml` and `icon.png` to output)
  (research §8). Its SDK pin of 6.2.0 is replaced with 6.19.0.
- The plugin class is `ShowTaskbarPlugin : GenericPlugin`. It logs one `Info` line through
  `LogManager.GetLogger()` in `OnApplicationStarted` and overrides nothing else.
- Code style follows darklinkpower's guide: 4-space indent, PascalCase for public members,
  `_camelCase` for private fields (research §10).
- Keep logic that can be tested off-desktop in plain classes that don't reference Playnite
  types or WPF. 000 has almost none.

## Patterns to avoid

- Don't reference the `Playnite` or `Playnite.Common` assemblies, and don't ship
  `Playnite.SDK.dll` (research §1, §3).
- Don't add NuGet dependencies to the plugin project. Any dependency must match a version
  Playnite already ships (research §2), and 000 needs none.
- Don't add settings (`GetSettings`/`ISettings`), menus or sidebar items. FR-4 says there is
  nothing to configure.
- Don't write files to the plugin data folder (Q5).
- Don't add CI (PRD revision 2026-11-28).

## Out of scope

- Any taskbar code or Win32 interop (001).
- Resilience to system events (002).
- Publishing, add-on database manifests and CI (003).
- Playnite 11 and Fullscreen mode.

## Risks

- **NUnit on net462 under `dotnet test` doesn't work as expected.** Mitigation: phase 1
  proves it; fall back to MSTest (D3).
- **`Toolbox.exe pack` rejects the folder, or its output name is not what we expect.**
  Mitigation: the plan checks the `.pext` contents by listing the ZIP, not by assuming them.
- **The Toolbox output folder holds extra files** (`.pdb`, `.deps.json`, dependency copies).
  Mitigation: the plan checks the package contents; the Release build excludes what isn't
  needed.
- **SDK 6.19.0 and Playnite 10.65 drift apart** in a Playnite update. The add-on still loads
  while Playnite's SDK major stays 6 and its version stays at or above 6.19.0 (research §2).

## TDD impact

`docs/TDD.md` is created by this stage. These system-wide decisions become Decision log
entries:

- **D-001** Stack: C#, .NET Framework 4.6.2, SDK-style project, PlayniteSDK 6.19.0,
  `GenericPlugin` (D1).
- **D-002** Packaging with `Toolbox.exe pack` (D2).
- **D-003** NUnit 3 on net462 for tests that can run off-desktop; everything else is checked
  by hand (D3).
- **D-004** Permanent add-on ID `ShowTaskbar_<guid>`, identical to the plugin GUID (D4).
- **D-005** Repo layout `src/` / `tests/` / `scripts/` (D5).
- **D-006** `extension.yaml` is the version source, guarded by a test (D7).

D6 (dev loop) and D8 (feasibility) are slice-local; D6's loop is described in TDD §9.
