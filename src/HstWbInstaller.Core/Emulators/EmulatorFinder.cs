using static System.Environment;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// Finds emulators where they are normally installed.
/// </summary>
public static class EmulatorFinder
{
    public static IReadOnlyList<Emulator> Find() => Find(GetCandidates());

    /// <summary>
    /// Find the first file that exists in each group of paths.
    /// </summary>
    public static IReadOnlyList<Emulator> Find(IEnumerable<IReadOnlyList<string>> candidates) => candidates
        .Select(paths => paths.FirstOrDefault(File.Exists))
        .OfType<string>()
        .Distinct(AppPaths.PathComparer)
        .Select(Emulator.Create)
        .ToList();

    private static IEnumerable<IReadOnlyList<string>> GetCandidates()
    {
        if (OperatingSystem.IsWindows())
        {
            return GetWindowsCandidates();
        }

        // an application that isn't started from a terminal can have a short PATH on macOS
        string[] directories =
        [
            .. (GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator),
            "/usr/local/bin", "/opt/homebrew/bin", "/usr/bin", "/usr/games", "/snap/bin"
        ];

        // the same directory can be there with several names, so only the first one is used
        IReadOnlyList<string> commands = directories
            .Where(Path.IsPathRooted)
            .Select(directory => Path.Combine(directory, "fs-uae"))
            .ToList();

        return OperatingSystem.IsMacOS()
            ?
            [
                GetMacOsPaths("/Applications"),
                GetMacOsPaths(Path.Combine(GetFolderPath(SpecialFolder.UserProfile), "Applications")),
                commands
            ]
            : [commands];
    }

    private static IReadOnlyList<string> GetMacOsPaths(string directory) =>
        [Path.Combine(directory, "FS-UAE.app", "Contents", "MacOS", "fs-uae")];

    private static IEnumerable<IReadOnlyList<string>> GetWindowsCandidates()
    {
        foreach (var programFiles in GetDirectories(SpecialFolder.ProgramFiles, SpecialFolder.ProgramFilesX86))
        {
            yield return GetWinUaePaths(Path.Combine(programFiles, "WinUAE"));
            yield return GetWinUaePaths(Path.Combine(programFiles, "Cloanto", "Amiga Forever", "WinUAE"));
        }

        // FS-UAE is installed in the same directory as its data
        foreach (var directory in GetDirectories(SpecialFolder.MyDocuments, SpecialFolder.UserProfile,
                     SpecialFolder.LocalApplicationData))
        {
            var fsUae = Path.Combine(directory, "FS-UAE");
            yield return
            [
                Path.Combine(fsUae, "Windows", "x86-64", "fs-uae.exe"),
                Path.Combine(fsUae, "FS-UAE", "Windows", "x86-64", "fs-uae.exe"),
                Path.Combine(fsUae, "System", "FS-UAE", "Windows", "x86-64", "fs-uae.exe"),
                Path.Combine(fsUae, "fs-uae.exe")
            ];
        }
    }

    // the 64-bit version is preferred, when both are installed
    private static IReadOnlyList<string> GetWinUaePaths(string directory) =>
    [
        Path.Combine(directory, "winuae64.exe"),
        Path.Combine(directory, "winuae.exe")
    ];

    private static IEnumerable<string> GetDirectories(params IEnumerable<SpecialFolder> folders) =>
        folders.Select(folder => GetFolderPath(folder)).Where(directory => directory.Length > 0);
}
