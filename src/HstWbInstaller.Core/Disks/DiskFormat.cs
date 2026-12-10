namespace HstWbInstaller.Core.Disks;

/// <summary>
/// How a disk is partitioned.
/// </summary>
public enum DiskLayout
{
    /// <summary>
    /// A Rigid Disk Block with Amiga partitions on the whole disk.
    /// </summary>
    Rdb,

    /// <summary>
    /// A Master Boot Record with a FAT32 partition to boot a PiStorm from, and a PiStorm RDB partition.
    /// </summary>
    PiStormMbr,

    /// <summary>
    /// A GUID Partition Table with a FAT32 partition to boot a PiStorm from, and a PiStorm RDB partition.
    /// </summary>
    PiStormGpt
}

/// <summary>
/// File system of the Amiga partitions.
/// </summary>
public enum AmigaFileSystem
{
    /// <summary>
    /// PFS3 with pfs3aio from Aminet.
    /// </summary>
    Pfs3,

    /// <summary>
    /// Fast File System from the Install disk of Amiga OS 3.1.
    /// </summary>
    Ffs
}

/// <summary>
/// How to partition and format a disk.
/// </summary>
/// <param name="Layout">How the disk is partitioned.</param>
/// <param name="Size">Size of the disk in bytes.</param>
/// <param name="FileSystem">File system of the Amiga partitions.</param>
public record DiskFormat(DiskLayout Layout, long Size, AmigaFileSystem FileSystem);

/// <summary>
/// Amiga partition to create in the Rigid Disk Block.
/// </summary>
/// <param name="DeviceName">Device name, for example DH0.</param>
/// <param name="VolumeName">Name of the volume, for example Workbench.</param>
/// <param name="Size">About how big it is in bytes. The last partition gets what is left.</param>
/// <param name="Bootable">True, if the Amiga boots from it.</param>
public record PlannedPartition(string DeviceName, string VolumeName, long Size, bool Bootable);

/// <summary>
/// The layouts and file systems to choose from, and texts to show them with.
/// </summary>
public static class DiskFormatTexts
{
    public static IReadOnlyList<DiskLayout> Layouts { get; } = [DiskLayout.Rdb, DiskLayout.PiStormMbr, DiskLayout.PiStormGpt];

    public static IReadOnlyList<AmigaFileSystem> FileSystems { get; } = [AmigaFileSystem.Pfs3, AmigaFileSystem.Ffs];

    public static string GetTitle(DiskLayout layout) => layout switch
    {
        DiskLayout.Rdb => "RDB",
        DiskLayout.PiStormMbr => "PiStorm MBR",
        DiskLayout.PiStormGpt => "PiStorm GPT",
        _ => layout.ToString()
    };

    public static string GetTitle(AmigaFileSystem fileSystem) => fileSystem switch
    {
        AmigaFileSystem.Pfs3 => "PFS3",
        AmigaFileSystem.Ffs => "FFS",
        _ => fileSystem.ToString()
    };

    /// <summary>
    /// Describe the partitions, for example "DH0 Workbench 1 GB, DH1 Work 7 GB".
    /// </summary>
    public static string DescribePartitions(DiskFormat format)
    {
        var partitions = string.Join(", ", DiskPartitioner.GetPartitions(format)
            .Select(partition => $"{partition.DeviceName} {partition.VolumeName} {FormatSize(partition.Size)}"));
        return format.Layout == DiskLayout.Rdb
            ? partitions
            : $"FAT32 {DiskFormatter.PiStormBootVolumeName} {FormatSize(DiskPartitioner.PiStormBootSize)}, " +
              $"PiStorm RDB with {partitions}";
    }

    /// <summary>
    /// Format a size in GB, for example "1 GB" or "1.5 GB".
    /// </summary>
    public static string FormatSize(long size) =>
        $"{((double)size / DiskPartitioner.Gigabyte).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} GB";
}
