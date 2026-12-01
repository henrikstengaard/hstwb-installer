# HstWB Installer Core

`HstWbInstaller.Core` is a class library with the logic that the [GUI](../HstWbInstaller.Gui/README.md) and the [TUI](../HstWbInstaller.Tui/README.md) share.

Core must not depend on any user interface framework. Write the logic so that either front end can call it, for example by returning results and reporting progress through events or `IProgress<T>` instead of writing to the console or showing dialogs.

## Planned responsibilities

- Load and save configuration and settings
- Detect Amiga OS and Kickstart rom files
- Handle packages and user packages
- Prepare images
- Configure and run the WinUAE and FS-UAE emulators

## Build

```
dotnet build
```
