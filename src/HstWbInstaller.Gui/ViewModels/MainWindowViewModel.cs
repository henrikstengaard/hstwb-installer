using System.Reactive;
using HstWbInstaller.Core;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Installation;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private const string ConfigurationPage = "Configuration";

    private readonly IDialogs _dialogs;
    private readonly Action _exit;
    private readonly ConfigurationViewModel _configuration;
    private readonly InstallViewModel _install;
    private readonly Dictionary<string, ViewModelBase> _pages;
    private ViewModelBase _currentPage;
    private bool _isSidebarExpanded = true;
    private string? _restartError;

    /// <param name="dataLibrary">Directories and data sets for the data page, and roms for the configuration page.</param>
    /// <param name="configurationEditor">Configurations for the configuration page.</param>
    /// <param name="configurationRunner">Configurations and emulators for the run page.</param>
    /// <param name="installer">What to install and where for the install page.</param>
    /// <param name="diskCreator">Creates and partitions disk images for the configuration page.</param>
    /// <param name="dialogs">Dialogs of the window.</param>
    /// <param name="exit">Exits the application, after it's started again as administrator.</param>
    public MainWindowViewModel(DataLibrary dataLibrary, ConfigurationEditor configurationEditor,
        ConfigurationRunner configurationRunner, Installer installer, DiskCreator diskCreator, IDialogs dialogs,
        Action exit)
    {
        _dialogs = dialogs;
        _exit = exit;
        _configuration = new ConfigurationViewModel(configurationEditor, dataLibrary, diskCreator, dialogs);
        _install = new InstallViewModel(installer, dataLibrary, dialogs);

        IReadOnlyList<NavItemViewModel> shortcuts =
        [
            new("Data", "Data", "fa-file",
                "Set up Amiga OS and rom sources."),
            new(ConfigurationPage, "Configuration", "fa-tools",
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
            ["Data"] = new DataViewModel(dataLibrary, dialogs),
            [ConfigurationPage] = _configuration,
            ["Run"] = new RunViewModel(configurationRunner, configurationEditor, dialogs),
            ["Install"] = _install,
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
        (viewModel as ConfigurationViewModel)?.OnShown();
        (viewModel as RunViewModel)?.OnShown();
        (viewModel as InstallViewModel)?.OnShown();

        foreach (var navItem in NavItems.Concat(FooterNavItems))
        {
            navItem.IsActive = navItem.Page == page;
        }
    }

    /// <summary>
    /// Ask to quit, or what to do with unsaved changes and an installation that isn't done. Returns true, if the application can be closed.
    /// </summary>
    public async Task<bool> ConfirmQuitAsync() => _configuration.IsModified || _install.IsInstalling
        ? await ConfirmUnsavedChangesAsync() && await _install.ConfirmStopAsync()
        : await _dialogs.AskAsync("Quit", $"Do you want to quit {AppInfo.Name}?", "Quit", "Cancel") == 0;

    private async Task<bool> ConfirmUnsavedChangesAsync()
    {
        if (!_configuration.IsModified)
        {
            return true;
        }

        // show the changes, and the error if they can't be saved
        NavigateTo(ConfigurationPage);
        return await _configuration.ConfirmUnsavedChangesAsync();
    }

    private async Task RestartAsAdministratorAsync()
    {
        RestartError = null;

        if (!await ConfirmUnsavedChangesAsync() || !await _install.ConfirmStopAsync())
        {
            return;
        }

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
