using System.Text;
using DiscUtils.Partitions;
using Hst.Amiga.RigidDiskBlocks;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Installation;
using HstWbInstaller.Core.Tests.Installation;

namespace HstWbInstaller.Core.Tests.Disks;

public sealed class DiskFormatterTests : IDisposable
{
    private const long Gb = DiskPartitioner.Gigabyte;

    private readonly TemporaryDirectory _directory = new();
    private readonly string _imagePath;
    private readonly string _fileSystemPath;

    public DiskFormatterTests()
    {
        _imagePath = _directory.GetPath("disk.hdf");
        _fileSystemPath = _directory.Write(TestDisks.FileSystem, "pfs3aio");
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task RdbDiskIsPartitionedAndFormatted()
    {
        var log = new List<string>();
        await DiskFormatter.FormatAsync(_imagePath, new DiskFormat(DiskLayout.Rdb, 4 * Gb, AmigaFileSystem.Pfs3),
            _fileSystemPath, new SyncProgress(log), false, CancellationToken.None);

        Assert.Equal(4 * Gb, new FileInfo(_imagePath).Length);
        Assert.Contains("Formatting Workbench (DH0)", log);

        await using (var stream = File.OpenRead(_imagePath))
        {
            var rigidDiskBlock = await RigidDiskBlockReader.Read(stream);
            Assert.Equal("pfs3aio", Assert.Single(rigidDiskBlock.FileSystemHeaderBlocks).FileSystemName);
            Assert.Equal(["DH0", "DH1"], rigidDiskBlock.PartitionBlocks.Select(block => block.DriveName));
            Assert.All(rigidDiskBlock.PartitionBlocks, block => Assert.Equal("PFS\u0003", Encoding.ASCII.GetString(block.DosType)));
            Assert.True(rigidDiskBlock.PartitionBlocks.First().Bootable);
            Assert.False(rigidDiskBlock.PartitionBlocks.Last().Bootable);
            Assert.InRange(rigidDiskBlock.PartitionBlocks.First().PartitionSize, Gb, Gb + 1024 * 1024);
        }

        var target = InstallTargetReader.Read(_imagePath);
        Assert.False(target.IsPiStorm);
        Assert.Equal(["DH0", "DH1"], target.Partitions.Select(partition => partition.DeviceName));
    }

    [Theory]
    [InlineData(DiskLayout.PiStormMbr, "mbr/2")]
    [InlineData(DiskLayout.PiStormGpt, "gpt/2")]
    public async Task PiStormDiskHasFat32AndRdbPartitions(DiskLayout layout, string rdbPath)
    {
        await DiskFormatter.FormatAsync(_imagePath, new DiskFormat(layout, 4 * Gb, AmigaFileSystem.Pfs3),
            _fileSystemPath, null, false, CancellationToken.None);

        await using (var stream = File.OpenRead(_imagePath))
        {
            using var disk = new DiscUtils.Raw.Disk(stream, DiscUtils.Streams.Ownership.None);
            PartitionTable table = layout == DiskLayout.PiStormMbr ? new BiosPartitionTable(disk) : new GuidPartitionTable(disk);
            Assert.Equal(2, table.Partitions.Count);
            Assert.Equal(2048, table.Partitions[0].FirstSector);
            Assert.Equal(DiskPartitioner.PiStormBootSize / 512, table.Partitions[0].SectorCount);
            if (layout == DiskLayout.PiStormMbr)
            {
                Assert.Equal(0x0c, table.Partitions[0].BiosType);
                Assert.Equal(0x76, table.Partitions[1].BiosType);
            }
            else
            {
                Assert.Equal(Hst.Imager.Core.Constants.GuidPartitionTypes.PiStormRdb, table.Partitions[1].GuidType);
            }
        }

        var target = InstallTargetReader.Read(_imagePath);
        Assert.True(target.IsPiStorm);
        Assert.Equal(rdbPath, target.RdbPath);
        Assert.Equal(["DH0", "DH1"], target.Partitions.Select(partition => partition.DeviceName));
    }

    [Fact]
    public async Task FfsIsCopiedFromAdf()
    {
        var adfPath = _directory.GetPath("install.adf");
        await TestDisks.CreateAdfAsync(adfPath, new TestFile("L/FastFileSystem", TestDisks.FileSystem));

        await DiskFormatter.FormatAsync(_imagePath, new DiskFormat(DiskLayout.Rdb, 4 * Gb, AmigaFileSystem.Dos3),
            adfPath, null, false, CancellationToken.None);

        await using var stream = File.OpenRead(_imagePath);
        var rigidDiskBlock = await RigidDiskBlockReader.Read(stream);
        Assert.Equal("FastFileSystem", Assert.Single(rigidDiskBlock.FileSystemHeaderBlocks).FileSystemName);
        Assert.Equal(["DH0", "DH1", "DH2"], rigidDiskBlock.PartitionBlocks.Select(block => block.DriveName));
        Assert.All(rigidDiskBlock.PartitionBlocks, block => Assert.Equal("DOS\u0003", Encoding.ASCII.GetString(block.DosType)));
    }

    [Theory]
    [InlineData(AmigaFileSystem.Pfs3, "PFS\u0003")]
    [InlineData(AmigaFileSystem.Pds3, "PDS\u0003")]
    [InlineData(AmigaFileSystem.Sfs0, "SFS\u0000")]
    [InlineData(AmigaFileSystem.Dos3, "DOS\u0003")]
    [InlineData(AmigaFileSystem.Dos4, "DOS\u0004")]
    [InlineData(AmigaFileSystem.Dos5, "DOS\u0005")]
    [InlineData(AmigaFileSystem.Dos6, "DOS\u0006")]
    [InlineData(AmigaFileSystem.Dos7, "DOS\u0007")]
    public async Task PartitionsHaveDosTypeOfFileSystem(AmigaFileSystem fileSystem, string dosType)
    {
        var name = DiskFormatter.GetFileSystemInfo(fileSystem).Name;
        var fileSystemPath = _directory.Write(CreateFileSystem("46.13"), name);

        await DiskFormatter.FormatAsync(_imagePath,
            new DiskFormat(DiskLayout.Rdb, 512 * DiskPartitioner.Megabyte, fileSystem), fileSystemPath, null, false,
            CancellationToken.None);

        await using var stream = File.OpenRead(_imagePath);
        var rigidDiskBlock = await RigidDiskBlockReader.Read(stream);
        Assert.Equal(name, Assert.Single(rigidDiskBlock.FileSystemHeaderBlocks).FileSystemName);
        Assert.Equal(dosType, Encoding.ASCII.GetString(Assert.Single(rigidDiskBlock.PartitionBlocks).DosType));
    }

    [Theory]
    [InlineData(AmigaFileSystem.Dos6)]
    [InlineData(AmigaFileSystem.Dos7)]
    public async Task LongFileNamesNeedFfsFromAmigaOs314(AmigaFileSystem fileSystem)
    {
        var fileSystemPath = _directory.Write(CreateFileSystem("40.1"), "FastFileSystem");

        var exception = await Assert.ThrowsAsync<IOException>(() => DiskFormatter.FormatAsync(_imagePath,
            new DiskFormat(DiskLayout.Rdb, 512 * DiskPartitioner.Megabyte, fileSystem), fileSystemPath, null, true,
            CancellationToken.None));
        Assert.Contains("FastFileSystem 40.1 doesn't have the long file names", exception.Message);
        Assert.False(File.Exists(_imagePath));
        Assert.False(DiskFormatter.HasLongFileNames(46, 12));
        Assert.True(DiskFormatter.HasLongFileNames(47, 0));
    }

    // the file system is written in blocks of 4 bytes
    private static byte[] CreateFileSystem(string version) =>
        [0, 0, 3, 0xf3, .. Encoding.ASCII.GetBytes($"$VER: FastFileSystem {version} (01.01.22)".PadRight(40, '\0'))];

    [Fact]
    public async Task SfsDiskIsFormatted()
    {
        var fileSystemPath = _directory.Write(TestDisks.FileSystem, "SmartFilesystem");

        await DiskFormatter.FormatAsync(_imagePath, new DiskFormat(DiskLayout.PiStormMbr, 5 * Gb, AmigaFileSystem.Sfs0),
            fileSystemPath, null, false, CancellationToken.None);

        var target = InstallTargetReader.Read(_imagePath);
        Assert.Equal(["DH0", "DH1"], target.Partitions.Select(partition => partition.DeviceName));
        using (var volumes = new AmigaVolumes())
        {
            await volumes.MountPartitionAsync("DH0", _imagePath, 1, false, target.RdbPath);
            await volumes.WriteTextAsync("DH0:A", "a");
        }

        Assert.True(InstallTargetReader.Read(_imagePath).SystemPartition.HasFiles);
    }

    [Fact]
    public async Task SmallDiskHasOnePartition()
    {
        await DiskFormatter.FormatAsync(_imagePath,
            new DiskFormat(DiskLayout.Rdb, 512 * DiskPartitioner.Megabyte, AmigaFileSystem.Pfs3), _fileSystemPath, null,
            false, CancellationToken.None);

        Assert.Equal(512 * DiskPartitioner.Megabyte, new FileInfo(_imagePath).Length);
        Assert.Equal("DH0", Assert.Single(InstallTargetReader.Read(_imagePath).Partitions).DeviceName);
    }

    [Fact]
    public async Task MissingFileSystemChangesNothing()
    {
        var notFileSystem = _directory.Write("text", "readme.txt");
        File.WriteAllText(_imagePath, "existing");

        var exception = await Assert.ThrowsAsync<IOException>(() => DiskFormatter.FormatAsync(_imagePath,
            new DiskFormat(DiskLayout.Rdb, 4 * Gb, AmigaFileSystem.Pfs3), notFileSystem, null, false,
            CancellationToken.None));

        Assert.Contains("There is no pfs3aio", exception.Message);
        Assert.Equal("existing", File.ReadAllText(_imagePath));
    }

    [Fact]
    public async Task NewDiskIsDeletedWhenStopped()
    {
        using var cancellation = new CancellationTokenSource();
        var log = new SyncProgress([], line =>
        {
            if (line.StartsWith("Adding partition"))
            {
                cancellation.Cancel();
            }
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DiskFormatter.FormatAsync(_imagePath,
            new DiskFormat(DiskLayout.Rdb, 4 * Gb, AmigaFileSystem.Pfs3), _fileSystemPath, log, true,
            cancellation.Token));

        Assert.False(File.Exists(_imagePath));
    }

    [Fact]
    public async Task SizeMustFit()
    {
        var exception = await Assert.ThrowsAsync<IOException>(() => DiskFormatter.FormatAsync(_imagePath,
            new DiskFormat(DiskLayout.PiStormMbr, 3 * Gb, AmigaFileSystem.Pfs3), _fileSystemPath, null, false,
            CancellationToken.None));

        Assert.Contains("at least 4 GB", exception.Message);
        Assert.False(File.Exists(_imagePath));
    }

    /// <summary>
    /// Reports on the thread that reports, unlike <see cref="Progress{T}"/>.
    /// </summary>
    private sealed class SyncProgress(List<string> lines, Action<string>? reported = null) : IProgress<string>
    {
        public void Report(string value)
        {
            lines.Add(value);
            reported?.Invoke(value);
        }
    }
}
