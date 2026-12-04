using System.ComponentModel;
using System.Diagnostics;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// The saved configuration and the emulator to run it in.
/// </summary>
public class ConfigurationRunner
{
    private readonly SettingsStore _settingsStore;
    private readonly ConfigurationEditor _editor;
    private readonly string _directory;
    private readonly Func<IReadOnlyList<Emulator>> _findEmulators;
    private readonly Func<ProcessStartInfo, Task<int>> _runProcess;
    private string? _lastOpenName;

    /// <summary>
    /// Create a runner with the installed emulators.
    /// </summary>
    public ConfigurationRunner(SettingsStore settingsStore, ConfigurationEditor editor)
        : this(settingsStore, editor, AppPaths.UserEmulatorsDirectory, EmulatorFinder.Find, RunProcessAsync)
    {
    }

    /// <param name="settingsStore">Settings with the selected emulator and configuration.</param>
    /// <param name="editor">Saved configurations, and the one that is open.</param>
    /// <param name="directory">Directory to write the configurations of the emulators to.</param>
    /// <param name="findEmulators">Finds the installed emulators.</param>
    /// <param name="runProcess">Starts a process, waits until it exits and returns its exit code.</param>
    public ConfigurationRunner(SettingsStore settingsStore, ConfigurationEditor editor, string directory,
        Func<IReadOnlyList<Emulator>> findEmulators, Func<ProcessStartInfo, Task<int>> runProcess)
    {
        _settingsStore = settingsStore;
        _editor = editor;
        _directory = directory;
        _findEmulators = findEmulators;
        _runProcess = runProcess;
    }

    public IReadOnlyList<string> ConfigurationNames { get; private set; } = [];

    /// <summary>
    /// Name of the selected configuration. Null, if none are saved.
    /// </summary>
    public string? ConfigurationName { get; private set; }

    /// <summary>
    /// The installed emulators, and the selected one if it's another.
    /// </summary>
    public IReadOnlyList<Emulator> Emulators { get; private set; } = [];

    /// <summary>
    /// The selected emulator. Null, if none are found.
    /// </summary>
    public Emulator? Emulator { get; private set; }

    /// <summary>
    /// True, until the emulator exits. Only one is run at a time, as two can't use the same disks.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// True, while the installer writes to the disks of a configuration. They can't be used by an emulator then.
    /// </summary>
    public bool IsInstalling { get; internal set; }

    public bool CanRun => ConfigurationName is not null && Emulator is not null && !IsRunning;

    /// <summary>
    /// True, if the selected configuration is open with changes that aren't saved. They are not used when it's run.
    /// </summary>
    public bool HasUnsavedChanges => _editor.IsModified && _editor.SavedName == ConfigurationName;

    /// <summary>
    /// Get the names of the emulators. The ones with the same name also have their directory.
    /// </summary>
    public IReadOnlyList<string> GetEmulatorNames() => Emulators
        .Select(emulator => Emulators.Count(other => other.Name == emulator.Name) == 1
            ? emulator.Name
            : $"{emulator.Name} in {Path.GetDirectoryName(emulator.Path)}")
        .ToList();

    /// <summary>
    /// Find emulators and read the names of the saved configurations.
    /// A configuration that is opened since the last time is selected.
    /// </summary>
    /// <exception cref="IOException">The configurations can't be read.</exception>
    public void Refresh()
    {
        RefreshEmulators();

        ConfigurationNames = [];
        try
        {
            ConfigurationNames = _editor.GetSavedNames();
        }
        finally
        {
            var openName = _editor.SavedName;
            string?[] names =
            [
                openName != _lastOpenName ? openName : null, ConfigurationName,
                _settingsStore.Current.RunConfiguration, ConfigurationNames.FirstOrDefault()
            ];
            ConfigurationName = names.FirstOrDefault(name => name is not null && ConfigurationNames.Contains(name));
            _lastOpenName = openName;
        }
    }

    /// <exception cref="IOException">The settings can't be saved. The configuration is still selected.</exception>
    public void SelectConfiguration(string name)
    {
        ConfigurationName = name;
        _settingsStore.Update(settings => settings with { RunConfiguration = name });
    }

    /// <summary>
    /// Select an installed emulator or any other one.
    /// </summary>
    /// <param name="path">Executable file of the emulator.</param>
    /// <exception cref="IOException">
    /// It's not an emulator that can be used, or the settings can't be saved. It's still selected in the last case.
    /// </exception>
    public void SelectEmulator(string path)
    {
        var emulator = Emulator.Create(path);
        try
        {
            _settingsStore.Update(settings => settings with { Emulator = emulator.Path });
        }
        finally
        {
            RefreshEmulators();
        }
    }

    /// <summary>
    /// Get what can stop the selected configuration from working, and what the selected emulator doesn't support.
    /// </summary>
    /// <exception cref="IOException">The configuration can't be loaded.</exception>
    public IReadOnlyList<string> GetWarnings()
    {
        if (ConfigurationName is null)
        {
            return [];
        }

        var configuration = ConfigurationRules.Normalize(_editor.Load(ConfigurationName));
        var warnings = ConfigurationRules.GetWarnings(configuration);
        return Emulator is null
            ? warnings
            : [.. warnings, .. EmulatorConfiguration.Create(Emulator.Type, configuration).Warnings];
    }

    /// <summary>
    /// Run the selected configuration as it's saved, and wait until the emulator exits.
    /// The emulator keeps running, if the application exits first.
    /// </summary>
    /// <returns>Exit code of the emulator.</returns>
    /// <exception cref="IOException">
    /// The configuration can't be converted, the emulator can't be started, or the installer is using the disks.
    /// </exception>
    public async Task<int> RunAsync()
    {
        if (!CanRun)
        {
            throw new InvalidOperationException("There is nothing to run, or an emulator is already running.");
        }

        if (IsInstalling)
        {
            throw new IOException("Wait until the installation is done, as it uses the disks.");
        }

        IsRunning = true;
        try
        {
            return await _runProcess(Emulator!.CreateStartInfo(WriteConfiguration(Emulator.Type, ConfigurationName!)));
        }
        finally
        {
            IsRunning = false;
        }
    }

    private string WriteConfiguration(EmulatorType type, string name)
    {
        var configuration = EmulatorConfiguration.Create(type, _editor.Load(name));
        try
        {
            Directory.CreateDirectory(_directory);
        }
        catch (UnauthorizedAccessException e)
        {
            throw new IOException(e.Message, e);
        }

        // FS-UAE has a directory with saved states for each filename
        var path = Path.Combine(_directory, name + EmulatorConfiguration.GetFileExtension(type));
        configuration.Save(path);
        return path;
    }

    private void RefreshEmulators()
    {
        var emulators = _findEmulators();
        var selectedPath = _settingsStore.Current.Emulator;
        var selected = emulators.FirstOrDefault(emulator => AppPaths.PathComparer.Equals(emulator.Path, selectedPath));

        if (selected is null && selectedPath is not null)
        {
            try
            {
                selected = Emulator.Create(selectedPath);
                emulators = [.. emulators, selected];
            }
            catch (IOException)
            {
                // it's removed since it was selected
            }
        }

        Emulators = emulators;
        Emulator = selected ?? emulators.FirstOrDefault();
    }

    private static async Task<int> RunProcessAsync(ProcessStartInfo startInfo)
    {
        try
        {
            using var process = Process.Start(startInfo) ??
                                throw new IOException($"Failed to start '{startInfo.FileName}'.");
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        catch (Win32Exception e)
        {
            throw new IOException($"Failed to start '{startInfo.FileName}': {e.Message}", e);
        }
    }
}
