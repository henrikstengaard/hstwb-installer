using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Enumeration;
using System.Security.Cryptography;

namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Finds all files in the data directories and calculates their MD5 checksums.
/// Checksums are kept in memory, so files that haven't changed aren't read again in the next scan.
/// </summary>
public class DataScanner
{
    private const string RomKeyFilename = "rom.key";

    // larger than any Amiga OS cd-rom
    private const long MaxChecksumSize = 1024 * 1024 * 1024;

    // much larger than any Kickstart rom or key
    private const long MaxRomSize = 16 * 1024 * 1024;

    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);

    private readonly ConcurrentDictionary<(string Path, long Size, DateTime Modified), string> _checksums = new();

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
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Report(files.Count, paths.Count, path);

            try
            {
                files.Add(await ScanFileAsync(path, cancellationToken));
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

        if (size > MaxChecksumSize)
        {
            return new ScannedFile(path, null, ChecksumState.TooLarge);
        }

        if (size <= MaxRomSize)
        {
            var bytes = new byte[size];
            await stream.ReadExactlyAsync(bytes, cancellationToken);

            // not kept in memory, because the checksum depends on the key
            if (KickstartRom.IsEncrypted(bytes))
            {
                return await ReadRomKeyAsync(path, cancellationToken) is { } romKey
                    ? new ScannedFile(path, GetChecksum(KickstartRom.Decrypt(bytes, romKey)),
                        EncryptedMd5Checksum: GetChecksum(bytes))
                    : new ScannedFile(path, null, ChecksumState.RomKeyMissing);
            }

            checksum = GetChecksum(bytes);
        }
        else
        {
            checksum = Convert.ToHexStringLower(await MD5.HashDataAsync(stream, cancellationToken));
        }

        _checksums[key] = checksum;
        return new ScannedFile(path, checksum);
    }

    private static string GetChecksum(byte[] bytes) => Convert.ToHexStringLower(MD5.HashData(bytes));

    private static async Task<byte[]?> ReadRomKeyAsync(string romPath, CancellationToken cancellationToken)
    {
        // the name can be in upper case, which matters on Linux
        var keyPath = Directory.EnumerateFiles(Path.GetDirectoryName(romPath)!)
            .FirstOrDefault(path => Path.GetFileName(path).Equals(RomKeyFilename, StringComparison.OrdinalIgnoreCase));

        if (keyPath is null)
        {
            return null;
        }

        var key = await File.ReadAllBytesAsync(keyPath, cancellationToken);
        return key.Length == 0 ? null : key;
    }
}
