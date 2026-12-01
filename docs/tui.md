# TUI

`src/HstWbInstaller.Tui` is built with Terminal.Gui v2 (2.6.0).

## Structure

| Path | Description |
|------|-------------|
| `Program.cs` | Entry point. Creates and runs the Terminal.Gui application with `MainWindow`. |
| `MainWindow.cs` | Main window with the menu on the left and the content area on the right. |
| `Views/PageView.cs` | Base class for main views. A `FrameView` with the title in the border and a word-wrapped description. |
| `Views/*View.cs` | Main views. |

## Navigation

- `MainWindow` creates all page views once and adds them to the content area.
- The "Menu" `FrameView` is 20 columns wide and holds a `ListView` with the page titles.
- When the `ListView` selection changes (`ValueChanged`), `ShowPage` makes the selected page visible and hides the others.
- Data is selected on start. `Esc` quits.

Terminal.Gui has no icons, so the menu shows text only.

## Add a main view

1. Add `Views/<Name>View.cs` deriving from `PageView` with a title and a description.
2. Add it to `_pages` in `MainWindow`. The order of `_pages` is the order of the menu.
3. Add the view to the GUI as well. See [gui.md](gui.md).

## Terminal.Gui API

The Terminal.Gui v2 API changes between versions. Check it in `~/.nuget/packages/terminal.gui/<version>/lib/net10.0/Terminal.Gui.xml` before using it.
