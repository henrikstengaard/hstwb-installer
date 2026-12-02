using Terminal.Gui.Text;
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
        Description = description;
        Width = Dim.Fill();
        Height = Dim.Fill();

        // a frame is a tab group by default, which Tab does not leave
        TabStop = TabBehavior.TabStop;

        DescriptionView = CreateTextView(description);
        Add(DescriptionView);
    }

    public string Description { get; }

    /// <summary>
    /// View with the description. Place page content below it.
    /// </summary>
    protected View DescriptionView { get; }

    /// <summary>
    /// Create a view with word-wrapped text, which is as high as the text.
    /// </summary>
    protected static View CreateTextView(string text, int indent = 0)
    {
        var textView = new View
        {
            Text = text,
            X = indent,
            Width = Dim.Fill()
        };
        textView.TextFormatter.WordWrap = true;

        // Dim.Auto keeps the old height when the terminal gets narrower, so count the wrapped lines in each layout
        textView.Height = Dim.Func(_ => CountLines(text, (textView.SuperView?.Viewport.Width ?? 0) - indent));
        return textView;
    }

    private static int CountLines(string text, int width) =>
        width <= 0
            ? 1
            : text.Split('\n').Sum(line => Math.Max(1, TextFormatter.WordWrapText(line, width).Count));
}
