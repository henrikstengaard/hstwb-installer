---
name: port-powershell-feature
description: Port a feature from the PowerShell version of HstWB Installer (setup.ps1, run.ps1, modules/*.psm1 in the repository root) to the C# rewrite in src. Use when asked to port, convert, reimplement or move existing installer behavior (settings, Amiga OS or Kickstart detection, packages, user packages, images, emulator config, install or self install) into HstWbInstaller.Core and wire it into the GUI and TUI.
---

# Port a PowerShell feature to Core

The PowerShell version in the repository root is the reference. The C# rewrite in `src` replaces it. Follow these steps for every feature you port.

For file formats, detection rules and emulator config details, load the `amiga-installer-reference` skill.

## 1. Find the PowerShell code

Search for the behavior in:

| File | What is there |
|------|---------------|
| `modules/config.psm1` | Ini settings, default and upgraded settings, emulator detection, assigns, reading images, packages and user packages. |
| `modules/data.psm1` | Amiga OS and Kickstart detection, set validation, zip helpers, package sorting and dependencies, install log. |
| `modules/packages.psm1`, `modules/version.psm1` | Package helpers and version info. |
| `setup.ps1` | Console menus. Each `Configure*`, `Select*` and `Change*` function is one menu screen. |
| `run.ps1` | `RunInstall`, `RunBuildSelfInstall`, `RunBuildPackageInstallation`, `RunBuildUserPackageInstallation`, and the `Build*ScriptLines` and `Build*ConfigText` functions that generate AmigaDOS scripts and emulator config. |

Read the whole function and every function it calls before writing C#. Make a note of:

- Which `$hstwb` fields it reads and writes (`$hstwb.Settings.*`, `$hstwb.Paths.*`, `$hstwb.Packages`, `$hstwb.AmigaOsEntries`, `$hstwb.KickstartEntries`, `$hstwb.Assigns`, ...).
- Its side effects: files written, directories created, processes started.
- What is UI and what is logic. Dialogs, `Write-Host`, `Read-Host`, menus and colored output are UI. Everything else is logic.

## 2. Design the Core API

- Replace the `$hstwb` hashtable with small typed models. Use `record` types for data read from files (CSV rows, `hstwb-image.json`, `hstwb-package.json`) and classes for state that changes.
- Pass the inputs a function needs as parameters. Don't create one big shared state object like `$hstwb`.
- Put each area in its own folder and namespace in `HstWbInstaller.Core`, for example `HstWbInstaller.Core.Kickstart` or `HstWbInstaller.Core.Packages`.
- Return results. Report progress with `IProgress<T>` or events. Use `async` and `CancellationToken` for file scanning, extracting and running the emulator.
- Report problems with return values or exceptions. Never write to the console or show dialogs.
- Strings like `'Yes'`/`'No'` and `'True'`/`'False'` become `bool`. Installer modes and similar values become `enum`s.

## 3. Replace PowerShell and Windows habits

| PowerShell | C# |
|------------|----|
| `Join-Path`, `"$dir\file"` | `Path.Combine` |
| `$env:LOCALAPPDATA\HstWB Installer` | `Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)` combined with `HstWB Installer` |
| `${Env:ProgramFiles}\WinUAE\winuae64.exe` | Probe per OS. WinUAE is Windows only. FS-UAE also runs on macOS and Linux. |
| `Get-ChildItem -Recurse` | `Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)` |
| `MD5CryptoServiceProvider` | `MD5.HashData` / `MD5.HashDataAsync`, then `Convert.ToHexStringLower` |
| `ConvertFrom-Json` | `System.Text.Json` with `JsonSerializerOptions { PropertyNameCaseInsensitive = true }` |
| `Import-Csv -Delimiter ';'` | A small `;` CSV reader in Core |
| `System.IO.Compression.ZipFile` | Same API (`ZipFile`, `ZipArchive`) |
| `Write-Host` / `Read-Host` / WinForms dialogs | Not in Core. The GUI and TUI handle them. |
| String compare with `-eq` (case insensitive) | `StringComparison.OrdinalIgnoreCase` |

Paths inside emulator configs: FS-UAE needs `/`. WinUAE accepts the host path as is.

## 4. Port behavior, not bugs

The PowerShell code has some known bugs. Port what it was meant to do, and add a test for it:

- `FindMatchingFileNames` in `data.psm1` uses `$amigaOsEntry` instead of `$kickstartEntry`, so Kickstart name matching never works.
- `FindMatchingAmigaOsEntriesByAdfVolumeName` checks the `DOS` magic with `-and`, so the check skips almost nothing. It should skip files that don't start with `D`, `O`, `S`.
- `ReadPackages` checks `$packages[$package.Id]` but stores packages under `$package.Name.ToLower()`, so the "keep the newest version" rule never works.
- `DefaultSettings` sets `Kickstart.KickstartRomDir`, but detection reads `Kickstart.KickstartDir`. `UpgradeSettings` renames it later.

If you find another bug, tell the user about it. Don't quietly copy it or quietly fix it.

## 5. Settings compatibility

Old users have `hstwb-installer-settings.ini` and `hstwb-installer-assigns.ini` in `%LOCALAPPDATA%\HstWB Installer`. Ask the user whether the rewrite has to read these files before you design a new settings format. If it does, port `ReadIniText` and `UpgradeSettings` so old keys (`Workbench.*`, `Winuae.WinuaePath`, `KickstartRomPath`/`KickstartRomDir`/`KickstartRomSet`, comma-separated `InstallPackages`) are upgraded.

## 6. Tests

- Put tests in `src/HstWbInstaller.Core.Tests`. If the project doesn't exist yet, create it with xUnit, reference Core, add it with `dotnet sln HstWbInstaller.sln add`, and add it to the project tables in `src/README.md`, `docs/architecture.md` and `AGENTS.md`.
- Never use real Amiga OS or Kickstart files in tests. They are licensed. Build fake files in the test: an 901120 byte adf with `DOS` and a volume name at `0x6E1B0`, or a rom that starts with `AMIROMTYPE1` plus a made-up key. Compute the expected MD5 in the test and use that, not real hashes.
- Use a temporary directory for file system tests and delete it afterwards.
- Cover the bugs listed in step 4 with tests that show the intended behavior.

## 7. Wire into the GUI and TUI

Only after Core works and is tested:

- GUI (`HstWbInstaller.Gui`, Avalonia): add views and view models that call Core. Follow `docs/gui.md`. Compiled bindings are on, so set `x:DataType` on views.
- TUI (`HstWbInstaller.Tui`, Terminal.Gui v2): add the same feature as Terminal.Gui views calling the same Core API. Follow `docs/tui.md`.
- Keep both front ends in step. If only one is done, say so.

## 8. Finish

- `dotnet build HstWbInstaller.sln` and `dotnet test HstWbInstaller.sln` from `src` both pass.
- Document how the feature is implemented in `docs`: add a document for the feature or update an existing one, and list new documents in `docs/README.md` and `AGENTS.md`.
- Update the `README.md` of each project you changed if what it does or how to run it changed. Move the item from "Planned responsibilities" in `src/HstWbInstaller.Core/README.md` when it's done.
- Tell the user which PowerShell functions are now ported and which are left.
