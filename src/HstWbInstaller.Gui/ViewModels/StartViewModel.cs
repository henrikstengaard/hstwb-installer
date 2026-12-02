using System.Reactive;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Start page with a shortcut to each of the other main views.
/// </summary>
public class StartViewModel(IReadOnlyList<NavItemViewModel> shortcuts, Action<string> navigateTo) : ViewModelBase
{
    public IReadOnlyList<NavItemViewModel> Shortcuts { get; } = shortcuts;

    public ReactiveCommand<string, Unit> NavigateToCommand { get; } = ReactiveCommand.Create(navigateTo);
}
