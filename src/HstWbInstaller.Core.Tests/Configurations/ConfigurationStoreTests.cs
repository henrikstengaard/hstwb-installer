using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Tests.Configurations;

public sealed class ConfigurationStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly AmigaConfiguration _configuration = ConfigurationRules.Create(AmigaModel.A1200);
    private readonly ConfigurationStore _store;

    public ConfigurationStoreTests()
    {
        _store = new ConfigurationStore(_directory.GetPath("configurations"));
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void NoNamesWhenDirectoryDoesNotExist()
    {
        Assert.Empty(_store.GetNames());
    }

    [Fact]
    public void LoadReadsTheSavedConfiguration()
    {
        var configuration = ConfigurationRules.ChangeAccelerator(_configuration, AcceleratorBoard.CyberStormPpc) with
        {
            Description = "Test æøå",
            KickstartRom = "kick.rom",
            Cpu = new CpuSettings
                { Model = CpuModel.M68060, Fpu = FpuModel.Internal, Jit = true, Speed = CpuSpeed.Max },
            Memory = new MemorySettings { Chip = 2048, Slow = 512, Fast = 4096, Zorro3 = 65536 },
            Accelerator = new AcceleratorSettings
                { Board = AcceleratorBoard.CyberStormPpc, Memory = 65536, Rom = "a.rom" },
            GraphicsCard = new GraphicsCardSettings { Type = GraphicsCardType.Picasso4, Memory = 4096, Rom = "p.rom" },
            Floppies = [new FloppyDrive { Type = FloppyDriveType.Hd, Path = "a.adf" }],
            Disks =
            [
                new Disk { Type = DiskType.Image, Path = "hd.hdf", ReadOnly = true },
                new Disk { Type = DiskType.Directory, Path = "dir", VolumeName = "Work", BootPriority = -5 },
                new Disk { Type = DiskType.Image, Path = "b.hdf", DeviceName = "WORK", Bootable = false }
            ],
            CdRoms = [new CdRomDrive { Path = "a.iso" }, new CdRomDrive()]
        };

        _store.Save("A1200", configuration);
        var loaded = _store.Load("A1200");

        Assert.Equal(configuration.Floppies, loaded.Floppies);
        Assert.Equal(configuration.Disks, loaded.Disks);
        Assert.Equal(configuration.CdRoms, loaded.CdRoms);
        Assert.Equal(configuration, loaded with
        {
            Floppies = configuration.Floppies, Disks = configuration.Disks, CdRoms = configuration.CdRoms
        });
        Assert.Equal(["A1200"], _store.GetNames());
        Assert.Single(Directory.GetFiles(_directory.GetPath("configurations")));
    }

    [Fact]
    public void FileUsesDocumentedNames()
    {
        _directory.Write(
            """
            {
              "model": "a500plus",
              "cpu": { "model": "68ec020", "fpu": "68881", "speed": "max" },
              "memory": { "chip": 1024 },
              "disks": [
                { "type": "image", "path": "a.hdf" },
                { "type": "directory", "path": "b", "deviceName": "WORK", "bootable": false }
              ]
            }
            """, "configurations", "Minimal.json");

        var configuration = _store.Load("Minimal");

        Assert.Equal(AmigaModel.A500Plus, configuration.Model);
        Assert.Equal(new CpuSettings { Model = CpuModel.M68EC020, Fpu = FpuModel.M68881, Speed = CpuSpeed.Max },
            configuration.Cpu);
        Assert.Equal(1024, configuration.Memory.Chip);
        Assert.Equal(new AcceleratorSettings(), configuration.Accelerator);
        Assert.Equal(
        [
            new Disk { Type = DiskType.Image, Path = "a.hdf", DeviceName = string.Empty, Bootable = true },
            new Disk { Type = DiskType.Directory, Path = "b", DeviceName = "WORK", Bootable = false }
        ], configuration.Disks);
        Assert.Empty(configuration.CdRoms);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "model": "a1300", "cpu": { "model": "68000" }, "memory": { "chip": 512 } }""")]
    [InlineData("""{ "model": "a500", "cpu": null, "memory": { "chip": 512 } }""")]
    [InlineData("""{ "model": "a500", "cpu": { "model": "68000" }, "memory": { "chip": 512 }, "disks": [null] }""")]
    [InlineData("""{ "model": "a500", "cpu": { "model": "68000" }, "memory": { "chip": 512 }, "cdRoms": [null] }""")]
    public void BrokenFileIsReportedAndTheOthersCanBeLoaded(string text)
    {
        _store.Save("Good", _configuration);
        var path = _directory.Write(text, "configurations", "Broken.json");

        Assert.Equal(["Broken", "Good"], _store.GetNames());
        Assert.Contains(path, Assert.Throws<IOException>(() => _store.Load("Broken")).Message);
        Assert.Equal(AmigaModel.A1200, _store.Load("Good").Model);
    }

    [Fact]
    public void SaveWithAnotherNameRenames()
    {
        _store.Save("Old", _configuration);

        _store.Save("New", _configuration with { Description = "Changed" }, "Old");

        Assert.Equal(["New"], _store.GetNames());
        Assert.Equal("Changed", _store.Load("New").Description);
    }

    [Fact]
    public void RenameCanChangeUpperAndLowerCase()
    {
        _store.Save("amiga", _configuration);

        _store.Save("Amiga", _configuration with { Description = "Changed" }, "amiga");

        Assert.Equal(["Amiga"], _store.GetNames());
        Assert.Equal("Changed", _store.Load("Amiga").Description);
    }

    [Fact]
    public void SaveDoesNotOverwriteAnotherConfiguration()
    {
        _store.Save("First", _configuration with { Description = "First" });
        _store.Save("Second", _configuration with { Description = "Second" });

        Assert.Throws<IOException>(() => _store.Save("First", _configuration));
        Assert.Throws<IOException>(() => _store.Save("first", _configuration, "Second"));

        Assert.Equal(["First", "Second"], _store.GetNames());
        Assert.Equal("First", _store.Load("First").Description);
        Assert.Equal("Second", _store.Load("Second").Description);
    }

    [Fact]
    public void DeleteOnlyDeletesTheConfiguration()
    {
        _store.Save("First", _configuration);
        _store.Save("Second", _configuration);

        _store.Delete("First");
        _store.Delete("First");

        Assert.Equal(["Second"], _store.GetNames());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" a")]
    [InlineData("a ")]
    [InlineData("a.")]
    [InlineData("..")]
    [InlineData("../a")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a\nb")]
    [InlineData("con")]
    [InlineData("NUL.txt")]
    [InlineData("lpt1")]
    public void InvalidNamesAreNotSaved(string name)
    {
        Assert.NotNull(ConfigurationStore.GetNameError(name));
        Assert.Throws<IOException>(() => _store.Save(name, _configuration));
        Assert.Empty(_store.GetNames());
    }

    [Theory]
    [InlineData("A1200")]
    [InlineData("Amiga 500+ (3.1.4)")]
    [InlineData("Console")]
    [InlineData("COMB")]
    public void ValidNamesAreSaved(string name)
    {
        _store.Save(name, _configuration);

        Assert.Equal([name], _store.GetNames());
    }
}
