using System.Reactive;
using HstWbInstaller.Core.DataSets;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Directories to scan and the data sets found in them.
/// </summary>
public class DataViewModel : ViewModelBase
{
    private const int MaxErrors = 10;

    private readonly DataLibrary _library;
    private readonly Func<Task<IReadOnlyList<string>>> _pickDirectories;

    private IReadOnlyList<DataSetViewModel> _dataSets;
    private IReadOnlyList<string> _scanErrors;
    private string? _settingsError;
    private CancellationTokenSource? _scanCancellation;
    private bool _isScanStarted;
    private bool _showOnlyMatching;
    private string _statusText = string.Empty;

    /// <param name="library">Directories and data sets.</param>
    /// <param name="pickDirectories">Asks the user for directories. Returns none, if the user cancels.</param>
    public DataViewModel(DataLibrary library, Func<Task<IReadOnlyList<string>>> pickDirectories)
    {
        _library = library;
        _pickDirectories = pickDirectories;
        _settingsError = library.SettingsError;

        var loadResult = library.LoadDataSets();
        _dataSets = loadResult.DataSets.Select(dataSet => new DataSetViewModel(dataSet)).ToList();
        _scanErrors = loadResult.Errors;

        AddDirectoriesCommand = ReactiveCommand.CreateFromTask(AddDirectoriesAsync);
        RemoveDirectoryCommand = ReactiveCommand.Create<string>(directory =>
            ChangeDirectories(() => _library.RemoveDirectory(directory)));
        ScanCommand = ReactiveCommand.Create(StartScan);
        CancelScanCommand = ReactiveCommand.Create(() => { _scanCancellation?.Cancel(); });
    }

    public IReadOnlyList<string> Directories => _library.Directories;

    public bool HasDirectories => Directories.Count > 0;

    /// <summary>
    /// Data sets grouped by type and sorted by title.
    /// </summary>
    public IReadOnlyList<DataSetGroupViewModel> Groups => _dataSets
        .Where(dataSet => !ShowOnlyMatching || dataSet.IsMatching)
        .GroupBy(dataSet => dataSet.Type)
        .OrderBy(group => group.Key)
        .Select(group => new DataSetGroupViewModel(
            group.Key == DataSetType.AmigaOs ? "Amiga OS" : "Kickstart",
            group.OrderBy(dataSet => dataSet.Title, StringComparer.CurrentCultureIgnoreCase).ToList()))
        .ToList();

    public bool HasGroups => _dataSets.Any(dataSet => !ShowOnlyMatching || dataSet.IsMatching);

    public bool ShowOnlyMatching
    {
        get => _showOnlyMatching;
        set
        {
            this.RaiseAndSetIfChanged(ref _showOnlyMatching, value);
            RaiseGroupsChanged();
        }
    }

    public bool IsScanning => _scanCancellation is not null;

    public string StatusText
    {
        get => _statusText;
        private set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    public string? ErrorText
    {
        get
        {
            var errors = _settingsError is null ? _scanErrors : [_settingsError, .. _scanErrors];
            var lines = errors.Take(MaxErrors);
            return string.Join(Environment.NewLine,
                errors.Count > MaxErrors ? lines.Append($"And {errors.Count - MaxErrors} more errors.") : lines);
        }
    }

    public ReactiveCommand<Unit, Unit> AddDirectoriesCommand { get; }
    public ReactiveCommand<string, Unit> RemoveDirectoryCommand { get; }
    public ReactiveCommand<Unit, Unit> ScanCommand { get; }
    public ReactiveCommand<Unit, Unit> CancelScanCommand { get; }

    /// <summary>
    /// Scan when the page is shown the first time.
    /// </summary>
    public void OnShown()
    {
        if (!_isScanStarted)
        {
            StartScan();
        }
    }

    private async Task AddDirectoriesAsync()
    {
        var directories = await _pickDirectories();
        if (directories.Count > 0)
        {
            ChangeDirectories(() => _library.AddDirectories(directories));
        }
    }

    private void ChangeDirectories(Action change)
    {
        try
        {
            change();
            _settingsError = null;
        }
        catch (IOException e)
        {
            _settingsError = e.Message;
        }

        this.RaisePropertyChanged(nameof(Directories));
        this.RaisePropertyChanged(nameof(HasDirectories));
        this.RaisePropertyChanged(nameof(ErrorText));
        StartScan();
    }

    private async void StartScan()
    {
        _isScanStarted = true;

        // a new scan replaces the current one, for example when a directory is added while scanning
        _scanCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _scanCancellation = cancellation;
        this.RaisePropertyChanged(nameof(IsScanning));
        StatusText = "Scanning...";

        var progress = new Progress<ScanProgress>(value =>
        {
            if (_scanCancellation == cancellation)
            {
                StatusText = value.TotalFiles == 0
                    ? $"Searching for files: {value.Path}"
                    : $"Scanning file {value.ScannedFiles + 1} of {value.TotalFiles}: {value.Path}";
            }
        });

        DataLibraryScanResult? result = null;
        try
        {
            result = await _library.ScanAsync(progress, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // keep the sets from the last scan
        }

        if (_scanCancellation != cancellation)
        {
            return;
        }

        _scanCancellation = null;
        this.RaisePropertyChanged(nameof(IsScanning));

        if (result is null)
        {
            StatusText = "Scan cancelled. Scan again to update the sets.";
            return;
        }

        ShowResult(result);
    }

    private void ShowResult(DataLibraryScanResult result)
    {
        var expandedIds = _dataSets.Where(dataSet => dataSet.IsExpanded).Select(dataSet => dataSet.Id).ToHashSet();
        _dataSets = result.Matches
            .Select(match => new DataSetViewModel(match) { IsExpanded = expandedIds.Contains(match.DataSet.Id) })
            .ToList();
        _scanErrors = result.Errors;

        StatusText = $"{_dataSets.Count(dataSet => dataSet.IsMatching)} of {_dataSets.Count} sets match.";
        this.RaisePropertyChanged(nameof(ErrorText));
        RaiseGroupsChanged();
    }

    private void RaiseGroupsChanged()
    {
        this.RaisePropertyChanged(nameof(Groups));
        this.RaisePropertyChanged(nameof(HasGroups));
    }
}
