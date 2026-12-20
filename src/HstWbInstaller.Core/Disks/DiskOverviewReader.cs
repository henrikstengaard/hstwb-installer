using System.Collections.Concurrent;
using Hst.Amiga.RigidDiskBlocks;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.Helpers;
using Hst.Imager.Core.Medias;
using Hst.Imager.Core.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace HstWbInstaller.Core.Disks;

/// <summary>
/// Reads the partition tables of a disk image, to show how it's partitioned like Hst Imager does.
/// </summary>
public static class DiskOverviewReader
{
    /// <summary>
    /// Unallocated parts smaller than this percent of the table aren't shown,
    /// for example the first MB before the MBR partitions.
    /// </summary>
    public const double MinUnallocatedPercent = 1;

    private static readonly ConcurrentDictionary<string, (long Length, DateTime LastWriteTime, DiskOverview Overview)>
        Cache = new(AppPaths.PathComparer);

    /// <summary>
    /// Read the partition tables. A disk image that hasn't changed since it was read last isn't read again.
    /// </summary>
    /// <exception cref="IOException">The disk image doesn't exist or can't be read.</exception>
    public static async Task<DiskOverview> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
        {
            throw new IOException($"The disk image '{path}' doesn't exist.");
        }

        var key = file.FullName;
        if (Cache.TryGetValue(key, out var cached) && cached.Length == file.Length &&
            cached.LastWriteTime == file.LastWriteTimeUtc)
        {
            return cached.Overview;
        }

        DiskOverview overview;
        try
        {
            // the caller can be the UI thread, which the tasks must not continue on
            overview = await Task.Run(() => ReadOverviewAsync(path), cancellationToken);
        }
        catch (Exception e) when (e is not IOException and not OperationCanceledException)
        {
            // a damaged disk image can make the readers throw any exception
            throw new IOException($"Failed to read the disk image '{path}': {e.Message}", e);
        }

        Cache[key] = (file.Length, file.LastWriteTimeUtc, overview);
        return overview;
    }

    /// <summary>
    /// Read the partition tables on the thread it's called on.
    /// </summary>
    /// <exception cref="IOException">The disk image doesn't exist or can't be read.</exception>
    public static DiskOverview Read(string path) =>
        Task.Run(() => ReadAsync(path)).GetAwaiter().GetResult();

    private static async Task<DiskOverview> ReadOverviewAsync(string path)
    {
        using var commandHelper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false);
        var mediaResult = await commandHelper.GetReadableFileMedia(path);
        if (mediaResult.IsFaulted)
        {
            throw new IOException(mediaResult.Error.Message);
        }

        using var media = mediaResult.Value;
        var diskInfo = await new DiskInfoReader().ReadDiskInfo(media);

        var tables = new List<DiskOverviewTable>();
        var piStormRdb = await ReadPiStormRdbAsync(media);

        // a GUID Partition Table also has a protective Master Boot Record, which isn't shown
        if (diskInfo.GptPartitionTablePart is { } gpt)
        {
            tables.Add(CreateTable("GUID Partition Table", "GPT", gpt, diskInfo.Size, null, piStormRdb));
        }
        else if (diskInfo.MbrPartitionTablePart is { } mbr)
        {
            tables.Add(CreateTable("Master Boot Record", "MBR", mbr, diskInfo.Size, null, piStormRdb));
        }

        if (diskInfo.RdbPartitionTablePart is { } rdb)
        {
            tables.Add(CreateTable("Rigid Disk Block", "RDB", rdb, diskInfo.Size, diskInfo.RigidDiskBlock));
        }

        return new DiskOverview(path, diskInfo.Size, tables);
    }

    /// <summary>
    /// Read the Rigid Disk Block in the first PiStorm RDB partition. Returns null, if there isn't one.
    /// </summary>
    private static async Task<(int PartitionNumber, DiskOverviewTable Table)?> ReadPiStormRdbAsync(Media media)
    {
        if (MediaHelper.GetPiStormRdbPartitions(media) is not [var (partitionTable, number), ..])
        {
            return null;
        }

        var piStormMedia = MediaHelper.GetPiStormRdbMedia(media, $"{partitionTable}/{number}", "/");
        if (!piStormMedia.HasPiStormRdb)
        {
            return null;
        }

        var diskInfo = await new DiskInfoReader().ReadDiskInfo(piStormMedia.Media);
        return diskInfo.RdbPartitionTablePart is { } rdb
            ? (number, CreateTable($"Rigid Disk Block in partition {number}", "RDB", rdb, diskInfo.Size,
                diskInfo.RigidDiskBlock))
            : null;
    }

    private static DiskOverviewTable CreateTable(string title, string name, PartitionTablePart table, long size,
        RigidDiskBlock? rigidDiskBlock, (int PartitionNumber, DiskOverviewTable Table)? nested = null)
    {
        var parts = new List<DiskOverviewPart>();
        foreach (var part in table.Parts.OrderBy(part => part.StartOffset))
        {
            var percent = size <= 0 ? 0 : 100.0 * part.Size / size;
            switch (part.PartType)
            {
                case PartType.PartitionTable:
                    parts.Add(new DiskOverviewPart(DiskOverviewPartType.PartitionTable, name, string.Empty, null,
                        part.Size, part.StartOffset, percent));
                    break;
                case PartType.Unallocated when percent >= MinUnallocatedPercent:
                    parts.Add(new DiskOverviewPart(DiskOverviewPartType.Unallocated, "Unallocated", string.Empty, null,
                        part.Size, part.StartOffset, percent));
                    break;
                case PartType.Partition:
                    // a DOS type is shown as PDS3 instead of PDS\3, the same as when it's formatted
                    var fileSystem = (part.FileSystem ?? string.Empty).Replace("\\", string.Empty);
                    parts.Add(new DiskOverviewPart(DiskOverviewPartType.Partition,
                        GetPartitionName(part, fileSystem, rigidDiskBlock), fileSystem, part.PartitionNumber,
                        part.Size, part.StartOffset, percent)
                    {
                        Table = nested is { } inner && inner.PartitionNumber == part.PartitionNumber ? inner.Table : null
                    });
                    break;
            }
        }

        return new DiskOverviewTable(title, name, size, parts);
    }

    /// <summary>
    /// Device name of an Amiga partition, or else the file system or partition type, for example "FAT32" or "PiStorm RDB".
    /// </summary>
    private static string GetPartitionName(PartInfo part, string fileSystem, RigidDiskBlock? rigidDiskBlock)
    {
        if (rigidDiskBlock is not null && part.PartitionNumber is { } number &&
            rigidDiskBlock.PartitionBlocks.ElementAtOrDefault(number - 1) is { } block)
        {
            return block.DriveName;
        }

        return fileSystem.Length > 0 ? fileSystem : part.PartitionType ?? string.Empty;
    }
}
