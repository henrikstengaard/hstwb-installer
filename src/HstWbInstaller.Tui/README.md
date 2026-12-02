# HstWB Installer TUI

`HstWbInstaller.Tui` is the terminal interface for HstWB Installer. It is built with [Terminal.Gui](https://github.com/gui-cs/Terminal.Gui) v2, so the installer can be used in a terminal, for example over SSH or on systems without a desktop.

The main window has a menu with the main views: Start, Data, Configuration, Run, Install, Guide me and About. Start has shortcuts to the other views. Data scans directories for Amiga OS and Kickstart rom files. The menu also has a button to restart as administrator, or as root on macOS and Linux.

See [docs/tui.md](../../docs/tui.md) for structure and implementation details.

## Run

```
dotnet run
```

Use the arrow keys or the mouse to select a view in the menu. Use `Tab` to move between the menu and the view. Use `Enter` or `Space` to expand and collapse data sets. Press `Esc` to quit and `Enter` to confirm. The built executable is named `HstWbInstaller.Tui`.
