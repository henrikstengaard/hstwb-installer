using Avalonia.Controls;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Gui.ViewModels;

namespace HstWbInstaller.Gui.Views;

public partial class MainWindow : Window, IDialogs
{
    private bool _isQuitConfirmed;
    private bool _isQuitDialogOpen;
    private readonly WindowDialogs _dialogs;

    public MainWindow()
    {
        InitializeComponent();
        _dialogs = new WindowDialogs(this);
    }

    /// <summary>
    /// Close the window without asking to quit.
    /// </summary>
    public void CloseWithoutConfirm()
    {
        _isQuitConfirmed = true;
        Close();
    }

    public Task<IReadOnlyList<string>> PickDirectoriesAsync() => _dialogs.PickDirectoriesAsync();

    public Task<string?> PickFileAsync(ConfigurationFileType fileType) => _dialogs.PickFileAsync(fileType);

    public Task<string?> SaveFileAsync(string title, ConfigurationFileType fileType, string suggestedName) =>
        _dialogs.SaveFileAsync(title, fileType, suggestedName);

    public Task<int?> AskAsync(string title, string message, params IReadOnlyList<string> buttons) =>
        _dialogs.AskAsync(title, message, buttons);

    public Task ShowDiskFormatAsync(DiskFormatViewModel viewModel) => _dialogs.ShowDiskFormatAsync(viewModel);

    public Task ShowDiskSettingsAsync(DiskSettingsViewModel viewModel) => _dialogs.ShowDiskSettingsAsync(viewModel);

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        // don't hold up the operating system, when it shuts down
        if (e.Cancel || _isQuitConfirmed || e.CloseReason == WindowCloseReason.OSShutdown ||
            DataContext is not MainWindowViewModel viewModel)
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
        var isConfirmed = await viewModel.ConfirmQuitAsync();
        _isQuitDialogOpen = false;

        if (isConfirmed)
        {
            CloseWithoutConfirm();
        }
    }
}
