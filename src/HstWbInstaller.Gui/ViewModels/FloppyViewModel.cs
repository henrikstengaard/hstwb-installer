using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Floppy drive and the disk image in it.
/// </summary>
public class FloppyViewModel(ConfigurationChoiceViewModel drive, ConfigurationFileViewModel file) : ViewModelBase
{
    public ConfigurationChoiceViewModel Drive { get; } = drive;
    public ConfigurationFileViewModel File { get; } = file;

    /// <summary>
    /// False, if the first option is selected, which is no drive.
    /// </summary>
    public bool HasDrive => Drive.Options.SelectedIndex > 0;

    public void Refresh()
    {
        Drive.Refresh();
        File.Refresh();
        this.RaisePropertyChanged(nameof(HasDrive));
    }
}
