# TUI

`src/HstWbInstaller.Tui` is built with Terminal.Gui v2 (2.6.0).

## Structure

| Path | Description |
|------|-------------|
| `Program.cs` | Entry point. Creates and runs the Terminal.Gui application with `MainWindow`. Runs the application again with `sudo` when requested. |
| `MainWindow.cs` | Main window with the menu on the left and the content area on the right. |
| `Views/PageView.cs` | Base class for main views. A `FrameView` with the title in the border and a word-wrapped description. Place page content below `DescriptionView`. |
| `Views/StartView.cs` | Start page with a button and a description for each shortcut. |
| `Views/*View.cs` | Main views. |

## Navigation

- `MainWindow` creates all page views once and adds them to the content area.
- The "Menu" `FrameView` is 20 columns wide and holds a `ListView` with the page titles.
- When the `ListView` selection changes (`ValueChanged`), `ShowPage` makes the selected page visible and hides the others.
- Start is selected on start. Its buttons select the page in the menu. `Tab` moves between the menu and the page. `Esc` quits.
- `MainWindow` handles `IsRunningChanging` to ask before it quits. `Enter` quits and `Esc` cancels. It doesn't ask when restarting as administrator.
- The content area has `CanFocus` set. Without it, buttons and links on the pages can't get focus.
- The start page fits an 80x24 terminal exactly, so its buttons have no shadow.

Terminal.Gui has no icons, so the menu shows text only.

## Restart as administrator

The bottom of the menu has a "Restart as admin" button, or "Restart as root" on macOS and Linux. It is hidden when the application already runs as administrator or root, and the window title then says so. The button works as in Hst Commander:

- It asks first, with Restart and Cancel.
- On Windows it shows the UAC prompt and quits when the new instance is started. The TUI stays open if the user declines.
- On macOS and Linux `MainWindow` sets `IsSudoRequested` and stops. `Program.cs` then disposes the Terminal.Gui application to release the terminal, and calls `Elevation.RunWithSudo`. If `sudo` fails, the same `MainWindow` is run again in a new Terminal.Gui application and shows the error. The pages keep their state.

See [architecture.md](architecture.md#restart-as-administrator).

## Add a main view

1. Add `Views/<Name>View.cs` deriving from `PageView` with a title and a description.
2. Add it to `shortcuts` in `MainWindow`. This adds it to the menu and the start page. Check that the start page still fits the terminal.
3. Add the view to the GUI as well. See [gui.md](gui.md).

## Terminal.Gui API

The Terminal.Gui v2 API changes between versions. Check it in `~/.nuget/packages/terminal.gui/<version>/lib/net10.0/Terminal.Gui.xml` before using it.
