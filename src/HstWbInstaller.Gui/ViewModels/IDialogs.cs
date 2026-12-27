using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Dialogs for the view models, so they don't depend on the window.
/// </summary>
public interface IDialogs
{
    /// <summary>
    /// Ask the user for directories. Returns none, if the user cancels.
    /// </summary>
    Task<IReadOnlyList<string>> PickDirectoriesAsync();

    /// <summary>
    /// Ask the user for a file. Returns null, if the user cancels.
    /// </summary>
    Task<string?> PickFileAsync(ConfigurationFileType fileType);

    /// <summary>
    /// Ask the user where to save a new file. The user is asked before an existing file is replaced.
    /// Returns null, if the user cancels.
    /// </summary>
    /// <param name="title">Title of the dialog.</param>
    /// <param name="fileType">Type of the file. Its first extension is used, if the user leaves it out.</param>
    /// <param name="suggestedName">Name of the file to begin with.</param>
    Task<string?> SaveFileAsync(string title, ConfigurationFileType fileType, string suggestedName);

    /// <summary>
    /// Ask the user a question. Returns the index of the clicked button, or null if the dialog is closed.
    /// The first button is the default and the last cancels.
    /// </summary>
    Task<int?> AskAsync(string title, string message, params IReadOnlyList<string> buttons);

    /// <summary>
    /// Show a dialog that creates a disk image, or partitions and formats one, until the user closes it.
    /// </summary>
    Task ShowDiskFormatAsync(DiskFormatViewModel viewModel);

    /// <summary>
    /// Show a dialog with the settings of a disk, until the user closes it.
    /// </summary>
    Task ShowDiskSettingsAsync(DiskSettingsViewModel viewModel);
}
