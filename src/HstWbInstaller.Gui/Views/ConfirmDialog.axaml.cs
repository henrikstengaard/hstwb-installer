using Avalonia.Controls;

namespace HstWbInstaller.Gui.Views;

/// <summary>
/// Dialog asking a question. The result is the index of the clicked button, or null if it's closed.
/// The first button is the default and the last cancels.
/// </summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog()
    {
        InitializeComponent();
    }

    public ConfirmDialog(string title, string message, IReadOnlyList<string> buttons) : this()
    {
        Title = title;
        MessageText.Text = message;

        for (var i = 0; i < buttons.Count; i++)
        {
            var index = i;
            var button = new Button
            {
                Content = buttons[i],
                IsDefault = i == 0,
                IsCancel = i == buttons.Count - 1
            };
            button.Classes.Set("accent", i == 0);
            button.Click += (_, _) => Close(index);
            ButtonsPanel.Children.Add(button);
        }

        Opened += (_, _) => ButtonsPanel.Children[0].Focus();
    }
}
