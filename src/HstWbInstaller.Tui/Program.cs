using HstWbInstaller.Core;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using Terminal.Gui.App;

namespace HstWbInstaller.Tui;

internal static class Program
{
    public static void Main(string[] args)
    {
        using var mainWindow = new MainWindow(new DataLibrary(), new ConfigurationEditor());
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
