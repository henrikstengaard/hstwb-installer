using System.Reactive;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Disks;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Hard disk image or directory in the configuration.
/// </summary>
public class DiskViewModel(Func<Disk> getDisk, Action<Func<Disk, Disk>> change, Action remove, Func<Task> format)
    : ViewModelBase
{
    public bool IsDirectory => getDisk().Type == DiskType.Directory;
    public string Icon => IsDirectory ? "fa-solid fa-folder-open" : "fa-solid fa-hard-drive";
    public string TypeText => IsDirectory ? "Directory" : "Image";
    public string Path => getDisk().Path;

    /// <summary>
    /// True, if it's an image that can be partitioned and formatted.
    /// </summary>
    public bool CanFormat => !IsDirectory && !ReadOnly;

    public bool ReadOnly
    {
        get => getDisk().ReadOnly;
        set
        {
            if (value != ReadOnly)
            {
                change(disk => disk with { ReadOnly = value });
            }
        }
    }

    public string VolumeName
    {
        get => getDisk().VolumeName;
        set
        {
            if (value != VolumeName)
            {
                change(disk => disk with { VolumeName = value });
            }
        }
    }

    /// <summary>
    /// Boot priority. It's null while the user has cleared the text box, and the last value is then kept.
    /// </summary>
    public decimal? BootPriority
    {
        get => getDisk().BootPriority;
        set
        {
            if (value is not null && value != BootPriority)
            {
                change(disk => disk with { BootPriority = (int)value });
            }
        }
    }

    /// <summary>
    /// Partition tables of the image, or empty while it's read, or if it can't be read or isn't partitioned.
    /// </summary>
    public IReadOnlyList<DiskOverviewTable> Tables { get; private set; } = [];

    /// <summary>
    /// Why the partitions aren't shown, or null if they are.
    /// </summary>
    public string? OverviewText { get; private set; }

    public bool HasOverviewText => OverviewText is not null;

    public ReactiveCommand<Unit, Unit> RemoveCommand { get; } = ReactiveCommand.Create(remove);

    public ReactiveCommand<Unit, Unit> FormatCommand { get; } = ReactiveCommand.CreateFromTask(format);

    private int _overviewVersion;

    /// <summary>
    /// Read the partition tables of the image, if it has changed or another image is used.
    /// </summary>
    public async Task LoadOverviewAsync()
    {
        var version = ++_overviewVersion;
        var path = IsDirectory ? null : Path;
        IReadOnlyList<DiskOverviewTable> tables = [];
        string? text = null;
        if (path is not null)
        {
            try
            {
                var overview = await DiskOverviewReader.ReadAsync(path);
                tables = overview.Tables;
                text = tables.Count == 0 ? "Not partitioned." : null;
            }
            catch (IOException e)
            {
                text = e.Message;
            }
        }

        // a newer read has started meanwhile, or nothing has changed. An image that hasn't changed isn't read again
        if (version != _overviewVersion || (ReferenceEquals(tables, Tables) && text == OverviewText))
        {
            return;
        }

        Tables = tables;
        OverviewText = text;
        this.RaisePropertyChanged(nameof(Tables));
        this.RaisePropertyChanged(nameof(OverviewText));
        this.RaisePropertyChanged(nameof(HasOverviewText));
    }

    public void Refresh()
    {
        // the image can have been partitioned, or another configuration with another image opened
        _ = LoadOverviewAsync();

        string[] properties =
        [
            nameof(IsDirectory), nameof(Icon), nameof(TypeText), nameof(Path), nameof(CanFormat), nameof(ReadOnly), nameof(VolumeName),
            nameof(BootPriority)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
