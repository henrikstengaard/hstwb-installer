# TUI

`src/HstWbInstaller.Tui` is built with Terminal.Gui v2 (2.6.0).

## Structure

| Path | Description |
|------|-------------|
| `Program.cs` | Entry point. Creates and runs the Terminal.Gui application with `MainWindow`. Runs the application again with `sudo` when requested. |
| `MainWindow.cs` | Main window with the menu on the left and the content area on the right. |
| `Views/PageView.cs` | Base class for main views. A `FrameView` with the title in the border and a word-wrapped description. Place page content below `DescriptionView`. It also has the dialogs to choose an option or a file. |
| `Views/StartView.cs` | Start page with a button and a description for each shortcut. |
| `Views/DataView.cs` | Data page with directories and a tree of data sets. |
| `Views/ConfigurationView.cs` | Configuration page with buttons and a list of settings. |
| `Views/RunView.cs` | Run page with the configuration and emulator to run. |
| `Views/InstallView.cs` | Install page with what to install and the disk to install it to. |
| `Views/DataTreeNode.cs` | Nodes in the tree with their text and status. |
| `Views/*View.cs` | Main views. |

## Navigation

- `MainWindow` creates all page views once and adds them to the content area.
- The "Menu" `FrameView` is 20 columns wide and holds a `ListView` with the page titles.
- When the `ListView` selection changes (`ValueChanged`), `ShowPage` makes the selected page visible and hides the others.
- Start is selected on start. Its buttons select the page in the menu. `Tab` moves between the menu and the page. `Esc` quits.
- `MainWindow` handles `IsRunningChanging` to ask before it quits. `Enter` quits and `Esc` cancels. It doesn't ask when restarting as administrator. With unsaved changes in the configuration it shows the configuration page and asks to save or discard them instead.
- The content area has `CanFocus` set. Without it, buttons and links on the pages can't get focus.
- The menu and the pages set `TabStop` to `TabBehavior.TabStop`. A `FrameView` is a tab group by default, and `Tab` doesn't leave a tab group.
- The start page fits an 80x24 terminal exactly, so its buttons have no shadow.

Terminal.Gui has no icons, so the menu shows text only.

## Data page

`DataView` shows the directories and data sets from `DataLibrary` in Core. See [data-sets.md](data-sets.md).

- It scans the first time the page is visible, when directories are added or removed, and with the Scan button. The button cancels while scanning.
- The tree has the types, their data sets, the files in each set and the details of each file. Errors are the first node.
- `Enter`, `Space` or a click on a node expands or collapses it. The tree only reacts to clicks on the `+` and `-` symbols by itself, so `DataView` handles clicks.
- `✓`, `!` and `✗` show the status together with a color.
- The tree is built again after each scan and when the filter changes. `DataTreeNode.Key` is used to keep nodes expanded and selected.
- The scan runs in the background. Its progress and result are shown with `App.Invoke`, which runs in the main loop.

## Configuration page

`ConfigurationView` shows the configuration that is open in `ConfigurationEditor` in Core. See [configurations.md](configurations.md).

- The buttons open, create, copy, save and delete configurations. With unsaved changes, opening another one asks to save or discard them first.
- The list has a row for each setting, so it fits an 80x24 terminal. `Enter` edits the selected one in a dialog.
- The dialog of a rom has the roms from the last scan that fit, and then the actions to select another file or remove it.
- Files are shown without their directory. The dialog of a file or disk shows the whole path.
- `Update` creates the rows again after each change, as one setting can change others. The same row stays selected.
- The dialog of a disk has actions to change if it's read only, the device name, if it's bootable and the boot priority. A directory also has the volume name. A name that isn't valid isn't changed.
- "Add disk" can also create a hard disk image, and the dialog of an image that isn't read only can partition and format it. See [disks.md](disks.md).
  - `ShowDiskDialog` has rows for the type, the size in GB and the file system. The file systems are `PFS3`, `PDS3`, `SFS0` and `DOS3` to `DOS7`, each with a short label. PFS3, PDS3 and SFS0 have a Download row, and a File row when it isn't downloaded. FFS always has a File row. Below them are the partitions the disk gets and what prevents it.
  - Below the row of an image is a row for each of its partition tables, titled for example "Disk 1 RDB", so the titles are unique. `FormatBars` draws the parts in brackets, as wide as their share of the table. A partition table always shows its name, and other parts are at least 5 characters, so there is space for a device name, for example `[RDB][DH0 PFS3 1 GB][DH1 PFS3 3 GB      ]`. A part shows its name, file system and size, or less if it doesn't fit. Space that isn't used is filled with `░`. The bar of the Rigid Disk Block in a PiStorm RDB partition is indented, so it's below the partition and as wide as it. The bars fit the width of the list, and are drawn again when it changes. If the image can't be read or isn't partitioned, the row says so. `Enter` on a row opens the dialog of the disk. See [disks.md](disks.md#partition-overview).
  - Create asks where to save the image with `AskSavePath`. The image is added to the open configuration as an unsaved change. Partition and format asks first.
  - The buttons are views in the dialog, and not dialog buttons, so the dialog stays open while it works. The log and the status replace the partitions. Cancel and `Esc` stop it, and the dialog stays open until the disk is closed. When it's done, the dialog stays open with the log and the status. The rows and the start button are then disabled, and Cancel becomes Close.

## Run page

`RunView` shows the configuration and emulator that are selected in `ConfigurationRunner` in Core. See [emulators.md](emulators.md#run).

- The list has a row for the configuration and one for the emulator. `Enter` selects another one in a dialog.
- Warnings are below the Run button. The status at the bottom tells if the emulator is running or has exited.

## Install page

`InstallView` shows the script, options, configuration and disk that are selected in `Installer` in Core. See [install-scripts.md](install-scripts.md#install).

- The list has a row for each setting, and then one for each option of the script. `Enter` selects another value in a dialog.
- What prevents installing and the warnings are below the Install button. The log replaces them while installing, and shows the last lines that fit.
- The button cancels while installing.
- `ConfirmStop` asks to stop the installation when quitting and restarting as administrator. It blocks until the disk is closed.

## Restart as administrator

The bottom of the menu has a "Restart as admin" button, or "Restart as root" on macOS and Linux. It is hidden when the application already runs as administrator or root, and the window title then says so. The button works as in Hst Commander:

- It asks first, with Restart and Cancel. It then asks what to do with unsaved changes in the configuration.
- On Windows it shows the UAC prompt and quits when the new instance is started. The TUI stays open if the user declines.
- On macOS and Linux `MainWindow` sets `IsSudoRequested` and stops. `Program.cs` then disposes the Terminal.Gui application to release the terminal, and calls `Elevation.RunWithSudo`. If `sudo` fails, the same `MainWindow` is run again in a new Terminal.Gui application and shows the error. The pages keep their state.

See [architecture.md](architecture.md#restart-as-administrator).

## Add a main view

1. Add `Views/<Name>View.cs` deriving from `PageView` with a title and a description.
2. Add it to `shortcuts` in `MainWindow`. This adds it to the menu and the start page. Check that the start page still fits the terminal.
3. Add the view to the GUI as well. See [gui.md](gui.md).

## Terminal.Gui API

The Terminal.Gui v2 API changes between versions. Check it in `~/.nuget/packages/terminal.gui/<version>/lib/net10.0/Terminal.Gui.xml` before using it.
