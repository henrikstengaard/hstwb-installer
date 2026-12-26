using Avalonia.Controls;
using Avalonia.Platform.Storage;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Gui.ViewModels;

namespace HstWbInstaller.Gui.Views;

/// <summary>
/// Dialogs owned by a window.
/// </summary>
public class WindowDialogs(Window window) : IDialogs
{
    public async Task<IReadOnlyList<string>> PickDirectoriesAsync()
    {
        var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Add directory",
            AllowMultiple = true
        });

        // folders without a path are not in the file system, for example a phone
        return folders.Select(folder => folder.TryGetLocalPath()).OfType<string>().ToList();
    }

    public async Task<string?> PickFileAsync(ConfigurationFileType fileType)
    {
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = fileType.Title,
            FileTypeFilter = CreateFilters(fileType)
        });

        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> SaveFileAsync(string title, ConfigurationFileType fileType, string suggestedName)
    {
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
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
        new ConfirmDialog(title, message, buttons).ShowDialog<int?>(window);

    public Task ShowDiskFormatAsync(DiskFormatViewModel viewModel) =>
        new DiskFormatDialog(viewModel).ShowDialog(window);

    public Task ShowDiskSettingsAsync(DiskSettingsViewModel viewModel) =>
        new DiskSettingsDialog(viewModel).ShowDialog(window);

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
}
