using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Navigation item in the sidebar, which shows a page when clicked.
/// The description is shown in the shortcuts on the start page.
/// </summary>
public class NavItemViewModel(string page, string title, string icon, string description = "") : ReactiveObject
{
    private bool _isActive;

    public string Page { get; } = page;
    public string Title { get; } = title;
    public string Icon { get; } = icon;
    public string Description { get; } = description;

    public bool IsActive
    {
        get => _isActive;
        set => this.RaiseAndSetIfChanged(ref _isActive, value);
    }
}
