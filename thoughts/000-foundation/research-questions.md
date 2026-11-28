---
slug: 000-foundation
stage: questions
status: approved
updated: 2026-11-28
---

# Research questions

<!-- Neutral, fact-finding questions only. Must not reveal what we're building. -->

## Playnite extension platform (10.65)

1. What kinds of extensions does Playnite 10.65 support (e.g. generic plugins, library and
   metadata plugins, script extensions, themes), and what can each kind do and not do?
2. How is the Playnite SDK distributed, which SDK version matches Playnite 10.65, and which
   .NET runtime / target framework and language versions must an extension use?
3. What is the structure of an extension package (`.pext`) and its manifest
   (`extension.yaml` or equivalent): required fields, ID format and uniqueness rules,
   versioning, and how the package is produced (e.g. Playnite's Toolbox)?
4. How are extensions installed, enabled, disabled and uninstalled in Playnite 10.65? Which
   of these need a restart, and what files or folders remain on disk after uninstalling?
5. What lifecycle events and APIs does the SDK expose to a generic extension (start-up,
   shutdown, application/window events, logging), and where does extension log output go?
6. Can an extension get at Playnite's own main application window (WPF window object or
   native window handle) and observe its state, and are there examples of published
   extensions doing so?
7. What is the usual development loop for Playnite extensions: can one be loaded from a
   development folder without packaging, and how is it debugged?

## Build and test tooling

8. Can a Playnite extension be built, packaged and unit-tested entirely from the command line
   on Windows (`dotnet` CLI / MSBuild without the Visual Studio IDE)? What SDKs or targeting
   packs are needed, and what are the known pitfalls?
9. Which unit-test frameworks and runners work with the target framework found in Q2 from the
   command line, and how do existing open-source Playnite extensions structure their tests
   (if at all)?
10. How do established open-source Playnite extensions lay out their repositories (solution
    and project structure, build scripts, packaging scripts, licences)?

## Distribution

11. What are the requirements and process for listing an extension in Playnite's add-on
    browser (manifest repository, required metadata, review, update mechanism), and does
    the ID chosen at first install affect later listing or updates?

## Windows 11 taskbar

12. How does the Windows 11 taskbar's "Automatically hide the taskbar" mode decide when to
    show and hide itself, and which properties or messages of the foreground window
    influence that decision?
13. What known causes are there for an auto-hidden Windows 11 taskbar not appearing when the
    cursor reaches the screen edge while a particular application's maximized window is in
    front? Include any documented cases involving WPF applications or custom window chrome.
14. What documented Win32 / shell APIs exist for interacting with the taskbar and app bars
    (e.g. `SHAppBarMessage`, `ITaskbarList2`), and what does each do and require?
15. How can a program find out whether the taskbar's auto-hide setting is on (per monitor,
    where that applies), and how can it be told when the setting changes? Does this work the
    same on Windows 11?
16. Can a program make an auto-hidden taskbar slide into view, or hide again, without changing
    the auto-hide setting? List every method reported, documented or undocumented. For each,
    say what it needs (window handles, messages, privileges, COM interfaces), what it does on
    Windows 11, and any side effects or limits reported (focus changes, z-order, multiple
    monitors, the taskbar staying visible).
