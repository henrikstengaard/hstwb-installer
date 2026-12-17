using System.Diagnostics;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Core.Installation;
using HstWbInstaller.Core.Settings;
using HstWbInstaller.Core.Tests.Installation;

namespace HstWbInstaller.Core.Tests.Disks;

public sealed class DiskCreatorTests : IDisposable
{
    private const long Gb = DiskPartitioner.Gigabyte;

    private readonly TemporaryDirectory _directory = new();
    private readonly SettingsStore _settingsStore;
    private readonly ConfigurationRunner _runner;
    private readonly TaskCompletionSource<int> _process = new();
    private readonly List<string> _log = [];

    public DiskCreatorTests()
    {
        _settingsStore = new SettingsStore(_directory.GetPath("settings.json"));
        var store = new ConfigurationStore(_directory.GetPath("configurations"));
        store.Save("Test", ConfigurationRules.Create(AmigaModel.A1200), null);
        var editor = new ConfigurationEditor(store);
        var emulator = Emulator.Create(_directory.Write("", "emulator", "fs-uae"));
        _runner = new ConfigurationRunner(_settingsStore, editor, _directory.GetPath("emulators"), () => [emulator],
            (ProcessStartInfo _) => _process.Task);
    }

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(AmigaFileSystem.Pfs3, "pfs3aio.lha", "pfs3aio")]
    [InlineData(AmigaFileSystem.Sfs0, "SFS.lha", "SmartFilesystem")]
    public async Task CreatedDiskUsesDownloadedFileSystem(AmigaFileSystem fileSystem, string fileName, string name)
    {
        var creator = await CreateAsync();
        var format = new DiskFormat(DiskLayout.PiStormMbr, 4 * Gb, fileSystem);
        Assert.Contains(creator.GetWarnings(format), warning => warning.Contains($"{name} is downloaded from Aminet"));

        // the file system is downloaded once
        _directory.Write(TestDisks.FileSystem, "file-systems", fileName);
        Assert.Empty(creator.GetWarnings(format));
        var path = _directory.GetPath("new.hdf");

        await creator.CreateAsync(path, format, new LogProgress(_log));

        Assert.Contains("Formatting Workbench (DH0)", _log);
        Assert.DoesNotContain(_log, line => line.StartsWith("Downloading"));
        Assert.False(creator.IsBusy);
        Assert.True(InstallTargetReader.Read(path).IsPiStorm);
    }

    [Fact]
    public async Task DiskIsPartitionedWithSelectedFileSystem()
    {
        var creator = await CreateAsync();
        var path = _directory.GetPath("disk.hdf");
        await TestDisks.CreateImageAsync(path, TestDisks.Dos3, ("DH0", 0, true));
        var format = DiskCreator.GetDefaultFormat(path) with
        {
            Download = false,
            FileSystemPath = _directory.Write(TestDisks.FileSystem, "selected", "pfs3aio")
        };
        Assert.Equal(DiskPartitioner.MinRdbSize, format.Size);

        await creator.FormatAsync(path, format with { Size = 3 * Gb });

        Assert.Equal(3 * Gb, new FileInfo(path).Length);
        var target = InstallTargetReader.Read(path);
        Assert.Equal(["DH0", "DH1"], target.Partitions.Select(partition => partition.DeviceName));
        Assert.False(target.SystemPartition.HasFiles);
    }

    [Fact]
    public async Task FfsIsCopiedFromInstallDisk()
    {
        _directory.Write("""
            {
              "id": "amiga-os-3.1", "title": "Amiga OS 3.1", "type": "amigaOs",
              "files": [{ "id": "amiga-os-3.1-install", "name": "Install", "filenames": ["install.adf"], "required": true }]
            }
            """, "data-sets", "amiga-os-3.1.json");
        await TestDisks.CreateAdfAsync(_directory.GetPath("data", "install.adf"),
            new TestFile("L/FastFileSystem", TestDisks.FileSystem));
        var creator = await CreateAsync();
        var format = new DiskFormat(DiskLayout.Rdb, 2 * Gb, AmigaFileSystem.Dos3);
        Assert.Empty(creator.GetProblems(format));
        var path = _directory.GetPath("new.hdf");

        await creator.CreateAsync(path, format);

        Assert.Equal(2, InstallTargetReader.Read(path).Partitions.Count);
    }

    [Fact]
    public async Task DiskMustBeReadyForFormatting()
    {
        var creator = await CreateAsync();
        var format = new DiskFormat(DiskLayout.Rdb, 2 * Gb, AmigaFileSystem.Pfs3);
        var path = _directory.GetPath("disk.hdf");
        await TestDisks.CreateImageAsync(path, TestDisks.Dos3, ("DH0", 0, true));

        Assert.Empty(creator.GetProblems(format));
        Assert.Contains("Select a file with pfs3aio",
            Assert.Single(creator.GetProblems(format with { Download = false })));
        Assert.Contains("doesn't exist",
            Assert.Single(creator.GetProblems(format with { Download = false, FileSystemPath = "missing.lha" })));
        Assert.Contains("Install disk of Amiga OS 3.1",
            Assert.Single(creator.GetProblems(format with { FileSystem = AmigaFileSystem.Dos3 })));
        Assert.Contains("from Amiga OS 3.1.4 or newer",
            Assert.Single(creator.GetProblems(format with { FileSystem = AmigaFileSystem.Dos7 })));
        Assert.Empty(creator.GetProblems(format with { FileSystem = AmigaFileSystem.Dos7, FileSystemPath = path }));
        Assert.Contains("at least 0.1 GB", Assert.Single(creator.GetProblems(format with { Size = 1 })));
        var exception = await Assert.ThrowsAsync<IOException>(() =>
            creator.CreateAsync(_directory.GetPath("new.txt"), format));
        Assert.Contains(".hdf", exception.Message);

        _runner.Refresh();
        var run = _runner.RunAsync();
        exception = await Assert.ThrowsAsync<IOException>(() => creator.FormatAsync(path, format));
        Assert.Contains("Close the emulator", exception.Message);
        _process.SetResult(0);
        await run;

        Assert.Single(InstallTargetReader.Read(path).Partitions);
    }

    [Fact]
    public async Task NewDiskIsDeletedWhenStopped()
    {
        var creator = await CreateAsync();
        _directory.Write(TestDisks.FileSystem, "file-systems", "pfs3aio.lha");
        var path = _directory.GetPath("new.hdf");
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => creator.CreateAsync(path,
            new DiskFormat(DiskLayout.Rdb, 4 * Gb, AmigaFileSystem.Pfs3), new LogProgress(_log, line =>
            {
                if (line.StartsWith("Adding partition"))
                {
                    cancellation.Cancel();
                }
            }), cancellation.Token));

        Assert.False(File.Exists(path));
        Assert.False(creator.IsBusy);
    }

    private async Task<DiskCreator> CreateAsync()
    {
        Directory.CreateDirectory(_directory.GetPath("data-sets"));
        Directory.CreateDirectory(_directory.GetPath("data"));
        var library = new DataLibrary(_settingsStore, [_directory.GetPath("data-sets")]);
        library.AddDirectories([_directory.GetPath("data")]);
        await library.ScanAsync();
        return new DiskCreator(library, _runner, _directory.GetPath("file-systems"));
    }

    /// <summary>
    /// Reports on the thread that reports, unlike <see cref="Progress{T}"/>.
    /// </summary>
    private sealed class LogProgress(List<string> lines, Action<string>? reported = null) : IProgress<string>
    {
        public void Report(string value)
        {
            lock (lines)
            {
                lines.Add(value);
            }

            reported?.Invoke(value);
        }
    }
}
