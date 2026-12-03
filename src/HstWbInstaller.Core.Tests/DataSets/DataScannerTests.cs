using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Tests.DataSets;

public sealed class DataScannerTests : IDisposable
{
    private static readonly byte[] Content = [1, 2, 3, 4, 5];
    private static readonly byte[] Rom = Enumerable.Range(0, 1000).Select(i => (byte)(i * 7)).ToArray();
    private static readonly byte[] RomKey = [10, 20, 30];

    private readonly TemporaryDirectory _directory = new();
    private readonly DataScanner _scanner = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task FilesInSubdirectoriesAreFoundWithChecksum()
    {
        var path = _directory.Write(Content, "sub", "deeper", "file");
        var emptyPath = _directory.Write([], "empty.adf");

        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Empty(result.Errors);
        Assert.Equivalent(new[]
        {
            new ScannedFile(path, TemporaryDirectory.GetMd5(Content)),
            new ScannedFile(emptyPath, TemporaryDirectory.GetMd5([]))
        }, result.Files, true);
    }

    [Fact]
    public async Task LargeFileHasChecksum()
    {
        // larger than files that are checked for being a rom
        var bytes = new byte[17 * 1024 * 1024];
        Random.Shared.NextBytes(bytes);
        _directory.Write(bytes, "large.iso");

        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Equal(TemporaryDirectory.GetMd5(bytes), Assert.Single(result.Files).Md5Checksum);
    }

    [Fact]
    public async Task FileInOverlappingDirectoriesIsFoundOnce()
    {
        _directory.Write(Content, "sub", "a.adf");

        var result = await _scanner.ScanAsync([_directory.GetPath("sub"), _directory.Path, _directory.Path]);

        Assert.Single(result.Files);
    }

    [Fact]
    public async Task MissingDirectoryIsReportedAndOthersAreScanned()
    {
        _directory.Write(Content, "sub", "a.adf");

        var result = await _scanner.ScanAsync([_directory.GetPath("missing"), _directory.GetPath("sub")]);

        Assert.Contains("missing", Assert.Single(result.Errors));
        Assert.Single(result.Files);
    }

    [Fact]
    public async Task UnreadableFileIsReportedAndKeepsItsName()
    {
        var path = _directory.Write(Content, "locked.adf");
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Contains(path, Assert.Single(result.Errors));
        Assert.Equal(new ScannedFile(path, null, ChecksumState.Unreadable), Assert.Single(result.Files));
    }

    [Theory]
    [InlineData("rom.key")]
    [InlineData("ROM.KEY")]
    public async Task EncryptedRomHasChecksumsOfDecryptedRomAndFile(string keyFilename)
    {
        var encryptedRom = Encrypt(Rom);
        var path = _directory.Write(encryptedRom, "kick.rom");
        _directory.Write(RomKey, keyFilename);

        var result = await _scanner.ScanAsync([_directory.Path]);

        var file = result.Files.Single(file => file.Path == path);
        Assert.Equal(TemporaryDirectory.GetMd5(Rom), file.Md5Checksum);
        Assert.Equal(TemporaryDirectory.GetMd5(encryptedRom), file.EncryptedMd5Checksum);
    }

    [Fact]
    public async Task EncryptedRomWithoutKeyHasNoChecksumUntilKeyIsAdded()
    {
        var path = _directory.Write(Encrypt(Rom), "roms", "kick.rom");
        _directory.Write(RomKey, "other", "rom.key");
        _directory.Write([], "roms", "rom.key");

        var result = await _scanner.ScanAsync([_directory.GetPath("roms")]);
        Assert.Contains(new ScannedFile(path, null, ChecksumState.RomKeyMissing), result.Files);

        _directory.Write(RomKey, "roms", "rom.key");
        result = await _scanner.ScanAsync([_directory.GetPath("roms")]);
        Assert.Contains(new ScannedFile(path, TemporaryDirectory.GetMd5(Rom),
            EncryptedMd5Checksum: TemporaryDirectory.GetMd5(Encrypt(Rom))), result.Files);
    }

    [Fact]
    public async Task ChangedFileGetsNewChecksum()
    {
        _directory.Write(Content, "a.adf");
        await _scanner.ScanAsync([_directory.Path]);

        byte[] changed = [.. Content, 6];
        _directory.Write(changed, "a.adf");
        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Equal(TemporaryDirectory.GetMd5(changed), Assert.Single(result.Files).Md5Checksum);
    }

    [Fact]
    public async Task LinkedDirectoryIsNotFollowed()
    {
        _directory.Write(Content, "a.adf");
        try
        {
            Directory.CreateSymbolicLink(_directory.GetPath("link"), _directory.Path);
        }
        catch (IOException) when (OperatingSystem.IsWindows())
        {
            // creating links needs administrator privileges or developer mode
            return;
        }

        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Single(result.Files);
    }

    [Fact]
    public async Task ScanIsCancelled()
    {
        _directory.Write(Content, "a.adf");
        _directory.Write(Content, "b.adf");
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _scanner.ScanAsync([_directory.Path],
            new SynchronousProgress(_ => cancellation.Cancel()), cancellation.Token));
    }

    private static byte[] Encrypt(byte[] rom) =>
        [.. "AMIROMTYPE1"u8, .. rom.Select((value, i) => (byte)(value ^ RomKey[i % RomKey.Length]))];

    private class SynchronousProgress(Action<ScanProgress> report) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => report(value);
    }
}
