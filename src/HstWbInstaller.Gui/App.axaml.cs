using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Gui.ViewModels;
using HstWbInstaller.Gui.Views;

namespace HstWbInstaller.Gui;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow();
            mainWindow.DataContext = new MainWindowViewModel(new DataLibrary(), mainWindow.PickDirectoriesAsync,
                mainWindow.CloseWithoutConfirm);
            desktop.MainWindow = mainWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
