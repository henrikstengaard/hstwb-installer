using Avalonia.Controls;
using HstWbInstaller.Gui.ViewModels;

namespace HstWbInstaller.Gui.Views;

/// <summary>
/// Dialog with the settings of a disk in the configuration. It can also partition and format an image.
/// </summary>
public partial class DiskSettingsDialog : Window
{
    public DiskSettingsDialog()
    {
        InitializeComponent();
    }

    public DiskSettingsDialog(DiskSettingsViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.Dialogs = new WindowDialogs(this);
        viewModel.CloseRequested += Close;
        Opened += (_, _) => DeviceNameBox.Focus();
    }
}
