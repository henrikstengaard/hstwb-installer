using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Emulators;

namespace HstWbInstaller.Core.Tests.Emulators;

public sealed class EmulatorConfigurationTests : IDisposable
{
    private const int Mb = 1024;

    private readonly TemporaryDirectory _directory = new();

    public static TheoryData<EmulatorType> Emulators => [.. Enum.GetValues<EmulatorType>()];

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(AmigaModel.A500, "A500", "ocs", "A500")]
    [InlineData(AmigaModel.A500Plus, "A500+", "ecs", "A500+")]
    [InlineData(AmigaModel.A600, "A600", "ecs", "A600")]
    [InlineData(AmigaModel.A1000, "A1000", "ocs", "A1000")]
    [InlineData(AmigaModel.A1200, "A1200", "aga", "A1200")]
    [InlineData(AmigaModel.A2000, "A2000", "ecs_agnus", "A500")]
    [InlineData(AmigaModel.A3000, "A3000", "ecs", "A3000")]
    [InlineData(AmigaModel.A4000, "A4000", "aga", "A4000")]
    public void ModelSetsMainboardAndChipset(AmigaModel model, string mainboard, string chipset, string fsUaeModel)
    {
        var configuration = ConfigurationRules.Create(model);

        AssertHardware(configuration, ("chipset_compatible", mainboard), ("chipset", chipset));
        Assert.Equal(fsUaeModel, Convert(EmulatorType.FsUae, configuration)["amiga_model"]);
    }

    [Theory]
    [InlineData(CpuModel.M68000, FpuModel.None, "68000", "0", "true", "true")]
    [InlineData(CpuModel.M68EC020, FpuModel.M68881, "68020", "68881", "true", "true")]
    [InlineData(CpuModel.M68020, FpuModel.None, "68020", "0", "false", "true")]
    [InlineData(CpuModel.M68030, FpuModel.M68882, "68030", "68882", "false", "false")]
    [InlineData(CpuModel.M68040, FpuModel.Internal, "68040", "68040", "false", "false")]
    [InlineData(CpuModel.M68060, FpuModel.None, "68060", "0", "false", "false")]
    public void CpuAndFpuAreConverted(CpuModel cpu, FpuModel fpu, string cpuModel, string fpuModel, string is24Bit,
        string isExact) =>
        AssertHardware(
            ConfigurationRules.Create(AmigaModel.A1200) with { Cpu = new CpuSettings { Model = cpu, Fpu = fpu } },
            ("cpu_model", cpuModel), ("fpu_model", fpuModel), ("cpu_24bit_addressing", is24Bit),
            ("cpu_speed", "real"), ("cpu_compatible", "true"), ("cycle_exact", isExact), ("cachesize", "0"));

    [Theory]
    [InlineData(CpuSpeed.Original, true, "real", "8192")]
    [InlineData(CpuSpeed.Max, true, "max", "8192")]
    [InlineData(CpuSpeed.Max, false, "max", "0")]
    public void JitAndMaxSpeedHaveNoExactTiming(CpuSpeed speed, bool jit, string expectedSpeed, string cacheSize) =>
        AssertHardware(
            ConfigurationRules.Create(AmigaModel.A1200) with
            {
                Cpu = new CpuSettings { Model = CpuModel.M68020, Speed = speed, Jit = jit }
            },
            ("cpu_speed", expectedSpeed), ("cachesize", cacheSize), ("cpu_compatible", "false"),
            ("cycle_exact", "false"));

    [Theory]
    [InlineData(AcceleratorBoard.Blizzard1260, "true")]
    [InlineData(AcceleratorBoard.BlizzardPpc, "false")]
    public void PpcBoardsHaveNoExactInstructions(AcceleratorBoard board, string isCompatible) =>
        AssertHardware(ConfigurationRules.ChangeAccelerator(ConfigurationRules.Create(AmigaModel.A1200), board),
            ("cpu_speed", "real"), ("cpu_compatible", isCompatible));

    [Fact]
    public void MemoryIsConvertedToTheUnitOfEachOption()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A500) with
        {
            Cpu = new CpuSettings { Model = CpuModel.M68030 },
            Memory = new MemorySettings { Chip = 1 * Mb, Slow = 1792, Fast = 4 * Mb, Zorro3 = 256 * Mb }
        };

        AssertHardware(configuration, ("chipmem_size", "2"), ("bogomem_size", "7"), ("fastmem_size", "4"),
            ("z3mem_size", "256"), ("chipset", "ecs_agnus"));
        AssertHardware(configuration with { Memory = new MemorySettings { Chip = 512, Fast = 512 } },
            ("chipmem_size", "1"), ("bogomem_size", "0"), ("fastmem_size_k", "512"), ("z3mem_size", "0"));
    }

    [Theory]
    [InlineData(AmigaModel.A1200, AcceleratorBoard.Blizzard1230Iv, "Blizzard1230IV")]
    [InlineData(AmigaModel.A1200, AcceleratorBoard.Blizzard1260, "Blizzard1260")]
    [InlineData(AmigaModel.A1200, AcceleratorBoard.BlizzardPpc, "BlizzardPPC")]
    [InlineData(AmigaModel.A2000, AcceleratorBoard.Blizzard2060, "Blizzard2060")]
    [InlineData(AmigaModel.A4000, AcceleratorBoard.CyberStormMk3, "CyberStormMK3")]
    [InlineData(AmigaModel.A4000, AcceleratorBoard.CyberStormPpc, "CyberStormPPC")]
    public void AcceleratorIsConverted(AmigaModel model, AcceleratorBoard board, string type)
    {
        var configuration = ConfigurationRules.ChangeAccelerator(ConfigurationRules.Create(model), board);
        AssertHardware(configuration, ("cpuboard_type", type), ("cpuboardmem1_size", "64"));
    }

    [Theory]
    [InlineData(GraphicsCardType.UaeGfxZorro2, CpuModel.M68000, "ZorroII", "4")]
    [InlineData(GraphicsCardType.UaeGfxZorro3, CpuModel.M68030, "ZorroIII", "32")]
    [InlineData(GraphicsCardType.Picasso2, CpuModel.M68030, "PicassoII", "2")]
    [InlineData(GraphicsCardType.Picasso2Plus, CpuModel.M68030, "PicassoII+", "2")]
    [InlineData(GraphicsCardType.Picasso4, CpuModel.M68EC020, "PicassoIV_Z2", "4")]
    [InlineData(GraphicsCardType.Picasso4, CpuModel.M68030, "PicassoIV_Z3", "4")]
    public void GraphicsCardIsConverted(GraphicsCardType card, CpuModel cpu, string type, string memory)
    {
        var configuration = ConfigurationRules.ChangeCpu(ConfigurationRules.Create(AmigaModel.A2000), cpu);
        AssertHardware(ConfigurationRules.ChangeGraphicsCard(configuration, card), ("gfxcard_type", type),
            ("gfxcard_size", memory));
    }

    [Fact]
    public void FloppyDrivesAreConverted()
    {
        var path = _directory.GetPath("a b.adf");
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Floppies =
            [
                new FloppyDrive { Type = FloppyDriveType.Dd, Path = path }, new FloppyDrive(),
                new FloppyDrive { Type = FloppyDriveType.Hd }
            ]
        };

        AssertHardware(configuration, ("nr_floppies", "3"), ("floppy0type", "0"), ("floppy1type", "-1"),
            ("floppy2type", "1"), ("floppy3type", "-1"));
        Assert.Equal(path, Convert(EmulatorType.WinUae, configuration)["floppy0"]);
        Assert.Equal(ToFsUaePath(path), Convert(EmulatorType.FsUae, configuration)["floppy_drive_0"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FsUaeOnlyHasJitCompilerWithJit(bool jit)
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Cpu = new CpuSettings { Model = CpuModel.M68020, Jit = jit }
        };

        Assert.Equal(jit ? "1" : null, Convert(EmulatorType.FsUae, configuration).GetValueOrDefault("jit_compiler"));
    }

    [Fact]
    public void RomsAreConverted()
    {
        var configuration = ConfigurationRules.ChangeAccelerator(ConfigurationRules.Create(AmigaModel.A4000),
            AcceleratorBoard.CyberStormPpc);
        configuration = ConfigurationRules.ChangeGraphicsCard(configuration, GraphicsCardType.Picasso4);
        var (kickstart, accelerator, card) =
            (_directory.GetPath("kick.rom"), _directory.GetPath("cs.rom"), _directory.GetPath("p4.rom"));
        configuration = configuration with
        {
            KickstartRom = kickstart,
            Accelerator = configuration.Accelerator with { Rom = accelerator },
            GraphicsCard = configuration.GraphicsCard with { Rom = card }
        };

        var winUae = Convert(EmulatorType.WinUae, configuration);
        Assert.Equal((kickstart, accelerator, card),
            (winUae["kickstart_rom_file"], winUae["cpuboard_rom_file"], winUae["picassoiv_rom_file"]));

        var fsUae = Convert(EmulatorType.FsUae, configuration);
        Assert.Equal((ToFsUaePath(kickstart), ToFsUaePath(accelerator), ToFsUaePath(card)),
            (fsUae["kickstart_file"], fsUae["accelerator_rom"], fsUae["graphics_card_rom"]));
    }

    [Fact]
    public void DisksAreConverted()
    {
        var empty = _directory.Write(new byte[1024], "empty.hdf");
        var partition = _directory.Write("DOS\u0001", "partition.hdf");
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Disks =
            [
                new Disk { Type = DiskType.Image, Path = empty },
                new Disk { Type = DiskType.Image, Path = partition, ReadOnly = true },
                new Disk
                {
                    Type = DiskType.Directory, Path = _directory.Path, VolumeName = "Work", BootPriority = -5,
                    ReadOnly = true
                }
            ]
        };

        var lines = EmulatorConfiguration.Create(EmulatorType.WinUae, configuration).Text.Split("\r\n");
        Assert.Contains($"hardfile2=rw,DH0:{empty},0,0,0,512,0,,uae0", lines);
        Assert.Contains($"hardfile2=ro,DH1:{partition},32,1,2,512,0,,uae1", lines);
        Assert.Contains($"filesystem2=ro,DIR2:Work:{_directory.Path},-5", lines);

        var fsUae = Convert(EmulatorType.FsUae, configuration);
        Assert.Equal((ToFsUaePath(empty), "rdb"), (fsUae["hard_drive_0"], fsUae["hard_drive_0_type"]));
        Assert.Equal((ToFsUaePath(partition), "1"), (fsUae["hard_drive_1"], fsUae["hard_drive_1_read_only"]));
        Assert.DoesNotContain("hard_drive_0_read_only", fsUae.Keys);
        Assert.DoesNotContain("hard_drive_1_type", fsUae.Keys);
        Assert.Equal((ToFsUaePath(_directory.Path), "DIR2", "Work", "-5", "1"),
            (fsUae["hard_drive_2"], fsUae["hard_drive_2_device"], fsUae["hard_drive_2_label"],
                fsUae["hard_drive_2_priority"], fsUae["hard_drive_2_read_only"]));
    }

    [Fact]
    public void DeviceNamesAndBootPrioritiesAreConverted()
    {
        var path = _directory.GetPath("a.hdf");
        var image = new Disk { Type = DiskType.Image, Path = path, DeviceName = "WORK", BootPriority = 3 };
        var directory = new Disk
        {
            Type = DiskType.Directory, Path = _directory.Path, DeviceName = "HOST", VolumeName = "Files",
            BootPriority = 5, Bootable = false
        };
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Disks = [image, image with { DeviceName = string.Empty, Bootable = false }, directory]
        };

        var lines = EmulatorConfiguration.Create(EmulatorType.WinUae, configuration).Text.Split("\r\n");
        Assert.Contains($"hardfile2=rw,WORK:{path},0,0,0,512,3,,uae0", lines);
        Assert.Contains($"hardfile2=rw,DH1:{path},0,0,0,512,-128,,uae1", lines);
        Assert.Contains($"filesystem2=rw,HOST:Files:{_directory.Path},-128", lines);

        var fsUae = Convert(EmulatorType.FsUae, configuration);
        Assert.Equal(("3", "-128"), (fsUae["hard_drive_0_priority"], fsUae["hard_drive_1_priority"]));
        Assert.Equal(("HOST", "-128"), (fsUae["hard_drive_2_device"], fsUae["hard_drive_2_priority"]));
    }

    [Fact]
    public void FsUaeWarnsAboutTheDeviceNameOfAPartitionImage()
    {
        var partition = new Disk
        {
            Type = DiskType.Image, Path = _directory.Write("DOS\u0001", "partition.hdf"), DeviceName = "WORK"
        };

        Assert.Contains("WORK is DH0", Assert.Single(GetWarnings(partition)));
        Assert.Empty(GetWarnings(partition with { DeviceName = "dh0" }));
        Assert.Empty(GetWarnings(partition with { DeviceName = string.Empty }));

        // the names are in the partition table
        Assert.Empty(GetWarnings(partition with { Path = _directory.Write(new byte[1024], "empty.hdf") }));
        return;

        IReadOnlyList<string> GetWarnings(Disk disk) => EmulatorConfiguration.Create(EmulatorType.FsUae,
            ConfigurationRules.Create(AmigaModel.A1200) with { Disks = [disk] }).Warnings;
    }

    [Fact]
    public void CdRomsAreConverted()
    {
        var path = _directory.GetPath("a.iso");
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Disks = [new Disk { Type = DiskType.Image, Path = "hd.hdf" }],
            CdRoms = [new CdRomDrive { Path = path }, new CdRomDrive()]
        };

        var winUae = Convert(EmulatorType.WinUae, configuration);
        Assert.Equal(($"{path},image", string.Empty), (winUae["cdimage0"], winUae["cdimage1"]));
        Assert.Equal("cd0,ro,:,0,0,0,2048,0,,uae1", winUae["uaehf1"]);
        Assert.Equal("cd1,ro,:,0,0,0,2048,0,,uae2", winUae["uaehf2"]);

        var result = EmulatorConfiguration.Create(EmulatorType.FsUae, configuration);
        Assert.Equal(ToFsUaePath(path), Parse(result)["cdrom_drive_0"]);
        Assert.Contains("one cd-rom drive", Assert.Single(result.Warnings));

        // an empty drive
        var empty = Convert(EmulatorType.FsUae, configuration with { CdRoms = [new CdRomDrive()] });
        Assert.Equal("1", empty["cdrom_drive_count"]);
        Assert.DoesNotContain("cdrom_drive_0", empty.Keys);
    }

    [Fact]
    public void PathsWithSpecialCharacters()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            KickstartRom = _directory.GetPath("kick ;1.rom"),
            Floppies = [new FloppyDrive { Type = FloppyDriveType.Dd, Path = _directory.GetPath("ædisk.adf") }],
            Disks = [new Disk { Type = DiskType.Image, Path = _directory.GetPath("a,b.hdf") }]
        };

        var winUae = EmulatorConfiguration.Create(EmulatorType.WinUae, configuration);
        Assert.Empty(winUae.Warnings);
        Assert.Contains($"DH0:\"{_directory.GetPath("a,b.hdf")}\",0", winUae.Text);
        Assert.Equal(_directory.GetPath("ædisk.adf"), Parse(winUae)["floppy0.utf8"]);

        var fsUae = EmulatorConfiguration.Create(EmulatorType.FsUae, configuration);
        Assert.Equal(2, fsUae.Warnings.Count);
        Assert.Equal(ToFsUaePath(_directory.GetPath("ædisk.adf")), Parse(fsUae)["floppy_drive_0"]);
        Assert.DoesNotContain("kickstart_file", Parse(fsUae).Keys);
        Assert.DoesNotContain("hard_drive_0", fsUae.Text);
    }

    [Fact]
    public void DisksAndCdRomsOverTheLimitAreLeftOut()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A1200) with
        {
            Disks = [.. Enumerable.Range(0, 11).Select(i => new Disk { Type = DiskType.Image, Path = $"{i}.hdf" })],
            CdRoms = [.. Enumerable.Repeat(new CdRomDrive(), 9)]
        };

        var winUae = EmulatorConfiguration.Create(EmulatorType.WinUae, configuration);
        Assert.Single(winUae.Warnings);
        Assert.DoesNotContain("cdimage8", winUae.Text);

        var fsUae = EmulatorConfiguration.Create(EmulatorType.FsUae, configuration);
        Assert.Equal(2, fsUae.Warnings.Count);
        Assert.DoesNotContain("hard_drive_10", fsUae.Text);
    }

    [Fact]
    public void DescriptionCantAddOptions()
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A500) with { Description = "a\r\nuse_gui=yes" };
        Assert.Equal("no", Convert(EmulatorType.WinUae, configuration)["use_gui"]);
    }

    [Theory]
    [MemberData(nameof(Emulators))]
    public void ConfigurationIsCorrectedAndSavedWithoutByteOrderMark(EmulatorType emulator)
    {
        var configuration = ConfigurationRules.Create(AmigaModel.A500) with
        {
            Memory = new MemorySettings { Chip = 512, Zorro3 = 64 * Mb }
        };
        var result = EmulatorConfiguration.Create(emulator, configuration);
        var path = _directory.GetPath("a" + EmulatorConfiguration.GetFileExtension(emulator));

        result.Save(path);

        Assert.Contains("z3mem_size", result.Text);
        Assert.DoesNotContain("z3mem_size=64", result.Text.Replace(" ", string.Empty));
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(result.Text), File.ReadAllBytes(path));
        Assert.Throws<IOException>(() => result.Save(_directory.Path));
    }

    private static void AssertHardware(AmigaConfiguration configuration, params (string Name, string Value)[] expected)
    {
        var winUae = Convert(EmulatorType.WinUae, configuration);
        var fsUae = Convert(EmulatorType.FsUae, configuration);
        Assert.All(expected, option =>
        {
            Assert.Equal(option.Value, winUae[option.Name]);
            Assert.Equal(option.Value, fsUae[$"uae_{option.Name}"]);
        });
    }

    private static Dictionary<string, string> Convert(EmulatorType emulator, AmigaConfiguration configuration) =>
        Parse(EmulatorConfiguration.Create(emulator, configuration));

    // fails, if an option is there more than once
    private static Dictionary<string, string> Parse(EmulatorConfiguration configuration) => configuration.Text
        .Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Where(line => line.Contains('=') && !line.StartsWith("hardfile2") && !line.StartsWith("filesystem2"))
        .Select(line => line.Split('=', 2))
        .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim());

    private static string ToFsUaePath(string path) => path.Replace(Path.DirectorySeparatorChar, '/');
}
