using Hst.Imager.Core.Commands;
using Hst.Imager.Core.FileSystems;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Emulators;

namespace HstWbInstaller.Core.Disks;

/// <summary>
/// Creates disk images, and partitions and formats them, with a file system that is downloaded or found in the data
/// sets. The emulator can't run and it can't install meanwhile.
/// </summary>
public class DiskCreator
{
    /// <summary>
    /// Id of the data set with the Install disk of Amiga OS 3.1, which has the Fast File System.
    /// </summary>
    public const string FfsDataSetId = "amiga-os-3.1";

    /// <summary>
    /// Id of the Install disk of Amiga OS 3.1 in its data set.
    /// </summary>
    public const string FfsFileId = "amiga-os-3.1-install";

    /// <summary>
    /// Where FFS is copied from, when no file is selected.
    /// </summary>
    public const string FfsDefaultSource = "Install disk of Amiga OS 3.1 from the Data page";

    private readonly DataLibrary _library;
    private readonly ConfigurationRunner _runner;
    private readonly string _fileSystemsDirectory;

    /// <param name="library">Data sets with the Install disk of Amiga OS 3.1.</param>
    /// <param name="runner">Runs configurations, which can't be done while a disk is partitioned.</param>
    /// <param name="fileSystemsDirectory">Directory with downloaded file systems. Null for the one of the user.</param>
    public DiskCreator(DataLibrary library, ConfigurationRunner runner, string? fileSystemsDirectory = null)
    {
        _library = library;
        _runner = runner;
        _fileSystemsDirectory = fileSystemsDirectory ?? AppPaths.UserFileSystemsDirectory;
    }

    /// <summary>
    /// True, while a disk is installed to, created or partitioned.
    /// </summary>
    public bool IsBusy => _runner.IsInstalling;

    /// <summary>
    /// Get the url to download the file system from, and the name of the file. Null for FFS.
    /// </summary>
    public static (string Url, string FileName)? GetDownload(AmigaFileSystem fileSystem) => fileSystem switch
    {
        _ when fileSystem.IsPfs3() => (FormatCommand.Pfs3AioLhaUrl, "pfs3aio.lha"),
        AmigaFileSystem.Sfs0 => (FormatCommand.SmartFileSystemLhaUrl, "SFS.lha"),
        _ => null
    };

    /// <summary>
    /// Get how to partition and format a disk, before the user changes it.
    /// </summary>
    /// <param name="path">Disk image to use the size of, rounded to 0.1 GB, if it exists. Otherwise it's 8 GB.</param>
    public static DiskFormat GetDefaultFormat(string? path = null)
    {
        var size = 8 * DiskPartitioner.Gigabyte;
        try
        {
            if (path is not null && File.Exists(path))
            {
                var length = new FileInfo(path).Length;
                size = Math.Max(DiskPartitioner.MinRdbSize,
                    DiskPartitioner.FromGigabytes(Math.Round((decimal)length / DiskPartitioner.Gigabyte, 1)));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the default size is used
        }

        return new DiskFormat(DiskLayout.Rdb, size, AmigaFileSystem.Pds3);
    }

    /// <summary>
    /// Get what prevents a disk from being partitioned and formatted.
    /// </summary>
    public IReadOnlyList<string> GetProblems(DiskFormat format)
    {
        var problems = DiskPartitioner.GetProblems(format).ToList();
        var name = DiskFormatter.GetFileSystemInfo(format.FileSystem).Name;
        if (format.IsDownloaded)
        {
            // it's downloaded
        }
        else if (format.FileSystemPath.Length > 0)
        {
            if (!File.Exists(format.FileSystemPath))
            {
                problems.Add($"The file '{format.FileSystemPath}' with {name} doesn't exist.");
            }
        }
        else if (!format.FileSystem.IsFfs())
        {
            problems.Add($"Select a file with {name}, or download it from Aminet.");
        }
        else if (format.FileSystem.HasLongFileNames())
        {
            problems.Add($"Select a file with {name} from Amiga OS 3.1.4 or newer. " +
                         $"{DiskFormatTexts.GetTitle(format.FileSystem)} has long file names, which the one from " +
                         "Amiga OS 3.1 doesn't have.");
        }
        else if (GetFfsFile() is null)
        {
            problems.Add(_library.IsScanned
                ? $"Select a file with {name}. The Install disk of Amiga OS 3.1 isn't found on the Data page."
                : "Searching for the Install disk of Amiga OS 3.1, which FFS is copied from.");
        }

        return problems;
    }

    /// <summary>
    /// Get what the user should know before a disk is partitioned and formatted.
    /// </summary>
    public IReadOnlyList<string> GetWarnings(DiskFormat format)
    {
        var warnings = DiskPartitioner.GetWarnings(format).ToList();
        if (format.IsDownloaded && GetDownload(format.FileSystem) is var (url, fileName) &&
            !File.Exists(Path.Combine(_fileSystemsDirectory, fileName)))
        {
            warnings.Add($"{DiskFormatter.GetFileSystemInfo(format.FileSystem).Name} is downloaded from Aminet the " +
                         $"first time: {url}");
        }

        return warnings;
    }

    /// <summary>
    /// Create a disk image, partition and format it. An existing file is replaced.
    /// </summary>
    /// <param name="path">Path of the disk image.</param>
    /// <param name="format">How to partition and format it.</param>
    /// <param name="log">Receives what is done, one line at a time.</param>
    /// <param name="cancellationToken">Stops it. The disk image is then deleted.</param>
    /// <exception cref="IOException">It can't be created, or it fails. The disk image is then deleted.</exception>
    /// <exception cref="OperationCanceledException">It's stopped.</exception>
    public Task CreateAsync(string path, DiskFormat format, IProgress<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(path);
        if (!ConfigurationFileType.DiskImage.Extensions.Contains(Path.GetExtension(fullPath).ToLowerInvariant()))
        {
            throw new IOException(
                $"The disk image must be a {string.Join(", ", ConfigurationFileType.DiskImage.Extensions)} file.");
        }

        if (!Directory.Exists(Path.GetDirectoryName(fullPath)))
        {
            throw new IOException($"The directory of '{fullPath}' doesn't exist.");
        }

        return RunAsync(fullPath, format, true, log, cancellationToken);
    }

    /// <summary>
    /// Partition and format a disk image. Everything on it is deleted, and its size is changed.
    /// </summary>
    /// <param name="path">Path of the disk image.</param>
    /// <param name="format">How to partition and format it.</param>
    /// <param name="log">Receives what is done, one line at a time.</param>
    /// <param name="cancellationToken">Stops it. The disk image is then only partly formatted.</param>
    /// <exception cref="IOException">It can't be partitioned, or it fails.</exception>
    /// <exception cref="OperationCanceledException">It's stopped.</exception>
    public Task FormatAsync(string path, DiskFormat format, IProgress<string>? log = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(Path.GetFullPath(path), format, false, log, cancellationToken);

    private async Task RunAsync(string path, DiskFormat format, bool isNew, IProgress<string>? log,
        CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            throw new IOException("Wait until the installation is done, as it can use the same disk.");
        }

        if (_runner.IsRunning)
        {
            throw new IOException("Close the emulator before partitioning, as it can use the same disk.");
        }

        if (GetProblems(format) is [var problem, ..])
        {
            throw new IOException(problem);
        }

        _runner.IsInstalling = true;
        try
        {
            await Task.Run(() => FormatAsync(path, format, isNew, log, cancellationToken), cancellationToken);
        }
        finally
        {
            _runner.IsInstalling = false;
        }
    }

    private async Task FormatAsync(string path, DiskFormat format, bool isNew, IProgress<string>? log,
        CancellationToken cancellationToken)
    {
        var temporaryFile = (string?)null;
        try
        {
            string fileSystemPath;
            if (format.IsDownloaded && GetDownload(format.FileSystem) is var (url, fileName))
            {
                if (!File.Exists(Path.Combine(_fileSystemsDirectory, fileName)))
                {
                    log?.Report($"Downloading {url}");
                }

                Directory.CreateDirectory(_fileSystemsDirectory);
                fileSystemPath = await FileSystemHelper.DownloadFile(url, _fileSystemsDirectory, fileName);
            }
            else if (format.FileSystemPath.Length > 0)
            {
                fileSystemPath = format.FileSystemPath;
            }
            else
            {
                var file = GetFfsFile() ?? throw new IOException("The Install disk of Amiga OS 3.1 isn't found.");
                if (file.ImagePath is null)
                {
                    fileSystemPath = file.Path;
                }
                else
                {
                    // an adf file in an iso file is copied, so Hst Imager can read it
                    temporaryFile = Path.Combine(Path.GetTempPath(), $"{AppInfo.Name}-{Path.GetRandomFileName()}.adf");
                    using var image = new IsoImage(file.ImagePath);
                    await using var source = image.OpenFile(file.Path);
                    await using var destination = File.Create(temporaryFile);
                    await source.CopyToAsync(destination, cancellationToken);
                    fileSystemPath = temporaryFile;
                }
            }

            await DiskFormatter.FormatAsync(path, format, fileSystemPath, log, isNew, cancellationToken);
        }
        catch (Exception e) when (e is HttpRequestException)
        {
            throw new IOException($"Failed to download the file system: {e.Message}", e);
        }
        finally
        {
            if (temporaryFile is not null)
            {
                try
                {
                    File.Delete(temporaryFile);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // it's only a temporary file
                }
            }
        }
    }

    private ScannedFile? GetFfsFile() => _library.Matches
        .Where(match => match.DataSet.Id.Equals(FfsDataSetId, StringComparison.OrdinalIgnoreCase))
        .SelectMany(match => match.Files)
        .FirstOrDefault(file => file.File.Id.Equals(FfsFileId, StringComparison.OrdinalIgnoreCase) &&
                                file.ScannedFile is not null)
        ?.ScannedFile;
}
