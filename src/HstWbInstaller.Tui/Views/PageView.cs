using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Page shown in the content area of the main window, with the page title in the border and a short description.
/// </summary>
public abstract class PageView : FrameView
{
    protected PageView(string title, string description)
    {
        Title = title;
        Width = Dim.Fill();
        Height = Dim.Fill();

        var descriptionView = new View
        {
            Text = description,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        descriptionView.TextFormatter.WordWrap = true;

        Add(descriptionView);
    }
}
