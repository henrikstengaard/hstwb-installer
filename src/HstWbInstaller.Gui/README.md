# HstWB Installer GUI

`HstWbInstaller.Gui` is the graphical desktop interface for HstWB Installer. It is built with [Avalonia UI](https://avaloniaui.net/) 12 and the Fluent theme, so it runs on Windows, macOS and Linux.

The project is a blank Avalonia application with an empty main window, ready for features to be added. Put shared logic in [Core](../HstWbInstaller.Core/README.md) and keep this project for views and presentation code.

## Structure

| File | Description |
|------|-------------|
| `Program.cs` | Entry point. Configures and starts the Avalonia application. |
| `App.axaml` / `App.axaml.cs` | Application with theme and styles. Creates the main window. |
| `MainWindow.axaml` / `MainWindow.axaml.cs` | Main window. |

Compiled bindings are on by default (`AvaloniaUseCompiledBindingsByDefault`).

The application and window icon is [`../icon/hstwb-installer.ico`](../icon/README.md). It's linked into the project as `avares://HstWbInstaller.Gui/Assets/hstwb-installer.ico`.

## Run

```
dotnet run
```

The built executable is named `HstWbInstaller.Gui`.
