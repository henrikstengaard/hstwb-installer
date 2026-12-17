using Avalonia.Controls;
using HstWbInstaller.Gui.ViewModels;

namespace HstWbInstaller.Gui.Views;

/// <summary>
/// Dialog that creates a disk image, or partitions and formats one. It stays open when it's done, so the log can be read.
/// </summary>
public partial class DiskFormatDialog : Window
{
    private readonly DiskFormatViewModel? _viewModel;

    public DiskFormatDialog()
    {
        InitializeComponent();
    }

    public DiskFormatDialog(DiskFormatViewModel viewModel) : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.Dialogs = new WindowDialogs(this);
        viewModel.CloseRequested += Close;
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        // the disk is written until it's stopped, so it's stopped first and the dialog stays open until then
        if (_viewModel is { IsBusy: true } && e.CloseReason != WindowCloseReason.OSShutdown)
        {
            e.Cancel = true;
            _viewModel.Cancel();
        }
    }
}
