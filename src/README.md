# HstWB Installer source

This directory has the source code for the new version of HstWB Installer. It is written in C# on .NET 10 and replaces the PowerShell scripts in the repository root.

## Projects

| Directory | Project | Description |
|-----------|---------|-------------|
| [HstWbInstaller.Core](HstWbInstaller.Core/README.md) | `HstWbInstaller.Core` | Class library with logic shared by the GUI and TUI. |
| [HstWbInstaller.Gui](HstWbInstaller.Gui/README.md) | `HstWbInstaller.Gui` | Desktop graphical user interface built with [Avalonia UI](https://avaloniaui.net/). |
| [HstWbInstaller.Tui](HstWbInstaller.Tui/README.md) | `HstWbInstaller.Tui` | Terminal user interface built with [Terminal.Gui](https://github.com/gui-cs/Terminal.Gui). |

The GUI and TUI only present things to the user. Anything that works the same in both (configuration, packages, user packages, images, emulator setup and so on) belongs in Core.

```
HstWbInstaller.Gui ──┐
                     ├──> HstWbInstaller.Core
HstWbInstaller.Tui ──┘
```

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Build

From the `src` directory:

```
dotnet build HstWbInstaller.sln
```

## Run

```
dotnet run --project HstWbInstaller.Gui
dotnet run --project HstWbInstaller.Tui
```

## Shared settings

`Directory.Build.props` holds settings that every project uses: target framework, nullable reference types, implicit usings, version and product information.

## Icon

The application icon, with its sources and the scripts that build it, is in [icon](icon/README.md). The GUI and TUI use `icon/hstwb-installer.ico`.
