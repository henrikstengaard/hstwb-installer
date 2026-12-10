namespace HstWbInstaller.Core;

/// <summary>
/// Directories and files used by the application.
/// </summary>
public static class AppPaths
{
    private const string DataSetsDirectoryName = "data-sets";
    private const string InstallScriptsDirectoryName = "install-scripts";

    /// <summary>
    /// Directory with settings and data of the current user. It may not exist.
    /// </summary>
    public static string UserDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify),
        AppInfo.Name);

    public static string SettingsFile { get; } = Path.Combine(UserDirectory, "settings.json");

    /// <summary>
    /// Directory with the data sets that come with the application.
    /// </summary>
    public static string DataSetsDirectory { get; } = Path.Combine(AppContext.BaseDirectory, DataSetsDirectoryName);

    /// <summary>
    /// Directory with the user's own data sets.
    /// </summary>
    public static string UserDataSetsDirectory { get; } = Path.Combine(UserDirectory, DataSetsDirectoryName);

    /// <summary>
    /// Directory with the install scripts that come with the application.
    /// </summary>
    public static string InstallScriptsDirectory { get; } =
        Path.Combine(AppContext.BaseDirectory, InstallScriptsDirectoryName);

    /// <summary>
    /// Directory with the user's own install scripts.
    /// </summary>
    public static string UserInstallScriptsDirectory { get; } =
        Path.Combine(UserDirectory, InstallScriptsDirectoryName);

    /// <summary>
    /// Directory with the user's Amiga configurations.
    /// </summary>
    public static string UserConfigurationsDirectory { get; } = Path.Combine(UserDirectory, "configurations");

    /// <summary>
    /// Directory with the configurations that are written for emulators, when they are started.
    /// </summary>
    public static string UserEmulatorsDirectory { get; } = Path.Combine(UserDirectory, "emulators");

    /// <summary>
    /// Directory with roms that are copied from iso files, so emulators can read them.
    /// </summary>
    public static string UserRomsDirectory { get; } = Path.Combine(UserDirectory, "roms");

    /// <summary>
    /// Directory with Amiga file systems that are downloaded, for example pfs3aio.lha.
    /// </summary>
    public static string UserFileSystemsDirectory { get; } = Path.Combine(UserDirectory, "file-systems");

    /// <summary>
    /// Compares paths the way the file system of the operating system does by default.
    /// </summary>
    internal static StringComparer PathComparer { get; } = OperatingSystem.IsLinux()
        ? StringComparer.Ordinal
        : StringComparer.OrdinalIgnoreCase;
}
