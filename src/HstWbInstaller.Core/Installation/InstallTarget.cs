namespace HstWbInstaller.Core.Installation;

/// <summary>
/// Formatted partition on a disk image.
/// </summary>
/// <param name="Number">Number of the partition on the disk, from 1.</param>
/// <param name="DeviceName">Device name, for example DH0.</param>
/// <param name="HasFiles">True, if there are files or directories on the partition.</param>
public record InstallPartition(int Number, string DeviceName, bool HasFiles);

/// <summary>
/// Disk image to install to.
/// </summary>
/// <param name="Path">Path of the disk image.</param>
/// <param name="Partitions">The partitions that are formatted. The one the Amiga boots from is the first.</param>
/// <param name="RdbPath">Where the Rigid Disk Block is in the disk image: empty at the start of it,
/// or a PiStorm RDB partition, for example mbr/2 or gpt/2.</param>
public record InstallTarget(string Path, IReadOnlyList<InstallPartition> Partitions, string RdbPath = "")
{
    /// <summary>
    /// True, if the Amiga partitions are in a PiStorm RDB partition.
    /// </summary>
    public bool IsPiStorm => RdbPath.Length > 0;

    /// <summary>
    /// The partition the Amiga boots from.
    /// </summary>
    public InstallPartition SystemPartition => Partitions[0];
}
