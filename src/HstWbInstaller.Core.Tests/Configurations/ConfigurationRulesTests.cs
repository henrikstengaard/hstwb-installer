using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Tests.Configurations;

public sealed class ConfigurationRulesTests : IDisposable
{
    private const int Mb = 1024;

    private readonly TemporaryDirectory _directory = new();

    public static TheoryData<AmigaModel> Models => [.. Enum.GetValues<AmigaModel>()];

    public void Dispose() => _directory.Dispose();

    [Theory]
    [MemberData(nameof(Models))]
    public void ModelDefaultsAreNotCorrected(AmigaModel model)
    {
        var configuration = ConfigurationRules.Create(model);

        Assert.Equal(model, configuration.Model);
        Assert.Equal(ConfigurationRules.FloppyDriveCount, configuration.Floppies.Count);
        AssertSame(configuration, ConfigurationRules.Normalize(configuration));
        AssertSame(configuration, ConfigurationRules.ChangeModel(configuration, model));
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void EveryOptionCanBeSelected(AmigaModel model)
    {
        var start = ConfigurationRules.Create(model);

        // every board and cpu has its own options for the other settings
        foreach (var board in SelectAll(start, ConfigurationChoices.Accelerator))
        foreach (var cpu in SelectAll(board, ConfigurationChoices.Cpu))
        foreach (var card in SelectAll(cpu, ConfigurationChoices.GraphicsCard))
        foreach (var choice in GetChoices())
        {
            _ = SelectAll(card, choice).ToList();
        }
    }

    [Fact]
    public void ChangeModelKeepsFilesAndSetsHardware()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            KickstartRom = "kick.rom",
            Disks = [new Disk { Type = DiskType.Image, Path = "hd.hdf" }],
            CdRoms = [new CdRomDrive { Path = "a.iso" }]
        };
        configuration = ConfigurationRules.ChangeAccelerator(configuration, AcceleratorBoard.Blizzard1260);
        configuration = ConfigurationRules.ChangeGraphicsCard(configuration, GraphicsCardType.UaeGfxZorro3);

        var changed = ConfigurationRules.ChangeModel(configuration, AmigaModel.A500);

        Assert.Equal("kick.rom", changed.KickstartRom);
        Assert.Equal("hd.hdf", Assert.Single(changed.Disks).Path);
        Assert.Equal("a.iso", Assert.Single(changed.CdRoms).Path);
        Assert.Equal(CpuModel.M68000, changed.Cpu.Model);
        Assert.Equal(FpuModel.None, changed.Cpu.Fpu);
        Assert.Equal(new AcceleratorSettings(), changed.Accelerator);
        Assert.Equal(new GraphicsCardSettings(), changed.GraphicsCard);
    }

    [Fact]
    public void CpuWithout32BitAddressingHasNoJitOrZorro3()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A4000) with
        {
            GraphicsCard = new GraphicsCardSettings { Type = GraphicsCardType.UaeGfxZorro3, Memory = 32 * Mb }
        };
        configuration = configuration with { Cpu = configuration.Cpu with { Jit = true } };
        AssertSame(configuration, ConfigurationRules.Normalize(configuration));

        var changed = ConfigurationRules.ChangeCpu(configuration, CpuModel.M68EC020);

        Assert.False(changed.Cpu.Jit);
        Assert.Equal(0, changed.Memory.Zorro3);
        Assert.Equal(new GraphicsCardSettings(), changed.GraphicsCard);
    }

    [Theory]
    [InlineData(CpuModel.M68030, FpuModel.M68882, CpuModel.M68060, FpuModel.Internal)]
    [InlineData(CpuModel.M68030, FpuModel.None, CpuModel.M68040, FpuModel.Internal)]
    [InlineData(CpuModel.M68040, FpuModel.Internal, CpuModel.M68030, FpuModel.M68882)]
    [InlineData(CpuModel.M68040, FpuModel.Internal, CpuModel.M68000, FpuModel.None)]
    [InlineData(CpuModel.M68020, FpuModel.M68881, CpuModel.M68030, FpuModel.M68881)]
    public void FpuFollowsCpu(CpuModel cpu, FpuModel fpu, CpuModel newCpu, FpuModel expectedFpu)
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Cpu = new CpuSettings { Model = cpu, Fpu = fpu }
        };

        Assert.Equal(expectedFpu, ConfigurationRules.ChangeCpu(configuration, newCpu).Cpu.Fpu);
    }

    [Fact]
    public void AcceleratorLimitsCpuAndForgetsRomOfOldBoard()
    {
        var configuration = ConfigurationRules.ChangeAccelerator(
            ConfigurationRules.Create(AmigaModel.A1200), AcceleratorBoard.Blizzard1260);

        Assert.Equal(CpuModel.M68060, configuration.Cpu.Model);
        Assert.Equal(FpuModel.Internal, configuration.Cpu.Fpu);
        Assert.Equal(64 * Mb, configuration.Accelerator.Memory);

        configuration = configuration with { Accelerator = configuration.Accelerator with { Rom = "1260.rom" } };
        Assert.Equal("1260.rom", ConfigurationRules.Normalize(configuration).Accelerator.Rom);

        configuration = ConfigurationRules.ChangeAccelerator(configuration, AcceleratorBoard.Blizzard1230Iv);

        Assert.Equal(CpuModel.M68030, configuration.Cpu.Model);
        Assert.Equal(FpuModel.M68882, configuration.Cpu.Fpu);
        Assert.Null(configuration.Accelerator.Rom);
    }

    [Fact]
    public void LargeChipMemoryLeavesNoRoomForZorro2()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Memory = new MemorySettings { Chip = 4 * Mb, Fast = 4 * Mb },
            GraphicsCard = new GraphicsCardSettings { Type = GraphicsCardType.Picasso2, Memory = 2 * Mb }
        };

        var normalized = ConfigurationRules.Normalize(configuration);

        Assert.Equal(4 * Mb, normalized.Memory.Chip);
        Assert.Equal(0, normalized.Memory.Fast);
        Assert.Equal(GraphicsCardType.None, normalized.GraphicsCard.Type);
    }

    [Fact]
    public void PicassoIvUsesZorro3WithA32BitCpu()
    {
        var configuration = ConfigurationRules.ChangeGraphicsCard(
            ConfigurationRules.Create(AmigaModel.A4000), GraphicsCardType.Picasso4);
        configuration = configuration with
        {
            Memory = configuration.Memory with { Fast = 8 * Mb },
            GraphicsCard = configuration.GraphicsCard with { Rom = "piv.rom" }
        };
        const string warning = "Fast RAM and a Zorro II graphics card can't have more than 8 MB together.";

        Assert.Equal(4 * Mb, configuration.GraphicsCard.Memory);
        Assert.DoesNotContain(warning, ConfigurationRules.GetWarnings(configuration));

        // it also works without, but shares the address space with the fast memory
        var zorro2 = ConfigurationRules.ChangeCpu(configuration, CpuModel.M68000);
        Assert.Equal(configuration.GraphicsCard, zorro2.GraphicsCard);
        Assert.Contains(warning, ConfigurationRules.GetWarnings(zorro2));

        // the rom is for the old card
        Assert.Null(ConfigurationRules.ChangeGraphicsCard(configuration, GraphicsCardType.Picasso2).GraphicsCard.Rom);
        Assert.Null(ConfigurationRules.Normalize(configuration with
        {
            GraphicsCard = configuration.GraphicsCard with { Type = GraphicsCardType.Picasso2 }
        }).GraphicsCard.Rom);
    }

    [Fact]
    public void NormalizeCorrectsValuesFromEditedFiles()
    {
        var normalized = ConfigurationRules.Normalize(new AmigaConfiguration
        {
            Model = AmigaModel.A600,
            KickstartRom = " ",
            Cpu = new CpuSettings { Model = CpuModel.M68000, Fpu = FpuModel.Internal },
            Memory = new MemorySettings { Chip = -1, Slow = 3000, Fast = 3000, Zorro3 = int.MaxValue },
            Accelerator = new AcceleratorSettings { Board = AcceleratorBoard.CyberStormPpc, Memory = 1 },
            Floppies =
            [
                new FloppyDrive { Type = FloppyDriveType.None, Path = "a.adf" },
                new FloppyDrive { Type = FloppyDriveType.Hd, Path = "" }
            ],
            Disks =
            [
                new Disk { Type = DiskType.Image, Path = "a", DeviceName = " DH5: ", VolumeName = "Work", BootPriority = 5 },
                new Disk { Type = DiskType.Directory, Path = "b", VolumeName = "Work", BootPriority = 500 },
                new Disk { Type = DiskType.Directory, Path = "c", VolumeName = "Work", BootPriority = -128 }
            ],
            CdRoms = [new CdRomDrive { Path = " " }]
        });

        Assert.Null(normalized.KickstartRom);
        Assert.Equal(FpuModel.None, normalized.Cpu.Fpu);
        Assert.Equal(new MemorySettings { Chip = 512, Slow = Mb, Fast = 2 * Mb }, normalized.Memory);
        Assert.Equal(new AcceleratorSettings(), normalized.Accelerator);
        Assert.Equal(
            [new FloppyDrive(), new FloppyDrive { Type = FloppyDriveType.Hd }, new FloppyDrive(), new FloppyDrive()],
            normalized.Floppies);
        Assert.Equal(new Disk { Type = DiskType.Image, Path = "a", DeviceName = "DH5", BootPriority = 5 },
            normalized.Disks[0]);
        Assert.Equal(Disk.MaxBootPriority, normalized.Disks[1].BootPriority);
        Assert.True(normalized.Disks[1].Bootable);
        Assert.Equal((false, 0), (normalized.Disks[2].Bootable, normalized.Disks[2].BootPriority));
        Assert.Equal(new CdRomDrive(), Assert.Single(normalized.CdRoms));
    }

    [Fact]
    public void CreateDirectoryDiskUsesValidVolumeName()
    {
        Assert.Equal("Work", ConfigurationRules.CreateDirectoryDisk(_directory.GetPath("Work")).VolumeName);
        Assert.Equal("Work", ConfigurationRules.CreateDirectoryDisk(
            _directory.GetPath("Work") + Path.DirectorySeparatorChar).VolumeName);
        Assert.Equal(30, ConfigurationRules.CreateDirectoryDisk(
            _directory.GetPath(new string('a', 50))).VolumeName.Length);
        Assert.Equal("Disk", ConfigurationRules.CreateDirectoryDisk(
            Path.GetPathRoot(_directory.Path)!).VolumeName);
    }

    [Fact]
    public void NoWarningsWhenAllFilesExist()
    {
        var rom = _directory.Write("rom", "kick.rom");
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            KickstartRom = rom,
            Floppies = [new FloppyDrive { Type = FloppyDriveType.Dd, Path = _directory.Write("adf", "a.adf") }],
            Disks =
            [
                new Disk { Type = DiskType.Image, Path = _directory.Write("hdf", "hd.hdf") },
                ConfigurationRules.CreateDirectoryDisk(_directory.Path)
            ],
            CdRoms = [new CdRomDrive { Path = _directory.Write("iso", "a.iso") }, new CdRomDrive()]
        };

        Assert.Empty(ConfigurationRules.GetWarnings(configuration));
    }

    [Fact]
    public void WarningsForMissingFilesAndConflicts()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200);
        Assert.Equal(["No Kickstart rom is selected."], ConfigurationRules.GetWarnings(configuration));

        var missing = _directory.GetPath("missing");
        configuration = ConfigurationRules.ChangeAccelerator(configuration, AcceleratorBoard.BlizzardPpc);
        Assert.Contains("No rom is selected for the graphics card.", ConfigurationRules.GetWarnings(
            ConfigurationRules.ChangeGraphicsCard(configuration, GraphicsCardType.Picasso4)));
        configuration = ConfigurationRules.ChangeGraphicsCard(configuration, GraphicsCardType.Picasso2);
        var warnings = ConfigurationRules.GetWarnings(configuration with
        {
            KickstartRom = missing,
            Memory = configuration.Memory with { Fast = 8 * Mb },
            Floppies = [new FloppyDrive { Type = FloppyDriveType.Dd, Path = missing }],
            Disks =
            [
                new Disk { Type = DiskType.Image, Path = missing },
                new Disk { Type = DiskType.Directory, Path = missing, VolumeName = "Work" },
                new Disk { Type = DiskType.Directory, Path = _directory.Path, VolumeName = "work" },
                new Disk { Type = DiskType.Directory, Path = _directory.Path, VolumeName = "a:b" }
            ],
            CdRoms = [new CdRomDrive { Path = missing }]
        });

        Assert.Equal(
        [
            $"Kickstart rom is not found: {missing}",
            "No rom is selected for the accelerator.",
            "Fast RAM and a Zorro II graphics card can't have more than 8 MB together.",
            $"Floppy in DF0 is not found: {missing}",
            $"Disk image is not found: {missing}",
            $"Disk directory is not found: {missing}",
            "Volume name 'a:b' is not valid. It must have 1 to 30 characters without : and /.",
            $"Cd-rom image is not found: {missing}",
            "More than one disk has the volume name 'Work'."
        ], warnings);
    }

    [Fact]
    public void WarningsForDeviceNames()
    {
        var image = new Disk { Type = DiskType.Image, Path = _directory.Write("hdf", "hd.hdf") };
        var directory = ConfigurationRules.CreateDirectoryDisk(_directory.Path);
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            KickstartRom = _directory.Write("rom", "kick.rom")
        };

        Assert.Empty(GetWarnings(image, directory, image with { DeviceName = "WORK_1-a" }));

        // also the same as an automatic name
        Assert.Equal(["More than one disk has the device name 'DH0'."],
            GetWarnings(image, directory with { DeviceName = "dh0" }));
        Assert.Equal(["Device name 'D H' is not valid. It must have 1 to 30 characters: A to Z, digits, _ and -."],
            GetWarnings(image with { DeviceName = "D H" }));
        Assert.Single(GetWarnings(image with { DeviceName = new string('a', 31) }));
        return;

        IReadOnlyList<string> GetWarnings(params Disk[] disks) =>
            ConfigurationRules.GetWarnings(configuration with { Disks = disks });
    }

    private static IEnumerable<ConfigurationChoice> GetChoices() =>
    [
        ConfigurationChoices.Model, ConfigurationChoices.Cpu, ConfigurationChoices.Fpu, ConfigurationChoices.Jit,
        ConfigurationChoices.Speed, ConfigurationChoices.ChipMemory, ConfigurationChoices.SlowMemory,
        ConfigurationChoices.FastMemory, ConfigurationChoices.Zorro3Memory, ConfigurationChoices.Accelerator,
        ConfigurationChoices.AcceleratorMemory, ConfigurationChoices.GraphicsCard,
        ConfigurationChoices.GraphicsCardMemory, .. ConfigurationChoices.FloppyDrives
    ];

    /// <summary>
    /// Select each option and check that it stays selected, and that the result doesn't need correction.
    /// </summary>
    private static IEnumerable<AmigaConfiguration> SelectAll(AmigaConfiguration configuration,
        ConfigurationChoice choice)
    {
        var options = choice.GetOptions(configuration);
        Assert.Equal(options.Count, options.Distinct().Count());

        for (var i = 0; i < options.Count; i++)
        {
            var selected = choice.Select(configuration, i);

            Assert.Equal(options[i], choice.GetSelectedOption(selected));
            AssertSame(selected, ConfigurationRules.Normalize(selected));
            Assert.All(GetChoices(), other => Assert.True(other.GetSelectedIndex(selected) >= 0));
            yield return selected;
        }
    }

    // lists in records are compared by reference, so compare the json
    private static void AssertSame(AmigaConfiguration expected, AmigaConfiguration actual) =>
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(expected),
            System.Text.Json.JsonSerializer.Serialize(actual));
}
