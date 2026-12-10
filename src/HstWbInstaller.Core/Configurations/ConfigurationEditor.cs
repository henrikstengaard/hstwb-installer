namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// The configuration that is open for editing, and the saved configurations to open.
/// </summary>
public class ConfigurationEditor(ConfigurationStore store)
{
    private string _unchangedName = string.Empty;
    private string _unchangedJson = string.Empty;

    /// <summary>
    /// Create an editor with the configurations of the current user.
    /// </summary>
    public ConfigurationEditor() : this(new ConfigurationStore())
    {
    }

    /// <summary>
    /// The open configuration, which is always normalized. Null, if none is open.
    /// </summary>
    public AmigaConfiguration? Configuration { get; private set; }

    /// <summary>
    /// Name to save the open configuration with.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Name the open configuration is saved with. Null, if it's new.
    /// </summary>
    public string? SavedName { get; private set; }

    /// <summary>
    /// True, if changes are lost when the configuration is closed. A new configuration has none to begin with.
    /// </summary>
    public bool IsModified => Configuration is not null &&
                              (Name != _unchangedName ||
                               ConfigurationStore.Serialize(Configuration) != _unchangedJson);

    /// <summary>
    /// True, if the open configuration is different from its file or doesn't have one.
    /// </summary>
    public bool CanSave => Configuration is not null && (SavedName is null || IsModified);

    /// <exception cref="IOException">The directory can't be read.</exception>
    public IReadOnlyList<string> GetSavedNames() => store.GetNames();

    /// <summary>
    /// Load a saved configuration without opening it. It isn't normalized.
    /// </summary>
    /// <exception cref="IOException">The configuration can't be loaded.</exception>
    public AmigaConfiguration Load(string name) => store.Load(name);

    /// <summary>
    /// Open a new configuration. Changes in the current one are lost.
    /// </summary>
    /// <exception cref="IOException">The directory can't be read. The current one is still open.</exception>
    public void New() => Set(GetUnusedName("New configuration"), null, ConfigurationRules.Create(AmigaModel.A1200));

    /// <summary>
    /// Open a saved configuration. Changes in the current one are lost.
    /// Settings that don't work together are corrected, and it's then modified.
    /// </summary>
    /// <exception cref="IOException">The configuration can't be loaded. The current one is still open.</exception>
    public void Open(string name) => Set(name, name, store.Load(name));

    /// <summary>
    /// Open a copy of the open configuration as it's saved. Changes in the current one are lost.
    /// </summary>
    /// <exception cref="IOException">The configuration can't be loaded. The current one is still open.</exception>
    public void Duplicate()
    {
        if (SavedName is null)
        {
            throw new InvalidOperationException("The configuration is not saved.");
        }

        Set(GetUnusedName($"{SavedName} copy"), null, store.Load(SavedName));
    }

    /// <summary>
    /// Change the open configuration. Other settings are changed, if they don't work with the changed ones.
    /// </summary>
    public void Update(Func<AmigaConfiguration, AmigaConfiguration> change) =>
        Configuration = ConfigurationRules.Normalize(change(GetOpen()));

    /// <summary>
    /// Insert a disk image in a floppy drive, or remove it with null.
    /// </summary>
    public void SetFloppyPath(int index, string? path) => Update(configuration => configuration with
    {
        Floppies = configuration.Floppies
            .Select((drive, i) => i == index ? drive with { Path = path } : drive)
            .ToList()
    });

    public void AddDisk(Disk disk) =>
        Update(configuration => configuration with { Disks = [.. configuration.Disks, disk] });

    public void ChangeDisk(int index, Func<Disk, Disk> change) => Update(configuration => configuration with
    {
        Disks = configuration.Disks.Select((disk, i) => i == index ? change(disk) : disk).ToList()
    });

    /// <summary>
    /// Add a disk to a saved configuration and save it. If it's the open configuration, the disk is also added
    /// to it, and its other changes are kept without being saved.
    /// </summary>
    /// <exception cref="IOException">The configuration can't be loaded or saved.</exception>
    public void AddDiskToSaved(string name, Disk disk)
    {
        var saved = store.Load(name);
        var changed = saved with { Disks = [.. saved.Disks, disk] };
        store.Save(name, changed, name);

        if (SavedName != name || Configuration is null)
        {
            return;
        }

        if (IsModified)
        {
            Configuration = ConfigurationRules.Normalize(Configuration with { Disks = [.. Configuration.Disks, disk] });
            _unchangedJson = ConfigurationStore.Serialize(changed);
        }
        else
        {
            Set(Name, name, changed);
        }
    }

    /// <summary>
    /// Remove a disk from the configuration. Its files are not deleted.
    /// </summary>
    public void RemoveDisk(int index) => Update(configuration => configuration with
    {
        Disks = configuration.Disks.Where((_, i) => i != index).ToList()
    });

    /// <summary>
    /// Add a cd-rom drive with an image, or an empty one with null.
    /// </summary>
    public void AddCdRom(string? path) => Update(configuration => configuration with
    {
        CdRoms = [.. configuration.CdRoms, new CdRomDrive { Path = path }]
    });

    /// <summary>
    /// Insert an image in a cd-rom drive, or remove it with null.
    /// </summary>
    public void SetCdRomPath(int index, string? path) => Update(configuration => configuration with
    {
        CdRoms = configuration.CdRoms
            .Select((drive, i) => i == index ? drive with { Path = path } : drive)
            .ToList()
    });

    /// <summary>
    /// Remove a cd-rom drive from the configuration. Its image is not deleted.
    /// </summary>
    public void RemoveCdRom(int index) => Update(configuration => configuration with
    {
        CdRoms = configuration.CdRoms.Where((_, i) => i != index).ToList()
    });

    /// <exception cref="IOException">The configuration can't be saved. The changes are kept.</exception>
    public void Save()
    {
        var configuration = GetOpen();
        var name = Name.Trim();
        store.Save(name, configuration, SavedName);
        Set(name, name, configuration);
    }

    /// <summary>
    /// Delete the file of the open configuration and close it. The roms and disks it uses are not deleted.
    /// </summary>
    /// <exception cref="IOException">The configuration can't be deleted. It's still open.</exception>
    public void Delete()
    {
        if (SavedName is not null)
        {
            store.Delete(SavedName);
        }

        Configuration = null;
        SavedName = null;
        Name = string.Empty;
    }

    private AmigaConfiguration GetOpen() =>
        Configuration ?? throw new InvalidOperationException("No configuration is open.");

    private void Set(string name, string? savedName, AmigaConfiguration configuration)
    {
        Name = name;
        SavedName = savedName;
        Configuration = ConfigurationRules.Normalize(configuration);

        _unchangedName = name;
        _unchangedJson = ConfigurationStore.Serialize(configuration);
    }

    private string GetUnusedName(string name)
    {
        var names = store.GetNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unusedName = name;
        for (var i = 2; names.Contains(unusedName); i++)
        {
            unusedName = $"{name} {i}";
        }

        return unusedName;
    }
}
