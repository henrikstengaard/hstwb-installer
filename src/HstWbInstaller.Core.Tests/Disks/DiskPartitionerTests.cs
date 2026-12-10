using HstWbInstaller.Core.Disks;

namespace HstWbInstaller.Core.Tests.Disks;

public class DiskPartitionerTests
{
    private const long Gb = DiskPartitioner.Gigabyte;

    [Fact]
    public void RdbDiskHasWorkbenchAndWork()
    {
        var partitions = DiskPartitioner.GetPartitions(new DiskFormat(DiskLayout.Rdb, 8 * Gb, AmigaFileSystem.Pfs3));

        Assert.Equal(
        [
            new PlannedPartition("DH0", "Workbench", Gb, true),
            new PlannedPartition("DH1", "Work", 7 * Gb, false)
        ], partitions);
    }

    [Theory]
    [InlineData(DiskLayout.PiStormMbr)]
    [InlineData(DiskLayout.PiStormGpt)]
    public void PiStormDiskHasRdbAfterFat32Partition(DiskLayout layout)
    {
        var format = new DiskFormat(layout, 8 * Gb, AmigaFileSystem.Pfs3);
        var partitions = DiskPartitioner.GetPartitions(format);

        // 1 MB before the FAT32 partition and 100 sectors at the end aren't used
        var rdbSize = 8 * Gb - DiskPartitioner.PiStormBootSize - 1024 * 1024 - 100 * 512;
        Assert.Equal(rdbSize, DiskPartitioner.GetRdbSize(format));
        Assert.Equal(["DH0", "DH1"], partitions.Select(partition => partition.DeviceName));
        Assert.Equal(rdbSize - Gb, partitions[1].Size);
    }

    [Fact]
    public void FfsPartitionsAreAtMost2Gb()
    {
        var partitions = DiskPartitioner.GetPartitions(new DiskFormat(DiskLayout.Rdb, 8 * Gb, AmigaFileSystem.Ffs));

        Assert.Equal(["Workbench", "Work", "Work2", "Work3", "Work4"],
            partitions.Select(partition => partition.VolumeName));
        Assert.Equal([Gb, 2 * Gb, 2 * Gb, 2 * Gb, Gb], partitions.Select(partition => partition.Size));
    }

    [Fact]
    public void Pfs3PartitionsAreSmallerThanItsMaximum()
    {
        var partitions = DiskPartitioner.GetPartitions(new DiskFormat(DiskLayout.Rdb, 300 * Gb, AmigaFileSystem.Pfs3));

        Assert.Equal(4, partitions.Count);
        Assert.All(partitions, partition =>
            Assert.True(partition.Size < Hst.Imager.Core.FileSystems.FileSystemHelper.Pfs3MaxPartitionSize));
        Assert.Equal(299 * Gb, partitions.Skip(1).Sum(partition => partition.Size));
    }

    [Theory]
    [InlineData(DiskLayout.Rdb, 1, AmigaFileSystem.Pfs3, "at least 2 GB")]
    [InlineData(DiskLayout.PiStormMbr, 3, AmigaFileSystem.Pfs3, "at least 4 GB")]
    [InlineData(DiskLayout.PiStormGpt, 131, AmigaFileSystem.Pfs3, "PiStorm disk can be at most 130 GB")]
    [InlineData(DiskLayout.Rdb, 2049, AmigaFileSystem.Pfs3, "at most 2048 GB")]
    [InlineData(DiskLayout.Rdb, 64, AmigaFileSystem.Ffs, "With FFS the disk can be at most 63 GB")]
    [InlineData(DiskLayout.PiStormMbr, 66, AmigaFileSystem.Ffs, "With FFS the disk can be at most 65 GB")]
    public void SizeMustFit(DiskLayout layout, long size, AmigaFileSystem fileSystem, string expected)
    {
        var format = new DiskFormat(layout, size * Gb, fileSystem);

        Assert.Contains(expected, Assert.Single(DiskPartitioner.GetProblems(format)));
        Assert.Empty(DiskPartitioner.GetProblems(format with { Size = DiskPartitioner.GetMaxSize(layout, fileSystem) }));
        Assert.Empty(DiskPartitioner.GetProblems(format with { Size = DiskPartitioner.GetMinSize(layout) }));
    }

    [Theory]
    [InlineData(DiskLayout.Rdb, 4, AmigaFileSystem.Ffs, false)]
    [InlineData(DiskLayout.Rdb, 5, AmigaFileSystem.Ffs, true)]
    [InlineData(DiskLayout.PiStormMbr, 6, AmigaFileSystem.Ffs, false)]
    [InlineData(DiskLayout.PiStormMbr, 7, AmigaFileSystem.Ffs, true)]
    [InlineData(DiskLayout.Rdb, 100, AmigaFileSystem.Pfs3, false)]
    public void FfsWarnsAbout4Gb(DiskLayout layout, long size, AmigaFileSystem fileSystem, bool isWarned)
    {
        var warnings = DiskPartitioner.GetWarnings(new DiskFormat(layout, size * Gb, fileSystem));

        Assert.Equal(isWarned, warnings.Count == 1);
    }
}
