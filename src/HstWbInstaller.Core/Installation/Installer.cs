using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// The saved configuration, the disk in it and the script to install with.
/// </summary>
public class Installer
{
    /// <summary>
    /// Name of the volume with the partition the Amiga boots from.
    /// </summary>
    public const string SystemVolumeName = "SYSTEMDIR";

    /// <summary>
    /// Name of the volume with the files of the script.
    /// </summary>
    public const string InstallVolumeName = "INSTALLDIR";

    private const string FilesDirectoryName = "files";
    private const string SharedDirectoryName = "shared";

    private readonly SettingsStore _settingsStore;
    private readonly ConfigurationEditor _editor;
    private readonly DataLibrary _library;
    private readonly ConfigurationRunner _runner;
    private readonly string _scriptsDirectory;
    private readonly string _userScriptsDirectory;
    private readonly Dictionary<(string ScriptId, string OptionId), string> _choices = [];
    private string? _lastOpenName;
    private CancellationTokenSource? _cancellation;
    private Task _installation = Task.CompletedTask;
    private string? _targetError;
    private string? _configurationError;

    /// <summary>
    /// Create an installer with the scripts of the application and the current user.
    /// </summary>
    public Installer(SettingsStore settingsStore, ConfigurationEditor editor, DataLibrary library,
        ConfigurationRunner runner)
        : this(settingsStore, editor, library, runner, AppPaths.InstallScriptsDirectory,
            AppPaths.UserInstallScriptsDirectory)
    {
    }

    /// <param name="settingsStore">Settings with the selected configuration.</param>
    /// <param name="editor">Saved configurations, and the one that is open.</param>
    /// <param name="library">Files to install.</param>
    /// <param name="runner">Runs configurations, which can't be done while installing.</param>
    /// <param name="scriptsDirectory">Directory with the scripts of the application and the shared ones.</param>
    /// <param name="userScriptsDirectory">Directory with the user's own scripts.</param>
    public Installer(SettingsStore settingsStore, ConfigurationEditor editor, DataLibrary library,
        ConfigurationRunner runner, string scriptsDirectory, string userScriptsDirectory)
    {
        _settingsStore = settingsStore;
        _editor = editor;
        _library = library;
        _runner = runner;
        _scriptsDirectory = scriptsDirectory;
        _userScriptsDirectory = userScriptsDirectory;
    }

    public IReadOnlyList<string> ConfigurationNames { get; private set; } = [];

    /// <summary>
    /// Name of the selected configuration. Null, if none are saved.
    /// </summary>
    public string? ConfigurationName { get; private set; }

    /// <summary>
    /// The disk images in the selected configuration.
    /// </summary>
    public IReadOnlyList<Disk> Disks { get; private set; } = [];

    /// <summary>
    /// The selected disk image. Null, if the configuration has none.
    /// </summary>
    public Disk? Disk { get; private set; }

    public IReadOnlyList<InstallScript> Scripts { get; private set; } = [];

    /// <summary>
    /// Why some scripts could not be loaded.
    /// </summary>
    public IReadOnlyList<string> ScriptErrors { get; private set; } = [];

    /// <summary>
    /// The selected script. Null, if there are none.
    /// </summary>
    public InstallScript? Script { get; private set; }

    public bool IsInstalling => _runner.IsInstalling;

    public bool CanInstall => !IsInstalling && GetProblems().Count == 0;

    /// <summary>
    /// The partitions of the selected disk image. Null, if it can't be installed to.
    /// </summary>
    public InstallTarget? Target { get; private set; }

    private DataSetMatch? DataSetMatch => Script is null
        ? null
        : _library.Matches.FirstOrDefault(match =>
            match.DataSet.Id.Equals(Script.DataSet, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Read the scripts, the names of the saved configurations and the selected disk.
    /// A configuration that is opened since the last time is selected.
    /// </summary>
    /// <exception cref="IOException">The configurations can't be read.</exception>
    public void Refresh()
    {
        // what is selected can't be changed while it's used
        if (IsInstalling)
        {
            return;
        }

        var (scripts, errors) = InstallScriptLoader.Load([_scriptsDirectory, _userScriptsDirectory]);
        Scripts = scripts;
        ScriptErrors = errors;
        Script = scripts.FirstOrDefault(script => script.Id == Script?.Id) ?? scripts.FirstOrDefault();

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
                _settingsStore.Current.InstallConfiguration, ConfigurationNames.FirstOrDefault()
            ];
            ConfigurationName = names.FirstOrDefault(name => name is not null && ConfigurationNames.Contains(name));
            _lastOpenName = openName;
            RefreshDisks();
        }
    }

    /// <exception cref="IOException">The settings can't be saved. The configuration is still selected.</exception>
    public void SelectConfiguration(string name)
    {
        CheckNotInstalling();
        ConfigurationName = name;
        RefreshDisks();
        _settingsStore.Update(settings => settings with { InstallConfiguration = name });
    }

    public void SelectDisk(int index)
    {
        CheckNotInstalling();
        Disk = Disks[index];
        RefreshTarget();
    }

    public void SelectScript(int index)
    {
        CheckNotInstalling();
        Script = Scripts[index];
    }

    /// <summary>
    /// Get the index of the selected choice for an option of the selected script.
    /// </summary>
    public int GetChoiceIndex(InstallOption option)
    {
        var id = _choices.GetValueOrDefault((Script!.Id, option.Id));
        return Math.Max(0, option.Choices.ToList().FindIndex(choice => choice.Id == id));
    }

    public void SelectChoice(InstallOption option, int index)
    {
        CheckNotInstalling();
        _choices[(Script!.Id, option.Id)] = option.Choices[index].Id;
    }

    /// <summary>
    /// Get what has to be fixed before it can be installed.
    /// </summary>
    public IReadOnlyList<string> GetProblems()
    {
        var problems = new List<string>();

        if (Script is null)
        {
            problems.Add("There are no install scripts.");
        }
        else if (GetFilesProblem(Script) is { } filesProblem)
        {
            problems.Add(filesProblem);
        }

        if (ConfigurationName is null)
        {
            problems.Add("Create a configuration with a hard disk image on the Configuration page and save it.");
        }
        else if (_configurationError is not null)
        {
            problems.Add(_configurationError);
        }
        else if (Disk is null)
        {
            problems.Add("The configuration has no hard disk image. Add one on the Configuration page and save it.");
        }
        else if (Disk.ReadOnly)
        {
            problems.Add("The disk is read only in the configuration.");
        }
        else if (_targetError is not null)
        {
            problems.Add(_targetError);
        }

        return problems;
    }

    /// <summary>
    /// Get what the user should know before installing.
    /// </summary>
    public IReadOnlyList<string> GetWarnings()
    {
        var warnings = new List<string>(ScriptErrors);

        if (DataSetMatch is { Status: DataSetStatus.ValidWithWarning })
        {
            warnings.Add($"Some files for {Script!.Title} are only found by filename and could be other versions. " +
                         "See the Data page.");
        }

        if (_editor.IsModified && _editor.SavedName is not null && _editor.SavedName == ConfigurationName)
        {
            warnings.Add("The configuration has changes that aren't saved. They are not used.");
        }

        if (Target is { IsPiStorm: true })
        {
            warnings.Add("The disk is for a PiStorm. Write it to an SD card to use it. " +
                         "WinUAE and FS-UAE may not be able to start it.");
        }

        return warnings;
    }

    /// <summary>
    /// Install to the selected disk. The disk is only partly installed, if it fails or is stopped.
    /// </summary>
    /// <param name="log">Receives what is done, one line at a time.</param>
    /// <exception cref="IOException">It can't be installed, or it fails.</exception>
    /// <exception cref="OperationCanceledException">The installation is stopped.</exception>
    public async Task InstallAsync(IProgress<string>? log = null)
    {
        CheckNotInstalling();
        if (_runner.IsRunning)
        {
            throw new IOException("Close the emulator before installing, as it can use the same disk.");
        }

        // the disk can be changed since it was selected
        RefreshTarget();
        if (GetProblems() is [var problem, ..])
        {
            throw new IOException(problem);
        }

        var script = Script!;
        var target = Target!;
        var dataSet = DataSetMatch!;
        var options = script.Options.ToDictionary(option => option.Id,
            option => option.Choices[GetChoiceIndex(option)].Id);

        try
        {
            await RunAsync(token =>
            {
                Install(script, target, dataSet, options, log, token);
                return Task.CompletedTask;
            });
        }
        catch (IOException e)
        {
            throw new IOException($"{e.Message}{Environment.NewLine}The disk is only partly installed.", e);
        }
    }

    /// <summary>
    /// Stop the installation, and wait until the disk is written and closed.
    /// </summary>
    public async Task StopAsync()
    {
        _cancellation?.Cancel();

        // the one who installs gets the errors. Don't continue on the UI thread, as it can be blocked while it waits
        await _installation.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>
    /// Run work on another thread, which can be stopped with <see cref="StopAsync"/>. The emulator can't run meanwhile.
    /// </summary>
    private async Task RunAsync(Func<CancellationToken, Task> work)
    {
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _runner.IsInstalling = true;
        try
        {
            _installation = Task.Run(() => work(cancellation.Token));
            await _installation;
        }
        finally
        {
            _cancellation = null;
            _runner.IsInstalling = false;
            RefreshTarget();
        }
    }

    private void Install(InstallScript script, InstallTarget target, DataSetMatch dataSet,
        IReadOnlyDictionary<string, string> options, IProgress<string>? log, CancellationToken cancellationToken)
    {
        try
        {
            using var volumes = new AmigaVolumes();
            foreach (var partition in target.Partitions)
            {
                volumes.MountPartitionAsync(partition.DeviceName, target.Path, partition.Number, isReadOnly: false,
                        target.RdbPath)
                    .GetAwaiter().GetResult();
            }

            volumes.MountPartitionAsync(SystemVolumeName, target.Path, target.SystemPartition.Number, isReadOnly: false,
                    target.RdbPath)
                .GetAwaiter().GetResult();

            var filesDirectory = Path.Combine(script.Directory, FilesDirectoryName);
            if (Directory.Exists(filesDirectory))
            {
                volumes.MountDirectoryAsync(InstallVolumeName, filesDirectory).GetAwaiter().GetResult();
            }

            var api = new ScriptApi(volumes, target.Partitions.Select(partition => partition.DeviceName).ToList(),
                dataSet, options, log, cancellationToken);
            ScriptRunner.Run(script.Directory, Path.Combine(_scriptsDirectory, SharedDirectoryName), api.AddTo,
                cancellationToken);
        }
        catch (Exception e) when (e is not (IOException or OperationCanceledException))
        {
            // damaged disks can make the file systems throw any exception
            throw new IOException(e.Message, e);
        }
    }

    private string? GetFilesProblem(InstallScript script)
    {
        if (DataSetMatch is not { } match)
        {
            return _library.IsScanned
                ? $"There is no data set with the id '{script.DataSet}'."
                : $"Searching for the files for {script.Title}.";
        }

        if (match.Status != DataSetStatus.Invalid)
        {
            return null;
        }

        var missing = match.Files
            .Where(file => file.File.Required && file.MatchType == FileMatchType.Missing)
            .Select(file => file.File.Name)
            .ToList();
        return missing.Count == 0 || missing.Count == match.Files.Count(file => file.File.Required)
            ? $"The files for {script.Title} are not found. Add the directory with them on the Data page."
            : $"Some files for {script.Title} are missing: {string.Join(", ", missing)}. " +
              "Add the directory with them on the Data page.";
    }

    private void RefreshDisks()
    {
        var path = Disk?.Path;
        Disks = [];
        _configurationError = null;

        if (ConfigurationName is not null)
        {
            try
            {
                Disks = _editor.Load(ConfigurationName).Disks.Where(disk => disk.Type == DiskType.Image).ToList();
            }
            catch (IOException e)
            {
                _configurationError = e.Message;
            }
        }

        Disk = Disks.FirstOrDefault(disk => disk.Path == path) ?? Disks.FirstOrDefault();
        RefreshTarget();
    }

    private void RefreshTarget()
    {
        Target = null;
        _targetError = null;

        if (Disk is null)
        {
            return;
        }

        try
        {
            Target = InstallTargetReader.Read(Disk.Path);
        }
        catch (IOException e)
        {
            _targetError = e.Message;
        }
    }

    private void CheckNotInstalling()
    {
        if (IsInstalling)
        {
            throw new InvalidOperationException("It's already installing.");
        }
    }
}
