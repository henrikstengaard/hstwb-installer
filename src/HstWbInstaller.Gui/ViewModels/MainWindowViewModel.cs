using System.Reactive;
using HstWbInstaller.Core;
using HstWbInstaller.Core.DataSets;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private readonly Action _exit;
    private readonly Dictionary<string, ViewModelBase> _pages;
    private ViewModelBase _currentPage;
    private bool _isSidebarExpanded = true;
    private string? _restartError;

    /// <param name="dataLibrary">Directories and data sets for the data page.</param>
    /// <param name="pickDirectories">Asks the user for directories.</param>
    /// <param name="exit">Exits the application, after it's started again as administrator.</param>
    public MainWindowViewModel(DataLibrary dataLibrary, Func<Task<IReadOnlyList<string>>> pickDirectories, Action exit)
    {
        _exit = exit;

        IReadOnlyList<NavItemViewModel> shortcuts =
        [
            new("Data", "Data", "fa-file",
                "Set up Amiga OS and Kickstart rom sources and emulators."),
            new("Configuration", "Configuration", "fa-tools",
                "Edit Amiga configurations for running in an emulator or installing packages."),
            new("Run", "Run", "fa-play",
                "Run a configuration in an Amiga emulator."),
            new("Install", "Install", "fa-download",
                "Install Amiga OS or packages to a configuration."),
            new("GuideMe", "Guide me", "fa-life-ring",
                "Answer a series of questions about what you want to do, and get guided through setup of Amiga OS and packages.")
        ];
        NavItems = [new NavItemViewModel("Start", "Start", "fa-home") { IsActive = true }, .. shortcuts];

        _pages = new Dictionary<string, ViewModelBase>
        {
            ["Start"] = new StartViewModel(shortcuts, NavigateTo),
            ["Data"] = new DataViewModel(dataLibrary, pickDirectories),
            ["Configuration"] = new ConfigurationViewModel(),
            ["Run"] = new RunViewModel(),
            ["Install"] = new InstallViewModel(),
            ["GuideMe"] = new GuideMeViewModel(),
            ["About"] = new AboutViewModel()
        };
        _currentPage = _pages["Start"];

        NavigateToCommand = ReactiveCommand.Create<string>(NavigateTo);
        ToggleSidebarCommand = ReactiveCommand.Create(() => { IsSidebarExpanded = !IsSidebarExpanded; });
        RestartAsAdministratorCommand = ReactiveCommand.CreateFromTask(RestartAsAdministratorAsync);
    }

    public bool IsAdministrator { get; } = Elevation.IsAdministrator;

    public string Title => IsAdministrator ? $"{AppInfo.Name} (Administrator)" : AppInfo.Name;

    public IReadOnlyList<NavItemViewModel> NavItems { get; }

    /// <summary>
    /// Navigation items at the bottom of the sidebar.
    /// </summary>
    public IReadOnlyList<NavItemViewModel> FooterNavItems { get; } =
    [
        new("About", "About", "fa-question")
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

    public string? RestartError
    {
        get => _restartError;
        private set => this.RaiseAndSetIfChanged(ref _restartError, value);
    }

    public ReactiveCommand<string, Unit> NavigateToCommand { get; }
    public ReactiveCommand<Unit, Unit> ToggleSidebarCommand { get; }
    public ReactiveCommand<Unit, Unit> RestartAsAdministratorCommand { get; }

    public void NavigateTo(string page)
    {
        if (!_pages.TryGetValue(page, out var viewModel))
        {
            return;
        }

        CurrentPage = viewModel;
        (viewModel as DataViewModel)?.OnShown();

        foreach (var navItem in NavItems.Concat(FooterNavItems))
        {
            navItem.IsActive = navItem.Page == page;
        }
    }

    private async Task RestartAsAdministratorAsync()
    {
        RestartError = null;

        try
        {
            if (await Elevation.StartAsAdministratorAsync())
            {
                _exit();
            }
        }
        catch (IOException e)
        {
            RestartError = $"Failed to restart as administrator: {e.Message}";
        }
    }
}
