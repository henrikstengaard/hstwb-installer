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
/// File system of the Amiga partitions. The name is its DOS type.
/// </summary>
public enum AmigaFileSystem
{
    /// <summary>
    /// PFS3 with pfs3aio from Aminet. Uses TD64 or NSD commands.
    /// </summary>
    Pfs3,

    /// <summary>
    /// PFS3 with pfs3aio from Aminet. Uses direct SCSI commands.
    /// </summary>
    Pds3,

    /// <summary>
    /// Smart File System with SmartFilesystem from Aminet.
    /// </summary>
    Sfs0,

    /// <summary>
    /// Fast File System with international mode.
    /// </summary>
    Dos3,

    /// <summary>
    /// Fast File System with directory cache.
    /// </summary>
    Dos4,

    /// <summary>
    /// Fast File System with international mode and directory cache.
    /// </summary>
    Dos5,

    /// <summary>
    /// Fast File System with long file names. Needs FastFileSystem from Amiga OS 3.1.4 or newer.
    /// </summary>
    Dos6,

    /// <summary>
    /// Fast File System with long file names and directory cache. Needs FastFileSystem from Amiga OS 3.1.4 or newer.
    /// </summary>
    Dos7
}

/// <summary>
/// What the file systems are and need.
/// </summary>
public static class AmigaFileSystemExtensions
{
    /// <summary>
    /// True, if it's the Fast File System.
    /// </summary>
    public static bool IsFfs(this AmigaFileSystem fileSystem) => fileSystem is AmigaFileSystem.Dos3 or
        AmigaFileSystem.Dos4 or AmigaFileSystem.Dos5 or AmigaFileSystem.Dos6 or AmigaFileSystem.Dos7;

    /// <summary>
    /// True, if it's PFS3.
    /// </summary>
    public static bool IsPfs3(this AmigaFileSystem fileSystem) =>
        fileSystem is AmigaFileSystem.Pfs3 or AmigaFileSystem.Pds3;

    /// <summary>
    /// True, if it has long file names and needs FastFileSystem from Amiga OS 3.1.4 or newer.
    /// </summary>
    public static bool HasLongFileNames(this AmigaFileSystem fileSystem) =>
        fileSystem is AmigaFileSystem.Dos6 or AmigaFileSystem.Dos7;
}

/// <summary>
/// How to partition and format a disk.
/// </summary>
/// <param name="Layout">How the disk is partitioned.</param>
/// <param name="Size">Size of the disk in bytes.</param>
/// <param name="FileSystem">File system of the Amiga partitions.</param>
/// <param name="Download">Download the file system from Aminet. Only PFS3, PDS3 and SFS0 can be downloaded.</param>
/// <param name="FileSystemPath">File with the file system, when it isn't downloaded: the file itself, or an lha, adf or
/// iso file with it. Empty for FFS (DOS3 to DOS7) to use the Install disk of Amiga OS 3.1 from the data sets.</param>
public record DiskFormat(
    DiskLayout Layout,
    long Size,
    AmigaFileSystem FileSystem,
    bool Download = true,
    string FileSystemPath = "")
{
    /// <summary>
    /// True, if the file system is downloaded from Aminet.
    /// </summary>
    public bool IsDownloaded => Download && !FileSystem.IsFfs();
}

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

    public static IReadOnlyList<AmigaFileSystem> FileSystems { get; } =
    [
        AmigaFileSystem.Pfs3, AmigaFileSystem.Pds3, AmigaFileSystem.Sfs0, AmigaFileSystem.Dos3, AmigaFileSystem.Dos4,
        AmigaFileSystem.Dos5, AmigaFileSystem.Dos6, AmigaFileSystem.Dos7
    ];

    public static string GetTitle(DiskLayout layout) => layout switch
    {
        DiskLayout.Rdb => "RDB",
        DiskLayout.PiStormMbr => "PiStorm MBR",
        DiskLayout.PiStormGpt => "PiStorm GPT",
        _ => layout.ToString()
    };

    /// <summary>
    /// Get the DOS type of the file system, for example "PFS3" or "DOS7".
    /// </summary>
    public static string GetTitle(AmigaFileSystem fileSystem) => fileSystem.ToString().ToUpperInvariant();

    /// <summary>
    /// Get a short text about how the file system differs from the others, for example "direct SCSI".
    /// </summary>
    public static string GetLabel(AmigaFileSystem fileSystem) => fileSystem switch
    {
        AmigaFileSystem.Pfs3 => "PFS3, TD64/NSD",
        AmigaFileSystem.Pds3 => "PFS3, direct SCSI",
        AmigaFileSystem.Sfs0 => "Smart File System",
        AmigaFileSystem.Dos3 => "FFS, international",
        AmigaFileSystem.Dos4 => "FFS, dir cache",
        AmigaFileSystem.Dos5 => "FFS, intl., dir cache",
        AmigaFileSystem.Dos6 => "FFS, long filenames",
        AmigaFileSystem.Dos7 => "FFS, long filenames, dir cache",
        _ => string.Empty
    };

    /// <summary>
    /// Get the file system to choose, with its DOS type and label, for example "PDS3: PFS3, direct SCSI".
    /// </summary>
    public static string GetOption(AmigaFileSystem fileSystem) => $"{GetTitle(fileSystem)}: {GetLabel(fileSystem)}";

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
        $"{FormatGigabytes(size)} GB";

    /// <summary>
    /// Format the size of a part of a disk, for example "1.5 GB", "512 MB" or "32 KB".
    /// </summary>
    public static string FormatPartSize(long size)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return size switch
        {
            >= DiskPartitioner.Gigabyte => FormatSize(size),
            >= 1024 * 1024 => $"{((double)size / (1024 * 1024)).ToString("0.#", culture)} MB",
            >= 1024 => $"{((double)size / 1024).ToString("0.#", culture)} KB",
            _ => $"{size} bytes"
        };
    }

    /// <summary>
    /// Short text for a part of a disk, for example "DH0, PDS3, 1 GB".
    /// </summary>
    public static string DescribePart(DiskOverviewPart part) =>
        string.Join(", ", new[] { part.Name, part.FileSystem, FormatPartSize(part.Size) }
            .Where(text => !string.IsNullOrEmpty(text)).Distinct());

    /// <summary>
    /// Format a size as a number of GB with up to one decimal, for example "1" or "0.5".
    /// </summary>
    public static string FormatGigabytes(long size) =>
        ((double)size / DiskPartitioner.Gigabyte).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Parse a number of GB, for example "8" or "0.5", with a dot or the decimal separator of the user.
    /// Returns null, if it isn't a positive number.
    /// </summary>
    public static long? ParseGigabytes(string text)
    {
        // no thousands separators, as "0,5" would then be 5
        var styles = System.Globalization.NumberStyles.AllowDecimalPoint;
        if (!decimal.TryParse(text.Trim(), styles, System.Globalization.CultureInfo.InvariantCulture, out var value) &&
            !decimal.TryParse(text.Trim(), styles, System.Globalization.CultureInfo.CurrentCulture, out value))
        {
            return null;
        }

        return value > 0 && value <= DiskPartitioner.MaxDiskSize / DiskPartitioner.Gigabyte
            ? DiskPartitioner.FromGigabytes(value)
            : null;
    }
}
