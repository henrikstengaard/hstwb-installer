namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Reports progress with an action right away. Unlike Progress, it doesn't need a synchronization context.
/// </summary>
internal class InvokeProgress(Action<string> report) : IProgress<string>
{
    public void Report(string value) => report(value);
}
