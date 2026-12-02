# HstWB Installer source

This directory has the source code for the new version of HstWB Installer. It is written in C# on .NET 10 and replaces the PowerShell scripts in the repository root.

## Projects

| Directory | Description |
|-----------|-------------|
| [HstWbInstaller.Core](HstWbInstaller.Core/README.md) | Class library with logic shared by the GUI and TUI. |
| HstWbInstaller.Core.Tests | Tests of Core. |
| [HstWbInstaller.Gui](HstWbInstaller.Gui/README.md) | Desktop graphical user interface built with [Avalonia UI](https://avaloniaui.net/). |
| [HstWbInstaller.Tui](HstWbInstaller.Tui/README.md) | Terminal user interface built with [Terminal.Gui](https://github.com/gui-cs/Terminal.Gui). |
| [icon](icon/README.md) | Application icon with its sources and build scripts. |

Technical documentation is in [docs](../docs/README.md).

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Build

From the `src` directory:

```
dotnet build HstWbInstaller.sln
```

## Test

```
dotnet test HstWbInstaller.sln
```

## Run

```
dotnet run --project HstWbInstaller.Gui
dotnet run --project HstWbInstaller.Tui
```
