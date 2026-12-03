using System.Text.Json;

namespace HstWbInstaller.Core.Settings;

/// <summary>
/// Loads and saves settings in a json file.
/// </summary>
public class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectNullableAnnotations = true
    };

    private AppSettings? _current;
    private string? _loadError;
    private bool _isLoadFailed;

    /// <summary>
    /// The settings in use. They are loaded the first time, and are the defaults if that fails.
    /// </summary>
    public AppSettings Current
    {
        get
        {
            if (_current is null)
            {
                try
                {
                    _current = Load();
                }
                catch (IOException e)
                {
                    _current = new AppSettings();
                    _loadError = e.Message;
                }
            }

            return _current;
        }
    }

    /// <summary>
    /// Why <see cref="Current"/> could not be loaded.
    /// </summary>
    public string? LoadError => Current is null ? null : _loadError;

    /// <summary>
    /// Change the settings in use and save them.
    /// </summary>
    /// <exception cref="IOException">The file can't be written. The settings in use are still changed.</exception>
    public void Update(Func<AppSettings, AppSettings> change)
    {
        _current = change(Current);
        Save(_current);
    }

    /// <summary>
    /// Load the settings. Returns default settings, if the file doesn't exist.
    /// </summary>
    /// <exception cref="IOException">The file can't be read or is not valid.</exception>
    public AppSettings Load()
    {
        _isLoadFailed = false;

        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            _isLoadFailed = true;
            throw new IOException($"Failed to load settings '{path}': {e.Message}", e);
        }
    }

    /// <summary>
    /// Save the settings. A file that could not be loaded is kept as a .bak file.
    /// </summary>
    /// <exception cref="IOException">The file can't be written.</exception>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

            // write to another file first, so the settings aren't lost if writing fails
            var temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));

            if (_isLoadFailed && File.Exists(path))
            {
                File.Move(path, path + ".bak", true);
            }

            File.Move(temporaryPath, path, true);
            _isLoadFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Failed to save settings '{path}': {e.Message}", e);
        }
    }
}
