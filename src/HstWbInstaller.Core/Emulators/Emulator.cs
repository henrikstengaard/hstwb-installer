using System.Diagnostics;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// An installed emulator.
/// </summary>
/// <param name="Type">Type of the emulator.</param>
/// <param name="Path">Path of the executable file.</param>
/// <param name="Name">Name with the version, if it's known.</param>
public record Emulator(EmulatorType Type, string Path, string Name)
{
    /// <summary>
    /// Create an emulator from its executable file, or its .app directory on macOS.
    /// </summary>
    /// <exception cref="IOException">The file doesn't exist or is not an emulator that can be used.</exception>
    public static Emulator Create(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        if (path.EndsWith(".app", StringComparison.OrdinalIgnoreCase) && Directory.Exists(path))
        {
            path = System.IO.Path.Combine(path, "Contents", "MacOS", "fs-uae");
        }

        if (!File.Exists(path))
        {
            throw new IOException($"The emulator '{path}' doesn't exist.");
        }

        var version = GetVersion(path);
        var filename = System.IO.Path.GetFileNameWithoutExtension(path);
        if (IsName(filename, "winuae") || IsName(filename, "winuae64") || IsName(version?.ProductName, "WinUAE"))
        {
            return OperatingSystem.IsWindows()
                ? new Emulator(EmulatorType.WinUae, path, GetName("WinUAE", path, version))
                : throw new IOException("WinUAE only runs on Windows.");
        }

        return IsName(filename, "fs-uae") || IsName(version?.ProductName, "FS-UAE")
            ? new Emulator(EmulatorType.FsUae, path, GetName("FS-UAE", path, version))
            : throw new IOException($"'{path}' is not WinUAE or FS-UAE.");
    }

    /// <summary>
    /// Get how to start the emulator with a configuration file in its own format.
    /// </summary>
    public ProcessStartInfo CreateStartInfo(string configurationPath)
    {
        string[] arguments = Type == EmulatorType.WinUae ? ["-f", configurationPath] : [configurationPath];

        // FS-UAE writes its log to the terminal, which would be on top of the TUI. The output isn't redirected to
        // this process, as the emulator can still be running when it exits
        var startInfo = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(Path, arguments) { CreateNoWindow = true }
            : new ProcessStartInfo("/bin/sh",
                ["-c", "exec \"$0\" \"$@\" </dev/null >/dev/null 2>&1", Path, .. arguments]);
        startInfo.UseShellExecute = false;
        startInfo.WorkingDirectory = System.IO.Path.GetDirectoryName(Path)!;
        return startInfo;
    }

    private static bool IsName(string? value, string name) =>
        string.Equals(value?.Trim(), name, StringComparison.OrdinalIgnoreCase);

    private static FileVersionInfo? GetVersion(string path)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetName(string name, string path, FileVersionInfo? version)
    {
        // only Windows executables have a version
        if (version is { FileMajorPart: > 0 })
        {
            name = $"{name} {version.FileMajorPart}.{version.FileMinorPart}.{version.FileBuildPart}";
        }

        return path.Contains("Amiga Forever", StringComparison.OrdinalIgnoreCase) ? $"{name} (Amiga Forever)" : name;
    }
}
