using System.Buffers.Binary;
using System.Text;
using Hst.Amiga.Vm.Libraries.Dos;
using Hst.Core;
using Hst.Imager.Core.Caching;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.FileSystems;
using Hst.Imager.Core.Models;
using Hst.Imager.Core.Models.FileSystems;
using Hst.Imager.Core.UaeMetadatas;
using Hst.Imager.Core.Volumes;
using Microsoft.Extensions.Logging.Abstractions;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// New position of an icon, and of the window its drawer opens in. The ones that are null are kept.
/// </summary>
public record IconPosition(int? X = null, int? Y = null, short? DrawerX = null, short? DrawerY = null,
    short? DrawerWidth = null, short? DrawerHeight = null);

/// <summary>
/// Files on mounted partitions, adf files and directories. They are used with Amiga paths, for example
/// "DH0:S/Startup-Sequence". The last name can be an AmigaDOS pattern where it's noted, for example "DH0:Libs/#?.library".
/// </summary>
/// <remarks>
/// Damaged disks can make the file systems throw any exception, and not only <see cref="IOException"/>.
/// </remarks>
public sealed class AmigaVolumes : IDisposable
{
    // an icon file starts with a DiskObject structure. A DrawerData structure is next, if it has a window
    private const ushort IconMagic = 0xe310;
    private const int IconXOffset = 58;
    private const int IconYOffset = 62;
    private const int IconDrawerDataPointerOffset = 66;
    private const int IconDrawerDataOffset = 78;

    private static readonly Encoding StrictLatin1 = Encoding.GetEncoding("iso-8859-1",
        EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    private readonly CommandHelper _commandHelper = new(NullLogger<ICommandHelper>.Instance, false);
    private readonly MemoryAppCache _cache = new();
    private readonly VolumeFactory _volumeFactory;
    private readonly Dictionary<string, MountedVolume> _volumes = new(StringComparer.OrdinalIgnoreCase);

    // partitions are on a disk that is only opened once, and can't be closed before all of them are written
    private readonly Dictionary<string, Media> _disks = [];
    private readonly Dictionary<(string Path, int Number), AmigaVolume> _partitions = [];

    private readonly Lazy<DirectoryInfo> _temporaryDirectory =
        new(() => Directory.CreateTempSubdirectory("hstwb-installer-"));

    public AmigaVolumes()
    {
        _volumeFactory = new VolumeFactory(_commandHelper, [], new UaeMetadataHelper(_cache));
    }

    /// <summary>
    /// Write what is changed and unmount everything.
    /// </summary>
    public void Dispose()
    {
        try
        {
            foreach (var partition in _partitions.Values)
            {
                partition.Dispose();
            }
        }
        finally
        {
            foreach (var disk in _disks.Values)
            {
                disk.Dispose();
            }

            _volumeFactory.Dispose();
            _commandHelper.Dispose();
            _cache.Dispose();
            if (_temporaryDirectory.IsValueCreated)
            {
                _temporaryDirectory.Value.Delete(true);
            }
        }
    }

    public bool IsMounted(string name) => _volumes.ContainsKey(name);

    /// <summary>
    /// Mount a partition on a disk image.
    /// </summary>
    /// <param name="name">Name to use in paths.</param>
    /// <param name="path">Path of the disk image.</param>
    /// <param name="number">Number of the partition, from 1.</param>
    /// <param name="isReadOnly">True, if it can't be changed. It's the same for all partitions on a disk image.</param>
    public async Task MountPartitionAsync(string name, string path, int number, bool isReadOnly)
    {
        path = Path.GetFullPath(path);
        if (!_disks.TryGetValue(path, out var disk))
        {
            disk = Check(isReadOnly
                ? await _commandHelper.GetReadableFileMedia(path)
                : await _commandHelper.GetWritableFileMedia(path));
            _disks.Add(path, disk);
        }

        // a partition can have more than one name
        if (!_partitions.TryGetValue((path, number), out var partition))
        {
            var (_, fileSystem) = Check(await new VolumeMounter().MountRdbFileSystemVolume(disk, number.ToString()));
            partition = new AmigaVolume(disk, PartitionTableType.RigidDiskBlock, number, fileSystem, ownsMedia: false);
            _partitions.Add((path, number), partition);
        }

        AddVolume(name, new MountedVolume(partition, [], isReadOnly, false));
    }

    /// <summary>
    /// Mount an adf file. It can't be changed.
    /// </summary>
    public async Task MountAdfAsync(string name, string path)
    {
        var (volume, root) = Check(await _volumeFactory.Open(Path.GetFullPath(path), VolumeAccess.Read));
        if (volume is not AmigaVolume)
        {
            throw new IOException($"'{path}' isn't an Amiga disk.");
        }

        AddVolume(name, new MountedVolume(volume, root, true, false));
    }

    /// <summary>
    /// Mount an adf file from a stream, for example a file in an iso file. It can't be changed.
    /// </summary>
    public async Task MountAdfAsync(string name, Stream stream, CancellationToken cancellationToken = default)
    {
        var path = GetTemporaryPath(".adf");
        await using (var file = File.Create(path))
        {
            await stream.CopyToAsync(file, cancellationToken);
        }

        await MountAdfAsync(name, path);
    }

    /// <summary>
    /// Mount a directory on the computer. It can't be changed.
    /// </summary>
    public async Task MountDirectoryAsync(string name, string path)
    {
        var (volume, root) = await _volumeFactory.OpenLocalDirectory(Path.GetFullPath(path));
        AddVolume(name, new MountedVolume(volume, root, true, true));
    }

    /// <summary>
    /// Check if a file or directory exists, or if any matches a pattern.
    /// </summary>
    public async Task<bool> ExistsAsync(string path)
    {
        var location = Resolve(path);
        if (await FindAsync(location) is not null)
        {
            return true;
        }

        return AmigaPattern.IsWild(location.Name) &&
               await FindAsync(location.Parent) is { } parent && IsDirectory(parent) &&
               (await ListMatchesAsync(location)).Count > 0;
    }

    public async Task<bool> HasEntriesAsync(string path) => (await ListAsync(Resolve(path))).Count > 0;

    /// <summary>
    /// Copy a file, the contents of a directory, or what matches a pattern.
    /// Dates, comments and protection bits are also copied. Files that exist are replaced.
    /// </summary>
    /// <param name="from">File, directory or pattern.</param>
    /// <param name="to">
    /// Directory, which is created if it doesn't exist. For a single file it's a directory that exists, or the new name.
    /// </param>
    /// <param name="all">True, to copy directories in the directory or matching the pattern too.</param>
    /// <param name="cancellationToken">Cancels between files.</param>
    public async Task CopyAsync(string from, string to, bool all, CancellationToken cancellationToken = default)
    {
        var source = Resolve(from);
        var target = Resolve(to);
        CheckWritable(target);

        var entry = await FindAsync(source);
        if (entry is null)
        {
            var matches = await GetMatchesAsync(source);
            await CopyEntriesAsync(source.Parent, matches.Where(match => all || !IsDirectory(match)), target,
                cancellationToken);
        }
        else if (IsDirectory(entry))
        {
            await CopyContentsAsync(source, target, all, cancellationToken);
        }
        else
        {
            var isTargetDirectory = await FindAsync(target) is { } targetEntry && IsDirectory(targetEntry);
            if (!isTargetDirectory && to.EndsWith('/'))
            {
                throw new IOException($"The directory '{to}' doesn't exist.");
            }

            await CopyFileAsync(source, entry, isTargetDirectory ? target.Append(entry.Name) : target);
        }
    }

    /// <summary>
    /// Create a directory and the ones it's in. Nothing is changed, if it exists.
    /// </summary>
    public async Task MakeDirectoryAsync(string path)
    {
        var location = Resolve(path);
        CheckWritable(location);
        await EnsureDirectoryAsync(location);
    }

    /// <summary>
    /// Remove a file, a directory or what matches a pattern, also if it's protected.
    /// </summary>
    /// <param name="path">File, directory or pattern.</param>
    /// <param name="all">True, to remove directories that aren't empty.</param>
    /// <param name="cancellationToken">Cancels between files.</param>
    public async Task RemoveAsync(string path, bool all, CancellationToken cancellationToken = default)
    {
        var location = Resolve(path);
        CheckWritable(location);

        foreach (var (match, entry) in await FindOrMatchAsync(location))
        {
            await RemoveEntryAsync(match, entry, all, cancellationToken);
        }
    }

    /// <summary>
    /// Rename or move a file or directory on the same volume.
    /// </summary>
    public async Task RenameAsync(string from, string to)
    {
        var source = Resolve(from);
        var target = Resolve(to);
        CheckWritable(source);
        CheckWritable(target);
        await GetAsync(source);

        if (source.Volume.Volume != target.Volume.Volume)
        {
            throw new IOException($"'{from}' can't be renamed to '{to}', as they aren't on the same volume.");
        }

        Check(await source.Volume.Volume.Move(source.Names, target.Names, false));
    }

    /// <summary>
    /// Change the protection bits of a file, a directory or what matches a pattern.
    /// </summary>
    /// <param name="path">File, directory or pattern.</param>
    /// <param name="bits">For example "+rwed", "-p" or "rwed".</param>
    public async Task ProtectAsync(string path, string bits)
    {
        var location = Resolve(path);
        CheckWritable(location);

        var change = Check(AttributesChange.Parse(AttributesMode.Amiga, bits.ToLowerInvariant().Split(' ')));
        foreach (var (match, _) in await FindOrMatchAsync(location))
        {
            Check(await match.Volume.Volume.SetAttributes(match.Names, change));
        }
    }

    /// <summary>
    /// Read a text file. Amiga text files are Latin-1.
    /// </summary>
    public async Task<string> ReadTextAsync(string path) =>
        Encoding.Latin1.GetString(await ReadBytesAsync(Resolve(path)));

    /// <summary>
    /// Write a text file. The protection bits and comment are kept, if it exists.
    /// </summary>
    public async Task WriteTextAsync(string path, string text)
    {
        byte[] bytes;
        try
        {
            bytes = StrictLatin1.GetBytes(text);
        }
        catch (EncoderFallbackException e)
        {
            throw new IOException($"The text for '{path}' has characters that Amiga text files can't have.", e);
        }

        var location = Resolve(path);
        CheckWritable(location);
        await WriteBytesAsync(location, bytes);
    }

    /// <summary>
    /// Extract an lha, lzx or zip file to a directory. It's created if it doesn't exist.
    /// </summary>
    public async Task ExtractAsync(string archive, string to, CancellationToken cancellationToken = default)
    {
        var target = Resolve(to);
        CheckWritable(target);

        // archives are read from files on the computer
        var source = Resolve(archive);
        var path = GetTemporaryPath(Path.GetExtension(source.Name));
        await File.WriteAllBytesAsync(path, await ReadBytesAsync(source), cancellationToken);

        var (volume, root) = Check(await _volumeFactory.Open(path, VolumeAccess.Read));
        if (volume is not ArchiveVolume)
        {
            throw new IOException($"'{archive}' isn't an archive that can be extracted.");
        }

        await CopyContentsAsync(new Location(archive, new MountedVolume(volume, root, true, false), root), target,
            true, cancellationToken);
    }

    /// <summary>
    /// Change where an icon is shown. Everything else in the icon is kept.
    /// </summary>
    /// <param name="path">File, directory or disk with the icon, without .info.</param>
    /// <param name="position">New position.</param>
    public async Task SetIconPositionAsync(string path, IconPosition position)
    {
        var location = Resolve(path + ".info");
        CheckWritable(location);

        // change the bytes, as writing the icon again could lose data of other icon formats in the same file
        var bytes = await ReadBytesAsync(location);
        if (bytes.Length < IconDrawerDataOffset || BinaryPrimitives.ReadUInt16BigEndian(bytes) != IconMagic)
        {
            throw new IOException($"'{location.Path}' isn't an icon that can be changed.");
        }

        if (position.X is { } x)
        {
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(IconXOffset), x);
        }

        if (position.Y is { } y)
        {
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(IconYOffset), y);
        }

        short?[] drawer = [position.DrawerX, position.DrawerY, position.DrawerWidth, position.DrawerHeight];
        if (drawer.Any(value => value is not null))
        {
            if (BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(IconDrawerDataPointerOffset)) == 0 ||
                bytes.Length < IconDrawerDataOffset + drawer.Length * sizeof(short))
            {
                throw new IOException($"'{location.Path}' isn't the icon of a disk or drawer, so it has no window.");
            }

            for (var i = 0; i < drawer.Length; i++)
            {
                if (drawer[i] is { } value)
                {
                    BinaryPrimitives.WriteInt16BigEndian(bytes.AsSpan(IconDrawerDataOffset + i * sizeof(short)), value);
                }
            }
        }

        await WriteBytesAsync(location, bytes);
    }

    private void AddVolume(string name, MountedVolume volume)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains(':') || name.Contains('/'))
        {
            throw new IOException($"'{name}' can't be used as the name of a volume.");
        }

        if (!_volumes.TryAdd(name, volume))
        {
            throw new IOException($"Another volume has the name '{name}'.");
        }
    }

    private Location Resolve(string path)
    {
        var index = path.IndexOf(':');
        if (index < 1)
        {
            throw new IOException($"The path '{path}' has no volume name, for example SYSTEMDIR:.");
        }

        if (!_volumes.TryGetValue(path[..index], out var volume))
        {
            throw new IOException($"There is no volume with the name '{path[..index]}' for the path '{path}'.");
        }

        var relativePath = path[(index + 1)..];
        if (relativePath.EndsWith('/'))
        {
            relativePath = relativePath[..^1];
        }
        else if (relativePath.Length == 0)
        {
            return new Location(path, volume, volume.Root);
        }

        // an empty name is the parent directory on an Amiga. The others could lead out of a directory on the computer
        var names = relativePath.Split('/');
        if (names.Any(name => name.Length == 0 || name.Contains(':') ||
                              (volume.IsDirectory && (name is "." or ".." || name.IndexOfAny(['\\', '\0']) >= 0))))
        {
            throw new IOException($"The path '{path}' isn't valid.");
        }

        return new Location(path, volume, [.. volume.Root, .. names]);
    }

    private static void CheckWritable(Location location)
    {
        if (location.Volume.IsReadOnly)
        {
            throw new IOException($"'{location.Path}' can't be changed, as the volume is read only.");
        }
    }

    private static async Task<Entry?> FindAsync(Location location)
    {
        var result = await location.Volume.Volume.GetEntry(location.Names);
        return result.IsSuccess ? result.Value : null;
    }

    private static async Task<Entry> GetAsync(Location location) =>
        await FindAsync(location) ?? throw new IOException($"'{location.Path}' doesn't exist.");

    private static async Task<IReadOnlyList<Entry>> ListAsync(Location location) =>
        Check(await location.Volume.Volume.ListEntries(location.Names)).ToList();

    private static async Task<IReadOnlyList<Entry>> ListMatchesAsync(Location location)
    {
        var pattern = new AmigaPattern(location.Name, true);
        return (await ListAsync(location.Parent)).Where(entry => pattern.IsMatch(entry.Name)).ToList();
    }

    /// <summary>
    /// Get what matches the pattern in the last name. It's an error, if there isn't any.
    /// </summary>
    private static async Task<IReadOnlyList<Entry>> GetMatchesAsync(Location location)
    {
        if (!AmigaPattern.IsWild(location.Name))
        {
            throw new IOException($"'{location.Path}' doesn't exist.");
        }

        if (!IsDirectory(await GetAsync(location.Parent)))
        {
            throw new IOException($"'{location.Parent.Path}' isn't a directory.");
        }

        var matches = await ListMatchesAsync(location);
        return matches.Count > 0 ? matches : throw new IOException($"Nothing matches '{location.Path}'.");
    }

    private static async Task<IReadOnlyList<(Location Location, Entry Entry)>> FindOrMatchAsync(Location location)
    {
        // the name of a file can have the characters of a pattern
        if (await FindAsync(location) is { } entry)
        {
            return [(location, entry)];
        }

        return (await GetMatchesAsync(location))
            .Select(match => (location.Parent.Append(match.Name), match))
            .ToList();
    }

    private static async Task CopyContentsAsync(Location source, Location target, bool all,
        CancellationToken cancellationToken)
    {
        if (source.Volume.Volume == target.Volume.Volume &&
            source.Names.SequenceEqual(target.Names.Take(source.Names.Length), StringComparer.OrdinalIgnoreCase))
        {
            throw new IOException($"'{source.Path}' can't be copied into itself.");
        }

        var entries = await ListAsync(source);
        await CopyEntriesAsync(source, entries.Where(entry => all || !IsDirectory(entry)), target, cancellationToken);
    }

    private static async Task CopyEntriesAsync(Location source, IEnumerable<Entry> entries, Location target,
        CancellationToken cancellationToken)
    {
        await EnsureDirectoryAsync(target);

        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var entrySource = source.Append(entry.Name);
            var entryTarget = target.Append(entry.Name);
            if (!IsDirectory(entry))
            {
                await CopyFileAsync(entrySource, entry, entryTarget);
                continue;
            }

            var isNew = await FindAsync(entryTarget) is null;
            await CopyContentsAsync(entrySource, entryTarget, true, cancellationToken);
            if (isNew)
            {
                // last, as the date of a directory changes when files are added to it
                Check(await target.Volume.Volume.SetEntryInfo(entryTarget.Names, entry, false));
            }
        }
    }

    private static async Task CopyFileAsync(Location source, Entry entry, Location target)
    {
        // read all of it first, as both can be on the same volume
        using var stream = new MemoryStream(await ReadBytesAsync(source));
        Check(await target.Volume.Volume.WriteFile(target.Names, stream, true));
        Check(await target.Volume.Volume.SetEntryInfo(target.Names, entry, false));
    }

    private static async Task<byte[]> ReadBytesAsync(Location location)
    {
        if (IsDirectory(await GetAsync(location)))
        {
            throw new IOException($"'{location.Path}' is a directory and not a file.");
        }

        await using var stream = Check(await location.Volume.Volume.OpenFile(location.Names));
        using var bytes = new MemoryStream();
        await stream.CopyToAsync(bytes);
        return bytes.ToArray();
    }

    private static async Task WriteBytesAsync(Location location, byte[] bytes)
    {
        var existing = await FindAsync(location);
        using var stream = new MemoryStream(bytes);
        Check(await location.Volume.Volume.WriteFile(location.Names, stream, true));

        if (existing is not null)
        {
            // without the date, so it's the date of the change
            existing.Date = null;
            Check(await location.Volume.Volume.SetEntryInfo(location.Names, existing, false));
        }
    }

    private static async Task EnsureDirectoryAsync(Location location)
    {
        for (var i = location.Volume.Root.Length + 1; i <= location.Names.Length; i++)
        {
            var names = location.Names[..i];
            if (await FindAsync(location with { Names = names }) is not { } entry)
            {
                Check(await location.Volume.Volume.CreateDirectory(names));
            }
            else if (!IsDirectory(entry))
            {
                throw new IOException($"'{location.Path}' can't be a directory, as '{entry.Name}' is a file.");
            }
        }
    }

    private static async Task RemoveEntryAsync(Location location, Entry entry, bool all,
        CancellationToken cancellationToken)
    {
        if (location.IsRoot)
        {
            throw new IOException($"The volume '{location.Path}' can't be removed.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (IsDirectory(entry))
        {
            var children = await ListAsync(location);
            if (children.Count > 0 && !all)
            {
                throw new IOException($"The directory '{location.Path}' isn't empty.");
            }

            foreach (var child in children)
            {
                await RemoveEntryAsync(location.Append(child.Name), child, true, cancellationToken);
            }
        }

        Check(await location.Volume.Volume.Delete(location.Names));
    }

    private string GetTemporaryPath(string extension) =>
        Path.Combine(_temporaryDirectory.Value.FullName, Guid.NewGuid().ToString("N") + extension);

    private static bool IsDirectory(Entry entry) => entry.Type == EntryType.Dir;

    private static void Check(Result result)
    {
        if (result.IsFaulted)
        {
            throw new IOException(result.Error.Message);
        }
    }

    private static T Check<T>(Result<T> result) =>
        result.IsSuccess ? result.Value : throw new IOException(result.Error.Message);

    /// <param name="Volume">Volume with the files.</param>
    /// <param name="Root">Directory in the volume that paths start from.</param>
    /// <param name="IsReadOnly">True, if it can't be changed.</param>
    /// <param name="IsDirectory">True, if it's a directory on the computer.</param>
    private sealed record MountedVolume(IVolume Volume, string[] Root, bool IsReadOnly, bool IsDirectory);

    /// <param name="Path">Path to show to the user.</param>
    /// <param name="Volume">Volume the path is on.</param>
    /// <param name="Names">Names of the directories and the file, from the root of <see cref="IVolume"/>.</param>
    private sealed record Location(string Path, MountedVolume Volume, string[] Names)
    {
        public bool IsRoot => Names.Length == Volume.Root.Length;

        public string Name => IsRoot ? string.Empty : Names[^1];

        public Location Parent => IsRoot
            ? this
            : new Location(Path.TrimEnd('/')[..^Name.Length], Volume, Names[..^1]);

        public Location Append(string name) =>
            new(Path.EndsWith(':') || Path.EndsWith('/') ? Path + name : $"{Path}/{name}", Volume, [.. Names, name]);
    }
}
