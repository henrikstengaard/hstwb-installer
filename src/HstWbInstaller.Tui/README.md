# HstWB Installer TUI

`HstWbInstaller.Tui` is the terminal interface for HstWB Installer. It is built with [Terminal.Gui](https://github.com/gui-cs/Terminal.Gui) v2, so the installer can be used in a terminal, for example over SSH or on systems without a desktop.

The main window has a menu with the main views: Data, Configuration, Run, Install and Guide me.

See [docs/tui.md](../../docs/tui.md) for structure and implementation details.

## Run

```
dotnet run
```

Use the arrow keys or the mouse to select a view in the menu. Press `Esc` to quit. The built executable is named `HstWbInstaller.Tui`.
