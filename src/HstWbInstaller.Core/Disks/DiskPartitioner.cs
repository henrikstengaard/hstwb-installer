using Hst.Imager.Core.FileSystems;

namespace HstWbInstaller.Core.Disks;

/// <summary>
/// Plans the partitions of a disk, and checks that they can be created.
/// </summary>
public static class DiskPartitioner
{
    public const long Megabyte = 1L << 20;
    public const long Gigabyte = 1L << 30;

    /// <summary>
    /// Smallest RDB disk.
    /// </summary>
    public const long MinRdbSize = 100 * Megabyte;

    /// <summary>
    /// Smallest Amiga partitions on a PiStorm disk.
    /// </summary>
    public const long MinPiStormRdbSize = 2 * Gigabyte;

    /// <summary>
    /// Disks smaller than this have one partition the Amiga boots from.
    /// </summary>
    public const long MinSplitSize = 2 * Gigabyte;

    /// <summary>
    /// Size of the FAT32 partition on a PiStorm disk.
    /// </summary>
    public const long PiStormBootSize = 2 * Gigabyte;

    /// <summary>
    /// Size of the partition the Amiga boots from.
    /// </summary>
    public const long WorkbenchSize = Gigabyte;

    /// <summary>
    /// Most partitions in a Rigid Disk Block.
    /// </summary>
    public const int MaxPartitions = 32;

    /// <summary>
    /// Largest partition with the Smart File System and blocks of 512 bytes.
    /// </summary>
    public const long MaxSfsPartitionSize = 128 * Gigabyte;

    /// <summary>
    /// Largest PiStorm RDB partition, the same as Hst Imager makes.
    /// </summary>
    public const long MaxPiStormRdbSize = 128 * Gigabyte;

    /// <summary>
    /// Largest disk, as a Master Boot Record can't have partitions after 2 TB.
    /// </summary>
    public const long MaxDiskSize = 2048 * Gigabyte;

    /// <summary>
    /// Largest partition with the Fast File System from Amiga OS 3.1.
    /// </summary>
    public const long MaxFfsPartitionSize = 2 * Gigabyte;

    /// <summary>
    /// Fast File System before Amiga OS 3.5 can't read after the first 4 GB of a disk.
    /// </summary>
    public const long MaxFfsDiskSize = 4 * Gigabyte;

    internal const int SectorSize = 512;

    /// <summary>
    /// First sector of the first partition in a Master Boot Record or GUID Partition Table, so it starts at 1 MB.
    /// </summary>
    internal const long FirstSector = 2048;

    /// <summary>
    /// Sectors at the end that partitions can't use. Hst Imager keeps them free, and GPT has its backup there.
    /// </summary>
    internal const long EndSectors = 100;

    // gap of 10 cylinders with 16 heads and 63 sectors, so partitions are smaller than the maximum of the file system
    private const long CylinderGap = 10L * 16 * 63 * SectorSize;

    /// <summary>
    /// Smallest disk with the layout. A PiStorm disk has the FAT32 partition and about 2 GB for the Amiga partitions.
    /// </summary>
    public static long GetMinSize(DiskLayout layout) =>
        layout == DiskLayout.Rdb ? MinRdbSize : PiStormBootSize + MinPiStormRdbSize;

    /// <summary>
    /// Get the size in bytes of a number of GB, in whole MB.
    /// </summary>
    public static long FromGigabytes(decimal gigabytes) => (long)Math.Round(gigabytes * 1024) * Megabyte;

    /// <summary>
    /// Largest disk with the layout and file system, in whole GB.
    /// </summary>
    public static long GetMaxSize(DiskLayout layout, AmigaFileSystem fileSystem)
    {
        var maxSize = layout == DiskLayout.Rdb ? MaxDiskSize : PiStormBootSize + MaxPiStormRdbSize;
        if (Fits(maxSize))
        {
            return maxSize;
        }

        // the number of partitions only grows with the size, so search for the largest size in GB that fits
        var low = Math.Max(1, GetMinSize(layout) / Gigabyte);
        var high = maxSize / Gigabyte;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (Fits(middle * Gigabyte))
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low * Gigabyte;

        bool Fits(long size) => GetPartitions(new DiskFormat(layout, size, fileSystem)).Count <= MaxPartitions;
    }

    /// <summary>
    /// Get what prevents the disk from being partitioned.
    /// </summary>
    public static IReadOnlyList<string> GetProblems(DiskFormat format)
    {
        var minSize = GetMinSize(format.Layout);
        if (format.Size < minSize)
        {
            return format.Layout == DiskLayout.Rdb
                ? [$"The disk must be at least {DiskFormatTexts.FormatSize(minSize)}."]
                : [$"A PiStorm disk must be at least {DiskFormatTexts.FormatSize(minSize)}: {DiskFormatTexts.FormatSize(PiStormBootSize)} for the FAT32 partition and {DiskFormatTexts.FormatSize(MinPiStormRdbSize)} for the Amiga partitions."];
        }

        var maxSize = GetMaxSize(format.Layout, format.FileSystem);
        if (format.Size <= maxSize)
        {
            return [];
        }

        if (format.FileSystem.IsFfs() &&
            maxSize < GetMaxSize(format.Layout, AmigaFileSystem.Pfs3))
        {
            return
            [
                $"With {DiskFormatTexts.GetTitle(format.FileSystem)} the disk can be at most {maxSize / Gigabyte} GB, as FFS partitions can be at most " +
                $"{MaxFfsPartitionSize / Gigabyte} GB and there can be {MaxPartitions} partitions. Use PFS3, PDS3 or SFS0 for a larger disk."
            ];
        }

        return format.Layout == DiskLayout.Rdb
            ? [$"The disk can be at most {maxSize / Gigabyte} GB."]
            : [$"A PiStorm disk can be at most {maxSize / Gigabyte} GB, as its PiStorm RDB partition can be at most {MaxPiStormRdbSize / Gigabyte} GB."];
    }

    /// <summary>
    /// Get what the user should know about the disk.
    /// </summary>
    public static IReadOnlyList<string> GetWarnings(DiskFormat format) =>
        format.FileSystem.IsFfs() && GetRdbSize(format) > MaxFfsDiskSize
            ? [$"FFS from Amiga OS 3.1 can't use what is after the first {MaxFfsDiskSize / Gigabyte} GB of the Amiga partitions on many Amigas. Use PFS3, PDS3 or SFS0 for a larger disk."]
            : [];

    /// <summary>
    /// Get the Amiga partitions to create. The first is the one the Amiga boots from. Below 2 GB it's the only one.
    /// </summary>
    public static IReadOnlyList<PlannedPartition> GetPartitions(DiskFormat format)
    {
        var rdbSize = GetRdbSize(format);
        if (format.Size < MinSplitSize)
        {
            return [new PlannedPartition("DH0", "Workbench", rdbSize, true)];
        }

        var partitions = new List<PlannedPartition> { new("DH0", "Workbench", WorkbenchSize, true) };
        var rest = rdbSize - WorkbenchSize;

        foreach (var size in FileSystemHelper.CalculateRdbPartitionSizes(rest, GetMaxPartitionSize(format.FileSystem)))
        {
            var number = partitions.Count;
            partitions.Add(new PlannedPartition($"DH{number}", number >= 2 ? $"Work{number}" : "Work", size, false));
        }

        return partitions;
    }

    /// <summary>
    /// Get the first and last sector of the PiStorm RDB partition.
    /// </summary>
    internal static (long First, long Last) GetPiStormRdbSectors(long size)
    {
        var first = FirstSector + PiStormBootSize / SectorSize;
        return (first, size / SectorSize - EndSectors - 1);
    }

    /// <summary>
    /// Get the size of the Rigid Disk Block with the Amiga partitions.
    /// </summary>
    public static long GetRdbSize(DiskFormat format)
    {
        if (format.Layout == DiskLayout.Rdb)
        {
            return format.Size;
        }

        var (first, last) = GetPiStormRdbSectors(format.Size);
        return Math.Max(0, (last - first + 1) * SectorSize);
    }

    private static long GetMaxPartitionSize(AmigaFileSystem fileSystem) => fileSystem switch
    {
        _ when fileSystem.IsFfs() => MaxFfsPartitionSize,
        AmigaFileSystem.Sfs0 => MaxSfsPartitionSize - CylinderGap,
        _ => FileSystemHelper.Pfs3MaxPartitionSize - CylinderGap
    };
}
