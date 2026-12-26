# GUI

`src/HstWbInstaller.Gui` is built with Avalonia UI 12 and the Fluent theme. The navigation and styles follow the Avalonia app in Hst Imager.

## Packages

| Package | Use |
|---------|-----|
| `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter` | Avalonia UI. |
| `ReactiveUI.Avalonia.Reactive` | View models (`ReactiveObject`, `ReactiveCommand`). |
| `Optris.Icons.Avalonia`, `Optris.Icons.Avalonia.FontAwesome` | FontAwesome icons with the `ia:Icon` control. |

`Program.cs` registers the FontAwesome icon provider and calls `UseReactiveUI`.

## Structure

| Path | Description |
|------|-------------|
| `Program.cs` | Entry point. Registers the icon provider and ReactiveUI, and starts the application. |
| `App.axaml` / `App.axaml.cs` | Fluent theme, light and dark color brushes, the `PageLayout` and `SettingCard` control themes and styles. Creates the main window with `MainWindowViewModel` and gives it the dialogs and an action to close the window without asking. |
| `Controls/PageLayout.cs` | Page layout with a title, a description, scrollable content and an optional action bar. |
| `Controls/SettingCard.cs` | Card with an icon and a title above a setting. |
| `Controls/OptionComboBox.cs` | Combo box for options that change. |
| `Controls/StatusIcon.cs` | Icon with the color of a status: valid, warning, error or none. |
| `Controls/DiskPartitionBar.cs` | Bar with the parts of a partition table, each as wide as its share. |
| `ViewModels/ViewModelBase.cs` | Base class for view models. |
| `ViewModels/IDialogs.cs` | Dialogs for the view models: select directories or a file, save a file, ask a question, create or partition a disk, and change the settings of a disk. `WindowDialogs` implements it for a window, and `MainWindow` uses it. |
| `ViewModels/NavItemViewModel.cs` | Sidebar item with page key, title, icon, description and active state. |
| `ViewModels/MainWindowViewModel.cs` | Navigation items, page view models, the current page, the sidebar state and restart as administrator. |
| `ViewModels/*ViewModel.cs` | View model for each main view. |
| `ViewModels/DataSetViewModel.cs`, `ViewModels/DataSetFileViewModel.cs` | Data set on the data page, and a file in its details. |
| `ViewModels/ConfigurationChoiceViewModel.cs`, `ViewModels/ConfigurationRomViewModel.cs`, `ViewModels/ConfigurationFileViewModel.cs`, `ViewModels/FloppyViewModel.cs`, `ViewModels/DiskViewModel.cs`, `ViewModels/CdRomViewModel.cs` | Settings on the configuration page. |
| `ViewModels/DiskFormatViewModel.cs` | How to partition and format a disk, in the dialog that creates or partitions it. |
| `ViewModels/DiskSettingsViewModel.cs` | Settings of a disk in the configuration, in the dialog that changes them. |
| `Views/MainWindow.axaml` | Main window with the sidebar and the content area. |
| `Views/ConfirmDialog.axaml` | Dialog asking a question, with a button for each answer. |
| `Views/DiskFormatDialog.axaml` | Dialog that creates a disk image, or partitions and formats one. |
| `Views/DiskSettingsDialog.axaml` | Dialog with the settings of a disk. |
| `Views/WindowDialogs.cs` | The dialogs of `IDialogs`, owned by a window. |
| `Views/*View.axaml` | Main views. |

## Navigation

- `MainWindowViewModel.NavItems` lists the items at the top of the sidebar and `FooterNavItems` the items at the bottom. Each item has a page key, a title and a FontAwesome icon name.
- `StartViewModel` gets the same items as `NavItems`, except Start, and shows them as shortcuts with title, icon and description.
- The page view models are created once in `MainWindowViewModel` and kept in a dictionary by page key. A view keeps its state when the user navigates away and back.
- `NavigateToCommand` takes a page key, sets `CurrentPage` and marks the matching item active.
- `MainWindow.axaml` shows `CurrentPage` in a `ContentControl`. A `DataTemplate` per view model type picks the view.
- `ToggleSidebarCommand` switches the sidebar between 240 pixels with labels and 62 pixels with icons only.

| View | Page key | Icon |
|------|----------|------|
| Start | `Start` | `fa-home` |
| Data | `Data` | `fa-file` |
| Configuration | `Configuration` | `fa-tools` |
| Run | `Run` | `fa-play` |
| Install | `Install` | `fa-download` |
| Guide me | `GuideMe` | `fa-life-ring` |
| About | `About` | `fa-question` |

FontAwesome Free has no lighthouse icon, so Guide me uses `fa-life-ring`.

## Restart as administrator

The sidebar shows "Restart as administrator" above About when the application doesn't run as administrator. `RestartAsAdministratorCommand` first asks what to do with unsaved changes in the configuration. It then calls `Elevation.StartAsAdministratorAsync` in Core and exits when the new instance is started. Nothing happens if the user declines. If it fails, `RestartError` is shown above the page. See [architecture.md](architecture.md#restart-as-administrator).

When running as administrator, the item is hidden and the window title ends with "(Administrator)".

## Quit

`MainWindow.OnClosing` cancels closing and calls `MainWindowViewModel.ConfirmQuitAsync`, which asks to quit. With unsaved changes it shows the configuration page and asks to save or discard them instead. The window is closed again when the user confirms. It doesn't ask when the operating system shuts down or when restarting as administrator, which uses `CloseWithoutConfirm`.

## Pages

Each main view is a `UserControl` with a `PageLayout` as its root. Set `Title` and `Description`. Put the content inside `PageLayout`. Put buttons in `PageLayout.Actions` to show them in the action bar at the bottom.

## Data page

`DataViewModel` shows the directories and data sets from `DataLibrary` in Core. See [data-sets.md](data-sets.md).

- It scans the first time the page is shown, when directories are added or removed, and with the Scan button. `MainWindowViewModel.NavigateTo` calls `OnShown`.
- A new scan cancels the current one. The sets from the last complete scan are kept when a scan is cancelled.
- `IDialogs.PickDirectoriesAsync` shows the folder picker.
- The view models of the data sets are created again after each scan. Expanded sets are kept by id.
- `DataSetViewModel.Files` is empty when the set is collapsed, so controls are only created for files that are shown.

## Configuration page

`ConfigurationViewModel` shows the configuration that is open in `ConfigurationEditor` in Core. See [configurations.md](configurations.md).

- The list at the top has the saved configurations. Selecting one opens it. `OnShown` reads the list again, and shows what is saved from the Run page.
- With unsaved changes, opening another configuration, New and Duplicate ask to save or discard them first.
- The view models of the settings have no state of their own. After each change, `RefreshSettings` updates all of them, as one setting can change others.
- Use `OptionComboBox` for options that change, and not a two-way binding of the selection in a `ComboBox`. The combo box changes its selection when the items are replaced, and the binding can then skip the next change by the user. It also scrolls the page with the mouse wheel instead of changing the option.

A rom is a combo box with the roms from the last scan that fit, and a button to select another file. See [configurations.md](configurations.md#roms). The page starts a scan when it's shown, if there hasn't been one.

The `fa-gear` button of a disk opens `DiskSettingsDialog`:

- It has the device name, bootable and boot priority, and the volume name of a directory. The automatic device name is shown while the text box is empty.
- `DiskSettingsViewModel` changes a copy of the disk. The configuration is only changed when the user clicks OK, which is disabled while a name isn't valid.
- "Partition and format…" of an image opens `DiskFormatDialog` on top of it. It's disabled, when the disk is read only.
- Directories have their settings as text in the Disks card, and images have their partitions.

The Disks card can also create disk images, and partition and format them. See [disks.md](disks.md).

- "Create image…" opens `DiskFormatDialog`. When the image is created, it's added to the open configuration as an unsaved change.
- "Partition and format…" in the settings of an image opens the same dialog for it.
- `DiskFormatDialog` has the type, the size in GB and the file system (`PFS3`, `PDS3`, `SFS0` and `DOS3` to `DOS7`, each with a short label), the partitions the disk gets, and what prevents it. PFS3, PDS3 and SFS0 have a "Download from Aminet" check box. Without it, and for FFS, a file with the file system can be selected.
- The dialog has its own `WindowDialogs`, so the file dialogs and questions are owned by it. Create asks where to save the image, and Partition and format asks first.
- The dialog shows the log and the status while it works. The settings and the start button are disabled meanwhile. Cancel and closing the dialog stop it, and the dialog stays open until the disk is closed.
- When it's done, the dialog stays open with the log and the status, so the user can read them. The settings and the start button stay disabled, and Cancel becomes Close. `ConfigurationViewModel` checks `DiskFormatViewModel.CreatedPath` when the dialog is closed.
- Below each image is a bar for each of its partition tables, like Hst Imager shows them. See [disks.md](disks.md#partition-overview). `DiskViewModel.LoadOverviewAsync` reads them on another thread, and `Tables` has them. `OverviewText` says why there are none, for example "Not partitioned." or why the image can't be read. `RefreshSettings` reads them again after each change, and they are only shown again if the image has changed. They are also read again when the dialog is closed.
- `DiskPartitionBar` shows one table. A table inside a partition is another `DiskPartitionBar` in the same column of the grid, below the partition, so they stay aligned. The column is at least as wide as all parts in it. Each part is a `Border` with the name, and the size if it's a partition or unallocated. Its width is its percent of the table, at least 52 pixels, so a small partition can still be seen and `FAT32` fits in it. The tooltip has the partition number, name, file system and size.

Each type of setting is a `SettingCard` with an icon:

| Setting | Icon |
|---------|------|
| Model | `fa-computer` |
| Kickstart rom | `fa-power-off` |
| CPU | `fa-microchip` |
| FPU | `fa-calculator` |
| JIT | `fa-bolt` |
| CPU speed | `fa-gauge-high` |
| RAM | `fa-memory` |
| Accelerator | `fa-rocket` |
| Graphics card | `fa-display` |
| Floppies | `fa-floppy-disk` |
| Disks | `fa-hard-drive` |
| CD-ROMs | `fa-compact-disc` |

## Run page

`RunViewModel` shows the configuration and emulator that are selected in `ConfigurationRunner` in Core. See [emulators.md](emulators.md#run).

- `OnShown` finds the emulators and the saved configurations again.
- The status in the action bar tells if the emulator is running or has exited. Run is disabled until it exits.

| Setting | Icon |
|---------|------|
| Configuration | `fa-computer` |
| Emulator | `fa-gamepad` |

## Install page

`InstallViewModel` shows the script, options, configuration and disk that are selected in `Installer` in Core. See [install-scripts.md](install-scripts.md#install).

- `OnShown` reads the scripts, the saved configurations and the disk again. It also scans for data sets, if it isn't done.
- What prevents installing and the warnings are shown below the settings. Install is disabled until there is nothing that prevents it.
- The settings are disabled and Install is replaced with Cancel while installing. The log is shown at the top until something else is selected or the page is shown again.
- `ConfirmStopAsync` asks to stop the installation when quitting and restarting as administrator. It waits until the disk is closed.

| Setting | Icon |
|---------|------|
| Log | `fa-list-ul` |
| Install | `fa-download` |
| Configuration | `fa-computer` |
| Disk | `fa-hard-drive` |

## Styles and colors

`App.axaml` defines brushes for the `Dark` and `Light` theme variants. The theme follows the operating system. Use the `App*Brush` resources with `DynamicResource` instead of hard-coded colors. Add a new brush to both variants.

A selector matches the style key of a control. Use `:is(TextBlock).body` to also match `SelectableTextBlock`.

| Style class | Use |
|-------------|-----|
| `Border.sidebar`, `Border.sidebar.collapsed` | Sidebar width. |
| `Button.nav-item`, `Button.nav-item.active` | Sidebar items. |
| `Border.nav-indicator` | Bar next to the active item. |
| `TextBlock.nav-label` | Sidebar item label. |
| `TextBlock.page-title`, `TextBlock.page-description` | Page header. |
| `TextBlock.body` | Wrapped body text. |
| `TextBlock.detail` | Small, wrapped text for details. |
| `TextBlock.section-title` | Title of a section on a page. |
| `TextBlock.status` | Status in the action bar, on one line. |
| `HyperlinkButton.link` | Link in text. |
| `Button.shortcut` | Shortcut on the start page. |
| `Button.icon` | Button with only an icon. |
| `Button.data-set`, `Border.data-set-file` | Data set to expand or collapse, and a file in its details. |
| `Border.card` | Background of an item in a list. |
| `Icon.status`, with `valid`, `warning` or `error` | Set by `StatusIcon`. |
| `Border.disk-part`, with `table`, `partition` or `unallocated` | Part of a partition table, set by `DiskPartitionBar`. The colors are the `AppDiskPartitionTable*`, `AppDiskPartition*` and `AppDiskUnallocated*` brushes: blue, green and grey like Hst Imager. |
| `Border.warning` | Warning or error message. |
| `Border.action-bar` | Action bar at the bottom of a page. |

## Add a main view

1. Add `ViewModels/<Name>ViewModel.cs` deriving from `ViewModelBase`.
2. Add `Views/<Name>View.axaml` and `.axaml.cs` with a `PageLayout`.
3. Add the view model to the pages dictionary and a `NavItemViewModel` with a description to `shortcuts` in `MainWindowViewModel`. This adds it to the sidebar and the start page. Use `FooterNavItems` for the bottom of the sidebar.
4. Add a `DataTemplate` for the view model in `MainWindow.axaml`.
5. Add the view to the TUI as well. See [tui.md](tui.md).

## Bindings and icon

Compiled bindings are on by default (`AvaloniaUseCompiledBindingsByDefault`). Set `x:DataType` on every view and data template.

The window icon is linked into the project as `avares://HstWbInstaller.Gui/Assets/hstwb-installer.ico` from `src/icon/hstwb-installer.ico`. The image on the About page is linked as `Assets/hstwb-installer.png` from `src/icon/hstwb-installer-256x256.png`.
