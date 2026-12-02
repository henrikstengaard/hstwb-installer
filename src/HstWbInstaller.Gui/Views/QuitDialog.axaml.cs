using Avalonia.Controls;
using Avalonia.Interactivity;

namespace HstWbInstaller.Gui.Views;

/// <summary>
/// Dialog asking to quit the application. The result is true, when the user wants to quit.
/// </summary>
public partial class QuitDialog : Window
{
    public QuitDialog()
    {
        InitializeComponent();
        Opened += (_, _) => QuitButton.Focus();
    }

    private void OnQuitClick(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);
}
