using System.Security.Cryptography;
using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// Rom file to choose for a configuration.
/// </summary>
/// <param name="Name">Name shown to the user.</param>
/// <param name="Path">Path to set in the configuration.</param>
/// <param name="ImageFile">
/// The rom, if it's inside an iso file. <see cref="CopyFromImage"/> then copies it to the path, as emulators can't read it
/// from the iso file.
/// </param>
public record RomOption(string Name, string Path, ScannedFile? ImageFile = null)
{
    private const string InvalidFilenameChars = "<>:\"/\\|?*";

    /// <summary>
    /// Create an option for a rom that is found in a scan.
    /// </summary>
    public static RomOption Create(string name, ScannedFile file) => file.ImagePath is null
        ? new RomOption(name, file.Path)
        : new RomOption(name, GetCopyPath(file), file);

    /// <summary>
    /// Copy the rom from the iso file it's in, and its rom key if it's encrypted. Does nothing, if it's already copied or
    /// isn't in an iso file.
    /// </summary>
    /// <exception cref="IOException">The rom can't be copied.</exception>
    public void CopyFromImage()
    {
        if (ImageFile?.ImagePath is null)
        {
            return;
        }

        var isEncrypted = ImageFile.EncryptedMd5Checksum is not null;
        var directory = System.IO.Path.GetDirectoryName(Path)!;
        var keyPath = System.IO.Path.Combine(directory, KickstartRom.KeyFilename);
        try
        {
            if (File.Exists(Path) && GetChecksum(File.ReadAllBytes(Path)) == GetFileChecksum(ImageFile) &&
                (!isEncrypted || File.Exists(keyPath)))
            {
                return;
            }

            var (rom, key) = ReadFromImage(ImageFile, isEncrypted);
            Directory.CreateDirectory(directory);
            if (key is not null)
            {
                Write(keyPath, key);
            }

            Write(Path, rom);
        }
        catch (Exception e)
        {
            // a damaged iso file can give any exception
            throw new IOException($"Failed to copy rom from '{ImageFile.DisplayPath}': {e.Message}", e);
        }
    }

    private static (byte[] Rom, byte[]? Key) ReadFromImage(ScannedFile file, bool isEncrypted)
    {
        using var image = new IsoImage(file.ImagePath!);
        var rom = Read(image, file.Path);
        if (GetChecksum(rom) != GetFileChecksum(file))
        {
            throw new IOException("It has changed since the last scan.");
        }

        if (!isEncrypted)
        {
            return (rom, null);
        }

        var keyPath = image.EnumerateDirectories([])
            .Select(files => files.Contains(file.Path) ? KickstartRom.FindKey(files) : null)
            .FirstOrDefault(path => path is not null);
        return (rom, Read(image, keyPath ?? throw new IOException("Its rom.key is missing.")));
    }

    private static byte[] Read(IsoImage image, string path)
    {
        using var stream = image.OpenFile(path);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    // never leaves a file that is only partly written
    private static void Write(string path, byte[] bytes)
    {
        var temporaryPath = path + ".tmp";
        File.WriteAllBytes(temporaryPath, bytes);
        File.Move(temporaryPath, path, true);
    }

    /// <summary>
    /// The directory is the checksum, so different roms with the same name don't replace each other, and the path is the
    /// same each time.
    /// </summary>
    private static string GetCopyPath(ScannedFile file)
    {
        // names in an iso file can have characters that aren't valid in the file system
        var filename = string.Concat(System.IO.Path.GetFileName(file.Path)
            .Select(c => char.IsControl(c) || InvalidFilenameChars.Contains(c) ? '_' : c)).TrimEnd('.', ' ');
        return System.IO.Path.Combine(AppPaths.UserRomsDirectory, GetFileChecksum(file)!,
            filename.Length == 0 ? "rom" : filename);
    }

    private static string? GetFileChecksum(ScannedFile file) => file.EncryptedMd5Checksum ?? file.Md5Checksum;

    private static string GetChecksum(byte[] bytes) => Convert.ToHexStringLower(MD5.HashData(bytes));
}
