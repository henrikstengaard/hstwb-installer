using DiscUtils.Iso9660;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Tests.DataSets;

/// <summary>
/// Tests of iso files in data directories, and of the roms in them.
/// </summary>
public sealed class IsoImageTests : IDisposable
{
    private const string RomPath = "Amiga Files/Shared/rom/amiga-os-310-a1200.rom";
    private const string KeyPath = "Amiga Files/Shared/rom/rom.key";

    private static readonly byte[] Content = [1, 2, 3, 4, 5];
    private static readonly byte[] Rom = Enumerable.Range(0, 5000).Select(i => (byte)(i * 7)).ToArray();
    private static readonly byte[] RomKey = [10, 20, 30];

    private static readonly byte[] EncryptedRom =
        [.. "AMIROMTYPE1"u8, .. Rom.Select((value, i) => (byte)(value ^ RomKey[i % RomKey.Length]))];

    private readonly TemporaryDirectory _directory = new();
    private readonly DataScanner _scanner = new();

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FilesInIsoFileAreFoundWithChecksum(bool hasLongFilenames)
    {
        var bytes = CreateIso(hasLongFilenames, ("TOP.ADF", Content), ("SUB/DEEPER/KICK.ROM", Rom));
        var path = _directory.Write(bytes, "disc.ISO");

        // the second scan has the files in memory
        for (var i = 0; i < 2; i++)
        {
            var result = await _scanner.ScanAsync([_directory.Path]);

            Assert.Empty(result.Errors);
            Assert.Equal(
            [
                new ScannedFile(path, TemporaryDirectory.GetMd5(bytes)),
                new ScannedFile("TOP.ADF", TemporaryDirectory.GetMd5(Content), ImagePath: path),
                new ScannedFile("SUB/DEEPER/KICK.ROM", TemporaryDirectory.GetMd5(Rom), ImagePath: path)
            ], result.Files);
        }
    }

    [Fact]
    public async Task ChangedIsoFileIsReadAgain()
    {
        var path = _directory.Write(CreateIso(true, ("a.adf", Content)), "disc.iso");
        await _scanner.ScanAsync([_directory.Path]);

        _directory.Write(CreateIso(true, ("b.adf", Rom), ("c.adf", Rom)), "disc.iso");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Equal(["b.adf", "c.adf"], result.Files.Skip(1).Select(file => file.Path));
    }

    [Fact]
    public async Task EncryptedRomInIsoFileNeedsKeyInItsDirectory()
    {
        _directory.Write(CreateIso(true, (RomPath, EncryptedRom), (KeyPath, RomKey), ("other/kick.rom", EncryptedRom)),
            "disc.iso");

        var files = (await _scanner.ScanAsync([_directory.Path])).Files;

        var rom = files.Single(file => file.Path == RomPath);
        Assert.Equal(TemporaryDirectory.GetMd5(Rom), rom.Md5Checksum);
        Assert.Equal(TemporaryDirectory.GetMd5(EncryptedRom), rom.EncryptedMd5Checksum);
        Assert.Equal(ChecksumState.RomKeyMissing, files.Single(file => file.Path == "other/kick.rom").ChecksumState);
    }

    [Fact]
    public async Task DamagedIsoFilesAreReportedAndOthersAreScanned()
    {
        var iso = CreateIso(true, ("a.adf", Content), ("b.rom", Rom));
        _directory.Write(Content, "1-other.iso");
        _directory.Write(iso[..^12288], "2-cut.iso");
        _directory.Write(iso, "3-good.iso");

        var result = await _scanner.ScanAsync([_directory.Path]);

        Assert.Equal(2, result.Errors.Count);
        Assert.Contains("1-other.iso", result.Errors[0]);
        Assert.Contains("2-cut.iso", result.Errors[1]);
        Assert.Equal(2, result.Files.Count(file => file.ImagePath == _directory.GetPath("3-good.iso")));
    }

    [Fact]
    public void NormalFileIsPreferred()
    {
        var md5 = TemporaryDirectory.GetMd5(Rom);
        var dataSet = new DataSet
        {
            Id = "a", Title = "A", Type = DataSetType.Rom,
            Files =
            [
                new DataSetFile { Id = "a", Filenames = ["a.rom"], Md5Checksums = [md5], Required = true },
                new DataSetFile { Id = "b", Filenames = ["b.rom"], Required = true }
            ]
        };

        var match = DataSetMatcher.Match([dataSet],
        [
            new ScannedFile("a.rom", md5, ImagePath: "disc.iso"), new ScannedFile("renamed.rom", md5),
            new ScannedFile("b.rom", md5, ImagePath: "disc.iso"), new ScannedFile("B.ROM", null)
        ]).Single();

        Assert.Equal(["renamed.rom", "B.ROM"], match.Files.Select(file => file.ScannedFile?.Path));
    }

    [Fact]
    public async Task RomIsCopiedFromIsoFileWithItsKey()
    {
        var isoPath = _directory.Write(CreateIso(true, (RomPath, EncryptedRom), (KeyPath, RomKey)), "disc.iso");
        var option = await GetRomOptionAsync("copy");

        option.CopyFromImage();

        Assert.Equal(EncryptedRom, File.ReadAllBytes(option.Path));
        Assert.Equal(RomKey, File.ReadAllBytes(_directory.GetPath("copy", "rom.key")));
        Assert.Equal(2, Directory.GetFiles(_directory.GetPath("copy")).Length);

        // it's already copied, so the iso file isn't needed
        File.Delete(isoPath);
        option.CopyFromImage();

        File.Delete(option.Path);
        Assert.Contains(RomPath, Assert.Throws<IOException>(option.CopyFromImage).Message);
    }

    [Fact]
    public async Task RomIsNotCopiedWhenTheIsoFileHasChanged()
    {
        _directory.Write(CreateIso(true, (RomPath, Rom)), "disc.iso");
        var option = await GetRomOptionAsync("copy");
        _directory.Write(CreateIso(true, (RomPath, Content)), "disc.iso");

        Assert.Throws<IOException>(option.CopyFromImage);
        Assert.False(File.Exists(option.Path));
    }

    [Fact]
    public void PathOfCopyIsAValidFilenameInDirectoryWithChecksum()
    {
        var file = new ScannedFile("rom/kick: 3.1?.", "decrypted", EncryptedMd5Checksum: "encrypted", ImagePath: "a.iso");

        Assert.Equal(Path.Combine(AppPaths.UserRomsDirectory, "encrypted", "kick_ 3.1_"),
            RomOption.Create("Kick", file).Path);
        Assert.Equal(new RomOption("Kick", "kick.rom"), RomOption.Create("Kick", new ScannedFile("kick.rom", "md5")));
    }

    private async Task<RomOption> GetRomOptionAsync(string directory)
    {
        var result = await _scanner.ScanAsync([_directory.Path]);
        var option = RomOption.Create("Rom", result.Files.Single(file => file.Path == RomPath));

        // not in the directory of the current user
        return option with { Path = _directory.GetPath(directory, Path.GetFileName(option.Path)) };
    }

    private static byte[] CreateIso(bool hasLongFilenames, params (string Path, byte[] Bytes)[] files)
    {
        var builder = new CDBuilder { UseJoliet = hasLongFilenames, VolumeIdentifier = "TEST" };
        foreach (var (path, bytes) in files)
        {
            builder.AddFile(path.Replace('/', '\\'), bytes);
        }

        using var stream = new MemoryStream();
        builder.Build(stream);
        return stream.ToArray();
    }
}
