namespace HstWbInstaller.Core;

/// <summary>
/// Application name, version and links.
/// </summary>
public static class AppInfo
{
    public const string Name = "HstWB Installer";
    public const string ReleasesUrl = "https://github.com/henrikstengaard/hstwb-installer/releases";
    public const string IssuesUrl = "https://github.com/henrikstengaard/hstwb-installer/issues";

    public static string Version { get; } = typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? string.Empty;
}
