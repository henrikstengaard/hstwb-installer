using System.Reactive;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Data sets of the same type.
/// </summary>
public record DataSetGroupViewModel(string Title, IReadOnlyList<DataSetViewModel> DataSets);

/// <summary>
/// Data set with details, which are shown when it's expanded.
/// </summary>
public class DataSetViewModel : ViewModelBase
{
    private readonly IReadOnlyList<DataSetFileViewModel> _files;
    private bool _isExpanded;

    /// <summary>
    /// Create a view model for a data set, which isn't matched with scanned files yet.
    /// </summary>
    public DataSetViewModel(DataSet dataSet)
        : this(dataSet, Status.None, "The directories are not scanned yet.",
            dataSet.Files.Select(file => new DataSetFileViewModel(file, null)))
    {
    }

    public DataSetViewModel(DataSetMatch match)
        : this(match.DataSet, GetStatus(match.Status), GetReason(match),
            match.Files.Select(file => new DataSetFileViewModel(file.File, file)))
    {
    }

    private DataSetViewModel(DataSet dataSet, Status status, string reason, IEnumerable<DataSetFileViewModel> files)
    {
        Id = dataSet.Id;
        Type = dataSet.Type;
        Title = dataSet.Title;
        Description = dataSet.Description;
        Status = status;
        Reason = reason;
        _files = files.ToList();
        ToggleCommand = ReactiveCommand.Create(() => { IsExpanded = !IsExpanded; });
    }

    public string Id { get; }
    public DataSetType Type { get; }
    public string Title { get; }
    public string Description { get; }
    public Status Status { get; }

    /// <summary>
    /// Why the data set has its status.
    /// </summary>
    public string Reason { get; }

    public bool IsMatching => Status is Status.Valid or Status.Warning;

    /// <summary>
    /// Files in the data set. Empty when collapsed, so controls are only created for files that are shown.
    /// </summary>
    public IReadOnlyList<DataSetFileViewModel> Files => IsExpanded ? _files : [];

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            this.RaiseAndSetIfChanged(ref _isExpanded, value);
            this.RaisePropertyChanged(nameof(Files));
        }
    }

    public ReactiveCommand<Unit, Unit> ToggleCommand { get; }

    private static Status GetStatus(DataSetStatus status) => status switch
    {
        DataSetStatus.Valid => Status.Valid,
        DataSetStatus.ValidWithWarning => Status.Warning,
        _ => Status.Error
    };

    private static string GetReason(DataSetMatch match)
    {
        if (match.Files.All(file => file.MatchType == FileMatchType.Missing))
        {
            return "Not valid. None of the files are found.";
        }

        switch (match.Status)
        {
            case DataSetStatus.Valid:
                return "Valid. All files that are found match.";
            case DataSetStatus.ValidWithWarning:
                var filenameCount = match.Files.Count(file => file.MatchType == FileMatchType.Filename);
                return $"Valid, but {CountFiles(filenameCount)} only found by filename. " +
                       "It can be another version or a changed file, which may not work.";
            default:
                var requiredCount = match.Files.Count(file => file.File.Required);
                var missingCount = match.Files.Count(file =>
                    file.File.Required && file.MatchType == FileMatchType.Missing);
                return $"Not valid. {missingCount} of {requiredCount} required files " +
                       $"{(missingCount == 1 ? "is" : "are")} missing.";
        }
    }

    private static string CountFiles(int count) => count == 1 ? "1 file is" : $"{count} files are";
}
