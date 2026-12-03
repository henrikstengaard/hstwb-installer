using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Enumeration;
using System.Security.Cryptography;

namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Finds all files in the data directories and inside their iso files, and calculates their MD5 checksums.
/// Checksums are kept in memory, so files that haven't changed aren't read again in the next scan.
/// </summary>
public class DataScanner
{
    // larger than any Amiga OS cd-rom
    private const long MaxChecksumSize = 1024 * 1024 * 1024;

    // much larger than any Kickstart rom or key
    private const long MaxRomSize = 16 * 1024 * 1024;

    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);

    private readonly ConcurrentDictionary<(string Path, long Size, DateTime Modified), string> _checksums = new();

    private readonly ConcurrentDictionary<(string Path, long Size, DateTime Modified), IReadOnlyList<ScannedFile>>
        _imageFiles = new();

    /// <summary>
    /// Scan the directories and their subdirectories. Directories and files that can't be read are returned as errors.
    /// </summary>
    /// <exception cref="OperationCanceledException">The scan is cancelled.</exception>
    public Task<ScanResult> ScanAsync(IEnumerable<string> directories, IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var directoryList = directories.ToList();
        return Task.Run(() => ScanDirectoriesAsync(directoryList, progress, cancellationToken), cancellationToken);
    }

    private async Task<ScanResult> ScanDirectoriesAsync(List<string> directories, IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var paths = new List<string>();
        var knownPaths = new HashSet<string>(AppPaths.PathComparer);
        long lastReport = 0;

        foreach (var directory in directories)
        {
            foreach (var path in EnumerateFiles(directory, errors))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // the same file is found more than once, when directories overlap
                if (knownPaths.Add(path))
                {
                    paths.Add(path);
                }

                Report(0, 0, path);
            }
        }

        var files = new List<ScannedFile>(paths.Count);
        for (var i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            cancellationToken.ThrowIfCancellationRequested();
            Report(i, paths.Count, path);

            try
            {
                files.Add(await ScanFileAsync(path, cancellationToken));
                if (IsoImage.IsImage(path))
                {
                    files.AddRange(await ScanImageAsync(path, errors, file => Report(i, paths.Count, file),
                        cancellationToken));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                files.Add(new ScannedFile(path, null, ChecksumState.Unreadable));
                errors.Add($"Failed to read file '{path}': {e.Message}");
            }
        }

        return new ScanResult(files, errors);

        // limit the number of reports, so a user interface can keep up
        void Report(int scannedFiles, int totalFiles, string path)
        {
            if (progress is null || (lastReport != 0 && Stopwatch.GetElapsedTime(lastReport) < ProgressInterval))
            {
                return;
            }

            lastReport = Stopwatch.GetTimestamp();
            progress.Report(new ScanProgress(scannedFiles, totalFiles, path));
        }
    }

    private static IEnumerable<string> EnumerateFiles(string directory, List<string> errors)
    {
        var rootPath = Path.GetFullPath(directory);
        var directories = new Queue<string>([rootPath]);

        // read one directory at a time, so one that can't be read doesn't stop the others. Discs can have damaged ones
        while (directories.TryDequeue(out var path))
        {
            var isRoot = path == rootPath;
            var files = new List<string>();
            try
            {
                foreach (var (entryPath, isDirectory) in EnumerateEntries(path, !isRoot))
                {
                    if (isDirectory)
                    {
                        directories.Enqueue(entryPath);
                    }
                    else
                    {
                        files.Add(entryPath);
                    }
                }
            }
            catch (DirectoryNotFoundException) when (!isRoot)
            {
                // deleted during the scan
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                errors.Add($"Failed to read directory '{path}': {e.Message}");
            }

            foreach (var file in files)
            {
                yield return file;
            }
        }
    }

    private static FileSystemEnumerable<(string Path, bool IsDirectory)> EnumerateEntries(string directory,
        bool ignoreInaccessible) =>
        new(directory, (ref FileSystemEntry entry) => (entry.ToFullPath(), entry.IsDirectory),
            new EnumerationOptions
            {
                IgnoreInaccessible = ignoreInaccessible,
                AttributesToSkip = FileAttributes.None
            })
        {
            // links can loop. Not all reparse points are links, for example directories in OneDrive
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                !entry.IsDirectory ||
                (entry.Attributes & FileAttributes.ReparsePoint) == 0 ||
                new DirectoryInfo(entry.ToFullPath()).LinkTarget is null
        };

    private async Task<ScannedFile> ScanFileAsync(string path, CancellationToken cancellationToken)
    {
        // get size and time from the open file, as a link has its own
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, true);

        var size = stream.Length;
        var key = (path, size, File.GetLastWriteTimeUtc(stream.SafeFileHandle));
        if (_checksums.TryGetValue(key, out var checksum))
        {
            return new ScannedFile(path, checksum);
        }

        var file = await GetScannedFileAsync(stream, path,
            () => KickstartRom.FindKey(Directory.EnumerateFiles(Path.GetDirectoryName(path)!)) is { } keyPath
                ? File.OpenRead(keyPath)
                : null, cancellationToken);

        // not kept in memory for encrypted roms, because the checksum depends on the key
        if (file is { Md5Checksum: not null, EncryptedMd5Checksum: null })
        {
            _checksums[key] = file.Md5Checksum;
        }

        return file;
    }

    /// <summary>
    /// Scan the files inside an iso file. All that can't be read are one error, as there can be many on a damaged disc.
    /// </summary>
    private async Task<IReadOnlyList<ScannedFile>> ScanImageAsync(string imagePath, List<string> errors,
        Action<string> report, CancellationToken cancellationToken)
    {
        (string, long, DateTime) key;
        using (var handle = File.OpenHandle(imagePath, share: FileShare.ReadWrite))
        {
            key = (imagePath, RandomAccess.GetLength(handle), File.GetLastWriteTimeUtc(handle));
        }

        if (_imageFiles.TryGetValue(key, out var knownFiles))
        {
            return knownFiles;
        }

        var files = new List<ScannedFile>();
        var imageErrors = new List<string>();
        try
        {
            using var image = new IsoImage(imagePath);
            foreach (var paths in image.EnumerateDirectories(imageErrors))
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var path in paths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    report(path);

                    try
                    {
                        await using var stream = image.OpenFile(path);
                        var file = await GetScannedFileAsync(stream, path,
                            () => KickstartRom.FindKey(paths) is { } keyPath ? image.OpenFile(keyPath) : null,
                            cancellationToken);
                        files.Add(file with { ImagePath = imagePath });
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        files.Add(new ScannedFile(path, null, ChecksumState.Unreadable, ImagePath: imagePath));
                        imageErrors.Add($"'{path}': {e.Message}");
                    }
                }
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            errors.Add($"Failed to read files in '{imagePath}': {e.Message}");
            return files;
        }

        if (imageErrors.Count == 0)
        {
            _imageFiles[key] = files;
        }
        else
        {
            var more = imageErrors.Count == 1 ? string.Empty : $" And {imageErrors.Count - 1} more.";
            errors.Add($"Failed to read files in '{imagePath}': {imageErrors[0]}{more}");
        }

        return files;
    }

    private static async Task<ScannedFile> GetScannedFileAsync(Stream stream, string path, Func<Stream?> openRomKey,
        CancellationToken cancellationToken)
    {
        var size = stream.Length;
        if (size > MaxChecksumSize)
        {
            return new ScannedFile(path, null, ChecksumState.TooLarge);
        }

        if (size > MaxRomSize)
        {
            return new ScannedFile(path, Convert.ToHexStringLower(await MD5.HashDataAsync(stream, cancellationToken)));
        }

        var bytes = await ReadAsync(stream, cancellationToken);
        if (!KickstartRom.IsEncrypted(bytes))
        {
            return new ScannedFile(path, GetChecksum(bytes));
        }

        await using var keyStream = openRomKey();
        var romKey = keyStream is null ? [] : await ReadAsync(keyStream, cancellationToken);
        return romKey.Length == 0
            ? new ScannedFile(path, null, ChecksumState.RomKeyMissing)
            : new ScannedFile(path, GetChecksum(KickstartRom.Decrypt(bytes, romKey)),
                EncryptedMd5Checksum: GetChecksum(bytes));
    }

    private static async Task<byte[]> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var bytes = new byte[stream.Length];
        await stream.ReadExactlyAsync(bytes, cancellationToken);
        return bytes;
    }

    private static string GetChecksum(byte[] bytes) => Convert.ToHexStringLower(MD5.HashData(bytes));
}
