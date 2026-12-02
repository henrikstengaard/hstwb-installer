namespace HstWbInstaller.Core.Settings;

/// <summary>
/// Settings of the current user.
/// </summary>
public record AppSettings
{
    /// <summary>
    /// Directories to scan for Amiga OS and Kickstart rom files.
    /// </summary>
    public IReadOnlyList<string> DataDirectories { get; init; } = [];
}
