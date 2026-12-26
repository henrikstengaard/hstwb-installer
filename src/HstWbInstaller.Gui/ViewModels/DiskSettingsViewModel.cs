using System.Reactive;
using HstWbInstaller.Core.Configurations;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Settings of a disk in the configuration, in a dialog. The configuration isn't changed before the user clicks OK.
/// </summary>
public class DiskSettingsViewModel : ViewModelBase
{
    private readonly int _index;
    private readonly Func<IDialogs, Task<string?>> _format;

    private Disk _disk;
    private string? _errorText;

    /// <param name="disk">Disk to change the settings of.</param>
    /// <param name="index">Index of the disk in the configuration.</param>
    /// <param name="format">Partitions and formats the image with dialogs owned by this one. Returns why it can't be
    /// done, or null.</param>
    public DiskSettingsViewModel(Disk disk, int index, Func<IDialogs, Task<string?>> format)
    {
        _disk = disk;
        _index = index;
        _format = format;

        FormatCommand = ReactiveCommand.CreateFromTask(FormatAsync);
        OkCommand = ReactiveCommand.Create(Ok, this.WhenAnyValue(x => x.IsValid));
        CancelCommand = ReactiveCommand.Create(() => CloseRequested?.Invoke());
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
    /// The changed disk. Null, if the user cancels.
    /// </summary>
    public Disk? Result { get; private set; }

    public string Path => _disk.Path;
    public bool IsDirectory => _disk.Type == DiskType.Directory;

    /// <summary>
    /// True, if the image can be partitioned and formatted.
    /// </summary>
    public bool CanFormat => !IsDirectory && !_disk.ReadOnly;

    public string DeviceName
    {
        get => _disk.DeviceName;
        set => Change(_disk with { DeviceName = value ?? string.Empty });
    }

    /// <summary>
    /// The name that is used, if the user doesn't enter one.
    /// </summary>
    public string AutomaticDeviceName => ConfigurationRules.GetAutomaticDeviceName(_disk.Type, _index);

    public string VolumeName
    {
        get => _disk.VolumeName;
        set => Change(_disk with { VolumeName = value ?? string.Empty });
    }

    public bool Bootable
    {
        get => _disk.Bootable;
        set => Change(_disk with { Bootable = value });
    }

    /// <summary>
    /// Boot priority. It's null while the user has cleared the text box, and the last value is then kept.
    /// </summary>
    public decimal? BootPriority
    {
        get => _disk.BootPriority;
        set
        {
            if (value is not null)
            {
                Change(_disk with { BootPriority = (int)value });
            }
        }
    }

    public decimal MinBootPriority => Disk.MinBootPriority;
    public decimal MaxBootPriority => Disk.MaxBootPriority;

    public string ProblemText => string.Join(Environment.NewLine,
        ConfigurationRules.GetDiskProblems(ConfigurationRules.Normalize(_disk)));

    public bool IsValid => ProblemText.Length == 0;

    /// <summary>
    /// Why the image can't be partitioned now.
    /// </summary>
    public string? ErrorText
    {
        get => _errorText;
        private set => this.RaiseAndSetIfChanged(ref _errorText, value);
    }

    public ReactiveCommand<Unit, Unit> FormatCommand { get; }
    public ReactiveCommand<Unit, Unit> OkCommand { get; }
    public ReactiveCommand<Unit, Unit> CancelCommand { get; }

    private async Task FormatAsync()
    {
        if (Dialogs is not null)
        {
            ErrorText = await _format(Dialogs);
        }
    }

    private void Ok()
    {
        Result = ConfigurationRules.Normalize(_disk);
        CloseRequested?.Invoke();
    }

    private void Change(Disk disk)
    {
        if (disk == _disk)
        {
            return;
        }

        _disk = disk;
        string[] properties =
        [
            nameof(DeviceName), nameof(VolumeName), nameof(Bootable), nameof(BootPriority), nameof(ProblemText),
            nameof(IsValid)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
