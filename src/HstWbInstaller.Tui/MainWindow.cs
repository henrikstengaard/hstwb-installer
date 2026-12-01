using System.Collections.ObjectModel;
using HstWbInstaller.Tui.Views;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui;

/// <summary>
/// Main window with a menu of pages on the left and the selected page on the right.
/// </summary>
public class MainWindow : Window
{
    private readonly PageView[] _pages =
    [
        new DataView(),
        new ConfigurationView(),
        new RunView(),
        new InstallView(),
        new GuideMeView()
    ];

    public MainWindow()
    {
        Title = "HstWB Installer (Esc to quit)";

        var menu = new FrameView
        {
            Title = "Menu",
            Width = 20,
            Height = Dim.Fill()
        };

        var menuList = new ListView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        menuList.SetSource(new ObservableCollection<string>(_pages.Select(page => page.Title)));
        menuList.ValueChanged += (_, e) => ShowPage(e.NewValue);
        menu.Add(menuList);

        var content = new View
        {
            X = Pos.Right(menu),
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        content.Add(_pages);

        Add(menu, content);

        menuList.SelectedItem = 0;
        ShowPage(0);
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
