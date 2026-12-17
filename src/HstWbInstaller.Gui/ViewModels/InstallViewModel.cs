using System.Reactive;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Installation;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Option of an install script and its choices.
/// </summary>
public record InstallOptionViewModel(string Title, OptionList Choices, ReactiveCommand<int, Unit> SelectCommand);

/// <summary>
/// What to install and the disk to install it to.
/// </summary>
public class InstallViewModel : ViewModelBase
{
    private readonly Installer _installer;
    private readonly DataLibrary _library;
    private readonly IDialogs _dialogs;

    private string? _errorText;
    private string _statusText = string.Empty;
    private string _logText = string.Empty;

    public InstallViewModel(Installer installer, DataLibrary library, IDialogs dialogs)
    {
        _installer = installer;
        _library = library;
        _dialogs = dialogs;

        SelectScriptCommand = ReactiveCommand.Create<int>(index => Change(() => _installer.SelectScript(index)));
        SelectConfigurationCommand = ReactiveCommand.Create<int>(index =>
        {
            var name = _installer.ConfigurationNames[index];
            Change(() => _installer.SelectConfiguration(name));
        });
        SelectDiskCommand = ReactiveCommand.Create<int>(index => Change(() => _installer.SelectDisk(index)));
        InstallCommand = ReactiveCommand.CreateFromTask(InstallAsync, this.WhenAnyValue(x => x.CanInstall));
        CancelCommand = ReactiveCommand.CreateFromTask(_installer.StopAsync);

        _library.Scanned += RefreshProperties;
    }

    public OptionList Scripts { get; private set; } = OptionList.Empty;
    public string? ScriptDescription => _installer.Script?.Description;
    public IReadOnlyList<InstallOptionViewModel> Options { get; private set; } = [];

    public OptionList Configurations { get; private set; } = OptionList.Empty;
    public bool HasConfigurations => Configurations.Options.Count > 0;

    public OptionList Disks { get; private set; } = OptionList.Empty;
    public bool HasDisks => Disks.Options.Count > 0;

    public bool IsInstalling => _installer.IsInstalling;
    public bool CanInstall => _installer.CanInstall;

    /// <summary>
    /// What has to be fixed before installing, and what the user should know.
    /// </summary>
    public string WarningText => IsInstalling
        ? string.Empty
        : string.Join(Environment.NewLine, _installer.GetProblems().Concat(_installer.GetWarnings()));

    public string? ErrorText
    {
        get => _errorText;
        private set => this.RaiseAndSetIfChanged(ref _errorText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    public string LogText
    {
        get => _logText;
        private set => this.RaiseAndSetIfChanged(ref _logText, value);
    }

    public ReactiveCommand<int, Unit> SelectScriptCommand { get; }
    public ReactiveCommand<int, Unit> SelectConfigurationCommand { get; }
    public ReactiveCommand<int, Unit> SelectDiskCommand { get; }
    public ReactiveCommand<Unit, Unit> InstallCommand { get; }
    public ReactiveCommand<Unit, Unit> CancelCommand { get; }

    /// <summary>
    /// Read scripts, configurations and the disk, which can have changed since the page was shown last.
    /// </summary>
    public void OnShown()
    {
        if (IsInstalling)
        {
            return;
        }

        Change(_installer.Refresh);
        _ = _library.EnsureScannedAsync();
    }

    /// <summary>
    /// Ask to stop, if it's installing. Returns true when nothing is being done.
    /// </summary>
    public async Task<bool> ConfirmStopAsync()
    {
        if (!IsInstalling)
        {
            return true;
        }

        if (await _dialogs.AskAsync("Installing",
                "Do you want to stop? The disk is then only partly installed.",
                "Stop", "Cancel") != 0)
        {
            return false;
        }

        await _installer.StopAsync();
        return true;
    }

    private async Task InstallAsync()
    {
        var deviceName = _installer.Target?.SystemPartition.DeviceName;
        if (_installer.Target?.SystemPartition.HasFiles == true &&
            await _dialogs.AskAsync("Disk has files",
                $"There are already files on {deviceName}. Do you want to install to it and replace the files with the same names?",
                "Install", "Cancel") != 0)
        {
            return;
        }

        var title = _installer.Script!.Title;
        await RunAsync(log => _installer.InstallAsync(log), $"Installing {title}",
            $"{title} is installed. Run the configuration to start it.",
            "The installation is stopped. The disk is only partly installed.",
            "The installation failed");
    }

    /// <summary>
    /// Run work on the selected disk, and show its log and status.
    /// </summary>
    private async Task RunAsync(Func<IProgress<string>, Task> work, string busyStatus, string doneStatus,
        string stoppedStatus, string failedStatus)
    {
        ErrorText = null;
        LogText = string.Empty;
        var log = new Progress<string>(line =>
            LogText = LogText.Length == 0 ? line : LogText + Environment.NewLine + line);

        try
        {
            var task = work(log);
            StatusText = busyStatus;
            RefreshProperties();

            await task;
            StatusText = doneStatus;
        }
        catch (OperationCanceledException)
        {
            StatusText = stoppedStatus;
        }
        catch (IOException e)
        {
            StatusText = failedStatus;
            ErrorText = e.Message;
        }

        RefreshLists();
    }

    private void Change(Action change)
    {
        ErrorText = null;
        StatusText = string.Empty;
        LogText = string.Empty;
        try
        {
            change();
        }
        catch (IOException e)
        {
            ErrorText = e.Message;
        }

        // also when it fails, as the list then has another option selected
        RefreshLists();
    }

    private void RefreshLists()
    {
        Scripts = new OptionList(_installer.Scripts.Select(script => script.Title).ToList(),
            _installer.Script is { } script ? _installer.Scripts.ToList().IndexOf(script) : -1);
        Options = _installer.Script?.Options.Select(CreateOption).ToList() ?? [];
        Configurations = new OptionList(_installer.ConfigurationNames,
            _installer.ConfigurationName is { } name ? _installer.ConfigurationNames.ToList().IndexOf(name) : -1);
        Disks = new OptionList(_installer.Disks.Select(disk => disk.Path).ToList(),
            _installer.Disk is { } disk ? _installer.Disks.ToList().IndexOf(disk) : -1);
        RefreshProperties();
    }

    private InstallOptionViewModel CreateOption(InstallOption option) => new(option.Title,
        new OptionList(option.Choices.Select(choice => choice.Title).ToList(), _installer.GetChoiceIndex(option)),
        ReactiveCommand.Create<int>(index => Change(() => _installer.SelectChoice(option, index))));

    private void RefreshProperties()
    {
        string[] properties =
        [
            nameof(Scripts), nameof(ScriptDescription), nameof(Options), nameof(Configurations),
            nameof(HasConfigurations), nameof(Disks), nameof(HasDisks), nameof(IsInstalling), nameof(CanInstall),
            nameof(WarningText)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
