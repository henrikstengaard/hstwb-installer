namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Tells if the MD5 checksum of a scanned file is known, and if not, why.
/// </summary>
public enum ChecksumState
{
    Calculated,

    /// <summary>
    /// The file is an encrypted Kickstart rom, and there is no usable rom.key in the same directory.
    /// </summary>
    RomKeyMissing,

    TooLarge,
    Unreadable
}

/// <summary>
/// File found in one of the data directories.
/// </summary>
/// <param name="Path">Full path of the file, or its path inside the iso file.</param>
/// <param name="Md5Checksum">
/// Lower case hex MD5 checksum, of the decrypted rom if it's an encrypted Kickstart rom. Null, if it isn't known.
/// </param>
/// <param name="ChecksumState">Tells why the checksum isn't known.</param>
/// <param name="EncryptedMd5Checksum">
/// Lower case hex MD5 checksum of the file itself, if it's an encrypted Kickstart rom that is decrypted. Otherwise null.
/// </param>
/// <param name="ImagePath">Full path of the iso file the file is inside. Null, if it's a normal file.</param>
public record ScannedFile(string Path, string? Md5Checksum, ChecksumState ChecksumState = ChecksumState.Calculated,
    string? EncryptedMd5Checksum = null, string? ImagePath = null)
{
    /// <summary>
    /// Path to show to the user.
    /// </summary>
    public string DisplayPath => ImagePath is null ? Path : $"{ImagePath} > {Path}";
}

/// <summary>
/// Files found in the data directories, and the directories and files that could not be read.
/// </summary>
public record ScanResult(IReadOnlyList<ScannedFile> Files, IReadOnlyList<string> Errors);

/// <summary>
/// Progress of a scan. <see cref="TotalFiles"/> is 0 while the directories are searched for files.
/// </summary>
public record ScanProgress(int ScannedFiles, int TotalFiles, string Path);
