# HstWB Installer Core

`HstWbInstaller.Core` is a class library with the logic that the [GUI](../HstWbInstaller.Gui/README.md) and the [TUI](../HstWbInstaller.Tui/README.md) share.

See [docs/architecture.md](../../docs/architecture.md) for the rules on what belongs in Core.

## Responsibilities

- Application name, version and links
- Detect administrator privileges and restart as administrator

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
