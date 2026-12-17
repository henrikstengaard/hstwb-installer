using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HstWbInstaller.Core;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Installation;
using HstWbInstaller.Core.Settings;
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
            var settingsStore = new SettingsStore(AppPaths.SettingsFile);
            var configurationEditor = new ConfigurationEditor();
            var dataLibrary = new DataLibrary(settingsStore);
            var configurationRunner = new ConfigurationRunner(settingsStore, configurationEditor);
            var installer = new Installer(settingsStore, configurationEditor, dataLibrary, configurationRunner);
            var diskCreator = new DiskCreator(dataLibrary, configurationRunner);
            mainWindow.DataContext = new MainWindowViewModel(dataLibrary, configurationEditor, configurationRunner,
                installer, diskCreator, mainWindow, mainWindow.CloseWithoutConfirm);
            desktop.MainWindow = mainWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
