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
public record InstallTarget(string Path, IReadOnlyList<InstallPartition> Partitions)
{
    /// <summary>
    /// The partition the Amiga boots from.
    /// </summary>
    public InstallPartition SystemPartition => Partitions[0];
}
