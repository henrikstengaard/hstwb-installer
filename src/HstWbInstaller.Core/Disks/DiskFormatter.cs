using Hst.Amiga.VersionStrings;
using Hst.Core;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.Commands.GptCommands;
using Hst.Imager.Core.Models;
using Microsoft.Extensions.Logging.Abstractions;
using ImagerConstants = Hst.Imager.Core.Constants;

namespace HstWbInstaller.Core.Disks;

/// <summary>
/// Creates a disk image, partitions it and formats the partitions.
/// </summary>
public static class DiskFormatter
{
    /// <summary>
    /// Name of the FAT32 partition on a PiStorm disk.
    /// </summary>
    public const string PiStormBootVolumeName = "BOOT";

    private const uint MaxTransfer = 0x1fe00;
    private const int BlockSize = 512;

    /// <summary>
    /// Create the disk image, partition it and format it. An existing file is replaced.
    /// </summary>
    /// <param name="path">Path of the disk image. Its extension says if it's a vhd file.</param>
    /// <param name="format">How to partition and format it.</param>
    /// <param name="fileSystemPath">File with the Amiga file system: the file itself, or an lha, adf or iso file with it.</param>
    /// <param name="log">Receives what is done, one line at a time.</param>
    /// <param name="deleteOnFailure">Delete the disk image, if it fails or is stopped.</param>
    /// <param name="cancellationToken">Stops it between the steps.</param>
    /// <exception cref="IOException">It fails.</exception>
    /// <exception cref="OperationCanceledException">It's stopped.</exception>
    public static async Task FormatAsync(string path, DiskFormat format, string fileSystemPath,
        IProgress<string>? log, bool deleteOnFailure, CancellationToken cancellationToken)
    {
        if (DiskPartitioner.GetProblems(format) is [var problem, ..])
        {
            throw new IOException(problem);
        }

        var temporaryDirectory = Path.Combine(Path.GetTempPath(), AppInfo.Name, Path.GetRandomFileName());
        try
        {
            using var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false,
                createSparseFiles: true, useCache: false, CacheType.Disk);
            var formatter = new Formatter(helper, Path.GetFullPath(path), format, log, cancellationToken);

            // the file system is found first, so nothing is changed if it's missing
            var fileSystem = await formatter.PrepareFileSystemAsync(fileSystemPath, temporaryDirectory);
            await formatter.FormatAsync(fileSystem);
        }
        catch (Exception e)
        {
            if (deleteOnFailure)
            {
                TryDelete(path);
            }

            if (e is IOException or OperationCanceledException)
            {
                throw;
            }

            // the file systems can throw any exception, for example when a disk can't be written
            throw new IOException(e.Message, e);
        }
        finally
        {
            try
            {
                if (Directory.Exists(temporaryDirectory))
                {
                    Directory.Delete(temporaryDirectory, true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // it's only a temporary file
            }
        }
    }

    /// <summary>
    /// Get the DOS type and name of the file system.
    /// </summary>
    public static (string DosType, string Name) GetFileSystemInfo(AmigaFileSystem fileSystem) =>
        (DiskFormatTexts.GetTitle(fileSystem), fileSystem switch
        {
            _ when fileSystem.IsPfs3() => "pfs3aio",
            AmigaFileSystem.Sfs0 => "SmartFilesystem",
            _ when fileSystem.IsFfs() => "FastFileSystem",
            _ => throw new ArgumentOutOfRangeException(nameof(fileSystem), fileSystem, null)
        });

    /// <summary>
    /// True, if FastFileSystem of the version has long file names for DOS6 and DOS7: 46.13 from Amiga OS 3.1.4 or newer.
    /// </summary>
    public static bool HasLongFileNames(int version, int revision) => version > 46 || version == 46 && revision >= 13;

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the error that it failed is more important
        }
    }

    private sealed class Formatter(
        ICommandHelper helper,
        string path,
        DiskFormat format,
        IProgress<string>? log,
        CancellationToken cancellationToken)
    {
        private readonly (string DosType, string Name) _fileSystem = GetFileSystemInfo(format.FileSystem);

        public async Task<string> PrepareFileSystemAsync(string fileSystemPath, string temporaryDirectory)
        {
            Report($"Finding {_fileSystem.Name} in '{Path.GetFileName(fileSystemPath)}'");
            var result = await AmigaFileSystemHelper.FindFileSystemInMedia(helper, fileSystemPath, _fileSystem.Name);
            Check(result, $"Failed to read '{fileSystemPath}'");
            if (result.Value.Item2.Length == 0)
            {
                throw new IOException($"There is no {_fileSystem.Name} in '{fileSystemPath}'.");
            }

            CheckVersion(result.Value.Item2);

            Directory.CreateDirectory(temporaryDirectory);
            var file = Path.Combine(temporaryDirectory, _fileSystem.Name);
            await File.WriteAllBytesAsync(file, result.Value.Item2, cancellationToken);
            return file;
        }

        private void CheckVersion(byte[] data)
        {
            if (!format.FileSystem.HasLongFileNames())
            {
                return;
            }

            // a file system without a version string is used as it is
            var version = VersionStringReader.Parse(VersionStringReader.Read(data));
            if (version != null && !HasLongFileNames(version.Version, version.Revision))
            {
                throw new IOException(
                    $"{_fileSystem.Name} {version.Version}.{version.Revision} doesn't have the long file names of " +
                    $"{_fileSystem.DosType}. Select FastFileSystem from Amiga OS 3.1.4 or newer.");
            }
        }

        public async Task FormatAsync(string fileSystemFile)
        {
            Report($"Creating disk image of {DiskFormatTexts.FormatSize(format.Size)}");
            await RunAsync(new BlankCommand(NullLogger<BlankCommand>.Instance, helper, path,
                new Size(format.Size, Unit.Bytes), false), "Failed to create the disk image");

            var rdbPath = format.Layout switch
            {
                DiskLayout.PiStormMbr => await PartitionMbrAsync(),
                DiskLayout.PiStormGpt => await PartitionGptAsync(),
                _ => path
            };

            await FormatRdbAsync(rdbPath, fileSystemFile);
        }

        private async Task<string> PartitionMbrAsync()
        {
            Report("Creating Master Boot Record");
            await RunAsync(new MbrInitCommand(NullLogger<MbrInitCommand>.Instance, helper, [], path),
                "Failed to create the Master Boot Record");

            var (rdbFirst, rdbLast) = DiskPartitioner.GetPiStormRdbSectors(format.Size);
            Report($"Adding FAT32 partition of {DiskFormatTexts.FormatSize(DiskPartitioner.PiStormBootSize)}");
            await RunAsync(new MbrPartAddCommand(NullLogger<MbrPartAddCommand>.Instance, helper, [], path,
                    nameof(MbrPartType.Fat32Lba), new Size(), DiskPartitioner.FirstSector, rdbFirst - 1, active: true),
                "Failed to add the FAT32 partition");

            Report($"Formatting {PiStormBootVolumeName} with FAT32");
            await RunAsync(new MbrPartFormatCommand(NullLogger<MbrPartFormatCommand>.Instance, helper, [], path, 1,
                PiStormBootVolumeName, "FAT32", 0), "Failed to format the FAT32 partition");

            Report("Adding PiStorm RDB partition");
            await RunAsync(new MbrPartAddCommand(NullLogger<MbrPartAddCommand>.Instance, helper, [], path,
                    nameof(MbrPartType.PiStormRdb), new Size(), rdbFirst, rdbLast, active: false),
                "Failed to add the PiStorm RDB partition");

            return Path.Combine(path, "mbr", "2");
        }

        private async Task<string> PartitionGptAsync()
        {
            Report("Creating GUID Partition Table");
            await RunAsync(new GptInitCommand(NullLogger<GptInitCommand>.Instance, helper, [], path),
                "Failed to create the GUID Partition Table");

            var (rdbFirst, rdbLast) = DiskPartitioner.GetPiStormRdbSectors(format.Size);
            Report($"Adding FAT32 partition of {DiskFormatTexts.FormatSize(DiskPartitioner.PiStormBootSize)}");
            await RunAsync(new GptPartAddCommand(NullLogger<GptPartAddCommand>.Instance, helper, [], path,
                    nameof(GptPartType.Fat32), "Boot", new Size(), DiskPartitioner.FirstSector, rdbFirst - 1),
                "Failed to add the FAT32 partition");

            Report($"Formatting {PiStormBootVolumeName} with FAT32");
            await RunAsync(new GptPartFormatCommand(NullLogger<GptPartFormatCommand>.Instance, helper, [], path, 1,
                GptPartType.Fat32, PiStormBootVolumeName, 0), "Failed to format the FAT32 partition");

            Report("Adding PiStorm RDB partition");
            await RunAsync(new GptPartAddCommand(NullLogger<GptPartAddCommand>.Instance, helper, [], path,
                    ImagerConstants.GuidPartitionTypes.PiStormRdb.ToString(), ImagerConstants.FileSystemNames.PiStormRdb,
                    new Size(), rdbFirst, rdbLast),
                "Failed to add the PiStorm RDB partition");

            return Path.Combine(path, "gpt", "2");
        }

        private async Task FormatRdbAsync(string rdbPath, string fileSystemFile)
        {
            Report("Creating Rigid Disk Block");
            await RunAsync(new RdbInitCommand(NullLogger<RdbInitCommand>.Instance, helper, [], rdbPath, "HstWB",
                new Size(), string.Empty, 0), "Failed to create the Rigid Disk Block");

            Report($"Adding file system {_fileSystem.Name}");
            await RunAsync(new RdbFsAddCommand(NullLogger<RdbFsAddCommand>.Instance, helper, [], rdbPath,
                    fileSystemFile, _fileSystem.DosType, _fileSystem.Name, null, null),
                $"Failed to add the file system {_fileSystem.Name}");

            var partitions = DiskPartitioner.GetPartitions(format);
            for (var i = 0; i < partitions.Count; i++)
            {
                var partition = partitions[i];

                // the last partition gets what is left
                var size = i < partitions.Count - 1 ? new Size(partition.Size, Unit.Bytes) : new Size();

                Report($"Adding partition {partition.DeviceName}");
                await RunAsync(new RdbPartAddCommand(NullLogger<RdbPartAddCommand>.Instance, helper, [], rdbPath,
                        partition.DeviceName, _fileSystem.DosType, size, null, null, null, MaxTransfer, null,
                        false, partition.Bootable, null, BlockSize, false, null),
                    $"Failed to add the partition {partition.DeviceName}");

                Report($"Formatting {partition.VolumeName} ({partition.DeviceName})");
                await RunAsync(new RdbPartFormatCommand(NullLogger<RdbPartFormatCommand>.Instance, helper, [],
                        rdbPath, i + 1, partition.VolumeName, false, string.Empty, _fileSystem.DosType),
                    $"Failed to format the partition {partition.DeviceName}");
            }
        }

        private async Task RunAsync(CommandBase command, string error)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Check(await command.Execute(cancellationToken), error);
        }

        private void Report(string text) => log?.Report(text);

        private static void Check(Result result, string error)
        {
            if (result.IsFaulted)
            {
                throw new IOException($"{error}: {result.Error.Message}");
            }
        }
    }
}
