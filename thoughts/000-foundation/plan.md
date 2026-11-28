---
slug: 000-foundation
stage: plan
status: approved
updated: 2026-11-28
---

# 000-foundation — Implementation plan

Follows `outline.md` (approved) and `design.md` (approved). All commands run from Git Bash
at the repo root. Every new text file is LF.

## Blocking questions

None.

## Phase 1: Walking skeleton that builds, tests and loads

### Steps

Repo hygiene (first files written, before any source):

- [x] Change: `.gitattributes` (new):
  ```
  * text=auto eol=lf
  *.png binary
  *.dll binary
  *.pext binary
  *.zip binary
  ```
- [x] Change: `.editorconfig` (new) — only `root = true` and
      `[*]` with `end_of_line = lf`, `insert_final_newline = true`.
- [x] Change: `.gitignore` (new): `bin/`, `obj/`, `dist/`, `*.user`, `.vs/`.
- [x] Change: `LICENSE` (new) — standard MIT text, `Copyright (c) 2026 Alex Tiley`
      (author per `questions.md` Q6).

Projects and solution (D1, D3, D5):

- [x] Generate the permanent plugin GUID once (lower-case, e.g.
      `python -c "import uuid; print(uuid.uuid4())"`). Record it in this plan under
      "Recorded values" below. It never changes after this step (D4).
- [x] Change: `src/ShowTaskbar/ShowTaskbar.csproj` (new):
  ```xml
  <Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <TargetFramework>net462</TargetFramework>
      <UseWPF>true</UseWPF>
      <LangVersion>12</LangVersion>
      <Version>0.1.0</Version>
      <AssemblyName>ShowTaskbar</AssemblyName>
      <RootNamespace>ShowTaskbar</RootNamespace>
    </PropertyGroup>
    <ItemGroup>
      <PackageReference Include="PlayniteSDK" Version="6.19.0" ExcludeAssets="runtime" />
    </ItemGroup>
    <ItemGroup>
      <None Update="extension.yaml" CopyToOutputDirectory="PreserveNewest" />
      <None Update="icon.png" Condition="Exists('icon.png')" CopyToOutputDirectory="PreserveNewest" />
    </ItemGroup>
  </Project>
  ```
  No other package references.
- [x] Change: `tests/ShowTaskbar.Tests/ShowTaskbar.Tests.csproj` (new): `net462`,
      `LangVersion 12`, `IsPackable false`; packages `NUnit` 3.14.0, `NUnit3TestAdapter` 4.6.0,
      `Microsoft.NET.Test.Sdk` 17.12.0; `ProjectReference` to
      `..\..\src\ShowTaskbar\ShowTaskbar.csproj`; and the manifest linked into output:
  ```xml
  <None Include="..\..\src\ShowTaskbar\extension.yaml" Link="extension.yaml"
        CopyToOutputDirectory="PreserveNewest" />
  ```
- [x] Change: `ShowTaskbar.sln` (new) via `dotnet new sln -n ShowTaskbar` and
      `dotnet sln add` for both projects. Check the generated `.sln` is LF
      (`git ls-files --eol` after `git add -N`, or `file ShowTaskbar.sln`); convert if not.

Tests first (D7):

- [x] Test: `tests/ShowTaskbar.Tests/ManifestReader.cs` (new) — `internal static class
ManifestReader` with `ReadTopLevel(string path)`. Rules: read all lines; skip blank lines,
      lines starting with `#`, and lines starting with whitespace (nested YAML); split at the
      first `:`; key = left part trimmed; value = right part trimmed with one pair of
      surrounding `'` or `"` removed. Duplicate keys throw. No YAML library.
- [x] Test: `tests/ShowTaskbar.Tests/ManifestTests.cs` (new) — loads
      `Path.Combine(TestContext.CurrentContext.TestDirectory, "extension.yaml")` once, then:
  - `Version_matches_assembly_version` — `typeof(AddonIdentity).Assembly.GetName().Version
.ToString(3)` equals manifest `Version`.
  - `Id_matches_plugin_guid` — manifest `Id` equals `AddonIdentity.ManifestId`, and
    `AddonIdentity.PluginGuid` parses with `Guid.Parse` and equals its own lower-case
    `ToString()` (so the string form can't drift).
  - `Module_and_type_are_correct` — `Module` is `ShowTaskbar.dll`, `Type` is `GenericPlugin`.
    Tests touch only `AddonIdentity` (no Playnite types), so they never need a Playnite API.
- [x] Run `dotnet test` → **red**: fails to compile (no `AddonIdentity`). Expected.
- [x] Change: `src/ShowTaskbar/AddonIdentity.cs` (new) — as in the outline's shape, with the
      recorded GUID. No `using` of Playnite or WPF namespaces.
- [x] Change: `src/ShowTaskbar/extension.yaml` (new), with the version **deliberately
      wrong** for the red run:
  ```yaml
  Id: ShowTaskbar_<guid>
  Name: Show Taskbar
  Author: Alex Tiley
  Version: 0.0.9
  Module: ShowTaskbar.dll
  Type: GenericPlugin
  ```
- [x] Run `dotnet test` → **red**: exactly `Version_matches_assembly_version` fails, the
      other two pass. This proves NUnit discovers and runs tests on net462 (D3). If no tests
      are discovered or the adapter fails to run on net462 and can't be fixed by package
      versions, stop, switch to MSTest (`MSTest.TestFramework` + `MSTest.TestAdapter`), and
      record the switch here and in `docs/TDD.md` D-003.
- [x] Change: `src/ShowTaskbar/extension.yaml` — `Version: 0.1.0`. Run `dotnet test` →
      **green**, 3 passed.

Plugin class:

- [x] Change: `src/ShowTaskbar/ShowTaskbarPlugin.cs` (new) — per the outline's shape:

  ```csharp
  public class ShowTaskbarPlugin : GenericPlugin
  {
      private static readonly ILogger _logger = LogManager.GetLogger();

      public override Guid Id { get; } = new Guid(AddonIdentity.PluginGuid);

      public ShowTaskbarPlugin(IPlayniteAPI api) : base(api) { }

      public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
      {
          try
          {
              var version = typeof(ShowTaskbarPlugin).Assembly.GetName().Version.ToString(3);
              _logger.Info($"Show Taskbar {version} started.");
          }
          catch (Exception ex)
          {
              _logger.Error(ex, "Show Taskbar failed during start-up.");
          }
      }
  }
  ```

  No settings, menus, sidebar items or other overrides. No `Properties` assignment.

### Success criteria

- Automated:
  - [x] `dotnet build` — succeeds with 0 warnings, 0 errors.
  - [x] `dotnet test` — 3 passed, 0 failed.
  - [x] `ls src/ShowTaskbar/bin/Debug/net462/` — contains `ShowTaskbar.dll` and
        `extension.yaml`; `ls src/ShowTaskbar/bin/Debug/net462/Playnite*.dll` finds nothing.
  - [x] `git ls-files --eol` (after `git add -N .`) — no new file shows `w/crlf` or
        `w/mixed`.
- Manual:
  - [ ] Playnite → Settings → For developers → External extensions → add the full path of
        `src/ShowTaskbar/bin/Debug/net462`. Restart Playnite.
  - [ ] `%LOCALAPPDATA%\Playnite\extensions.log` has exactly one line
        `Show Taskbar 0.1.0 started.` from this start, and no error mentioning ShowTaskbar.
  - [ ] No new menu item, sidebar item, settings page or notification appears.

## Phase 2: Package, install, uninstall

### Steps

- [x] Remove the External extensions entry from Playnite before the manual checks (so the
      dev copy and the installed copy don't conflict).
- [x] Change: `src/ShowTaskbar/ShowTaskbar.csproj` — add a Release-only property group:
      `<DebugType>none</DebugType>` (no `.pdb`). If the first `scripts/pack.sh` run lists any
      other extra (for example `*.deps.json` or a `.dll.config`), suppress it with the matching
      MSBuild property (e.g. `GenerateDependencyFile=false`) and note it under "Recorded values".
- [x] Change: `scripts/pack.sh` (new, LF, `chmod +x`, `set -euo pipefail`), no arguments:
  1. `PLAYNITE_DIR="${PLAYNITE_DIR:-$(cygpath -u "$LOCALAPPDATA")/Playnite}"`; if
     `$PLAYNITE_DIR/Toolbox.exe` is missing, print
     `Toolbox.exe not found in $PLAYNITE_DIR (set PLAYNITE_DIR)` to stderr and exit 1.
  2. `cd` to the repo root (script dir `/..`), `dotnet build -c Release`.
  3. `mkdir -p dist`, `rm -f dist/*.pext`, then
     `"$PLAYNITE_DIR/Toolbox.exe" pack "$(cygpath -w src/ShowTaskbar/bin/Release/net462)" "$(cygpath -w dist)"`;
     fail if it exits non-zero or `dist/` then holds no `.pext` (or more than one).
  4. `unzip -l` the `.pext` and print the listing; fail (exit 1) if any entry matches
     `Playnite*.dll` or `*.sln`, or if `extension.yaml` or `ShowTaskbar.dll` is missing.
  5. Print the `.pext` path and exit 0.
- [x] Run `scripts/pack.sh`. Record the actual `.pext` file name and listing under
      "Recorded values".
- [x] Change: `CLAUDE.md` — replace the Project placeholder with one sentence from
      `docs/PRD.md`, and fill in:
  - Stack: C#, .NET Framework 4.6.2, PlayniteSDK 6.19.0 (see `docs/TDD.md`)
  - Install: `dotnet restore`
  - Test: `dotnet test`
  - Lint / typecheck: `dotnet build` (no separate linter; expect 0 warnings)
  - Run locally: dev loop via External extensions (TDD §9); package with `scripts/pack.sh`
- [x] Change: `docs/TDD.md` — correct anything phases 1–2 proved different (the `.pext`
      name, Release output contents, an MSTest switch if it happened). Bump `updated`. No change
      if nothing differed.

### Success criteria

- Automated:
  - [ ] `dotnet test` — 3 passed.
  - [x] `scripts/pack.sh` — exits 0; listing shows exactly `extension.yaml`,
        `ShowTaskbar.dll` (and `icon.png` only if one was added); file name recorded below
        (expected `ShowTaskbar_<guid>_0_1_0.pext`).
  - [x] `PLAYNITE_DIR=/nonexistent scripts/pack.sh` — exits 1 with the Toolbox message.
- Manual:
  - [ ] Open the `.pext` in Playnite (double-click or drag onto the window), accept, restart.
        "Show Taskbar" appears under Add-ons → Installed → Generic, enabled. `extensions.log` has
        one `Show Taskbar 0.1.0 started.` line for this start.
  - [ ] Disable it, restart: no new start-up line; Playnite behaves as before.
  - [ ] Uninstall it, restart: `%LOCALAPPDATA%\Playnite\Extensions\ShowTaskbar_<guid>` is
        gone, and `%LOCALAPPDATA%\Playnite\ExtensionsData\<guid>` does not exist (never created).

## Recorded values

Filled in during implementation.

- Plugin GUID: `24925b41-a2c6-449b-b026-4e7f636d155c`
- `.pext` file name: `ShowTaskbar_24925b41-a2c6-449b-b026-4e7f636d155c_0_1_0.pext`
- `.pext` listing: `extension.yaml` (150 B), `ShowTaskbar.dll` (5120 B) — 2 files
- Release output extras suppressed: none beyond `.pdb` (`DebugType none`); Release output
  holds only `ShowTaskbar.dll` and `extension.yaml`

## Follow-ups

- While Playnite runs with the External extensions entry, it locks
  `src/ShowTaskbar/bin/Debug/net462/ShowTaskbar.dll`, so `dotnet build`/`dotnet test`
  (Debug) fail with MSB3027. Noted in `docs/TDD.md` §9. A later slice could point the dev
  entry at a copy of the build output instead, if the close-Playnite step gets annoying.
