using Terminal.Gui.App;

namespace HstWbInstaller.Tui;

internal static class Program
{
    public static void Main(string[] args)
    {
        using IApplication app = Application.Create().Init();
        app.Run<MainWindow>();
    }
}
