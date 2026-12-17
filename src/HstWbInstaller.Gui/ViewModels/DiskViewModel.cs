using System.Reactive;
using HstWbInstaller.Core.Configurations;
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

    public ReactiveCommand<Unit, Unit> RemoveCommand { get; } = ReactiveCommand.Create(remove);

    public ReactiveCommand<Unit, Unit> FormatCommand { get; } = ReactiveCommand.CreateFromTask(format);

    public void Refresh()
    {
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
