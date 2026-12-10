using System.Buffers.Binary;
using System.Text;
using Hst.Amiga;
using Hst.Amiga.Extensions;
using Hst.Amiga.FileSystems;
using Hst.Amiga.FileSystems.FastFileSystem;
using Hst.Amiga.FileSystems.Pfs3;
using Hst.Amiga.RigidDiskBlocks;
using Hst.Core.Extensions;
using FileMode = Hst.Amiga.FileSystems.FileMode;

namespace HstWbInstaller.Core.Tests.Installation;

/// <summary>
/// Makes disk images and adf files with made-up files.
/// </summary>
internal static class TestDisks
{
    public const string Dos3 = "DOS3";
    public const string Pfs3 = "PFS3";

    private const int PartitionSize = 10 * 1024 * 1024;

    /// <summary>
    /// Made-up file system. A file system has to be a program with a version, and its size a multiple of 4.
    /// </summary>
    public static byte[] FileSystem => [0, 0, 3, 0xf3, .. "$VER: filesystem 1.0 (01/01/22)     "u8];

    /// <summary>
    /// Create a disk image with a partition for each device name.
    /// </summary>
    /// <param name="path">Path of the disk image.</param>
    /// <param name="fileSystem"><see cref="Dos3"/> or <see cref="Pfs3"/>.</param>
    /// <param name="partitions">Device name, boot priority or null if it isn't bootable, and if it's formatted.</param>
    public static async Task CreateImageAsync(string path, string fileSystem,
        params (string DeviceName, int? BootPriority, bool IsFormatted)[] partitions)
    {
        var size = (partitions.Length + 1) * PartitionSize;
        byte[] dosType = [.. Encoding.ASCII.GetBytes(fileSystem[..3]), 3];

        await using var stream = File.Create(path);
        stream.SetLength(size);

        var rigidDiskBlock = RigidDiskBlock.Create(((long)size).ToUniversalSize());

        rigidDiskBlock.AddFileSystem(dosType, FileSystem);
        foreach (var partition in partitions)
        {
            rigidDiskBlock.AddPartition(partition.DeviceName, PartitionSize, bootable: partition.BootPriority is not null);
            rigidDiskBlock.PartitionBlocks.Last().BootPriority = partition.BootPriority ?? 0;
        }

        await RigidDiskBlockWriter.WriteBlock(rigidDiskBlock, stream);

        foreach (var (partition, block) in partitions.Zip(rigidDiskBlock.PartitionBlocks))
        {
            if (!partition.IsFormatted)
            {
                continue;
            }

            if (fileSystem == Pfs3)
            {
                await Pfs3Formatter.FormatPartition(stream, block, partition.DeviceName);
            }
            else
            {
                await FastFileSystemFormatter.FormatPartition(stream, block, partition.DeviceName);
            }
        }
    }

    /// <summary>
    /// Create an adf file with files. Their content is their path, if it isn't set.
    /// </summary>
    public static async Task CreateAdfAsync(string path, params IEnumerable<TestFile> files)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = File.Create(path);
        var floppy = FloppyDiskConstants.DoubleDensity.Size;
        stream.SetLength(floppy);
        await FastFileSystemFormatter.Format(stream, FloppyDiskConstants.DoubleDensity.LowCyl,
            FloppyDiskConstants.DoubleDensity.HighCyl, FloppyDiskConstants.DoubleDensity.ReservedBlocks,
            FloppyDiskConstants.DoubleDensity.Heads, FloppyDiskConstants.DoubleDensity.Sectors,
            FloppyDiskConstants.BlockSize, FloppyDiskConstants.BlockSize, [0x44, 0x4f, 0x53, 3], "Test");

        await using var volume = await FastFileSystemVolume.MountAdf(stream);
        foreach (var file in files)
        {
            await volume.ChangeDirectory("/");
            var names = file.Path.Split('/');
            foreach (var name in names[..^1])
            {
                if ((await volume.ListEntries()).All(entry => entry.Name != name))
                {
                    await volume.CreateDirectory(name);
                }

                await volume.ChangeDirectory(name);
            }

            await volume.CreateFile(names[^1], false, false);
            await using (var fileStream = await volume.OpenFile(names[^1], FileMode.Append, false, true))
            {
                await fileStream.WriteAsync(file.Content ?? Encoding.Latin1.GetBytes(file.Path));
            }

            if (file.Comment is not null)
            {
                await volume.SetComment(names[^1], file.Comment);
            }

            if (file.Date is { } date)
            {
                await volume.SetDate(names[^1], date);
            }

            if (file.ProtectionBits is { } bits)
            {
                await volume.SetProtectionBits(names[^1], bits);
            }
        }
    }

    /// <summary>
    /// Get all files and directories on a partition of a disk image by their path.
    /// </summary>
    public static async Task<Dictionary<string, Entry>> ReadEntriesAsync(string path, string deviceName)
    {
        await using var stream = File.Open(path, System.IO.FileMode.Open, FileAccess.ReadWrite);
        await using var volume = await MountAsync(stream, deviceName);

        var entries = new Dictionary<string, Entry>();
        var directories = new Stack<string>([string.Empty]);
        while (directories.TryPop(out var directory))
        {
            await ChangeDirectoryAsync(volume, directory);
            foreach (var entry in (await volume.ListEntries()).ToList())
            {
                var entryPath = directory + entry.Name;
                entries.Add(entryPath, entry);
                if (entry.Type == EntryType.Dir)
                {
                    directories.Push(entryPath + "/");
                }
            }
        }

        return entries;
    }

    public static async Task<byte[]> ReadFileAsync(string path, string deviceName, string file)
    {
        await using var stream = File.Open(path, System.IO.FileMode.Open, FileAccess.ReadWrite);
        await using var volume = await MountAsync(stream, deviceName);
        var index = file.LastIndexOf('/') + 1;
        await ChangeDirectoryAsync(volume, file[..index]);

        await using var fileStream = await volume.OpenFile(file[index..], FileMode.Read, false, true);
        using var bytes = new MemoryStream();
        await fileStream.CopyToAsync(bytes);
        return bytes.ToArray();
    }

    /// <summary>
    /// Create an icon of a drawer at 1, 2 with a window at 3, 4 and other data at the end.
    /// </summary>
    public static byte[] CreateIcon(bool hasWindow = true)
    {
        var bytes = new byte[200];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, 0xe310);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(58), 1);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(62), 2);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(66), hasWindow ? 1 : 0);
        BinaryPrimitives.WriteInt16BigEndian(bytes.AsSpan(78), 3);
        BinaryPrimitives.WriteInt16BigEndian(bytes.AsSpan(80), 4);
        Encoding.ASCII.GetBytes("other icon format").CopyTo(bytes, 150);
        return bytes;
    }

    private static async Task<IFileSystemVolume> MountAsync(Stream stream, string deviceName)
    {
        var rigidDiskBlock = await RigidDiskBlockReader.Read(stream);
        var block = rigidDiskBlock.PartitionBlocks.First(partition => partition.DriveName == deviceName);
        return block.DosType[0] == 'P'
            ? await Pfs3Volume.Mount(stream, block)
            : await FastFileSystemVolume.MountPartition(stream, block);
    }

    private static async Task ChangeDirectoryAsync(IFileSystemVolume volume, string directory)
    {
        await volume.ChangeDirectory("/");
        foreach (var name in directory.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            await volume.ChangeDirectory(name);
        }
    }
}

internal record TestFile(string Path, byte[]? Content = null, ProtectionBits? ProtectionBits = null,
    string? Comment = null, DateTime? Date = null)
{
    public static implicit operator TestFile(string path) => new(path);
}
