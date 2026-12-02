using Avalonia.Controls;

namespace HstWbInstaller.Gui.Views;

public partial class MainWindow : Window
{
    private bool _isQuitConfirmed;
    private bool _isQuitDialogOpen;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Close the window without asking to quit.
    /// </summary>
    public void CloseWithoutConfirm()
    {
        _isQuitConfirmed = true;
        Close();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        // don't hold up the operating system, when it shuts down
        if (e.Cancel || _isQuitConfirmed || e.CloseReason == WindowCloseReason.OSShutdown)
        {
            return;
        }

        // closing can't wait for the dialog, so it's cancelled and the window is closed again when confirmed
        e.Cancel = true;
        if (_isQuitDialogOpen)
        {
            return;
        }

        _isQuitDialogOpen = true;
        var isConfirmed = await new QuitDialog().ShowDialog<bool>(this);
        _isQuitDialogOpen = false;

        if (isConfirmed)
        {
            CloseWithoutConfirm();
        }
    }
}
