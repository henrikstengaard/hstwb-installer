# Architecture

## Projects

| Project | Type | Description |
|---------|------|-------------|
| `HstWbInstaller.Core` | Class library | Logic shared by the GUI and TUI. |
| `HstWbInstaller.Gui` | WinExe | Desktop GUI built with Avalonia UI 12 and the Fluent theme. See [gui.md](gui.md). |
| `HstWbInstaller.Tui` | Exe | Terminal UI built with Terminal.Gui v2. See [tui.md](tui.md). |
| `HstWbInstaller.Core.Tests` | Tests | xUnit tests of Core. |

```
HstWbInstaller.Gui ──┐
                     ├──> HstWbInstaller.Core
HstWbInstaller.Tui ──┘
```

Only the projects in `src/HstWbInstaller.sln` are part of the build.

## What goes where

- Core must not reference any UI framework. It returns results and reports progress with events or `IProgress<T>`. It doesn't write to the console or show dialogs.
- Anything that works the same in the GUI and TUI belongs in Core: configuration and settings, Amiga OS and Kickstart rom detection, packages, user packages, images and emulator setup.
- The GUI and TUI only contain views and presentation code. Texts shown to the user, such as view titles and descriptions, are presentation and live in each UI project.
- The code must run on Windows, macOS and Linux. Use `Path.Combine` and similar APIs. Don't assume Windows paths, drive letters or the registry.

## Main views

The GUI and TUI have the same main views:

| View | Description |
|------|-------------|
| Start | Shortcuts to the views below, except About. Shown when the application starts. |
| Data | Set up Amiga OS and rom sources. |
| Configuration | Edit Amiga configurations for running in an emulator or installing packages. |
| Run | Run a configuration in an Amiga emulator. |
| Install | Install Amiga OS or packages to a configuration. |
| Guide me | Guide the user through setup of Amiga OS and packages with a series of questions. |
| About | Version, description and links. |

Data scans directories, and iso files in them, for Amiga OS and rom files, see [data-sets.md](data-sets.md). Configuration edits Amiga configurations, see [configurations.md](configurations.md). Run finds the installed emulators and runs configurations in them, see [emulators.md](emulators.md). Configuration also creates, partitions and formats disk images, see [disks.md](disks.md). Install installs Amiga OS to a disk image with scripts, see [install-scripts.md](install-scripts.md). Guide me only shows a title and a short description for now.

## Application info

`AppInfo` in Core has the application name, version and links to GitHub releases and issues. The version comes from `src/Directory.Build.props`.

## Settings

`SettingsStore` in Core loads and saves `AppSettings` as json. There is one store for the application. Use `Current` to read the settings and `Update` to change some of them, so the others are kept. `AppPaths` has the paths of the settings, data sets, install scripts, configurations, copied roms, downloaded file systems and the files written for emulators. See [data-sets.md](data-sets.md#settings).

## Restart as administrator

`Elevation` in Core detects administrator privileges and starts the application again with them and the same arguments.

| Operating system | GUI | TUI |
|------------------|-----|-----|
| Windows | `runas` verb, which shows the UAC prompt. | Same as the GUI. The TUI opens in a new console window. |
| macOS | `osascript` with `do shell script ... with administrator privileges`. | `sudo` in the same terminal. |
| Linux | `pkexec`. It clears the environment, so `DISPLAY`, `XAUTHORITY` (or `~/.Xauthority`) and `DOTNET_ROOT` are passed on. | `sudo` in the same terminal. |

- The GUI calls `StartAsAdministratorAsync`. The TUI calls `StartWithUac` on Windows. Both return `true` when the new instance is started and `false` when the user declines. The caller exits the current instance when they return `true`.
- The TUI calls `RunWithSudo` on macOS and Linux. It first runs `sudo -v` to ask for the password, then runs the application with `sudo` and waits until it exits. `DOTNET_ROOT` is passed on.
- All of them throw `IOException` when they fail.

In the GUI on macOS and Linux the application is started in the background by a shell that exits right after. The exit code then tells if administrator privileges were granted.

## Shared build settings

`src/Directory.Build.props` holds settings that every project uses: `net10.0`, nullable reference types, implicit usings, latest C# version, authors, product and version. Don't repeat these in project files.

Use file-scoped namespaces that match the project name and folder, for example `namespace HstWbInstaller.Gui.Views;`.

## Icon

The application icon is `src/icon/hstwb-installer.ico`. The GUI and TUI use it as the application icon. See [`src/icon/README.md`](../src/icon/README.md) for how to rebuild the icons.
