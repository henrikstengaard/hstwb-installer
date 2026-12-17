using Hst.Amiga.RigidDiskBlocks;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.Helpers;
using Microsoft.Extensions.Logging.Abstractions;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// Reads the partitions of a disk image, to find out if it can be installed to.
/// </summary>
public static class InstallTargetReader
{
    /// <exception cref="IOException">The disk image can't be read or installed to.</exception>
    public static InstallTarget Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new IOException($"The disk image '{path}' doesn't exist.");
        }

        try
        {
            // the caller can be the UI thread, which the tasks must not continue on
            return Task.Run(() => ReadAsync(path)).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is not IOException)
        {
            // a damaged disk image can make the file systems throw any exception
            throw new IOException($"Failed to read the disk image '{path}': {e.Message}", e);
        }
    }

    private static async Task<InstallTarget> ReadAsync(string path)
    {
        var (blocks, rdbPath) = await ReadPartitionBlocksAsync(path);
        var systemBlock = blocks
            .Where(block => block is { Bootable: true, NoMount: false })
            .MaxBy(block => block.BootPriority);
        if (systemBlock is null)
        {
            throw new IOException($"The disk image '{path}' has no bootable partition.");
        }

        var partitions = new List<InstallPartition>();
        foreach (var block in blocks.OrderByDescending(block => block == systemBlock))
        {
            try
            {
                using var volumes = new AmigaVolumes();
                var number = blocks.IndexOf(block) + 1;
                await volumes.MountPartitionAsync(block.DriveName, path, number, isReadOnly: true, rdbPath);
                partitions.Add(new InstallPartition(number, block.DriveName,
                    await volumes.HasEntriesAsync($"{block.DriveName}:")));
            }
            catch (Exception e)
            {
                // only the system partition has to be formatted
                if (block == systemBlock)
                {
                    throw new IOException(
                        $"The bootable partition {block.DriveName} on the disk image '{path}' isn't formatted, " +
                        $"or its file system isn't supported: {e.Message}", e);
                }
            }
        }

        return new InstallTarget(path, partitions, rdbPath);
    }

    /// <summary>
    /// Read the partitions in the Rigid Disk Block at the start of the disk, or else in the first PiStorm RDB partition.
    /// </summary>
    private static async Task<(List<PartitionBlock> Blocks, string RdbPath)> ReadPartitionBlocksAsync(string path)
    {
        using var commandHelper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false);
        var mediaResult = await commandHelper.GetReadableFileMedia(path);
        if (mediaResult.IsFaulted)
        {
            throw new IOException(mediaResult.Error.Message);
        }

        using var media = mediaResult.Value;
        if (await MediaHelper.ReadRigidDiskBlockFromMedia(media) is { } rigidDiskBlock)
        {
            return (rigidDiskBlock.PartitionBlocks.ToList(), string.Empty);
        }

        if (MediaHelper.GetPiStormRdbPartitions(media) is [var (partitionTable, number), ..])
        {
            var rdbPath = $"{partitionTable}/{number}";
            var piStormMedia = MediaHelper.GetPiStormRdbMedia(media, rdbPath, "/");
            if (piStormMedia.HasPiStormRdb &&
                await MediaHelper.ReadRigidDiskBlockFromMedia(piStormMedia.Media) is { } piStormRigidDiskBlock)
            {
                return (piStormRigidDiskBlock.PartitionBlocks.ToList(), rdbPath);
            }

            throw new IOException(
                $"The PiStorm RDB partition on the disk image '{path}' isn't partitioned. It has no Rigid Disk Block.");
        }

        throw new IOException($"The disk image '{path}' isn't partitioned for an Amiga. It has no Rigid Disk Block.");
    }
}
