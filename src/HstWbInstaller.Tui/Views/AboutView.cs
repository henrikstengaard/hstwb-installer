using HstWbInstaller.Core;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

public class AboutView : PageView
{
    public AboutView() : base(
        "About",
        $"{AppInfo.Name} v{AppInfo.Version}\n\n" +
        "HstWB Installer automates installation of Amiga OS, Kickstart roms and packages with additional content onto Amiga hard disk images. The installation runs inside an Amiga emulator.\n\n" +
        "Amiga OS and Kickstart roms are licensed and not included. They can be bought from Cloanto Amiga Forever, Hyperion Entertainment and Amiga stores.\n\n" +
        "HstWB Installer is created and maintained by Henrik Nørfjand Stengaard.")
    {
        var releasesLabel = new Label
        {
            Text = "Download the latest version from:",
            Y = Pos.Bottom(DescriptionView) + 1
        };
        var releasesLink = new Link
        {
            Text = AppInfo.ReleasesUrl.Replace("https://", string.Empty),
            Url = AppInfo.ReleasesUrl,
            Y = Pos.Bottom(releasesLabel)
        };
        var issuesLabel = new Label
        {
            Text = "Report issues at:",
            Y = Pos.Bottom(releasesLink) + 1
        };
        var issuesLink = new Link
        {
            Text = AppInfo.IssuesUrl.Replace("https://", string.Empty),
            Url = AppInfo.IssuesUrl,
            Y = Pos.Bottom(issuesLabel)
        };

        Add(releasesLabel, releasesLink, issuesLabel, issuesLink);
    }
}
