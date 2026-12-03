using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Data sets matched with the files in the data directories, and what could not be read.
/// </summary>
public record DataLibraryScanResult(IReadOnlyList<DataSetMatch> Matches, IReadOnlyList<string> Errors);

/// <summary>
/// The user's data directories and the data sets to scan them for.
/// </summary>
public class DataLibrary
{
    private readonly SettingsStore _settingsStore;
    private readonly IReadOnlyList<string> _dataSetDirectories;
    private readonly DataScanner _scanner = new();
    private readonly Lock _scanLock = new();
    private AppSettings _settings;
    private int _startedScans;
    private int _runningScans;
    private int _lastScan;

    /// <summary>
    /// Create a data library with the settings and data sets of the application and the current user.
    /// </summary>
    public DataLibrary()
        : this(new SettingsStore(AppPaths.SettingsFile), [AppPaths.DataSetsDirectory, AppPaths.UserDataSetsDirectory])
    {
    }

    public DataLibrary(SettingsStore settingsStore, IReadOnlyList<string> dataSetDirectories)
    {
        _settingsStore = settingsStore;
        _dataSetDirectories = dataSetDirectories;

        try
        {
            _settings = settingsStore.Load();
        }
        catch (IOException e)
        {
            _settings = new AppSettings();
            SettingsError = e.Message;
        }
    }

    /// <summary>
    /// Why the settings could not be loaded.
    /// </summary>
    public string? SettingsError { get; }

    public IReadOnlyList<string> Directories => _settings.DataDirectories;

    /// <summary>
    /// Data sets matched in the last scan that completed. Empty before the first one.
    /// </summary>
    public IReadOnlyList<DataSetMatch> Matches { get; private set; } = [];

    /// <summary>
    /// Raised when <see cref="Matches"/> has changed. It can be on any thread.
    /// </summary>
    public event Action? Scanned;

    /// <summary>
    /// Add directories and save the settings. Directories that are already added are skipped.
    /// </summary>
    /// <exception cref="IOException">The settings can't be saved. The directories are still added.</exception>
    public void AddDirectories(IEnumerable<string> directories) =>
        SetDirectories(_settings.DataDirectories
            .Concat(directories.Select(directory => Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory))))
            .Distinct(AppPaths.PathComparer)
            .ToList());

    /// <summary>
    /// Remove a directory and save the settings. Nothing is deleted from the directory.
    /// </summary>
    /// <exception cref="IOException">The settings can't be saved. The directory is still removed.</exception>
    public void RemoveDirectory(string directory) =>
        SetDirectories(_settings.DataDirectories.Where(existing => existing != directory).ToList());

    public DataSetLoadResult LoadDataSets() => DataSetLoader.Load(_dataSetDirectories);

    /// <summary>
    /// Load the data sets, scan the directories and match them.
    /// </summary>
    /// <exception cref="OperationCanceledException">The scan is cancelled.</exception>
    public async Task<DataLibraryScanResult> ScanAsync(IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        int scan;
        lock (_scanLock)
        {
            scan = ++_startedScans;
            _runningScans++;
        }

        DataLibraryScanResult result;
        try
        {
            var (dataSets, loadErrors) = LoadDataSets();
            var (files, scanErrors) = await _scanner.ScanAsync(Directories, progress, cancellationToken);
            result = new DataLibraryScanResult(DataSetMatcher.Match(dataSets, files), [.. loadErrors, .. scanErrors]);
        }
        finally
        {
            lock (_scanLock)
            {
                _runningScans--;
            }
        }

        lock (_scanLock)
        {
            // a scan that was started later can have completed first, and it knows the latest directories
            if (scan < _lastScan)
            {
                return result;
            }

            _lastScan = scan;
            Matches = result.Matches;
        }

        Scanned?.Invoke();
        return result;
    }

    /// <summary>
    /// Scan, unless it's already done or running. <see cref="Scanned"/> tells when there is a result.
    /// </summary>
    public async Task EnsureScannedAsync()
    {
        lock (_scanLock)
        {
            if (_lastScan > 0 || _runningScans > 0)
            {
                return;
            }
        }

        await ScanAsync();
    }

    private void SetDirectories(IReadOnlyList<string> directories)
    {
        _settings = _settings with { DataDirectories = directories };
        _settingsStore.Save(_settings);
    }
}
