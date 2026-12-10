using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Hst.Amiga.FileSystems;
using HstWbInstaller.Core.Installation;

namespace HstWbInstaller.Core.Tests.Installation;

public sealed class AmigaVolumesTests : IDisposable
{
    private const ProtectionBits ReadWriteExecuteDelete =
        ProtectionBits.Read | ProtectionBits.Write | ProtectionBits.Executable | ProtectionBits.Delete;

    private readonly TemporaryDirectory _directory = new();
    private readonly string _imagePath;
    private readonly string _adfPath;

    public AmigaVolumesTests()
    {
        _imagePath = _directory.GetPath("disk.hdf");
        _adfPath = _directory.GetPath("disk.adf");
    }

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(TestDisks.Dos3)]
    [InlineData(TestDisks.Pfs3)]
    public async Task CopyKeepsDatesCommentsAndProtectionBits(string fileSystem)
    {
        var date = new DateTime(1994, 5, 6, 7, 8, 10);
        await ChangeAsync([
            new TestFile("C/Assign", "new"u8.ToArray(), ReadWriteExecuteDelete | ProtectionBits.Pure, "A comment", date),
            new TestFile("C/Protected", "first"u8.ToArray(), ProtectionBits.Read),
            "Locale/Countries/größe.country"
        ], async volumes =>
        {
            await volumes.CopyAsync("DF0:", "DH0:", true);

            // a protected file is replaced
            await volumes.WriteTextAsync("DH0:C/Protected", "changed");
            await volumes.CopyAsync("DF0:", "DH0:", true);
        }, fileSystem);

        var entries = await TestDisks.ReadEntriesAsync(_imagePath, "DH0");
        Assert.Equal(["C", "C/Assign", "C/Protected", "Locale", "Locale/Countries", "Locale/Countries/größe.country"],
            entries.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(ReadWriteExecuteDelete | ProtectionBits.Pure, entries["C/Assign"].ProtectionBits);
        Assert.Equal("A comment", entries["C/Assign"].Comment);
        Assert.Equal(date, entries["C/Assign"].Date);
        Assert.Equal(ProtectionBits.Read, entries["C/Protected"].ProtectionBits);
        Assert.Equal("first", await ReadAsync("C/Protected"));
    }

    [Fact]
    public async Task CopyOfPatternOnlyCopiesMatches()
    {
        await ChangeAsync(["Libs/68020.library", "Libs/68040.library", "Libs/icon.library", "Disk.info", "S/User-Startup"],
            async volumes =>
            {
                await volumes.CopyAsync("DF0:Libs/680?0.library", "DH0:Libs", false);
                await volumes.CopyAsync("DF0:~(Libs|Disk.info)", "DH0:All", true);
                await volumes.CopyAsync("DF0:#?", "DH0:Files", false);

                Assert.True(await volumes.ExistsAsync("DH0:libs/#?20.library"));
                Assert.False(await volumes.ExistsAsync("DH0:Libs/icon#?"));
                Assert.False(await volumes.ExistsAsync("DH0:Missing/#?"));
            });

        Assert.Equal([
            "All", "All/S", "All/S/User-Startup", "Files", "Files/Disk.info", "Libs", "Libs/68020.library",
            "Libs/68040.library"
        ], (await TestDisks.ReadEntriesAsync(_imagePath, "DH0")).Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task CopyOfFileIsToDirectoryOrNewName()
    {
        await ChangeAsync(["File"], async volumes =>
        {
            await volumes.MakeDirectoryAsync("DH0:A/B");
            await volumes.CopyAsync("DF0:File", "DH0:", false);
            await volumes.CopyAsync("DF0:File", "DH0:A", false);
            await volumes.CopyAsync("DF0:File", "DH0:A/B/Other", false);
            await volumes.CopyAsync("DH0:File", "DH0:Same", false);
            await Assert.ThrowsAsync<IOException>(() => volumes.CopyAsync("DF0:File", "DH0:Missing/", false));
            await Assert.ThrowsAsync<IOException>(() => volumes.CopyAsync("DF0:Missing", "DH0:", false));
            await Assert.ThrowsAsync<IOException>(() => volumes.CopyAsync("DF0:Missing#?", "DH0:", false));
        });

        Assert.Equal(["A", "A/B", "A/B/Other", "A/File", "File", "Same"],
            (await TestDisks.ReadEntriesAsync(_imagePath, "DH0")).Keys.Order(StringComparer.Ordinal));
        Assert.Equal("File", await ReadAsync("Same"));
    }

    [Fact]
    public async Task DirectoryCanNotBeCopiedIntoItself() => await ChangeAsync(["A/File"], async volumes =>
    {
        await volumes.CopyAsync("DF0:", "DH0:", true);
        await Assert.ThrowsAsync<IOException>(() => volumes.CopyAsync("DH0:A", "DH0:a/B", true));
        await Assert.ThrowsAsync<IOException>(() => volumes.CopyAsync("DH0:", "DH0:B", true));
    });

    [Fact]
    public async Task FilesAreRemovedRenamedAndProtected()
    {
        await ChangeAsync([
            new TestFile("A/1.info", ProtectionBits: 0), "A/2.info", "A/3", "B/C/4", "D/5"
        ], async volumes =>
        {
            await volumes.CopyAsync("DF0:", "DH0:", true);
            await volumes.RemoveAsync("DH0:A/#?.info", false);
            await Assert.ThrowsAsync<IOException>(() => volumes.RemoveAsync("DH0:B", false));
            await volumes.RemoveAsync("DH0:B", true);
            await volumes.RenameAsync("DH0:D/5", "DH0:A/6");
            await volumes.ProtectAsync("DH0:A/#?", "rwed");
            await volumes.ProtectAsync("DH0:A/3", "+PS -d");
            await Assert.ThrowsAsync<IOException>(() => volumes.ProtectAsync("DH0:A/3", "+x"));
            await Assert.ThrowsAsync<IOException>(() => volumes.RemoveAsync("DH0:", true));
            await Assert.ThrowsAsync<IOException>(() => volumes.RenameAsync("DH0:A/3", "DH0:A/6"));
        });

        var entries = await TestDisks.ReadEntriesAsync(_imagePath, "DH0");
        Assert.Equal(["A", "A/3", "A/6", "D"], entries.Keys.Order(StringComparer.Ordinal));
        Assert.Equal((ReadWriteExecuteDelete | ProtectionBits.Pure | ProtectionBits.Script) & ~ProtectionBits.Delete,
            entries["A/3"].ProtectionBits);
        Assert.Equal(ReadWriteExecuteDelete, entries["A/6"].ProtectionBits);
    }

    [Fact]
    public async Task TextIsLatin1AndKeepsProtectionBits()
    {
        await ChangeAsync([new TestFile("S/Test", [0xe6], ProtectionBits.Script | ProtectionBits.Read, "Comment")],
            async volumes =>
            {
                await volumes.CopyAsync("DF0:", "DH0:", true);
                Assert.Equal("æ", await volumes.ReadTextAsync("DH0:S/Test"));
                await volumes.WriteTextAsync("DH0:S/Test", "ø\n");
                await Assert.ThrowsAsync<IOException>(() => volumes.WriteTextAsync("DH0:S/Test", "€"));
            });

        var entry = (await TestDisks.ReadEntriesAsync(_imagePath, "DH0"))["S/Test"];
        Assert.Equal(ProtectionBits.Script | ProtectionBits.Read, entry.ProtectionBits);
        Assert.Equal("Comment", entry.Comment);
        Assert.Equal([0xf8, 0x0a], await TestDisks.ReadFileAsync(_imagePath, "DH0", "S/Test"));
    }

    [Fact]
    public async Task IconPositionOnlyChangesPosition()
    {
        var expected = TestDisks.CreateIcon();
        BinaryPrimitives.WriteInt32BigEndian(expected.AsSpan(58), -10);
        BinaryPrimitives.WriteInt16BigEndian(expected.AsSpan(82), 300);
        BinaryPrimitives.WriteInt16BigEndian(expected.AsSpan(84), 200);

        await ChangeAsync([
            new TestFile("Drawer.info", TestDisks.CreateIcon()), new TestFile("Tool.info", TestDisks.CreateIcon(false)),
            "Text.info"
        ], async volumes =>
        {
            await volumes.CopyAsync("DF0:", "DH0:", true);
            await volumes.SetIconPositionAsync("DH0:Drawer",
                new IconPosition(X: -10, DrawerWidth: 300, DrawerHeight: 200));
            await Assert.ThrowsAsync<IOException>(() =>
                volumes.SetIconPositionAsync("DH0:Tool", new IconPosition(DrawerX: 1)));
            await Assert.ThrowsAsync<IOException>(() => volumes.SetIconPositionAsync("DH0:Text", new IconPosition(1)));
        });

        Assert.Equal(expected, await TestDisks.ReadFileAsync(_imagePath, "DH0", "Drawer.info"));
    }

    [Fact]
    public async Task ArchiveIsExtracted()
    {
        var archivePath = _directory.GetPath("files", "test.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
        await using (var archive = await ZipFile.OpenAsync(archivePath, ZipArchiveMode.Create))
        {
            await using var stream = await archive.CreateEntry("Directory/File").OpenAsync();
            await stream.WriteAsync("content"u8.ToArray());
        }

        _directory.Write("text", "files", "text.txt");

        await ChangeAsync([], async volumes =>
        {
            await volumes.MountDirectoryAsync("INSTALLDIR", _directory.GetPath("files"));
            await volumes.ExtractAsync("INSTALLDIR:test.zip", "DH0:Temp");
            await Assert.ThrowsAsync<IOException>(() => volumes.ExtractAsync("INSTALLDIR:text.txt", "DH0:Temp"));
        });

        Assert.Equal("content", await ReadAsync("Temp/Directory/File"));
    }

    [Fact]
    public async Task OtherVolumesAndDirectoriesAreReadOnly()
    {
        _directory.Write("secret", "secret.txt");
        _directory.Write("text", "files", "text.txt");

        await ChangeAsync(["File"], async volumes =>
        {
            await volumes.MountDirectoryAsync("INSTALLDIR", _directory.GetPath("files"));
            Assert.Equal("text", await volumes.ReadTextAsync("INSTALLDIR:text.txt"));

            await Assert.ThrowsAsync<IOException>(() => volumes.WriteTextAsync("INSTALLDIR:new.txt", ""));
            await Assert.ThrowsAsync<IOException>(() => volumes.RemoveAsync("INSTALLDIR:text.txt", true));
            await Assert.ThrowsAsync<IOException>(() => volumes.WriteTextAsync("DF0:File", ""));

            string[] paths =
            [
                "INSTALLDIR:../secret.txt", "INSTALLDIR:..\\secret.txt", "INSTALLDIR:/secret.txt",
                "INSTALLDIR:./../secret.txt", "INSTALLDIR:" + _directory.GetPath("secret.txt"),
                _directory.GetPath("secret.txt"), "secret.txt", ":secret.txt", "Other:secret.txt"
            ];
            foreach (var path in paths)
            {
                await Assert.ThrowsAsync<IOException>(() => volumes.ReadTextAsync(path));
            }
        });

        Assert.False(File.Exists(_directory.GetPath("files", "new.txt")));
    }

    [Theory]
    [InlineData(TestDisks.Dos3)]
    [InlineData(TestDisks.Pfs3)]
    public async Task PartitionsOnTheSameDiskAreChangedTogether(string fileSystem)
    {
        await TestDisks.CreateImageAsync(_imagePath, fileSystem, ("DH0", 0, true), ("DH1", null, true));

        using (var volumes = new AmigaVolumes())
        {
            await volumes.MountPartitionAsync("DH0", _imagePath, 1, false);
            await volumes.MountPartitionAsync("DH1", _imagePath, 2, false);
            await volumes.MountPartitionAsync("SYSTEMDIR", _imagePath, 1, false);

            for (var i = 0; i < 50; i++)
            {
                await volumes.WriteTextAsync($"DH0:{i}", $"DH0 {i}");
                await volumes.WriteTextAsync($"DH1:{i}", $"DH1 {i}");
            }

            await volumes.CopyAsync("SYSTEMDIR:7", "DH1:Copy", false);
        }

        Assert.Equal(50, (await TestDisks.ReadEntriesAsync(_imagePath, "DH0")).Count);
        Assert.Equal(51, (await TestDisks.ReadEntriesAsync(_imagePath, "DH1")).Count);
        Assert.Equal("DH0 49", await ReadAsync("49"));
        Assert.Equal("DH1 49", await ReadAsync("49", "DH1"));
        Assert.Equal("DH0 7", await ReadAsync("Copy", "DH1"));
    }

    [Fact]
    public async Task PathOfDiskImageCanLookLikePartition()
    {
        var path = _directory.GetPath("rdb", "1", "My größe, disk (1).hdf");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await TestDisks.CreateImageAsync(path, TestDisks.Pfs3, ("DH0", 0, true), ("DH1", null, true));

        using (var volumes = new AmigaVolumes())
        {
            await volumes.MountPartitionAsync("DH1", path, 2, false);
            await volumes.WriteTextAsync("DH1:File", "text");
        }

        Assert.Empty(await TestDisks.ReadEntriesAsync(path, "DH0"));
        Assert.Equal(["File"], (await TestDisks.ReadEntriesAsync(path, "DH1")).Keys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingDiskImageIsNotMounted(bool isReadOnly)
    {
        using var volumes = new AmigaVolumes();

        await Assert.ThrowsAsync<IOException>(() => volumes.MountPartitionAsync("DH0", _imagePath, 1, isReadOnly));

        Assert.False(volumes.IsMounted("DH0"));
        Assert.False(Path.Exists(_imagePath));
    }

    private async Task ChangeAsync(IReadOnlyList<TestFile> files, Func<AmigaVolumes, Task> change,
        string fileSystem = TestDisks.Dos3)
    {
        await TestDisks.CreateImageAsync(_imagePath, fileSystem, ("DH0", 0, true));
        await TestDisks.CreateAdfAsync(_adfPath, files);

        using var volumes = new AmigaVolumes();
        await volumes.MountPartitionAsync("DH0", _imagePath, 1, false);
        await volumes.MountAdfAsync("DF0", _adfPath);
        await change(volumes);
    }

    private async Task<string> ReadAsync(string file, string deviceName = "DH0") =>
        Encoding.Latin1.GetString(await TestDisks.ReadFileAsync(_imagePath, deviceName, file));
}
