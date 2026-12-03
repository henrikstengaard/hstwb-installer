using System.Reactive;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Cd-rom drive and the image in it.
/// </summary>
public class CdRomViewModel(ConfigurationFileViewModel file, Action remove) : ViewModelBase
{
    public ConfigurationFileViewModel File { get; } = file;

    public string Text => File.Path ?? "Empty drive";

    public ReactiveCommand<Unit, Unit> RemoveCommand { get; } = ReactiveCommand.Create(remove);

    public void Refresh()
    {
        File.Refresh();
        this.RaisePropertyChanged(nameof(Text));
    }
}
