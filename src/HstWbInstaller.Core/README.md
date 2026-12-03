# HstWB Installer Core

`HstWbInstaller.Core` is a class library with the logic that the [GUI](../HstWbInstaller.Gui/README.md) and the [TUI](../HstWbInstaller.Tui/README.md) share.

See [docs/architecture.md](../../docs/architecture.md) for the rules on what belongs in Core.

## Responsibilities

- Application name, version and links
- Detect administrator privileges and restart as administrator
- Load and save settings
- Scan directories and iso files for data sets with Amiga OS and rom files. See [docs/data-sets.md](../../docs/data-sets.md).
- Load, edit and save Amiga configurations. See [docs/configurations.md](../../docs/configurations.md).
- Convert configurations to WinUAE and FS-UAE configurations. See [docs/emulators.md](../../docs/emulators.md).

## Planned responsibilities

- Handle packages and user packages
- Prepare images
- Find and run the WinUAE and FS-UAE emulators

## Build

```
dotnet build
```
