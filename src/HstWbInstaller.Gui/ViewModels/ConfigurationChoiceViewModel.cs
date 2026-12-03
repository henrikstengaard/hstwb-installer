using System.Reactive;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Setting with a list of options to choose from.
/// </summary>
public class ConfigurationChoiceViewModel(
    ConfigurationChoice choice,
    Func<AmigaConfiguration?> getConfiguration,
    Action<int> select) : ViewModelBase
{
    public string Title => choice.Title;

    public OptionList Options { get; private set; } = OptionList.Empty;

    public bool CanChange => Options.Options.Count > 1;

    public ReactiveCommand<int, Unit> SelectCommand { get; } = ReactiveCommand.Create(select);

    /// <summary>
    /// Update the options and the selected one from the configuration.
    /// </summary>
    public void Refresh()
    {
        if (getConfiguration() is { } configuration)
        {
            Options = new OptionList(choice.GetOptions(configuration), choice.GetSelectedIndex(configuration));
            this.RaisePropertyChanged(nameof(Options));
            this.RaisePropertyChanged(nameof(CanChange));
        }
    }
}
