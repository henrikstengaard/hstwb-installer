using System.Reactive;
using System.Reactive.Linq;
using HstWbInstaller.Core;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Saved configurations and the settings of the open one.
/// </summary>
public class ConfigurationViewModel : ViewModelBase
{
    private const string BusyText = "Wait until the installation is done, as it can use the same disk.";

    private readonly ConfigurationEditor _editor;
    private readonly DataLibrary _library;
    private readonly DiskCreator _diskCreator;
    private readonly IDialogs _dialogs;

    private IReadOnlyList<DiskViewModel> _disks = [];
    private IReadOnlyList<CdRomViewModel> _cdRoms = [];
    private string? _errorText;

    public ConfigurationViewModel(ConfigurationEditor editor, DataLibrary library, DiskCreator diskCreator,
        IDialogs dialogs)
    {
        _editor = editor;
        _library = library;
        _diskCreator = diskCreator;
        _dialogs = dialogs;

        Model = CreateChoice(ConfigurationChoices.Model);
        Cpu = CreateChoice(ConfigurationChoices.Cpu);
        Fpu = CreateChoice(ConfigurationChoices.Fpu);
        Jit = CreateChoice(ConfigurationChoices.Jit);
        Speed = CreateChoice(ConfigurationChoices.Speed);
        Memory =
        [
            CreateChoice(ConfigurationChoices.ChipMemory), CreateChoice(ConfigurationChoices.SlowMemory),
            CreateChoice(ConfigurationChoices.FastMemory), CreateChoice(ConfigurationChoices.Zorro3Memory)
        ];
        Accelerator = CreateChoice(ConfigurationChoices.Accelerator);
        AcceleratorMemory = CreateChoice(ConfigurationChoices.AcceleratorMemory);
        GraphicsCard = CreateChoice(ConfigurationChoices.GraphicsCard);
        GraphicsCardMemory = CreateChoice(ConfigurationChoices.GraphicsCardMemory);

        KickstartRom = CreateRom(ConfigurationRom.Kickstart);
        AcceleratorRom = CreateRom(ConfigurationRom.Accelerator);
        GraphicsCardRom = CreateRom(ConfigurationRom.GraphicsCard);
        Floppies = ConfigurationChoices.FloppyDrives.Select((drive, i) => new FloppyViewModel(
            CreateChoice(drive),
            CreateFile($"Floppy in {drive.Title}", ConfigurationFileType.Floppy,
                configuration => configuration.Floppies[i].Path,
                path => _editor.SetFloppyPath(i, path)))).ToList();

        OpenCommand = ReactiveCommand.CreateFromTask<int>(index =>
        {
            var name = SavedNames.Options[index];
            return OpenAsync(() => _editor.Open(name));
        });
        NewCommand = ReactiveCommand.CreateFromTask(() => OpenAsync(_editor.New));
        DuplicateCommand = ReactiveCommand.CreateFromTask(() => OpenAsync(_editor.Duplicate),
            this.WhenAnyValue(x => x.IsSaved));
        DeleteCommand = ReactiveCommand.CreateFromTask(DeleteAsync, this.WhenAnyValue(x => x.IsOpen));
        SaveCommand = ReactiveCommand.Create(() => { Save(); }, this.WhenAnyValue(x => x.CanSave));
        AddImageCommand = ReactiveCommand.CreateFromTask(AddImageAsync);
        CreateImageCommand = ReactiveCommand.CreateFromTask(CreateImageAsync);
        AddDirectoryCommand = ReactiveCommand.CreateFromTask(AddDirectoryAsync);
        AddCdRomCommand = ReactiveCommand.CreateFromTask(AddCdRomAsync);
        AddEmptyCdRomCommand = ReactiveCommand.Create(() => Change(() => _editor.AddCdRom(null)));

        // scans are started from the pages, so this is on the UI thread
        _library.Scanned += RefreshRoms;
    }

    /// <summary>
    /// Names of the saved configurations. The open one is selected.
    /// </summary>
    public OptionList SavedNames { get; private set; } = OptionList.Empty;

    public bool HasSavedNames => SavedNames.Options.Count > 0;

    public bool IsOpen => _editor.Configuration is not null;
    public bool IsSaved => _editor.SavedName is not null;
    public bool IsModified => _editor.IsModified;
    public bool CanSave => _editor.CanSave;

    public string Name
    {
        get => _editor.Name;
        set
        {
            if (value != _editor.Name)
            {
                Change(() => _editor.Name = value);
            }
        }
    }

    public string Description
    {
        get => _editor.Configuration?.Description ?? string.Empty;
        set
        {
            if (IsOpen && value != Description)
            {
                Change(() => _editor.Update(configuration => configuration with { Description = value }));
            }
        }
    }

    public ConfigurationChoiceViewModel Model { get; }
    public ConfigurationRomViewModel KickstartRom { get; }
    public ConfigurationChoiceViewModel Cpu { get; }
    public ConfigurationChoiceViewModel Fpu { get; }
    public ConfigurationChoiceViewModel Jit { get; }
    public ConfigurationChoiceViewModel Speed { get; }
    public IReadOnlyList<ConfigurationChoiceViewModel> Memory { get; }
    public ConfigurationChoiceViewModel Accelerator { get; }
    public ConfigurationChoiceViewModel AcceleratorMemory { get; }
    public ConfigurationRomViewModel AcceleratorRom { get; }
    public bool HasAccelerator => _editor.Configuration?.Accelerator.Board is not (null or AcceleratorBoard.None);
    public ConfigurationChoiceViewModel GraphicsCard { get; }
    public ConfigurationChoiceViewModel GraphicsCardMemory { get; }
    public ConfigurationRomViewModel GraphicsCardRom { get; }
    public bool HasGraphicsCard => _editor.Configuration?.GraphicsCard.Type is not (null or GraphicsCardType.None);
    public IReadOnlyList<FloppyViewModel> Floppies { get; }
    public IReadOnlyList<DiskViewModel> Disks => _disks;
    public IReadOnlyList<CdRomViewModel> CdRoms => _cdRoms;

    public string WarningText => _editor.Configuration is { } configuration
        ? string.Join(Environment.NewLine, ConfigurationRules.GetWarnings(configuration))
        : string.Empty;

    public string? ErrorText
    {
        get => _errorText;
        private set => this.RaiseAndSetIfChanged(ref _errorText, value);
    }

    /// <summary>
    /// Status of the open configuration, or the error as it can be scrolled out of view at the top of the page.
    /// </summary>
    public string StatusText => this switch
    {
        { ErrorText: { } error } => error,
        { IsOpen: false } => string.Empty,
        { IsModified: true } => "Unsaved changes",
        { IsSaved: false } => "Not saved yet",
        _ => "Saved"
    };

    public ReactiveCommand<int, Unit> OpenCommand { get; }
    public ReactiveCommand<Unit, Unit> NewCommand { get; }
    public ReactiveCommand<Unit, Unit> DuplicateCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteCommand { get; }
    public ReactiveCommand<Unit, Unit> SaveCommand { get; }
    public ReactiveCommand<Unit, Unit> AddImageCommand { get; }
    public ReactiveCommand<Unit, Unit> CreateImageCommand { get; }
    public ReactiveCommand<Unit, Unit> AddDirectoryCommand { get; }
    public ReactiveCommand<Unit, Unit> AddCdRomCommand { get; }
    public ReactiveCommand<Unit, Unit> AddEmptyCdRomCommand { get; }

    /// <summary>
    /// Update what can have changed outside the page since it was shown last, and find roms to select.
    /// </summary>
    public void OnShown()
    {
        ErrorText = null;
        RefreshAll();

        // errors are shown on the data page
        _ = _library.EnsureScannedAsync();
    }

    /// <summary>
    /// Ask what to do with unsaved changes. Returns true, if they are saved or can be lost.
    /// </summary>
    public async Task<bool> ConfirmUnsavedChangesAsync()
    {
        if (!IsModified)
        {
            return true;
        }

        return await _dialogs.AskAsync("Unsaved changes", $"Do you want to save the changes in '{Name}'?",
            "Save", "Discard", "Cancel") switch
        {
            0 => Save(),
            1 => true,
            _ => false
        };
    }

    private ConfigurationChoiceViewModel CreateChoice(ConfigurationChoice choice) =>
        new(choice, () => _editor.Configuration,
            index => Change(() => _editor.Update(configuration => choice.Select(configuration, index))));

    private ConfigurationFileViewModel CreateFile(string title, ConfigurationFileType fileType,
        Func<AmigaConfiguration, string?> getPath, Action<string?> setPath) =>
        new(title, () => _dialogs.PickFileAsync(fileType),
            () => _editor.Configuration is { } configuration ? getPath(configuration) : null,
            path => Change(() => setPath(path)));

    private ConfigurationRomViewModel CreateRom(ConfigurationRom rom)
    {
        var file = CreateFile(rom.Title, rom.FileType, rom.GetPath, SetPath);
        return new ConfigurationRomViewModel(rom, _library, file, () => _editor.Configuration, Select);

        void Select(RomOption option)
        {
            if (Try(option.CopyFromImage))
            {
                Change(() => SetPath(option.Path));
            }
            else
            {
                // the list has the option selected
                RefreshSettings();
            }
        }

        void SetPath(string? path) => _editor.Update(configuration => rom.SetPath(configuration, path));
    }

    private async Task OpenAsync(Action open)
    {
        if (await ConfirmUnsavedChangesAsync())
        {
            Try(open);
        }

        // also when nothing is opened, as the list then has another name selected
        RefreshAll();
    }

    private bool Save()
    {
        var isSaved = Try(_editor.Save);
        RefreshAll();
        return isSaved;
    }

    private async Task DeleteAsync()
    {
        if (await _dialogs.AskAsync("Delete configuration",
                $"Do you want to delete the configuration '{_editor.SavedName ?? Name}'? Its roms and disks are not deleted.",
                "Delete", "Cancel") == 0)
        {
            Try(_editor.Delete);
            RefreshAll();
        }
    }

    private async Task AddImageAsync()
    {
        if (await _dialogs.PickFileAsync(ConfigurationFileType.DiskImage) is { } path)
        {
            Change(() => _editor.AddDisk(new Disk { Type = DiskType.Image, Path = path }));
        }
    }

    private async Task CreateImageAsync()
    {
        if (!CheckNotBusy())
        {
            return;
        }

        var viewModel = new DiskFormatViewModel(_diskCreator, null);
        await _dialogs.ShowDiskFormatAsync(viewModel);
        if (viewModel.CreatedPath is { } path &&
            _editor.Configuration is { } configuration &&
            !configuration.Disks.Any(disk => AppPaths.PathComparer.Equals(disk.Path, path)))
        {
            Change(() => _editor.AddDisk(new Disk { Type = DiskType.Image, Path = path }));
        }

        // an image that is already in the configuration can have been replaced
        await LoadDiskOverviewsAsync();
    }

    private async Task EditDiskAsync(int index)
    {
        if (_editor.Configuration?.Disks[index] is not { } disk)
        {
            return;
        }

        var viewModel = new DiskSettingsViewModel(disk, index, dialogs => FormatDiskAsync(disk.Path, dialogs));
        await _dialogs.ShowDiskSettingsAsync(viewModel);
        if (viewModel.Result is { } result && result != disk)
        {
            Change(() => _editor.ChangeDisk(index, _ => result));
        }
    }

    /// <summary>
    /// Partition and format a disk image. Returns why it can't be done now, or null.
    /// </summary>
    private async Task<string?> FormatDiskAsync(string path, IDialogs dialogs)
    {
        if (_diskCreator.IsBusy)
        {
            return BusyText;
        }

        await dialogs.ShowDiskFormatAsync(new DiskFormatViewModel(_diskCreator, path));
        await LoadDiskOverviewsAsync();
        return null;
    }

    /// <summary>
    /// Show the partitions of the disk images again, as they can have changed.
    /// </summary>
    private Task LoadDiskOverviewsAsync() => Task.WhenAll(_disks.Select(disk => disk.LoadOverviewAsync()));

    private bool CheckNotBusy()
    {
        if (_diskCreator.IsBusy)
        {
            ErrorText = BusyText;
            return false;
        }

        ErrorText = null;
        return true;
    }

    private async Task AddDirectoryAsync()
    {
        foreach (var path in await _dialogs.PickDirectoriesAsync())
        {
            Change(() => _editor.AddDisk(ConfigurationRules.CreateDirectoryDisk(path)));
        }
    }

    private async Task AddCdRomAsync()
    {
        if (await _dialogs.PickFileAsync(ConfigurationFileType.CdRom) is { } path)
        {
            Change(() => _editor.AddCdRom(path));
        }
    }

    private bool Try(Action action)
    {
        try
        {
            action();
            ErrorText = null;
            return true;
        }
        catch (IOException e)
        {
            ErrorText = e.Message;
            return false;
        }
    }

    /// <summary>
    /// Change the open configuration.
    /// </summary>
    private void Change(Action change)
    {
        change();
        ErrorText = null;
        RefreshSettings();
    }

    private void RefreshAll()
    {
        RefreshNames();
        RefreshSettings();
    }

    private void RefreshNames()
    {
        IReadOnlyList<string> names = [];
        try
        {
            names = _editor.GetSavedNames();
        }
        catch (IOException e)
        {
            ErrorText = e.Message;
        }

        SavedNames = new OptionList(names, _editor.SavedName is { } name ? names.ToList().IndexOf(name) : -1);
        this.RaisePropertyChanged(nameof(SavedNames));
        this.RaisePropertyChanged(nameof(HasSavedNames));
    }

    private void RefreshSettings()
    {
        // keep the view models when possible, so the control that is used for editing keeps its focus
        var diskCount = _editor.Configuration?.Disks.Count ?? 0;
        if (_disks.Count != diskCount)
        {
            _disks = Enumerable.Range(0, diskCount)
                .Select(i => new DiskViewModel(i, () => _editor.Configuration!.Disks[i],
                    change => Change(() => _editor.ChangeDisk(i, change)),
                    () => Change(() => _editor.RemoveDisk(i)), () => EditDiskAsync(i)))
                .ToList();
            this.RaisePropertyChanged(nameof(Disks));
        }

        var cdRomCount = _editor.Configuration?.CdRoms.Count ?? 0;
        if (_cdRoms.Count != cdRomCount)
        {
            _cdRoms = Enumerable.Range(0, cdRomCount)
                .Select(i => new CdRomViewModel(
                    CreateFile("Cd-rom image", ConfigurationFileType.CdRom,
                        configuration => configuration.CdRoms[i].Path,
                        path => _editor.SetCdRomPath(i, path)),
                    () => Change(() => _editor.RemoveCdRom(i))))
                .ToList();
            this.RaisePropertyChanged(nameof(CdRoms));
        }

        ConfigurationChoiceViewModel[] choices =
        [
            Model, Cpu, Fpu, Jit, Speed, .. Memory, Accelerator, AcceleratorMemory, GraphicsCard, GraphicsCardMemory
        ];
        foreach (var choice in choices)
        {
            choice.Refresh();
        }

        RefreshRoms();
        foreach (var floppy in Floppies)
        {
            floppy.Refresh();
        }

        foreach (var disk in _disks)
        {
            disk.Refresh();
        }

        foreach (var cdRom in _cdRoms)
        {
            cdRom.Refresh();
        }

        string[] properties =
        [
            nameof(IsOpen), nameof(IsSaved), nameof(IsModified), nameof(CanSave), nameof(Name), nameof(Description),
            nameof(HasAccelerator), nameof(HasGraphicsCard), nameof(WarningText), nameof(StatusText)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }

    private void RefreshRoms()
    {
        KickstartRom.Refresh();
        AcceleratorRom.Refresh();
        GraphicsCardRom.Refresh();
    }
}
