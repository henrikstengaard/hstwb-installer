using DiscUtils.Iso9660;

namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Reads the files inside an iso file, without mounting it. Paths in it are relative and have / on all operating systems.
/// </summary>
/// <remarks>
/// A damaged image can make the reader throw any exception, and not only <see cref="IOException"/>.
/// </remarks>
internal sealed class IsoImage : IDisposable
{
    // directories can be nested without end in a damaged image
    private const int MaxDepth = 32;

    private readonly FileStream _stream;
    private readonly CDReader _reader;

    /// <exception cref="IOException">The file can't be read, or it's not an iso file.</exception>
    public IsoImage(string path)
    {
        _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920);
        try
        {
            if (!CDReader.Detect(_stream))
            {
                throw new IOException("It has no ISO 9660 file system.");
            }

            // long filenames are used when the image has them
            _reader = new CDReader(_stream, joliet: true, hideVersions: true);
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    public static bool IsImage(string path) =>
        Path.GetExtension(path).Equals(".iso", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Get the paths of the files in each directory. Directories that can't be read are added to the errors.
    /// </summary>
    public IEnumerable<IReadOnlyList<string>> EnumerateDirectories(List<string> errors)
    {
        var directories = new Queue<(string Path, int Depth)>([(string.Empty, 0)]);
        while (directories.TryDequeue(out var directory))
        {
            var files = new List<string>();
            try
            {
                files.AddRange(_reader.GetFiles(directory.Path).Select(Normalize));
                if (directory.Depth < MaxDepth)
                {
                    foreach (var path in _reader.GetDirectories(directory.Path))
                    {
                        directories.Enqueue((Normalize(path), directory.Depth + 1));
                    }
                }
            }
            catch (Exception e)
            {
                errors.Add($"'{directory.Path}': {e.Message}");
            }

            yield return files;
        }
    }

    public Stream OpenFile(string path) => _reader.OpenFile(path, FileMode.Open, FileAccess.Read);

    public void Dispose()
    {
        _reader.Dispose();
        _stream.Dispose();
    }

    private static string Normalize(string path) => path.Replace('\\', '/').Trim('/');
}
