using System.Reactive;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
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
/// What to install and the disk to install it to, and how to partition and format a disk.
/// </summary>
public class InstallViewModel : ViewModelBase
{
    private readonly Installer _installer;
    private readonly DataLibrary _library;
    private readonly IDialogs _dialogs;

    private string? _errorText;
    private string _statusText = string.Empty;
    private string _logText = string.Empty;
    private DiskFormat? _format;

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
        SelectDiskLayoutCommand = ReactiveCommand.Create<int>(index =>
            ChangeFormat(Format with { Layout = DiskFormatTexts.Layouts[index] }));
        SelectFileSystemCommand = ReactiveCommand.Create<int>(index =>
            ChangeFormat(Format with { FileSystem = DiskFormatTexts.FileSystems[index] }));
        CreateDiskCommand = ReactiveCommand.CreateFromTask(CreateDiskAsync, this.WhenAnyValue(x => x.CanCreateDisk));
        FormatDiskCommand = ReactiveCommand.CreateFromTask(FormatDiskAsync, this.WhenAnyValue(x => x.CanFormatDisk));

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
    /// How to partition and format a disk. The size of the selected disk is used, until the user changes it.
    /// </summary>
    public DiskFormat Format => _format ?? _installer.GetDefaultFormat();

    public OptionList DiskLayouts => new(DiskFormatTexts.Layouts.Select(DiskFormatTexts.GetTitle).ToList(),
        DiskFormatTexts.Layouts.ToList().IndexOf(Format.Layout));

    public OptionList FileSystems => new(DiskFormatTexts.FileSystems.Select(DiskFormatTexts.GetTitle).ToList(),
        DiskFormatTexts.FileSystems.ToList().IndexOf(Format.FileSystem));

    /// <summary>
    /// Size of the disk in GB.
    /// </summary>
    public decimal? DiskSize
    {
        get => Format.Size / DiskPartitioner.Gigabyte;
        set
        {
            if (value is { } size)
            {
                ChangeFormat(Format with { Size = (long)Math.Round(size) * DiskPartitioner.Gigabyte });
            }
        }
    }

    public string PartitionsText => DiskPartitioner.GetProblems(Format).Count == 0
        ? DiskFormatTexts.DescribePartitions(Format)
        : string.Empty;

    /// <summary>
    /// What has to be fixed before a disk can be partitioned, and what the user should know.
    /// </summary>
    public string FormatWarningText =>
        string.Join(Environment.NewLine, _installer.GetFormatProblems(Format).Concat(_installer.GetFormatWarnings(Format)));

    public bool CanCreateDisk => _installer.CanCreateDisk && _installer.GetFormatProblems(Format).Count == 0;
    public bool CanFormatDisk => _installer.CanFormatDisk && _installer.GetFormatProblems(Format).Count == 0;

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
    public ReactiveCommand<int, Unit> SelectDiskLayoutCommand { get; }
    public ReactiveCommand<int, Unit> SelectFileSystemCommand { get; }
    public ReactiveCommand<Unit, Unit> CreateDiskCommand { get; }
    public ReactiveCommand<Unit, Unit> FormatDiskCommand { get; }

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
    /// Ask to stop, if it's installing or formatting. Returns true when nothing is being done.
    /// </summary>
    public async Task<bool> ConfirmStopAsync()
    {
        if (!IsInstalling)
        {
            return true;
        }

        if (await _dialogs.AskAsync("Installing",
                "Do you want to stop? The disk is then only partly installed or formatted.",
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

    private async Task CreateDiskAsync()
    {
        var path = await _dialogs.SaveFileAsync("Create hard disk image", ConfigurationFileType.DiskImage,
            "amiga.hdf");
        if (path is null)
        {
            return;
        }

        var name = Path.GetFileName(path);
        var format = Format;
        await RunAsync(log => _installer.CreateDiskAsync(path, format, log), $"Creating {name}",
            $"{name} is created and added to the configuration.",
            $"Creating the disk image is stopped. {name} is deleted.",
            "Creating the disk image failed");
    }

    private async Task FormatDiskAsync()
    {
        var path = _installer.Disk!.Path;
        if (await _dialogs.AskAsync("Partition and format",
                $"Everything on '{path}' is deleted. Do you want to partition and format it?",
                "Partition and format", "Cancel") != 0)
        {
            return;
        }

        var name = Path.GetFileName(path);
        var format = Format;
        await RunAsync(log => _installer.FormatDiskAsync(format, log), $"Partitioning and formatting {name}",
            $"{name} is partitioned and formatted.",
            $"Partitioning is stopped. {name} is only partly formatted.",
            "Partitioning failed");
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

    private void ChangeFormat(DiskFormat format)
    {
        _format = format;
        RefreshProperties();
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
            nameof(WarningText), nameof(Format), nameof(DiskLayouts), nameof(FileSystems), nameof(DiskSize),
            nameof(PartitionsText), nameof(FormatWarningText), nameof(CanCreateDisk), nameof(CanFormatDisk)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
