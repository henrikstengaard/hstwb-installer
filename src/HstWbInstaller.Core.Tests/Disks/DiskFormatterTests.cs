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
            Assert.All(rigidDiskBlock.PartitionBlocks, block => Assert.Equal("PDS\u0003", Encoding.ASCII.GetString(block.DosType)));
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

        await DiskFormatter.FormatAsync(_imagePath, new DiskFormat(DiskLayout.Rdb, 4 * Gb, AmigaFileSystem.Ffs),
            adfPath, null, false, CancellationToken.None);

        await using var stream = File.OpenRead(_imagePath);
        var rigidDiskBlock = await RigidDiskBlockReader.Read(stream);
        Assert.Equal("FastFileSystem", Assert.Single(rigidDiskBlock.FileSystemHeaderBlocks).FileSystemName);
        Assert.Equal(["DH0", "DH1", "DH2"], rigidDiskBlock.PartitionBlocks.Select(block => block.DriveName));
        Assert.All(rigidDiskBlock.PartitionBlocks, block => Assert.Equal("DOS\u0003", Encoding.ASCII.GetString(block.DosType)));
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
            new DiskFormat(DiskLayout.PiStormMbr, 2 * Gb, AmigaFileSystem.Pfs3), _fileSystemPath, null, false,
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
