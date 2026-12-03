using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// Setting with the path of a rom file. Roms found in the data directories can be chosen, if they fit the hardware.
/// </summary>
public class ConfigurationRom
{
    private readonly Func<AmigaConfiguration, bool> _isUsed;
    private readonly Func<AmigaConfiguration, DataSetFile, bool> _isMatching;
    private readonly Func<AmigaConfiguration, string?> _getPath;
    private readonly Func<AmigaConfiguration, string?, AmigaConfiguration> _setPath;

    private ConfigurationRom(string title, ConfigurationFileType fileType,
        Func<AmigaConfiguration, bool> isUsed,
        Func<AmigaConfiguration, DataSetFile, bool> isMatching,
        Func<AmigaConfiguration, string?> getPath,
        Func<AmigaConfiguration, string?, AmigaConfiguration> setPath)
    {
        Title = title;
        FileType = fileType;
        _isUsed = isUsed;
        _isMatching = isMatching;
        _getPath = getPath;
        _setPath = setPath;
    }

    public static ConfigurationRom Kickstart { get; } = new("Kickstart rom", ConfigurationFileType.KickstartRom,
        _ => true,
        (configuration, file) => file.Models.Any(model => IsModel(configuration.Model, model)),
        configuration => configuration.KickstartRom,
        (configuration, path) => configuration with { KickstartRom = path });

    public static ConfigurationRom Accelerator { get; } = new("Accelerator rom", ConfigurationFileType.AcceleratorRom,
        configuration => configuration.Accelerator.Board != AcceleratorBoard.None,
        (configuration, file) => IsForBoard(file, configuration.Accelerator.Board.ToString()),
        configuration => configuration.Accelerator.Rom,
        (configuration, path) => configuration with
        {
            Accelerator = configuration.Accelerator with { Rom = path }
        });

    public static ConfigurationRom GraphicsCard { get; } = new("Graphics rom", ConfigurationFileType.GraphicsCardRom,
        configuration => ConfigurationRules.HasRom(configuration.GraphicsCard.Type),
        (configuration, file) => IsForBoard(file, configuration.GraphicsCard.Type.ToString()),
        configuration => configuration.GraphicsCard.Rom,
        (configuration, path) => configuration with
        {
            GraphicsCard = configuration.GraphicsCard with { Rom = path }
        });

    public string Title { get; }
    public ConfigurationFileType FileType { get; }

    /// <summary>
    /// True, if the hardware in the configuration has the rom.
    /// </summary>
    public bool IsUsed(AmigaConfiguration configuration) => _isUsed(configuration);

    public string? GetPath(AmigaConfiguration configuration) => _getPath(configuration);

    public AmigaConfiguration SetPath(AmigaConfiguration configuration, string? path) => _setPath(configuration, path);

    /// <summary>
    /// Get the roms that are found and fit the hardware. The rom in the configuration is always one of them.
    /// Other files in a data set can be missing, as only the rom itself is used.
    /// </summary>
    public IReadOnlyList<RomOption> GetOptions(AmigaConfiguration configuration, IEnumerable<DataSetMatch> matches)
    {
        var currentPath = GetPath(configuration);
        var roms = matches
            .Where(match => match.DataSet.Type == DataSetType.Rom)
            .SelectMany(match => match.Files)
            .Where(file => file is { MatchType: FileMatchType.Checksum, ScannedFile: not null })
            // a rom in an iso file is copied to a path with its checksum
            .Where(file => file.ScannedFile is { ImagePath: null } or { Md5Checksum: not null })
            .Select(file => (file.File, Option: RomOption.Create(file.File.DisplayName, file.ScannedFile!)))
            .ToList();

        // the same rom can be in several data sets and directories, so prefer the one in the configuration
        var options = roms
            .Where(rom => _isMatching(configuration, rom.File))
            .OrderByDescending(rom => IsCurrent(rom.Option))
            .ThenBy(rom => rom.Option.ImageFile is not null)
            .DistinctBy(rom => rom.File.Id, StringComparer.OrdinalIgnoreCase)
            .Select(rom => rom.Option)
            .DistinctBy(option => option.Path, AppPaths.PathComparer)
            .OrderBy(option => option.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        if (currentPath is not null && !options.Any(IsCurrent))
        {
            // a rom for other hardware is shown with its name, so the user can see what it is
            options.Add(roms.Select(rom => rom.Option).FirstOrDefault(IsCurrent) ??
                        new RomOption(Path.GetFileName(currentPath), currentPath));
        }

        return options;

        bool IsCurrent(RomOption option) => AppPaths.PathComparer.Equals(option.Path, currentPath);
    }

    /// <summary>
    /// Get the index of the rom in the configuration, or -1 if it has none.
    /// </summary>
    public int GetSelectedIndex(AmigaConfiguration configuration, IReadOnlyList<RomOption> options) =>
        options.ToList().FindIndex(option => AppPaths.PathComparer.Equals(option.Path, GetPath(configuration)));

    private static bool IsModel(AmigaModel model, string name) => name.ToUpperInvariant() switch
    {
        "A500" => model is AmigaModel.A500 or AmigaModel.A500Plus,
        "A500+" => model == AmigaModel.A500Plus,

        // the desktop model. An A4000T has other hardware for hard disks
        "A4000D" => model == AmigaModel.A4000,
        var upperName => upperName == model.ToString().ToUpperInvariant()
    };

    // the names are the same as in the configuration files, except for upper and lower case
    private static bool IsForBoard(DataSetFile file, string board) =>
        file.Boards.Contains(board, StringComparer.OrdinalIgnoreCase);
}
