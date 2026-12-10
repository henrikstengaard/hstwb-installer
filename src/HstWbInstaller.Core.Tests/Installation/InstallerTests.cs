using System.Diagnostics;
using System.Text;
using Hst.Amiga.FileSystems;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Installation;
using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.Tests.Installation;

public sealed class InstallerTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly ConfigurationStore _store;
    private readonly SettingsStore _settingsStore;
    private readonly ConfigurationEditor _editor;
    private readonly ConfigurationRunner _runner;
    private readonly TaskCompletionSource<int> _process = new();
    private readonly string _imagePath;
    private readonly LogList _log = new();

    public InstallerTests()
    {
        _store = new ConfigurationStore(_directory.GetPath("configurations"));
        _settingsStore = new SettingsStore(_directory.GetPath("settings.json"));
        _editor = new ConfigurationEditor(_store);
        _imagePath = _directory.GetPath("disk.hdf");

        var emulator = Emulator.Create(_directory.Write("", "emulator", "fs-uae"));
        _runner = new ConfigurationRunner(_settingsStore, _editor, _directory.GetPath("emulators"), () => [emulator],
            (ProcessStartInfo _) => _process.Task);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task ScriptInstallsFilesWithOptions()
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Pfs3, ("DH0", 0, true), ("DH1", 5, true), ("DH2", null, false));
        var installer = await CreateAsync("""
            import { hello } from "./lib/hello.js";
            log(hello(options.color));
            log(volumes.join());
            log(String(adf("optional")));
            const disk = adf("disk");
            copy(`${disk}:#?`, "SYSTEMDIR:", { all: true });
            copy("INSTALLDIR:file.txt", "DH0:");
            """);
        _directory.Write("export const hello = (name) => `Hello ${name}`;", "scripts", "test", "lib", "hello.js");
        _directory.Write("text", "scripts", "test", "files", "file.txt");
        installer.SelectChoice(installer.Script!.Options[0], 1);

        Assert.True(installer.CanInstall, string.Join("\n", installer.GetProblems()));
        Assert.False(installer.Target!.SystemPartition.HasFiles);
        await installer.InstallAsync(_log);

        Assert.Equal(["Hello blue", "DH1,DH0", "null"], _log);
        Assert.True(installer.Target!.SystemPartition.HasFiles);
        Assert.False(installer.IsInstalling);
        Assert.Equal(["S", "S/Startup-Sequence"],
            (await TestDisks.ReadEntriesAsync(_imagePath, "DH1")).Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["file.txt"], (await TestDisks.ReadEntriesAsync(_imagePath, "DH0")).Keys);
    }

    [Theory]
    [InlineData("\nfail('Stopped');", "Stopped (install.js, line 2)")]
    [InlineData("\n\ncopy('DH0:Missing', 'DH0:A');", "'DH0:Missing' doesn't exist. (install.js, line 3)")]
    [InlineData("\nlet a = ;", "(install.js, line 2)")]
    [InlineData("\nmissing();", "missing is not defined (install.js, line 2)")]
    [InlineData("copy('DH0:A', 'DH0:B', { All: true });", "The setting 'All' isn't known. It can be all. (install.js, line 1)")]
    [InlineData("copy('DH0:A');", "'to' must be a text. (install.js, line 1)")]
    [InlineData("iconPos('DH0:A', 1.5);", "'x' must be a whole number")]
    [InlineData("adf('unknown');", "has no file with the id 'unknown'")]
    [InlineData("await Promise.reject(new Error('Rejected'));", "Rejected")]
    [InlineData("function a() { a(); } a();", "")]
    public async Task ErrorInScriptTellsWhere(string script, string expected)
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync(script);

        var exception = await Assert.ThrowsAsync<IOException>(() => installer.InstallAsync());
        Assert.Contains(expected, exception.Message);
        Assert.False(installer.IsInstalling);
    }

    [Theory]
    [InlineData("import './../../secret.js';")]
    [InlineData("import '../secret.js';")]
    [InlineData("import '..\\\\secret.js';")]
    [InlineData("import 'hstwb/../secret.js';")]
    [InlineData("import 'hstwb/../../secret.js';")]
    [InlineData("import 'script/../../secret.js';")]
    [InlineData("await import('../secret.js');")]
    [InlineData("import './secret.json';")]
    [InlineData("import 'fs';")]
    [InlineData("import 'https://example.com/a.js';")]
    [InlineData("System.IO.File.ReadAllText('secret.js');")]
    [InlineData("importNamespace('System.IO');")]
    [InlineData("new Function('return 1')();")]
    [InlineData("log.GetType();")]
    public async Task ScriptOnlyHasItsOwnFilesAndFunctions(string script)
    {
        _directory.Write("log('secret');", "secret.js");
        _directory.Write("log('secret');", "scripts", "secret.js");
        _directory.Write("{}", "scripts", "test", "secret.json");
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync(script);

        await Assert.ThrowsAsync<IOException>(() => installer.InstallAsync(_log));
        Assert.Empty(_log);
    }

    [Fact]
    public async Task ScriptCanHandleErrors()
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync("try { readText('DH0:A'); } catch (e) { log(e.message); }");

        await installer.InstallAsync(_log);
        Assert.Equal(["'DH0:A' doesn't exist."], _log);
    }

    [Theory]
    [InlineData("log('Started'); while (true) { }")]
    [InlineData("log('Started'); while (true) { try { writeText('DH0:A', ''); } catch { } }")]
    public async Task InstallationCanBeCancelled(string script)
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync(script);
        _log.Added = () => _ = installer.StopAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            installer.InstallAsync(_log).WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.False(installer.IsInstalling);
    }

    [Fact]
    public async Task DisksAreUsedByInstallerOrEmulator()
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync("log('Started'); while (true) { }");
        _runner.Refresh();

        var started = new TaskCompletionSource();
        _log.Added = started.SetResult;
        var install = installer.InstallAsync(_log);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await Assert.ThrowsAsync<IOException>(() => _runner.RunAsync());
        await installer.StopAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => install);

        var run = _runner.RunAsync();
        await Assert.ThrowsAsync<IOException>(() => installer.InstallAsync());
        _process.SetResult(0);
        await run;
    }

    [Fact]
    public async Task DiskMustBeReadyForInstallation()
    {
        var installer = await CreateAsync("");
        Assert.Contains("doesn't exist", Assert.Single(installer.GetProblems()));
        Assert.False(installer.CanInstall);

        File.WriteAllBytes(_imagePath, new byte[1024 * 1024]);
        AssertProblem("no Rigid Disk Block");

        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", null, true));
        AssertProblem("no bootable partition");

        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Pfs3, ("DH0", 0, false), ("DH1", null, true));
        AssertProblem("DH0");

        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Pfs3, ("DH0", 0, true), ("DH1", null, false));
        installer.Refresh();
        Assert.Empty(installer.GetProblems());

        Save(new Disk { Type = DiskType.Image, Path = _imagePath, ReadOnly = true });
        AssertProblem("read only");

        Save(new Disk { Type = DiskType.Directory, Path = _directory.Path });
        AssertProblem("no hard disk image");
        return;

        void AssertProblem(string expected)
        {
            installer.Refresh();
            Assert.Contains(expected, Assert.Single(installer.GetProblems()));
        }
    }

    [Fact]
    public async Task MissingFilesAreNamed()
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync("");
        File.Delete(_directory.GetPath("data", "disk.adf"));
        await Library!.ScanAsync();

        Assert.Contains("not found", Assert.Single(installer.GetProblems()));
        await Assert.ThrowsAsync<IOException>(() => installer.InstallAsync());
    }

    [Theory]
    [InlineData(DiskLayout.Rdb)]
    [InlineData(DiskLayout.PiStormMbr)]
    [InlineData(DiskLayout.PiStormGpt)]
    public async Task CreatedDiskIsAddedToConfigurationAndInstalledTo(DiskLayout layout)
    {
        _directory.Write(TestDisks.FileSystem, "file-systems", "pfs3aio.lha");
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync("writeText('SYSTEMDIR:A', 'a');");
        var path = _directory.GetPath("new.hdf");
        var format = new DiskFormat(layout, 4 * DiskPartitioner.Gigabyte, AmigaFileSystem.Pfs3);
        Assert.Empty(installer.GetFormatWarnings(format));

        // the open configuration keeps its changes, which aren't saved
        _editor.Open("Test");
        _editor.Update(configuration => configuration with { Description = "Changed" });

        await installer.CreateDiskAsync(path, format, _log);

        Assert.Contains("Formatting Workbench (DH0)", _log);
        Assert.Equal([_imagePath, path], installer.Disks.Select(disk => disk.Path));
        Assert.Equal(path, installer.Disk!.Path);
        Assert.Equal([_imagePath, path], _store.Load("Test").Disks.Select(disk => disk.Path));
        Assert.Equal([_imagePath, path], _editor.Configuration!.Disks.Select(disk => disk.Path));
        Assert.True(_editor.IsModified);
        Assert.Equal(layout != DiskLayout.Rdb, installer.Target!.IsPiStorm);
        Assert.Equal(layout != DiskLayout.Rdb, installer.GetWarnings().Any(warning => warning.Contains("PiStorm")));

        Assert.True(installer.CanInstall, string.Join("\n", installer.GetProblems()));
        await installer.InstallAsync();
        Assert.True(installer.Target!.SystemPartition.HasFiles);
    }

    [Fact]
    public async Task SelectedDiskIsPartitionedAndFormatted()
    {
        _directory.Write(TestDisks.FileSystem, "file-systems", "pfs3aio.lha");
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync("writeText('SYSTEMDIR:A', 'a');");
        await installer.InstallAsync();
        Assert.True(installer.Target!.SystemPartition.HasFiles);
        Assert.Equal(DiskPartitioner.Gigabyte, installer.GetDefaultFormat().Size);

        await installer.FormatDiskAsync(new DiskFormat(DiskLayout.Rdb, 2 * DiskPartitioner.Gigabyte,
            AmigaFileSystem.Pfs3));

        Assert.Equal(2 * DiskPartitioner.Gigabyte, new FileInfo(_imagePath).Length);
        Assert.Equal(["DH0", "DH1"], installer.Target!.Partitions.Select(partition => partition.DeviceName));
        Assert.False(installer.Target!.SystemPartition.HasFiles);
    }

    [Fact]
    public async Task DiskMustBeReadyForFormatting()
    {
        await TestDisks.CreateImageAsync(_imagePath, TestDisks.Dos3, ("DH0", 0, true));
        var installer = await CreateAsync("");
        var format = new DiskFormat(DiskLayout.Rdb, 2 * DiskPartitioner.Gigabyte, AmigaFileSystem.Pfs3);

        Assert.Contains(installer.GetFormatWarnings(format), warning => warning.Contains("downloaded from Aminet"));
        Assert.Contains("Install disk of Amiga OS 3.1",
            Assert.Single(installer.GetFormatProblems(format with { FileSystem = AmigaFileSystem.Ffs })));
        Assert.Contains("at least 2 GB", Assert.Single(installer.GetFormatProblems(format with { Size = 1 })));
        var exception = await Assert.ThrowsAsync<IOException>(() =>
            installer.CreateDiskAsync(_directory.GetPath("new.txt"), format));
        Assert.Contains(".hdf", exception.Message);

        _runner.Refresh();
        var run = _runner.RunAsync();
        await Assert.ThrowsAsync<IOException>(() => installer.FormatDiskAsync(format));
        _process.SetResult(0);
        await run;

        Save(new Disk { Type = DiskType.Image, Path = _imagePath, ReadOnly = true });
        installer.Refresh();
        Assert.False(installer.CanFormatDisk);
        await Assert.ThrowsAsync<IOException>(() => installer.FormatDiskAsync(format));
        Assert.Single(installer.Target!.Partitions);
    }

    [Theory]
    [InlineData(TestDisks.Dos3, 0, "PAL", "ScreenMode_PAL_640x256.prefs")]
    [InlineData(TestDisks.Pfs3, 1, "NTSC", "ScreenMode_NTSC_640x200.prefs")]
    public async Task AmigaOs31IsInstalled(string fileSystem, int choice, string monitor, string screenMode)
    {
        await TestDisks.CreateImageAsync(_imagePath, fileSystem, ("DH0", 0, true), ("DH1", null, true));
        await CreateAmigaOs31DisksAsync();
        SaveDisk();

        var library = new DataLibrary(_settingsStore, [AppPaths.DataSetsDirectory]);
        library.AddDirectories([_directory.GetPath("data")]);
        await library.ScanAsync();
        var installer = new Installer(_settingsStore, _editor, library, _runner, AppPaths.InstallScriptsDirectory,
            _directory.GetPath("user"));
        installer.Refresh();
        installer.SelectScript(installer.Scripts.ToList().FindIndex(script => script.Id == "amiga-os-3.1"));
        installer.SelectChoice(installer.Script!.Options[0], choice);

        // a second time replaces the files, and doesn't change the startup sequence again
        await installer.InstallAsync(_log);
        await installer.InstallAsync(_log);

        var entries = await TestDisks.ReadEntriesAsync(_imagePath, "DH0");
        string[] expected =
        [
            "C/SetPatch", "C/TestCPU", "Locale/Countries/danmark.country", "Fonts/topaz/11", "Tools/HDToolBox",
            "S/BRUtab", "L/FastFileSystem", "Libs/68040.library", "Libs/68060.library", "Libs/mmu.library",
            "Storage/Monitors/PAL", $"Devs/Monitors/{monitor}", $"Devs/Monitors/{monitor}.info", "Storage.info",
            "S/Boot-Startup", "S/MMULib-Startup", "Prefs/AmigaOS"
        ];
        Assert.All(expected, path => Assert.Contains(path, entries.Keys));
        Assert.DoesNotContain("HstWB-Installer-Temp", entries.Keys);
        Assert.DoesNotContain("Libs/workbench.library", entries.Keys);
        Assert.True(entries["C/TestCPU"].ProtectionBits.HasFlag(ProtectionBits.Executable | ProtectionBits.Read));

        Assert.Equal("C:Version >NIL:\nIf Exists S:Boot-Startup\n  Execute S:Boot-Startup\nEndIf\nC:SetPatch QUIET\n",
            await ReadAsync("S/Startup-Sequence"));
        Assert.Equal("3.1", await ReadAsync("Prefs/AmigaOS"));
        Assert.DoesNotContain('\r', await ReadAsync("S/MMULib-Startup"));
        Assert.Equal(
            await File.ReadAllBytesAsync(Path.Combine(AppPaths.InstallScriptsDirectory, "amiga-os-3.1", "files", screenMode)),
            await TestDisks.ReadFileAsync(_imagePath, "DH0", "Prefs/Env-Archive/Sys/screenmode.prefs"));
        Assert.Equal(["Disk.info"], (await TestDisks.ReadEntriesAsync(_imagePath, "DH1")).Keys);
    }

    private async Task CreateAmigaOs31DisksAsync()
    {
        await CreateAsync("workbench",
        [
            "C/SetPatch", "Libs/icon.library", "L/Aux-Handler", "Prefs/Env-Archive/Sys/wbconfig.prefs",
            new TestFile("S/Startup-Sequence", "C:Version >NIL:\nC:SetPatch QUIET\n"u8.ToArray(),
                ProtectionBits.Read | ProtectionBits.Script),
            .. Icons("Prefs", "Prefs/Printer", "Utilities", "Utilities/Clock", "Utilities/MultiView", "System",
                "WBStartup", "Devs", "Expansion", "Disk")
        ]);
        await CreateAsync("locale", ["Countries/danmark.country"]);
        await CreateAsync("extras",
        [
            .. Icons("Tools", "Tools/IconEdit", "Tools/Commodities/Blanker", "Tools/Commodities/ClickToFront",
                "Tools/Commodities/CrossDOS", "Tools/Commodities/Exchange", "Tools/Commodities/FKey")
        ]);
        await CreateAsync("fonts", ["topaz/11"]);
        await CreateAsync("install",
        [
            "HDTools/BRU", "HDTools/HDBackup", "HDTools/HDBackup.help", "HDTools/HDToolBox", "HDTools/S/BRUtab",
            "HDTools/S/HDBackup.config", "L/FastFileSystem", "Libs/68040.library",
            .. Icons("HDTools/HDBackup", "HDTools/HDToolBox", "Update/Disk")
        ]);
        await CreateAsync("storage", ["Monitors/PAL", "Monitors/NTSC", .. Icons("Monitors", "Printers", "Monitors/PAL", "Monitors/NTSC")]);
        return;

        Task CreateAsync(string name, IEnumerable<TestFile> files) =>
            TestDisks.CreateAdfAsync(_directory.GetPath("data", $"amiga-os-310-{name}.adf"), files);

        IEnumerable<TestFile> Icons(params string[] paths) =>
            paths.Select(path => new TestFile(path + ".info", TestDisks.CreateIcon()));
    }

    /// <summary>
    /// Create an installer with a script and a configuration with the disk image.
    /// </summary>
    private async Task<Installer> CreateAsync(string script)
    {
        _directory.Write("""
            {
              "id": "test", "title": "Test", "dataSet": "test",
              "options": [
                {
                  "id": "color", "title": "Color",
                  "choices": [{ "id": "red", "title": "Red" }, { "id": "blue", "title": "Blue" }]
                }
              ]
            }
            """, "scripts", "test", "install.json");
        _directory.Write(script, "scripts", "test", "install.js");
        _directory.Write("""
            {
              "id": "test", "title": "Test", "type": "amigaOs",
              "files": [
                { "id": "disk", "name": "Disk", "filenames": ["disk.adf"], "required": true },
                { "id": "optional", "name": "Optional", "filenames": ["optional.adf"], "required": false }
              ]
            }
            """, "data-sets", "test.json");
        await TestDisks.CreateAdfAsync(_directory.GetPath("data", "disk.adf"), "S/Startup-Sequence");
        SaveDisk();

        Library = new DataLibrary(_settingsStore, [_directory.GetPath("data-sets")]);
        Library.AddDirectories([_directory.GetPath("data")]);
        await Library.ScanAsync();

        var installer = new Installer(_settingsStore, _editor, Library, _runner, _directory.GetPath("scripts"),
            _directory.GetPath("user"), _directory.GetPath("file-systems"));
        installer.Refresh();
        return installer;
    }

    private DataLibrary? Library { get; set; }

    private void SaveDisk() => Save(new Disk { Type = DiskType.Image, Path = _imagePath });

    private void Save(Disk disk)
    {
        var isSaved = _store.GetNames().Contains("Test");
        _store.Save("Test", ConfigurationRules.Create(AmigaModel.A1200) with { Disks = [disk] }, isSaved ? "Test" : null);
    }

    private async Task<string> ReadAsync(string file) =>
        Encoding.Latin1.GetString(await TestDisks.ReadFileAsync(_imagePath, "DH0", file));

    private sealed class LogList : List<string>, IProgress<string>
    {
        public Action? Added { get; set; }

        public void Report(string value)
        {
            Add(value);
            Added?.Invoke();
        }
    }
}
