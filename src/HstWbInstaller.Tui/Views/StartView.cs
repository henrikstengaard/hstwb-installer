using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Start page with a shortcut to each of the other main views.
/// </summary>
public class StartView : PageView
{
    public StartView(IEnumerable<PageView> shortcuts, Action<PageView> navigateTo)
        : base("Start", "Select what you want to do.")
    {
        var previous = DescriptionView;
        foreach (var page in shortcuts)
        {
            var button = new Button
            {
                Text = page.Title,
                ShadowStyle = null,
                Y = Pos.Bottom(previous) + 1
            };
            button.Accepting += (_, e) =>
            {
                e.Handled = true;
                navigateTo(page);
            };

            var description = CreateTextView(page.Description, indent: 2);
            description.Y = Pos.Bottom(button);

            Add(button, description);
            previous = description;
        }
    }
}
