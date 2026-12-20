# AGENTS.md

Guidance for AI coding agents working in this repository.

## Project

HstWB Installer automates installation of Amiga OS, Kickstart roms and packages with additional content onto Amiga hard disk images. It runs the installation inside the WinUAE or FS-UAE emulator, so users don't need to know how to partition, format and install an Amiga system by hand.

The user picks:

- An **image** template, partitioned and formatted, ready for a new installation.
- **Amiga OS** 3.2, 3.1.4, 3.1 (floppy disks or adf files) or 3.9 (cd-rom or iso file). Files are detected by MD5 checksum or adf volume name.
- **Kickstart roms** for WHDLoad. Detected by MD5 checksum, including Cloanto Amiga Forever encrypted roms with a rom key.
- **Packages**: Workbench enhancements (BetterWB, ClassicWB, HstWB) and demo/game launchers (Amiga Games Selector 2, iGame, HstLauncher).
- **User packages**: simple installs that copy files from the host into drawers in the Amiga image, for example EAB WHDLoad packs.
- **Installer mode**: *install* (installs everything, ready to use) or *build self install* (builds an image that installs Amiga OS and Kickstart roms on its first boot).

Amiga OS and Kickstart roms are licensed and are never shipped with the project.

## Focus: `src`

**New work goes in `src`.** It is a rewrite of HstWB Installer in C# on .NET 10 that will replace the PowerShell version in the repository root. Its technical documentation is in `docs`. The other root directories are reference material for the rewrite and will be moved out of the root later. Don't add new features to them.

### Technical documentation: `docs`

`docs` next to `src` has the technical and implementation details of the rewrite. Read the relevant document before changing that part of the code:

| Document | Contents |
|----------|----------|
| `docs/README.md` | Index of the documents. |
| `docs/architecture.md` | Projects, dependencies, what goes where, main views and shared build settings. |
| `docs/gui.md` | GUI structure, navigation, pages, styles and how to add a main view. |
| `docs/tui.md` | TUI structure, navigation and how to add a main view. |
| `docs/data-sets.md` | Data sets with Amiga OS and rom files: json format, scan, match and settings. |
| `docs/configurations.md` | Amiga configurations: json format, rules for what hardware fits together, and files. |
| `docs/emulators.md` | Find and run WinUAE and FS-UAE, and convert configurations to them: options, disks and what isn't supported. |
| `docs/install-scripts.md` | Install scripts in JavaScript: files, functions, how to write them and convert AmigaDOS scripts, and install to a disk image. |
| `docs/disks.md` | Create, partition and format disk images: RDB and PiStorm types, Amiga partitions, file systems and sizes. |

Maintain `docs` in the same change as the code:

- Update the documents when you change structure, navigation, views, packages, styles or how something is implemented.
- Add a new document for a new area, for example settings or Amiga OS detection, and add it to `docs/README.md` and the table above.
- Keep technical details in `docs`. READMEs in `src` only say what a project is and how to build and run it, and link to `docs`.

### Projects

| Project | Type | Description |
|---------|------|-------------|
| `HstWbInstaller.Core` | Class library | Logic shared by the GUI and TUI. |
| `HstWbInstaller.Gui` | WinExe | Desktop GUI built with Avalonia UI 12 and the Fluent theme. |
| `HstWbInstaller.Tui` | Exe | Terminal UI built with Terminal.Gui v2. |
| `HstWbInstaller.Core.Tests` | Tests | xUnit tests of Core. |

```
HstWbInstaller.Gui ──┐
                     ├──> HstWbInstaller.Core
HstWbInstaller.Tui ──┘
```

The projects are at an early stage. Core has application info, restart as administrator, settings, data sets with Amiga OS and rom files, Amiga configurations, runs them in WinUAE and FS-UAE, installs Amiga OS 3.1 with JavaScript install scripts, and creates, partitions and formats disk images (RDB, PiStorm MBR and PiStorm GPT). The GUI and TUI have navigation between the main views (Start, Data, Configuration, Run, Install, Guide me and About). Start has shortcuts to the other views. Data scans directories for data sets. Configuration edits Amiga configurations, creates, partitions and formats disk images, and shows their partitions. Run runs configurations in an installed emulator. Install installs Amiga OS 3.1 to a disk image. Guide me only shows a title and a short description for now.

Only the projects in `HstWbInstaller.sln` are part of the build. Other `HstWbInstaller.*` directories in `src` (for example `HstWbInstaller.Imager.*`, `HstWbInstaller.ConsoleApp`) only hold leftover `bin`/`obj` output from removed projects and are not tracked by git. Ignore them.

### Architecture rules

- Core must not reference any UI framework. Return results, and report progress with events or `IProgress<T>`. Don't write to the console or show dialogs from Core.
- Anything that works the same in the GUI and TUI belongs in Core: configuration and settings, Amiga OS and Kickstart rom detection, packages, user packages, images, emulator setup.
- The GUI and TUI only contain views and presentation code.
- The code must run on Windows, macOS and Linux. Use `Path.Combine` and similar APIs, and don't assume Windows paths, drive letters or the registry.

### Build and run

Requires the .NET 10 SDK. From `src`:

```
dotnet build HstWbInstaller.sln
dotnet test HstWbInstaller.sln
dotnet run --project HstWbInstaller.Gui
dotnet run --project HstWbInstaller.Tui
```

Tests of Core are in `HstWbInstaller.Core.Tests` and use xUnit. Never use real Amiga OS or Kickstart files in tests.

### Conventions

- `src/Directory.Build.props` sets shared settings for every project: `net10.0`, nullable reference types, implicit usings, latest C# version, authors, product and version (`2.0.0`). Don't repeat these in project files.
- Use file-scoped namespaces that match the project name and folder, for example `namespace HstWbInstaller.Core;` or `namespace HstWbInstaller.Gui.Views;`.
- The GUI uses compiled bindings by default (`AvaloniaUseCompiledBindingsByDefault`).
- The application icon is `src/icon/hstwb-installer.ico`. The GUI links it as `avares://HstWbInstaller.Gui/Assets/hstwb-installer.ico`. See `src/icon/README.md` for how to rebuild the icons.
- Each project has a short `README.md` about what it is and how to run it. Update it when that changes. Technical details go in `docs`.
- Documentation uses short, plain sentences.

## Skills

Project skills in `.claude/skills` hold detailed, task-specific guidance. Agents that don't load skills can read them as plain Markdown:

- `port-powershell-feature/SKILL.md`: steps for porting a feature from the PowerShell version to Core, the GUI and the TUI, including known PowerShell bugs not to copy.
- `amiga-installer-reference/SKILL.md`: Amiga file formats and detection rules (adf, Kickstart roms and `rom.key`, CSV entries, images, packages, user packages), settings files, the install flow and emulator config.

## Reference: the PowerShell version in the root

The current release is Windows only, written in PowerShell, and lives in the repository root. Use it to see how a feature works today when porting it to `src`. These directories will be moved later, so don't hard-code paths to them from `src`.

| Path | Contents |
|------|----------|
| `setup.ps1` | Console menu to configure image, Amiga OS, Kickstart roms, packages, user packages, emulator and installer mode. Settings are saved as ini files. |
| `run.ps1` | Runs the installer: prepares the image, writes emulator config and starts the emulator. |
| `launcher.ps1`, `install.ps1` | Launcher menu and installer bootstrap. |
| `modules/config.psm1` | Ini settings, default and upgraded settings, emulator detection (WinUAE, FS-UAE), assigns, reading images and packages. |
| `modules/data.psm1` | Amiga OS and Kickstart rom detection by MD5 and adf volume name, encrypted rom decryption, best matching set, zip helpers, package dependency sorting (topological sort). |
| `modules/dialog.psm1`, `modules/packages.psm1`, `modules/version.psm1` | Console dialogs, package helpers and version info. |
| `data/amiga-os-entries.csv`, `data/kickstart-entries.csv` | Known Amiga OS and Kickstart rom files with MD5 hashes, sets, models and versions (`;` separated). |
| `data/hstwb-packages.json`, `data/hstwb-repositories.json` | Package releases and the GitHub repositories they are built from. |
| `amiga/` | AmigaDOS scripts and 68000 binaries that run inside the emulator for install, self install, package and user package installation. |
| `images/` | Image templates: zipped hdf files with RDB partitions (PFS3 or DOS7), from 2 GB to 128 GB. |
| `packages/`, `user-packages/` | Bundled packages (zip) and user packages. |
| `winuae/`, `fs-uae/`, `emulators/` | Emulator config templates for WinUAE, FS-UAE, Amiberry and UAE4ARM. |
| `launcher/`, `support/` | Files for Amibian, Raspberry Pi, RetroPie and self install support. |
| `scripts/`, `tools/` | Helper scripts (hdf, rdb, md5, rom decryption) and release build scripts. |
| `wix/` | WiX installer for the Windows release. |
| `hstwb_installer.ico` | Copy of `src/icon/hstwb-installer.ico` used by the PowerShell version. |

The installation itself is written in AmigaDOS scripts in `amiga/` and runs inside the emulator. The C# rewrite replaces the host side: configuration, detection, image preparation and running the emulator.

## Git

- `master` is the main branch. `develop` is merged into it.
- Never commit directly to `master`. Commit changes to a branch, and create a pull request when the branch is ready to merge.
- `.github/workflows/prerelease.yml` is from the old .NET 5 / Electron.NET imager and does not build the projects in `src`.
