# Architecture

## Projects

| Project | Type | Description |
|---------|------|-------------|
| `HstWbInstaller.Core` | Class library | Logic shared by the GUI and TUI. |
| `HstWbInstaller.Gui` | WinExe | Desktop GUI built with Avalonia UI 12 and the Fluent theme. See [gui.md](gui.md). |
| `HstWbInstaller.Tui` | Exe | Terminal UI built with Terminal.Gui v2. See [tui.md](tui.md). |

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

The GUI and TUI have the same five main views:

| View | Description |
|------|-------------|
| Data | Set up Amiga OS and Kickstart rom sources and emulators. |
| Configuration | Edit Amiga configurations for running in an emulator or installing packages. |
| Run | Run a configuration in an Amiga emulator. |
| Install | Install Amiga OS or packages to a configuration. |
| Guide me | Guide the user through setup of Amiga OS and packages with a series of questions. |

The views only show a title and a short description for now. Data is the start view.

## Shared build settings

`src/Directory.Build.props` holds settings that every project uses: `net10.0`, nullable reference types, implicit usings, latest C# version, authors, product and version. Don't repeat these in project files.

Use file-scoped namespaces that match the project name and folder, for example `namespace HstWbInstaller.Gui.Views;`.

## Icon

The application icon is `src/icon/hstwb-installer.ico`. The GUI and TUI use it as the application icon. See [`src/icon/README.md`](../src/icon/README.md) for how to rebuild the icons.
