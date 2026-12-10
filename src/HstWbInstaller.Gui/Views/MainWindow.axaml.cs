using Avalonia.Controls;
using Avalonia.Platform.Storage;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Gui.ViewModels;

namespace HstWbInstaller.Gui.Views;

public partial class MainWindow : Window, IDialogs
{
    private bool _isQuitConfirmed;
    private bool _isQuitDialogOpen;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Close the window without asking to quit.
    /// </summary>
    public void CloseWithoutConfirm()
    {
        _isQuitConfirmed = true;
        Close();
    }

    public async Task<IReadOnlyList<string>> PickDirectoriesAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Add directory",
            AllowMultiple = true
        });

        // folders without a path are not in the file system, for example a phone
        return folders.Select(folder => folder.TryGetLocalPath()).OfType<string>().ToList();
    }

    public async Task<string?> PickFileAsync(ConfigurationFileType fileType)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = fileType.Title,
            FileTypeFilter = CreateFilters(fileType)
        });

        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> SaveFileAsync(string title, ConfigurationFileType fileType, string suggestedName)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = fileType.Extensions.FirstOrDefault()?.TrimStart('.'),
            FileTypeChoices = CreateFilters(fileType),
            ShowOverwritePrompt = true
        });

        return file?.TryGetLocalPath();
    }

    public Task<int?> AskAsync(string title, string message, params IReadOnlyList<string> buttons) =>
        new ConfirmDialog(title, message, buttons).ShowDialog<int?>(this);

    private static List<FilePickerFileType> CreateFilters(ConfigurationFileType fileType)
    {
        List<FilePickerFileType> filters = [FilePickerFileTypes.All];
        if (fileType.Extensions.Count > 0)
        {
            filters.Insert(0, new FilePickerFileType(fileType.Name)
            {
                // upper and lower case are different on Linux
                Patterns = fileType.Extensions
                    .SelectMany(extension => new[] { $"*{extension}", $"*{extension.ToUpperInvariant()}" })
                    .ToList()
            });
        }

        return filters;
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        // don't hold up the operating system, when it shuts down
        if (e.Cancel || _isQuitConfirmed || e.CloseReason == WindowCloseReason.OSShutdown ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        // closing can't wait for the dialog, so it's cancelled and the window is closed again when confirmed
        e.Cancel = true;
        if (_isQuitDialogOpen)
        {
            return;
        }

        _isQuitDialogOpen = true;
        var isConfirmed = await viewModel.ConfirmQuitAsync();
        _isQuitDialogOpen = false;

        if (isConfirmed)
        {
            CloseWithoutConfirm();
        }
    }
}
