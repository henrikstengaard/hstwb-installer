using System.Text.Json;
using System.Text.Json.Serialization;

namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// Loads and saves configurations as json files in a directory. The name of a configuration is its filename.
/// </summary>
public class ConfigurationStore(string directory)
{
    private const string Extension = ".json";
    private const int MaxNameLength = 100;

    // not allowed on Windows. Used on all operating systems, so the files can be copied between them
    private const string InvalidNameCharacters = "<>:\"/\\|?*";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    /// <summary>
    /// Create a store with the configurations of the current user.
    /// </summary>
    public ConfigurationStore() : this(AppPaths.UserConfigurationsDirectory)
    {
    }

    /// <summary>
    /// Get why a name can't be used for a configuration. Null, if it can.
    /// </summary>
    public static string? GetNameError(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "The name is empty.";
        }

        if (name.Length > MaxNameLength)
        {
            return $"The name is longer than {MaxNameLength} characters.";
        }

        if (name.Any(character => char.IsControl(character) || InvalidNameCharacters.Contains(character)))
        {
            return $"The name can't have any of the characters {InvalidNameCharacters}";
        }

        if (name[0] == ' ' || name[^1] is ' ' or '.')
        {
            return "The name can't start with a space, or end with a space or a dot.";
        }

        return IsReservedName(name.Split('.')[0].TrimEnd()) ? $"The name '{name}' is reserved by Windows." : null;
    }

    /// <summary>
    /// Get the names of the saved configurations.
    /// </summary>
    /// <exception cref="IOException">The directory can't be read.</exception>
    public IReadOnlyList<string> GetNames()
    {
        try
        {
            return Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*" + Extension)
                    .Select(path => Path.GetFileNameWithoutExtension(path))
                    .Order(StringComparer.CurrentCultureIgnoreCase)
                    .ToList()
                : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Failed to read directory '{directory}': {e.Message}", e);
        }
    }

    /// <summary>
    /// Load a configuration. It isn't normalized.
    /// </summary>
    /// <exception cref="IOException">The file can't be read or is not valid.</exception>
    public AmigaConfiguration Load(string name)
    {
        var path = GetPath(name);

        try
        {
            var configuration = JsonSerializer.Deserialize<AmigaConfiguration>(File.ReadAllText(path), JsonOptions)
                                ?? throw new InvalidDataException("The file has no configuration.");

            // json null in a list is not stopped by the nullable annotations
            if (configuration.Floppies.Any(drive => drive is null) || configuration.Disks.Any(disk => disk is null) ||
                configuration.CdRoms.Any(drive => drive is null))
            {
                throw new InvalidDataException("A floppy drive, disk or cd-rom drive is empty.");
            }

            return configuration;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                      or InvalidDataException)
        {
            throw new IOException($"Failed to load configuration '{path}': {e.Message}", e);
        }
    }

    /// <summary>
    /// Save a configuration. Another configuration with the same name is never overwritten.
    /// </summary>
    /// <param name="name">Name to save it with.</param>
    /// <param name="configuration">Configuration to save.</param>
    /// <param name="savedName">Name it's already saved with, or null if it's new. It's renamed, if the name is different.</param>
    /// <exception cref="IOException">The name can't be used or the file can't be written.</exception>
    public void Save(string name, AmigaConfiguration configuration, string? savedName = null)
    {
        if (GetNameError(name) is { } error)
        {
            throw new IOException(error);
        }

        // upper and lower case are the same on some file systems
        if (GetNames().Any(existing => existing != savedName &&
                                       string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new IOException($"Another configuration has the name '{name}'.");
        }

        var path = GetPath(name);
        var temporaryPath = path + ".tmp";

        try
        {
            Directory.CreateDirectory(directory);

            // write to another file first, so the configuration isn't lost if writing fails
            File.WriteAllText(temporaryPath, Serialize(configuration));

            if (savedName is not null && savedName != name && File.Exists(GetPath(savedName)))
            {
                File.Move(GetPath(savedName), path);
            }

            File.Move(temporaryPath, path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Failed to save configuration '{path}': {e.Message}", e);
        }
    }

    /// <exception cref="IOException">The file can't be deleted.</exception>
    public void Delete(string name)
    {
        var path = GetPath(name);

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Failed to delete configuration '{path}': {e.Message}", e);
        }
    }

    internal static string Serialize(AmigaConfiguration configuration) =>
        JsonSerializer.Serialize(configuration, JsonOptions);

    private static bool IsReservedName(string name) =>
        name.ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" ||
        (name.Length == 4 && char.IsAsciiDigit(name[3]) && name[..3].ToUpperInvariant() is "COM" or "LPT");

    private string GetPath(string name) => Path.Combine(directory, name + Extension);
}
