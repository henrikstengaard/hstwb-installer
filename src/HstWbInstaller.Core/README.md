# HstWB Installer Core

`HstWbInstaller.Core` is a class library with the logic that the [GUI](../HstWbInstaller.Gui/README.md) and the [TUI](../HstWbInstaller.Tui/README.md) share.

See [docs/architecture.md](../../docs/architecture.md) for the rules on what belongs in Core.

## Responsibilities

- Application name, version and links
- Detect administrator privileges and restart as administrator
- Load and save settings
- Scan directories and iso files for data sets with Amiga OS and rom files. See [docs/data-sets.md](../../docs/data-sets.md).
- Load, edit and save Amiga configurations. See [docs/configurations.md](../../docs/configurations.md).
- Find WinUAE and FS-UAE, and run configurations in them. See [docs/emulators.md](../../docs/emulators.md).
- Install Amiga OS to disk images with install scripts. See [docs/install-scripts.md](../../docs/install-scripts.md).
- Create, partition and format disk images for emulators and PiStorm. See [docs/disks.md](../../docs/disks.md).

## Planned responsibilities

- Handle packages and user packages
- Prepare images

## Build

```
dotnet build
```
