using System.Reactive;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Setting with the path of a file.
/// </summary>
public class ConfigurationFileViewModel : ViewModelBase
{
    private readonly Func<string?> _getPath;

    /// <param name="title">What the file is.</param>
    /// <param name="pickFile">Asks the user for a file. Returns null, if the user cancels.</param>
    /// <param name="getPath">Gets the path from the configuration.</param>
    /// <param name="setPath">Sets the path in the configuration.</param>
    public ConfigurationFileViewModel(string title, Func<Task<string?>> pickFile, Func<string?> getPath,
        Action<string?> setPath)
    {
        _getPath = getPath;
        Title = title;
        BrowseCommand = ReactiveCommand.CreateFromTask(async () =>
        {
            if (await pickFile() is { } path)
            {
                setPath(path);
            }
        });
        ClearCommand = ReactiveCommand.Create(() => setPath(null));
    }

    public string Title { get; }
    public string? Path => _getPath();
    public bool HasPath => Path is not null;

    public ReactiveCommand<Unit, Unit> BrowseCommand { get; }
    public ReactiveCommand<Unit, Unit> ClearCommand { get; }

    public void Refresh()
    {
        this.RaisePropertyChanged(nameof(Path));
        this.RaisePropertyChanged(nameof(HasPath));
    }
}
