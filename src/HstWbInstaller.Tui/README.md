# HstWB Installer TUI

`HstWbInstaller.Tui` is the terminal interface for HstWB Installer. It is built with [Terminal.Gui](https://github.com/gui-cs/Terminal.Gui) v2, so the installer can be used in a terminal, for example over SSH or on systems without a desktop.

The project is a blank Terminal.Gui application with an empty main window, ready for features to be added. Put shared logic in [Core](../HstWbInstaller.Core/README.md) and keep this project for views and presentation code.

## Structure

| File | Description |
|------|-------------|
| `Program.cs` | Entry point. Creates and runs the Terminal.Gui application. |
| `MainWindow.cs` | Main window. |

## Run

```
dotnet run
```

Press `Esc` to quit. The built executable is named `HstWbInstaller.Tui`.
