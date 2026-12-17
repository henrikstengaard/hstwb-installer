using System.Reactive;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// How to partition and format a disk, in a dialog that creates a disk image or partitions an existing one.
/// </summary>
public class DiskFormatViewModel : ViewModelBase
{
    private readonly DiskCreator _creator;
    private readonly string? _path;

    private DiskFormat _format;
    private CancellationTokenSource? _cancellation;
    private bool _isDone;
    private string? _errorText;
    private string _statusText = string.Empty;
    private string _logText = string.Empty;

    /// <param name="creator">Creates and partitions the disk.</param>
    /// <param name="path">Disk image to partition and format, or null to create a new one.</param>
    public DiskFormatViewModel(DiskCreator creator, string? path)
    {
        _creator = creator;
        _path = path;
        _format = DiskCreator.GetDefaultFormat(path);

        SelectLayoutCommand = ReactiveCommand.Create<int>(index =>
            Change(_format with { Layout = DiskFormatTexts.Layouts[index] }));
        SelectFileSystemCommand = ReactiveCommand.Create<int>(index =>
            Change(_format with { FileSystem = DiskFormatTexts.FileSystems[index] }));
        BrowseFileSystemCommand = ReactiveCommand.CreateFromTask(BrowseFileSystemAsync);
        ClearFileSystemCommand = ReactiveCommand.Create(() => Change(_format with { FileSystemPath = string.Empty }));
        StartCommand = ReactiveCommand.CreateFromTask(StartAsync, this.WhenAnyValue(x => x.CanStart));
        CancelCommand = ReactiveCommand.Create(Cancel);
    }

    /// <summary>
    /// Dialogs of the window the view model is shown in.
    /// </summary>
    public IDialogs? Dialogs { get; set; }

    /// <summary>
    /// Closes the window.
    /// </summary>
    public event Action? CloseRequested;

    /// <summary>
    /// The created disk image. Null, until it's created.
    /// </summary>
    public string? CreatedPath { get; private set; }

    public bool IsNew => _path is null;
    public string Title => IsNew ? "Create hard disk image" : "Partition and format";
    public string Description => IsNew
        ? "Create a new hard disk image, partition and format it, and add it to the configuration."
        : $"Partition and format '{_path}'. Everything on it is deleted.";
    public string StartText => IsNew ? "Create…" : "Partition and format";

    public DiskFormat Format => _format;

    public OptionList Layouts => new(DiskFormatTexts.Layouts.Select(DiskFormatTexts.GetTitle).ToList(),
        DiskFormatTexts.Layouts.ToList().IndexOf(_format.Layout));

    public OptionList FileSystems => new(DiskFormatTexts.FileSystems.Select(DiskFormatTexts.GetOption).ToList(),
        DiskFormatTexts.FileSystems.ToList().IndexOf(_format.FileSystem));

    /// <summary>
    /// Size of the disk in GB. It's null while the user has cleared the text box, and the last value is then kept.
    /// </summary>
    public decimal? Size
    {
        get => Math.Round((decimal)_format.Size / DiskPartitioner.Gigabyte, 1);
        set
        {
            if (value is > 0 && value != Size)
            {
                Change(_format with { Size = DiskPartitioner.FromGigabytes(value.Value) });
            }
        }
    }

    public decimal MinSize => 0.1m;
    public decimal MaxSize => DiskPartitioner.MaxDiskSize / DiskPartitioner.Gigabyte;

    /// <summary>
    /// True, if the file system can be downloaded from Aminet.
    /// </summary>
    public bool CanDownload => DiskCreator.GetDownload(_format.FileSystem) is not null;

    public bool Download
    {
        get => _format.Download;
        set
        {
            if (value != Download)
            {
                Change(_format with { Download = value });
            }
        }
    }

    /// <summary>
    /// True, if a file with the file system can be selected.
    /// </summary>
    public bool CanSelectFileSystem => !_format.IsDownloaded;

    public string FileSystemPath => _format.FileSystemPath;
    public bool HasFileSystemPath => FileSystemPath.Length > 0;

    public string FileSystemPlaceholder => _format.FileSystem.IsFfs() && !_format.FileSystem.HasLongFileNames()
        ? DiskCreator.FfsDefaultSource
        : $"Select a file with {DiskFormatter.GetFileSystemInfo(_format.FileSystem).Name}";

    public string PartitionsText => DiskPartitioner.GetProblems(_format).Count == 0
        ? DiskFormatTexts.DescribePartitions(_format)
        : string.Empty;

    /// <summary>
    /// What has to be fixed before the disk can be partitioned, and what the user should know.
    /// </summary>
    public string WarningText =>
        string.Join(Environment.NewLine, _creator.GetProblems(_format).Concat(_creator.GetWarnings(_format)));

    public bool IsBusy => _cancellation is not null;

    /// <summary>
    /// True, when the disk is created or partitioned. The dialog then only shows what was done.
    /// </summary>
    public bool IsDone => _isDone;

    public bool CanChange => !IsBusy && !IsDone;
    public bool CanStart => CanChange && _creator.GetProblems(_format).Count == 0;
    public string CancelText => IsDone ? "Close" : "Cancel";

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

    public ReactiveCommand<int, Unit> SelectLayoutCommand { get; }
    public ReactiveCommand<int, Unit> SelectFileSystemCommand { get; }
    public ReactiveCommand<Unit, Unit> BrowseFileSystemCommand { get; }
    public ReactiveCommand<Unit, Unit> ClearFileSystemCommand { get; }
    public ReactiveCommand<Unit, Unit> StartCommand { get; }
    public ReactiveCommand<Unit, Unit> CancelCommand { get; }

    /// <summary>
    /// Stop creating or partitioning the disk, or close the dialog.
    /// </summary>
    public void Cancel()
    {
        if (_cancellation is { } cancellation)
        {
            cancellation.Cancel();
        }
        else
        {
            CloseRequested?.Invoke();
        }
    }

    private async Task BrowseFileSystemAsync()
    {
        if (Dialogs is not null && await Dialogs.PickFileAsync(ConfigurationFileType.FileSystem) is { } path)
        {
            Change(_format with { FileSystemPath = path });
        }
    }

    private async Task StartAsync()
    {
        if (Dialogs is null)
        {
            return;
        }

        var format = _format;
        if (_path is null)
        {
            if (await Dialogs.SaveFileAsync("Create hard disk image", ConfigurationFileType.DiskImage, "amiga.hdf") is
                not { } newPath)
            {
                return;
            }

            var name = System.IO.Path.GetFileName(newPath);
            if (await RunAsync((log, token) => _creator.CreateAsync(newPath, format, log, token), $"Creating {name}",
                    $"Creating the disk image is stopped. {name} is deleted.", "Creating the disk image failed"))
            {
                CreatedPath = System.IO.Path.GetFullPath(newPath);
                Done($"{name} is created, partitioned and formatted.");
            }

            return;
        }

        var path = _path;
        if (await Dialogs.AskAsync("Partition and format",
                $"Everything on '{path}' is deleted. Do you want to partition and format it?",
                "Partition and format", "Cancel") != 0)
        {
            return;
        }

        var fileName = System.IO.Path.GetFileName(path);
        if (await RunAsync((log, token) => _creator.FormatAsync(path, format, log, token),
                $"Partitioning and formatting {fileName}",
                $"Partitioning is stopped. {fileName} is only partly formatted.", "Partitioning failed"))
        {
            Done($"{fileName} is partitioned and formatted.");
        }
    }

    /// <summary>
    /// Run the work and show its log. Returns true, if it's done.
    /// </summary>
    private async Task<bool> RunAsync(Func<IProgress<string>, CancellationToken, Task> work, string busyStatus,
        string stoppedStatus, string failedStatus)
    {
        ErrorText = null;
        LogText = string.Empty;
        var log = new Progress<string>(line =>
            LogText = LogText.Length == 0 ? line : LogText + Environment.NewLine + line);

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        StatusText = busyStatus;
        Refresh();
        try
        {
            await work(log, cancellation.Token);
            return true;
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
        finally
        {
            _cancellation = null;
            Refresh();
        }

        return false;
    }

    private void Done(string status)
    {
        _isDone = true;
        StatusText = status;
        Refresh();
    }

    private void Change(DiskFormat format)
    {
        _format = format;
        Refresh();
    }

    private void Refresh()
    {
        string[] properties =
        [
            nameof(Format), nameof(Layouts), nameof(FileSystems), nameof(Size), nameof(CanDownload), nameof(Download),
            nameof(CanSelectFileSystem), nameof(FileSystemPath), nameof(HasFileSystemPath),
            nameof(FileSystemPlaceholder), nameof(PartitionsText), nameof(WarningText), nameof(IsBusy),
            nameof(IsDone), nameof(CanChange), nameof(CanStart), nameof(CancelText)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
