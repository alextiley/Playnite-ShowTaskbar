---
slug: 000-foundation
stage: structure
status: approved
updated: 2026-11-28
---

# 000-foundation — Structure outline

Two phases. Phase 1 ends with an add-on that builds, passes its tests and loads in Playnite
through the dev loop (D6). Phase 2 ends with the real `.pext` installed, disabled and
uninstalled (FR-4, FR-6), and the docs that depend on the final commands.

## Phase 1: Walking skeleton that builds, tests and loads

- **Goal:** On a clean clone, `dotnet build` and `dotnet test` pass, and Playnite loads the
  add-on from the build folder and logs one start-up line.
- **Touches:**
  - `.gitattributes`, `.editorconfig` (new, first files written; LF per global rules)
  - `.gitignore` (new: `bin/`, `obj/`, `dist/`, `*.user`, `.vs/`)
  - `LICENSE` (new, MIT)
  - `ShowTaskbar.sln` (new, D5)
  - `src/ShowTaskbar/ShowTaskbar.csproj` (new: `net462`, `UseWPF`, `LangVersion 12`,
    `Version 0.1.0`, `PlayniteSDK 6.19.0` with `ExcludeAssets="runtime"`, copies
    `extension.yaml` (and `icon.png` if present) to output; D1)
  - `src/ShowTaskbar/extension.yaml` (new: `Id: ShowTaskbar_<guid>`, `Name: Show Taskbar`,
    `Author`, `Version: 0.1.0`, `Module: ShowTaskbar.dll`, `Type: GenericPlugin`; D4)
  - `src/ShowTaskbar/AddonIdentity.cs` (new, plain class, no Playnite types)
  - `src/ShowTaskbar/ShowTaskbarPlugin.cs` (new)
  - `tests/ShowTaskbar.Tests/ShowTaskbar.Tests.csproj` (new: `net462`, NUnit 3,
    NUnit3TestAdapter, Microsoft.NET.Test.Sdk; references the plugin project; links
    `src/ShowTaskbar/extension.yaml` into its output; D3)
  - `tests/ShowTaskbar.Tests/ManifestReader.cs`, `ManifestTests.cs` (new; D7)
- **Shape:**

  ```csharp
  namespace ShowTaskbar
  {
      // Plain class so tests can read the identity without loading Playnite.SDK.dll.
      public static class AddonIdentity
      {
          public const string PluginGuid = "<generated once, permanent>";
          public const string ManifestId = "ShowTaskbar_" + PluginGuid;
      }

      public class ShowTaskbarPlugin : GenericPlugin
      {
          private static readonly ILogger _logger = LogManager.GetLogger();
          public override Guid Id { get; }                // = new Guid(AddonIdentity.PluginGuid)
          public ShowTaskbarPlugin(IPlayniteAPI api);     // : base(api); sets nothing else
          public override void OnApplicationStarted(OnApplicationStartedEventArgs args);
              // one Info line with the assembly version; try/catch, never throws
      }
  }

  namespace ShowTaskbar.Tests
  {
      // Plain line parser for top-level "Key: value" lines; no YAML library.
      internal static class ManifestReader
      {
          public static IReadOnlyDictionary<string, string> ReadTopLevel(string path);
      }

      [TestFixture] public class ManifestTests
      {
          [Test] public void Version_matches_assembly_version();
          [Test] public void Id_matches_plugin_guid();
          [Test] public void Module_and_type_are_correct();   // ShowTaskbar.dll, GenericPlugin
      }
  }
  ```

- **Test checkpoint:**
  - Automated: `dotnet build` then `dotnet test` from Git Bash at the repo root; all three
    `ManifestTests` pass. Write them first and see them fail (for example, with the manifest
    version deliberately wrong). This is also the NUnit-on-net462 proof (D3). If NUnit
    can't be made to run, switch to MSTest and record it.
  - Automated: `src/ShowTaskbar/bin/Debug/net462/` holds no `Playnite.SDK.dll`.
  - Manual: add `src/ShowTaskbar/bin/Debug/net462` under Playnite → Settings → For developers
    → External extensions, then restart Playnite. `extensions.log` has one start-up line with
    `0.1.0`, there is no error for the add-on, and no menu, sidebar item, settings page or
    notification appears.

## Phase 2: Package, install, uninstall

- **Goal:** `scripts/pack.sh` produces a valid `.pext` that installs, disables and
  uninstalls cleanly through Playnite's own UI, and the project docs list the real commands.
- **Touches:**
  - `scripts/pack.sh` (new; D2)
  - `src/ShowTaskbar/ShowTaskbar.csproj` (existing: Release emits no `.pdb` or other extras)
  - `CLAUDE.md` (existing: Project sentence, Stack / Install / Test / Lint / Run lines)
  - `docs/TDD.md` (existing: correct anything phases 1–2 proved different, such as the
    `.pext` name or Release output)
- **Shape:**
  ```bash
  # scripts/pack.sh — no arguments
  # env: PLAYNITE_DIR (default: $LOCALAPPDATA/Playnite)
  # 1. fail clearly if $PLAYNITE_DIR/Toolbox.exe is missing
  # 2. dotnet build -c Release
  # 3. Toolbox.exe pack src/ShowTaskbar/bin/Release/net462 dist/
  # 4. list the .pext contents; fail if it holds Playnite.SDK.dll, Playnite*.dll or *.sln
  # exit 0 and print the .pext path on success
  ```
- **Test checkpoint:**
  - Automated: `dotnet test` still passes. `scripts/pack.sh` exits 0 and its listing shows
    exactly `extension.yaml`, `ShowTaskbar.dll` (and `icon.png` if present). The file name
    is whatever Toolbox produces, recorded in the plan (expected
    `ShowTaskbar_<guid>_0_1_0.pext`).
  - Manual (remove the External extensions entry first):
    1. Open the `.pext` in Playnite and restart. "Show Taskbar" is installed and enabled
       under Add-ons → Installed → Generic; `extensions.log` has one start-up line.
    2. Disable it and restart: no start-up line; Playnite behaves as before.
    3. Uninstall it and restart: `Extensions\ShowTaskbar_<guid>` is gone, and no
       `ExtensionsData\<guid>` folder was ever created (FR-6, Q5).

## Order rationale

Phase 1 proves the risky parts of the toolchain first (SDK-style net462 build, NUnit under
`dotnet test`, Playnite loading an SDK 6.19.0 plugin) on the fast dev loop. Phase 2 adds only
packaging, which depends on a build that already loads. The CLAUDE.md commands are written
last, once they have been run for real.
