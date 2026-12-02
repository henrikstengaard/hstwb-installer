using System.Collections.ObjectModel;
using HstWbInstaller.Core;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Tui.Views;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui;

/// <summary>
/// Main window with a menu of pages on the left and the selected page on the right.
/// </summary>
public class MainWindow : Window
{
    private static readonly string AdministratorName = OperatingSystem.IsWindows() ? "Administrator" : "root";

    private readonly PageView[] _pages;
    private bool _isRestarting;

    public MainWindow(DataLibrary dataLibrary)
    {
        Title = Elevation.IsAdministrator ? $"{AppInfo.Name} ({AdministratorName})" : AppInfo.Name;

        // ask before the window is closed, except when restarting
        IsRunningChanging += (_, e) => e.Cancel = !e.NewValue && !_isRestarting && !ConfirmQuit();

        var menu = new FrameView
        {
            Title = "Menu",

            // a frame is a tab group by default, which Tab does not leave
            TabStop = TabBehavior.TabStop,
            Width = 20,
            Height = Dim.Fill()
        };

        var menuList = new ListView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };

        PageView[] shortcuts =
        [
            new DataView(dataLibrary),
            new ConfigurationView(),
            new RunView(),
            new InstallView(),
            new GuideMeView()
        ];
        var startView = new StartView(shortcuts, page =>
        {
            menuList.SetFocus();
            menuList.SelectedItem = Array.IndexOf(_pages!, page);
        });
        _pages = [startView, .. shortcuts, new AboutView()];

        menuList.SetSource(new ObservableCollection<string>(_pages.Select(page => page.Title)));
        menuList.ValueChanged += (_, e) => ShowPage(e.NewValue);
        menu.Add(menuList);

        if (!Elevation.IsAdministrator)
        {
            menuList.Height = Dim.Fill(1);

            // short text without decorations to fit the width of the menu
            var restartButton = new Button
            {
                Text = OperatingSystem.IsWindows() ? "Restart as admin" : "Restart as root",
                Y = Pos.AnchorEnd(1),
                NoDecorations = true,
                NoPadding = true,
                ShadowStyle = null
            };
            restartButton.Accepting += (_, e) =>
            {
                e.Handled = true;
                RestartAsAdministrator();
            };
            menu.Add(restartButton);
        }

        var content = new View
        {
            X = Pos.Right(menu),
            CanFocus = true,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        content.Add(_pages);

        Add(menu, content);

        menuList.SelectedItem = 0;
        ShowPage(0);
    }

    /// <summary>
    /// True, if the window is closed to run the application again with sudo in the terminal.
    /// </summary>
    public bool IsSudoRequested { get; private set; }

    /// <summary>
    /// Show why the application could not be restarted as administrator.
    /// </summary>
    public void ShowRestartError(string message)
    {
        IsSudoRequested = false;
        _isRestarting = false;
        MessageBox.ErrorQuery(App!, "Error", $"Failed to restart as {AdministratorName}:\n{message}", "_OK");
    }

    // last button is the default
    private bool ConfirmQuit() =>
        MessageBox.Query(App!, "Quit", $"Do you want to quit {AppInfo.Name}?", "_Cancel", "_Quit") == 1;

    private void RestartAsAdministrator()
    {
        var question = OperatingSystem.IsWindows()
            ? $"Restart {AppInfo.Name} as administrator?\nIt opens in a new window."
            : $"Restart {AppInfo.Name} as root with sudo?";

        // last button is the default
        if (MessageBox.Query(App!, AdministratorName, question, "_Cancel", "_Restart") != 1)
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            // sudo asks for the password in the terminal, so it runs after the window is closed. See Program.cs
            IsSudoRequested = true;
            _isRestarting = true;
            App!.RequestStop(this);
            return;
        }

        try
        {
            if (Elevation.StartWithUac())
            {
                _isRestarting = true;
                App!.RequestStop(this);
            }
        }
        catch (IOException e)
        {
            ShowRestartError(e.Message);
        }
    }

    private void ShowPage(int? index)
    {
        if (index is null || index < 0 || index >= _pages.Length)
        {
            return;
        }

        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].Visible = i == index;
        }
    }
}
