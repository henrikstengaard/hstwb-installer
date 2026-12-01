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
| `App.axaml` / `App.axaml.cs` | Fluent theme, light and dark color brushes, the `PageLayout` control theme and styles. Creates the main window with `MainWindowViewModel`. |
| `Controls/PageLayout.cs` | Page layout with a title, a description, scrollable content and an optional action bar. |
| `ViewModels/ViewModelBase.cs` | Base class for view models. |
| `ViewModels/NavItemViewModel.cs` | Sidebar item with page key, title, icon and active state. |
| `ViewModels/MainWindowViewModel.cs` | Navigation items, page view models, the current page and the sidebar state. |
| `ViewModels/*ViewModel.cs` | View model for each main view. |
| `Views/MainWindow.axaml` | Main window with the sidebar and the content area. |
| `Views/*View.axaml` | Main views. |

## Navigation

- `MainWindowViewModel.NavItems` lists the sidebar items. Each item has a page key, a title and a FontAwesome icon name.
- The page view models are created once in `MainWindowViewModel` and kept in a dictionary by page key. A view keeps its state when the user navigates away and back.
- `NavigateToCommand` takes a page key, sets `CurrentPage` and marks the matching item active.
- `MainWindow.axaml` shows `CurrentPage` in a `ContentControl`. A `DataTemplate` per view model type picks the view.
- `ToggleSidebarCommand` switches the sidebar between 220 pixels with labels and 62 pixels with icons only.

| View | Page key | Icon |
|------|----------|------|
| Data | `Data` | `fa-file` |
| Configuration | `Configuration` | `fa-tools` |
| Run | `Run` | `fa-play` |
| Install | `Install` | `fa-download` |
| Guide me | `GuideMe` | `fa-life-ring` |

FontAwesome Free has no lighthouse icon, so Guide me uses `fa-life-ring`.

## Pages

Each main view is a `UserControl` with a `PageLayout` as its root. Set `Title` and `Description`. Put the content inside `PageLayout`. Put buttons in `PageLayout.Actions` to show them in the action bar at the bottom.

## Styles and colors

`App.axaml` defines brushes for the `Dark` and `Light` theme variants. The theme follows the operating system. Use the `App*Brush` resources with `DynamicResource` instead of hard-coded colors. Add a new brush to both variants.

| Style class | Use |
|-------------|-----|
| `Border.sidebar`, `Border.sidebar.collapsed` | Sidebar width. |
| `Button.nav-item`, `Button.nav-item.active` | Sidebar items. |
| `Border.nav-indicator` | Bar next to the active item. |
| `TextBlock.nav-label` | Sidebar item label. |
| `TextBlock.page-title`, `TextBlock.page-description` | Page header. |
| `Border.action-bar` | Action bar at the bottom of a page. |

## Add a main view

1. Add `ViewModels/<Name>ViewModel.cs` deriving from `ViewModelBase`.
2. Add `Views/<Name>View.axaml` and `.axaml.cs` with a `PageLayout`.
3. Add the view model to the pages dictionary and a `NavItemViewModel` to `NavItems` in `MainWindowViewModel`.
4. Add a `DataTemplate` for the view model in `MainWindow.axaml`.
5. Add the view to the TUI as well. See [tui.md](tui.md).

## Bindings and icon

Compiled bindings are on by default (`AvaloniaUseCompiledBindingsByDefault`). Set `x:DataType` on every view and data template.

The window icon is linked into the project as `avares://HstWbInstaller.Gui/Assets/hstwb-installer.ico` from `src/icon/hstwb-installer.ico`.
