namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Detects and decrypts Kickstart roms from Cloanto Amiga Forever.
/// </summary>
public static class KickstartRom
{
    public const string KeyFilename = "rom.key";

    private static ReadOnlySpan<byte> EncryptedHeader => "AMIROMTYPE1"u8;

    public static bool IsEncrypted(ReadOnlySpan<byte> bytes) => bytes.StartsWith(EncryptedHeader);

    /// <summary>
    /// Find rom.key in the files of a directory. The name can be in upper case, which matters on Linux.
    /// </summary>
    public static string? FindKey(IEnumerable<string> paths) => paths.FirstOrDefault(path =>
        Path.GetFileName(path).Equals(KeyFilename, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Decrypt an encrypted rom with the bytes of rom.key.
    /// </summary>
    public static byte[] Decrypt(ReadOnlySpan<byte> encryptedRom, ReadOnlySpan<byte> key)
    {
        if (!IsEncrypted(encryptedRom))
        {
            throw new ArgumentException("Rom is not encrypted.", nameof(encryptedRom));
        }

        if (key.IsEmpty)
        {
            throw new ArgumentException("Key is empty.", nameof(key));
        }

        var rom = encryptedRom[EncryptedHeader.Length..].ToArray();
        for (var i = 0; i < rom.Length; i++)
        {
            rom[i] ^= key[i % key.Length];
        }

        return rom;
    }
}
