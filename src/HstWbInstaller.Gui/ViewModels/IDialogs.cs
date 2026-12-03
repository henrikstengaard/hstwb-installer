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
    /// Ask the user a question. Returns the index of the clicked button, or null if the dialog is closed.
    /// The first button is the default and the last cancels.
    /// </summary>
    Task<int?> AskAsync(string title, string message, params IReadOnlyList<string> buttons);
}
