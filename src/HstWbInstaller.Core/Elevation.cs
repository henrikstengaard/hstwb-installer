using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;

namespace HstWbInstaller.Core;

/// <summary>
/// Detects administrator privileges and starts the application again with administrator privileges.
/// </summary>
public static class Elevation
{
    private const int WindowsErrorCancelled = 1223;
    private const int PkexecDismissed = 126;

    // pkexec clears the environment. These variables are needed to show a window and to find the .NET runtime.
    private static readonly string[] LinuxEnvironmentVariables = ["DISPLAY", "XAUTHORITY", "DOTNET_ROOT"];

    /// <summary>
    /// True, if the current process runs as administrator on Windows or as root on macOS and Linux.
    /// </summary>
    public static bool IsAdministrator => Environment.IsPrivilegedProcess;

    /// <summary>
    /// Start a new instance of the current application with administrator privileges and the same arguments.
    /// The password is asked for in a dialog, so this is for applications with a window.
    /// The caller must exit the current instance, when the new instance is started.
    /// </summary>
    /// <returns>True, if the new instance is started. False, if the user declined.</returns>
    /// <exception cref="IOException">The new instance could not be started.</exception>
    public static async Task<bool> StartAsAdministratorAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            return StartWithUac();
        }

        if (OperatingSystem.IsMacOS())
        {
            return await StartOnMacOsAsync(GetCurrentCommand());
        }

        if (OperatingSystem.IsLinux())
        {
            return await StartOnLinuxAsync(GetCurrentCommand());
        }

        throw new IOException("Restart as administrator is not supported on this operating system.");
    }

    /// <summary>
    /// Start a new instance of the current application as administrator with the same arguments on Windows.
    /// A console application opens in a new console window.
    /// The caller must exit the current instance, when the new instance is started.
    /// </summary>
    /// <returns>True, if the new instance is started. False, if the user declined.</returns>
    /// <exception cref="IOException">The new instance could not be started.</exception>
    [SupportedOSPlatform("windows")]
    public static bool StartWithUac()
    {
        var command = GetCurrentCommand();

        try
        {
            using var process = Process.Start(new ProcessStartInfo(command[0], command.Skip(1))
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Environment.CurrentDirectory
            });
            return true;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == WindowsErrorCancelled)
        {
            return false;
        }
        catch (Win32Exception e)
        {
            throw new IOException(e.Message, e);
        }
    }

    /// <summary>
    /// Run the current application as root with the same arguments using sudo in the current terminal on macOS and
    /// Linux, and wait until it exits. The caller must release the terminal first, as sudo asks for the password in it,
    /// and exit afterwards.
    /// </summary>
    /// <exception cref="IOException">
    /// Sudo is not installed or didn't grant root privileges, for example because of a wrong password.
    /// </exception>
    [UnsupportedOSPlatform("windows")]
    public static void RunWithSudo()
    {
        // ask for the password first, so a failure isn't mistaken for the exit code of the application
        if (RunInTerminal("sudo", ["-v"]) != 0)
        {
            throw new IOException("sudo did not grant root privileges.");
        }

        // sudo clears the environment, but DOTNET_ROOT can be needed to find the .NET runtime
        RunInTerminal("sudo", ["/usr/bin/env", .. GetEnvironmentArguments(["DOTNET_ROOT"]), .. GetCurrentCommand()]);
    }

    private static int RunInTerminal(string fileName, string[] args)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(fileName, args) { UseShellExecute = false })
                                ?? throw new IOException($"Failed to start '{fileName}'.");
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Win32Exception e)
        {
            throw new IOException(e.Message, e);
        }
    }

    private static string[] GetCurrentCommand()
    {
        var processPath = Environment.ProcessPath ?? throw new IOException("Path of the application is unknown.");
        var args = Environment.GetCommandLineArgs();

        // first argument is the application dll, which is only needed when it's started with "dotnet <dll>"
        var isDotnetHost = Path.GetFileNameWithoutExtension(processPath)
            .Equals("dotnet", StringComparison.OrdinalIgnoreCase);

        return isDotnetHost
            ? [processPath, Path.GetFullPath(args[0]), .. args.Skip(1)]
            : [processPath, .. args.Skip(1)];
    }

    private static async Task<bool> StartOnMacOsAsync(string[] command)
    {
        var script = AppleScriptQuote(CreateBackgroundScript(command));
        var prompt = AppleScriptQuote($"{AppInfo.Name} wants to restart as administrator.");

        var (exitCode, error) = await RunAsync("/usr/bin/osascript",
            ["-e", $"do shell script {script} with prompt {prompt} with administrator privileges"]);

        // error -128 is user canceled
        return IsStarted(exitCode, error, error.Contains("(-128)"));
    }

    private static async Task<bool> StartOnLinuxAsync(string[] command)
    {
        var variables = GetEnvironmentArguments(LinuxEnvironmentVariables);

        var (exitCode, error) = await RunAsync("pkexec",
            ["/bin/sh", "-c", CreateBackgroundScript(["/usr/bin/env", .. variables, .. command])]);

        return IsStarted(exitCode, error, exitCode == PkexecDismissed);
    }

    /// <summary>
    /// Get the environment variables that are set as NAME=value arguments for env.
    /// </summary>
    private static IEnumerable<string> GetEnvironmentArguments(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            var value = Environment.GetEnvironmentVariable(name);

            // default is .Xauthority in the home directory, which is another directory for root
            if (string.IsNullOrEmpty(value) && name == "XAUTHORITY")
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".Xauthority");
                value = File.Exists(path) ? path : null;
            }

            if (!string.IsNullOrEmpty(value))
            {
                yield return $"{name}={value}";
            }
        }
    }

    private static bool IsStarted(int exitCode, string error, bool isDeclined)
    {
        if (exitCode == 0)
        {
            return true;
        }

        return isDeclined
            ? false
            : throw new IOException(string.IsNullOrEmpty(error) ? $"Failed with exit code {exitCode}." : error);
    }

    /// <summary>
    /// Create a shell script, which starts the command in the background. The shell exits right after, so its
    /// exit code tells if administrator privileges were granted.
    /// </summary>
    private static string CreateBackgroundScript(IEnumerable<string> command) =>
        $"trap '' HUP; {string.Join(" ", command.Select(ShellQuote))} </dev/null >/dev/null 2>&1 &";

    private static async Task<(int ExitCode, string Error)> RunAsync(string fileName, string[] args)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(fileName, args)
            {
                UseShellExecute = false,
                RedirectStandardError = true
            }) ?? throw new IOException($"Failed to start '{fileName}'.");

            var error = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, error.Trim());
        }
        catch (Win32Exception e)
        {
            throw new IOException(e.Message, e);
        }
    }

    private static string ShellQuote(string value) => $"'{value.Replace("'", "'\\''")}'";

    private static string AppleScriptQuote(string value) =>
        $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
}
