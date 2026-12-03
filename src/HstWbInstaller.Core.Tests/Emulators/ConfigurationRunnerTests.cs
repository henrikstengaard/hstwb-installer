using System.Diagnostics;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.Tests.Emulators;

public sealed class ConfigurationRunnerTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly ConfigurationStore _store;
    private readonly ConfigurationEditor _editor;
    private readonly List<Emulator> _installed = [];
    private readonly List<ProcessStartInfo> _started = [];
    private Task<int> _process = Task.FromResult(0);

    public ConfigurationRunnerTests()
    {
        _store = new ConfigurationStore(_directory.GetPath("configurations"));
        _editor = new ConfigurationEditor(_store);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void NothingCanRunWithoutConfigurationsAndEmulators()
    {
        var runner = CreateRunner();
        runner.Refresh();

        Assert.Null(runner.ConfigurationName);
        Assert.Null(runner.Emulator);
        Assert.Empty(runner.GetWarnings());
        Assert.False(runner.CanRun);
    }

    [Fact]
    public void FirstConfigurationAndEmulatorAreSelected()
    {
        Save("B", "A");
        Install("1");
        Install("2");

        var runner = CreateRunner();
        runner.Refresh();

        Assert.Equal("A", runner.ConfigurationName);
        Assert.Equal(_installed[0], runner.Emulator);
        Assert.True(runner.CanRun);
    }

    [Fact]
    public void SelectionIsSaved()
    {
        Save("A", "B");
        Install("1");
        var other = _directory.Write("", "other", "fs-uae");
        var runner = CreateRunner();
        runner.Refresh();

        runner.SelectConfiguration("B");
        runner.SelectEmulator(other);

        var next = CreateRunner();
        next.Refresh();
        Assert.Equal("B", next.ConfigurationName);
        Assert.Equal(other, next.Emulator?.Path);
        Assert.Equal(2, next.Emulators.Count);
    }

    [Fact]
    public void SelectionThatIsGoneIsReplaced()
    {
        Save("A", "B");
        Install("1");
        var other = _directory.Write("", "other", "fs-uae");
        var runner = CreateRunner();
        runner.Refresh();
        runner.SelectConfiguration("B");
        runner.SelectEmulator(other);

        _store.Delete("B");
        File.Delete(other);
        runner.Refresh();

        Assert.Equal("A", runner.ConfigurationName);
        Assert.Equal(_installed, runner.Emulators);
        Assert.Equal(_installed[0], runner.Emulator);
    }

    [Fact]
    public void FileThatIsNotAnEmulatorIsNotSelected()
    {
        Install("1");
        var runner = CreateRunner();
        runner.Refresh();

        Assert.Throws<IOException>(() => runner.SelectEmulator(_directory.Write("", "notepad.exe")));

        Assert.Equal(_installed[0], runner.Emulator);
    }

    [Fact]
    public void ConfigurationIsSelectedWhenItIsOpened()
    {
        Save("A", "B", "C");
        _editor.Open("B");
        var runner = CreateRunner();
        runner.Refresh();
        Assert.Equal("B", runner.ConfigurationName);

        // another one is kept, until a configuration is opened again
        runner.SelectConfiguration("A");
        runner.Refresh();
        Assert.Equal("A", runner.ConfigurationName);

        _editor.Open("C");
        runner.Refresh();
        Assert.Equal("C", runner.ConfigurationName);
    }

    [Fact]
    public void OnlyChangesInTheSelectedConfigurationAreUnsavedChanges()
    {
        Save("A", "B");
        _editor.Open("B");
        var runner = CreateRunner();
        runner.Refresh();
        Assert.False(runner.HasUnsavedChanges);

        _editor.Update(configuration => configuration with { Description = "changed" });
        Assert.True(runner.HasUnsavedChanges);

        runner.SelectConfiguration("A");
        Assert.False(runner.HasUnsavedChanges);
    }

    [Fact]
    public void EmulatorsWithTheSameNameHaveTheirDirectory()
    {
        Install("1");
        Install("2");
        var runner = CreateRunner();
        runner.Refresh();

        Assert.Equal(
            [$"FS-UAE in {_directory.GetPath("1")}", $"FS-UAE in {_directory.GetPath("2")}"],
            runner.GetEmulatorNames());
    }

    [Fact]
    public void WarningsAreFromTheConfigurationAndTheEmulator()
    {
        _store.Save("A", ConfigurationRules.Create(AmigaModel.A1200) with
        {
            CdRoms = [new CdRomDrive(), new CdRomDrive()]
        });
        Install("1");
        var runner = CreateRunner();
        runner.Refresh();

        var warnings = runner.GetWarnings();

        Assert.Contains(warnings, warning => warning.Contains("Kickstart"));
        Assert.Contains(warnings, warning => warning.Contains("one cd-rom drive"));
    }

    [Fact]
    public async Task RunStartsTheEmulatorWithTheSavedConfiguration()
    {
        Save("My Amiga");
        Install("1");
        _editor.Open("My Amiga");
        _editor.Update(configuration => configuration with { Model = AmigaModel.A500 });
        var process = new TaskCompletionSource<int>();
        _process = process.Task;
        var runner = CreateRunner();
        runner.Refresh();

        var run = runner.RunAsync();

        var path = _directory.GetPath("emulators", "My Amiga.fs-uae");
        Assert.Equal(path, Assert.Single(_started).ArgumentList[^1]);
        Assert.Contains("amiga_model = A1200", await File.ReadAllTextAsync(path));
        Assert.True(runner.IsRunning);
        Assert.False(runner.CanRun);

        process.SetResult(3);
        Assert.Equal(3, await run);
        Assert.True(runner.CanRun);
    }

    [Fact]
    public async Task RunCanBeTriedAgainWhenItFails()
    {
        Save("A");
        Install("1");
        _process = Task.FromException<int>(new IOException("failed"));
        var runner = CreateRunner();
        runner.Refresh();

        await Assert.ThrowsAsync<IOException>(runner.RunAsync);
        Assert.True(runner.CanRun);

        // a configuration that is deleted after it was selected
        _store.Delete("A");
        await Assert.ThrowsAsync<IOException>(runner.RunAsync);
        Assert.Single(_started);
    }

    private ConfigurationRunner CreateRunner() => new(new SettingsStore(_directory.GetPath("settings.json")), _editor,
        _directory.GetPath("emulators"), () => _installed.ToList(), startInfo =>
        {
            _started.Add(startInfo);
            return _process;
        });

    private void Save(params IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            _store.Save(name, ConfigurationRules.Create(AmigaModel.A1200));
        }
    }

    private void Install(string directory) =>
        _installed.Add(Emulator.Create(_directory.Write("", directory, "fs-uae")));
}
