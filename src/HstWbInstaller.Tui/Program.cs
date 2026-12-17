using HstWbInstaller.Core;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Installation;
using HstWbInstaller.Core.Settings;
using Terminal.Gui.App;

namespace HstWbInstaller.Tui;

internal static class Program
{
    public static void Main(string[] args)
    {
        var settingsStore = new SettingsStore(AppPaths.SettingsFile);
        var configurationEditor = new ConfigurationEditor();
        var dataLibrary = new DataLibrary(settingsStore);
        var configurationRunner = new ConfigurationRunner(settingsStore, configurationEditor);
        using var mainWindow = new MainWindow(dataLibrary, configurationEditor, configurationRunner,
            new Installer(settingsStore, configurationEditor, dataLibrary, configurationRunner),
            new DiskCreator(dataLibrary, configurationRunner));
        string? restartError = null;

        while (true)
        {
            // the terminal is released when the application is disposed
            using (IApplication app = Application.Create().Init())
            {
                if (restartError is { } message)
                {
                    app.Invoke(() => mainWindow.ShowRestartError(message));
                }

                app.Run(mainWindow);
            }

            if (OperatingSystem.IsWindows() || !mainWindow.IsSudoRequested)
            {
                return;
            }

            try
            {
                Elevation.RunWithSudo();
                return;
            }
            catch (IOException e)
            {
                // show the window again with the error
                restartError = e.Message;
            }
        }
    }
}
