using HstWbInstaller.Core;

namespace HstWbInstaller.Gui.ViewModels;

public class AboutViewModel : ViewModelBase
{
    public string VersionText => $"{AppInfo.Name} v{AppInfo.Version}";
    public Uri ReleasesUri { get; } = new(AppInfo.ReleasesUrl);
    public Uri IssuesUri { get; } = new(AppInfo.IssuesUrl);
}
