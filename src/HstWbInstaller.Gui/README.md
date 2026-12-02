# HstWB Installer GUI

`HstWbInstaller.Gui` is the graphical desktop interface for HstWB Installer. It is built with [Avalonia UI](https://avaloniaui.net/) 12, so it runs on Windows, macOS and Linux.

The main window has a sidebar with the main views: Start, Data, Configuration, Run, Install, Guide me and About. Start has shortcuts to the other views. Data scans directories for Amiga OS and Kickstart rom files. The sidebar also has an item to restart as administrator. The sidebar can be collapsed to show icons only.

See [docs/gui.md](../../docs/gui.md) for structure and implementation details.

## Run

```
dotnet run
```

The built executable is named `HstWbInstaller.Gui`.
