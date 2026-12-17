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
    [InlineData(0.1, AmigaFileSystem.Pfs3)]
    [InlineData(1.9, AmigaFileSystem.Sfs0)]
    [InlineData(1.5, AmigaFileSystem.Dos3)]
    public void DiskSmallerThan2GbHasOnePartition(double size, AmigaFileSystem fileSystem)
    {
        var format = new DiskFormat(DiskLayout.Rdb, DiskPartitioner.FromGigabytes((decimal)size), fileSystem);

        Assert.Empty(DiskPartitioner.GetProblems(format));
        Assert.Equal(new PlannedPartition("DH0", "Workbench", format.Size, true),
            Assert.Single(DiskPartitioner.GetPartitions(format)));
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
        var partitions = DiskPartitioner.GetPartitions(new DiskFormat(DiskLayout.Rdb, 8 * Gb, AmigaFileSystem.Dos3));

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

    [Fact]
    public void SfsPartitionsAreAtMost128Gb()
    {
        var partitions = DiskPartitioner.GetPartitions(new DiskFormat(DiskLayout.Rdb, 300 * Gb, AmigaFileSystem.Sfs0));

        Assert.Equal(4, partitions.Count);
        Assert.All(partitions, partition => Assert.True(partition.Size < DiskPartitioner.MaxSfsPartitionSize));
        Assert.Equal(DiskPartitioner.MaxDiskSize, DiskPartitioner.GetMaxSize(DiskLayout.Rdb, AmigaFileSystem.Sfs0));
    }

    [Theory]
    [InlineData("8", 8 * Gb)]
    [InlineData("0.5", Gb / 2)]
    [InlineData(" 1.25 ", Gb + Gb / 4)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("4096", null)]
    [InlineData("big", null)]
    public void SizeIsParsedInGb(string text, long? expected)
    {
        Assert.Equal(expected, DiskFormatTexts.ParseGigabytes(text));
    }

    [Theory]
    [InlineData(DiskLayout.Rdb, 0.05, AmigaFileSystem.Pfs3, "at least 0.1 GB")]
    [InlineData(DiskLayout.PiStormMbr, 3, AmigaFileSystem.Pfs3, "at least 4 GB: 2 GB for the FAT32 partition and 2 GB")]
    [InlineData(DiskLayout.PiStormGpt, 131, AmigaFileSystem.Sfs0, "PiStorm disk can be at most 130 GB")]
    [InlineData(DiskLayout.Rdb, 2049, AmigaFileSystem.Pfs3, "at most 2048 GB")]
    [InlineData(DiskLayout.Rdb, 64, AmigaFileSystem.Dos3, "With DOS3 the disk can be at most 63 GB")]
    [InlineData(DiskLayout.PiStormMbr, 66, AmigaFileSystem.Dos3, "With DOS3 the disk can be at most 65 GB")]
    public void SizeMustFit(DiskLayout layout, double size, AmigaFileSystem fileSystem, string expected)
    {
        var format = new DiskFormat(layout, DiskPartitioner.FromGigabytes((decimal)size), fileSystem);

        Assert.Contains(expected, Assert.Single(DiskPartitioner.GetProblems(format)));
        Assert.Empty(DiskPartitioner.GetProblems(format with { Size = DiskPartitioner.GetMaxSize(layout, fileSystem) }));
        Assert.Empty(DiskPartitioner.GetProblems(format with { Size = DiskPartitioner.GetMinSize(layout) }));
    }

    [Theory]
    [InlineData(DiskLayout.Rdb, 4, AmigaFileSystem.Dos3, false)]
    [InlineData(DiskLayout.Rdb, 5, AmigaFileSystem.Dos3, true)]
    [InlineData(DiskLayout.PiStormMbr, 6, AmigaFileSystem.Dos3, false)]
    [InlineData(DiskLayout.PiStormMbr, 7, AmigaFileSystem.Dos3, true)]
    [InlineData(DiskLayout.Rdb, 100, AmigaFileSystem.Pfs3, false)]
    public void FfsWarnsAbout4Gb(DiskLayout layout, long size, AmigaFileSystem fileSystem, bool isWarned)
    {
        var warnings = DiskPartitioner.GetWarnings(new DiskFormat(layout, size * Gb, fileSystem));

        Assert.Equal(isWarned, warnings.Count == 1);
    }

    [Fact]
    public void FileSystemsHaveLabels()
    {
        Assert.Equal("PDS3: PFS3, direct SCSI", DiskFormatTexts.GetOption(AmigaFileSystem.Pds3));
        Assert.Equal("DOS7: FFS, long filenames, dir cache", DiskFormatTexts.GetOption(AmigaFileSystem.Dos7));
        Assert.All(DiskFormatTexts.FileSystems, fileSystem => Assert.NotEmpty(DiskFormatTexts.GetLabel(fileSystem)));
    }
}
