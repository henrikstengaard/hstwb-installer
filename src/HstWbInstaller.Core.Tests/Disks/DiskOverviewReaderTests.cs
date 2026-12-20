using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Tests.Installation;

namespace HstWbInstaller.Core.Tests.Disks;

public sealed class DiskOverviewReaderTests : IDisposable
{
    private const long Gb = DiskPartitioner.Gigabyte;

    private readonly TemporaryDirectory _directory = new();
    private readonly string _imagePath;
    private readonly string _fileSystemPath;

    public DiskOverviewReaderTests()
    {
        _imagePath = _directory.GetPath("disk.hdf");
        _fileSystemPath = _directory.Write(TestDisks.FileSystem, "pfs3aio");
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task RdbDiskHasRigidDiskBlockWithAmigaPartitions()
    {
        await FormatAsync(DiskLayout.Rdb, 4 * Gb);

        var overview = await DiskOverviewReader.ReadAsync(_imagePath);

        Assert.Equal(4 * Gb, overview.Size);
        var table = Assert.Single(overview.Tables);
        Assert.Equal("Rigid Disk Block", table.Title);
        Assert.Equal("RDB", table.Name);
        Assert.Equal(DiskOverviewPartType.PartitionTable, table.Parts[0].Type);
        var partitions = table.Parts.Where(part => part.Type == DiskOverviewPartType.Partition).ToList();
        Assert.Equal(["DH0", "DH1"], partitions.Select(part => part.Name));
        Assert.Equal([1, 2], partitions.Select(part => part.Number));
        Assert.All(partitions, part => Assert.Equal("PFS3", part.FileSystem));
        Assert.InRange(partitions[0].Percent, 24, 26);
        Assert.InRange(table.Parts.Sum(part => part.Percent), 99, 100.01);
        Assert.Equal("DH0, PFS3, 1 GB", DiskFormatTexts.DescribePart(partitions[0]));
    }

    [Theory]
    [InlineData(DiskLayout.PiStormMbr, "Master Boot Record", "MBR")]
    [InlineData(DiskLayout.PiStormGpt, "GUID Partition Table", "GPT")]
    public async Task PiStormDiskHasRigidDiskBlockInSecondPartition(DiskLayout layout, string title, string name)
    {
        await FormatAsync(layout, 4 * Gb);

        var overview = await DiskOverviewReader.ReadAsync(_imagePath);

        var table = Assert.Single(overview.Tables);
        Assert.Equal(title, table.Title);
        Assert.Equal(name, table.Name);
        var partitions = table.Parts.Where(part => part.Type == DiskOverviewPartType.Partition).ToList();
        Assert.Equal([1, 2], partitions.Select(part => part.Number));
        Assert.Equal(DiskPartitioner.PiStormBootSize, partitions[0].Size);
        Assert.Contains("FAT32", partitions[0].FileSystem, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(partitions[0].FileSystem, partitions[0].Name);
        Assert.Equal("PiStorm RDB", partitions[1].Name);
        Assert.InRange(partitions[0].Percent, 49, 51);
        Assert.DoesNotContain(table.Parts, part => part.Type == DiskOverviewPartType.Unallocated);

        Assert.Null(partitions[0].Table);
        var rdb = partitions[1].Table;
        Assert.NotNull(rdb);
        Assert.Equal("Rigid Disk Block in partition 2", rdb.Title);
        Assert.Equal(partitions[1].Size, rdb.Size);
        Assert.Equal(["DH0", "DH1"], rdb.Parts.Where(part => part.Type == DiskOverviewPartType.Partition)
            .Select(part => part.Name));
    }

    [Fact]
    public async Task BlankDiskHasNoTables()
    {
        await using (var stream = File.Create(_imagePath))
        {
            stream.SetLength(10 * 1024 * 1024);
        }

        var overview = await DiskOverviewReader.ReadAsync(_imagePath);

        Assert.Empty(overview.Tables);
    }

    [Fact]
    public async Task MissingDiskThrows()
    {
        await Assert.ThrowsAsync<IOException>(() => DiskOverviewReader.ReadAsync(_imagePath));
    }

    [Fact]
    public async Task ChangedDiskIsReadAgain()
    {
        await FormatAsync(DiskLayout.Rdb, 4 * Gb);
        var first = await DiskOverviewReader.ReadAsync(_imagePath);
        Assert.Same(first, await DiskOverviewReader.ReadAsync(_imagePath));

        await FormatAsync(DiskLayout.PiStormMbr, 4 * Gb);
        File.SetLastWriteTimeUtc(_imagePath, DateTime.UtcNow.AddMinutes(1));

        var second = await DiskOverviewReader.ReadAsync(_imagePath);
        Assert.Equal("MBR", Assert.Single(second.Tables).Name);
    }

    private Task FormatAsync(DiskLayout layout, long size) =>
        DiskFormatter.FormatAsync(_imagePath, new DiskFormat(layout, size, AmigaFileSystem.Pfs3), _fileSystemPath,
            null, false, CancellationToken.None);
}
