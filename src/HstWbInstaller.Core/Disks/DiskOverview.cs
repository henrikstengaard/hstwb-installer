namespace HstWbInstaller.Core.Disks;

/// <summary>
/// Partition tables of a disk image, to show how it's partitioned. It has no tables, if it isn't partitioned.
/// A table inside a partition is in <see cref="DiskOverviewPart.Table"/> of the partition.
/// </summary>
public record DiskOverview(string Path, long Size, IReadOnlyList<DiskOverviewTable> Tables);

/// <summary>
/// Master Boot Record, GUID Partition Table or Rigid Disk Block with its parts in the order they are on the disk.
/// </summary>
/// <param name="Title">For example "Master Boot Record" or "Rigid Disk Block in partition 2".</param>
/// <param name="Name">Short name: MBR, GPT or RDB.</param>
/// <param name="Size">Size of the disk or partition the table is in.</param>
public record DiskOverviewTable(string Title, string Name, long Size, IReadOnlyList<DiskOverviewPart> Parts);

/// <summary>
/// Part of a partition table: the table itself, a partition or space that isn't used.
/// </summary>
/// <param name="Name">Table name, partition type of an MBR or GPT partition, or device name of an Amiga partition.</param>
/// <param name="FileSystem">File system or DOS type, or empty if it isn't known.</param>
/// <param name="Number">Partition number from 1, or null if it isn't a partition.</param>
/// <param name="Percent">Percent of the table size, from 0 to 100.</param>
public record DiskOverviewPart(
    DiskOverviewPartType Type,
    string Name,
    string FileSystem,
    int? Number,
    long Size,
    long Offset,
    double Percent)
{
    /// <summary>
    /// Partition table inside the partition, or null. A PiStorm RDB partition has a Rigid Disk Block.
    /// </summary>
    public DiskOverviewTable? Table { get; init; }
}

public enum DiskOverviewPartType
{
    PartitionTable,
    Partition,
    Unallocated
}
