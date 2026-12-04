namespace HstWbInstaller.Core.Settings;

/// <summary>
/// Settings of the current user.
/// </summary>
public record AppSettings
{
    /// <summary>
    /// Directories to scan for Amiga OS and rom files.
    /// </summary>
    public IReadOnlyList<string> DataDirectories { get; init; } = [];

    /// <summary>
    /// Executable file of the emulator to run configurations in. Null, if it isn't selected.
    /// </summary>
    public string? Emulator { get; init; }

    /// <summary>
    /// Name of the configuration to run. Null, if it isn't selected.
    /// </summary>
    public string? RunConfiguration { get; init; }

    /// <summary>
    /// Name of the configuration to install to. Null, if it isn't selected.
    /// </summary>
    public string? InstallConfiguration { get; init; }
}
