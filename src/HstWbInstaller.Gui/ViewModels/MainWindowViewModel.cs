using System.Reactive;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private readonly Dictionary<string, ViewModelBase> _pages = new()
    {
        ["Data"] = new DataViewModel(),
        ["Configuration"] = new ConfigurationViewModel(),
        ["Run"] = new RunViewModel(),
        ["Install"] = new InstallViewModel(),
        ["GuideMe"] = new GuideMeViewModel()
    };

    private ViewModelBase _currentPage;
    private bool _isSidebarExpanded = true;

    public MainWindowViewModel()
    {
        _currentPage = _pages["Data"];
        NavigateToCommand = ReactiveCommand.Create<string>(NavigateTo);
        ToggleSidebarCommand = ReactiveCommand.Create(() => { IsSidebarExpanded = !IsSidebarExpanded; });
    }

    public string Title => "HstWB Installer";

    public IReadOnlyList<NavItemViewModel> NavItems { get; } =
    [
        new("Data", "Data", "fa-file") { IsActive = true },
        new("Configuration", "Configuration", "fa-tools"),
        new("Run", "Run", "fa-play"),
        new("Install", "Install", "fa-download"),
        new("GuideMe", "Guide me", "fa-life-ring")
    ];

    public ViewModelBase CurrentPage
    {
        get => _currentPage;
        private set => this.RaiseAndSetIfChanged(ref _currentPage, value);
    }

    public bool IsSidebarExpanded
    {
        get => _isSidebarExpanded;
        set => this.RaiseAndSetIfChanged(ref _isSidebarExpanded, value);
    }

    public ReactiveCommand<string, Unit> NavigateToCommand { get; }
    public ReactiveCommand<Unit, Unit> ToggleSidebarCommand { get; }

    public void NavigateTo(string page)
    {
        if (!_pages.TryGetValue(page, out var viewModel))
        {
            return;
        }

        CurrentPage = viewModel;

        foreach (var navItem in NavItems)
        {
            navItem.IsActive = navItem.Page == page;
        }
    }
}
