namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// What hardware fits together. The options only have values that work with the rest of the configuration.
/// </summary>
public static class ConfigurationRules
{
    public const int FloppyDriveCount = 4;

    private const int Mb = 1024;

    // the Zorro II address space
    private const int MaxZorro2 = 8 * Mb;

    // more chip memory than this uses the Zorro II address space
    private const int MaxChipWithZorro2 = 2 * Mb;

    private const int MaxVolumeNameLength = 30;
    private const int MaxDeviceNameLength = 30;
    private const int DefaultAcceleratorMemory = 64 * Mb;

    private static readonly int[] ChipSizes = [512, 1 * Mb, 2 * Mb, 4 * Mb, 8 * Mb];
    private static readonly int[] FastSizes = [0, 512, 1 * Mb, 2 * Mb, 4 * Mb, 8 * Mb];
    private static readonly int[] Zorro3Sizes = [0, .. GetSizes(1 * Mb, 1024 * Mb)];

    /// <summary>
    /// Create a configuration of an Amiga as it was sold, with one floppy drive.
    /// </summary>
    public static AmigaConfiguration Create(AmigaModel model)
    {
        var (cpu, memory) = GetModelDefaults(model);
        return Normalize(new AmigaConfiguration
        {
            Model = model,
            Cpu = cpu,
            Memory = memory,
            Floppies = [new FloppyDrive { Type = FloppyDriveType.Dd }]
        });
    }

    public static IReadOnlyList<CpuModel> GetCpuModels(AmigaConfiguration configuration) =>
        configuration.Accelerator.Board switch
        {
            AcceleratorBoard.None => Enum.GetValues<CpuModel>(),
            AcceleratorBoard.Blizzard1230Iv => [CpuModel.M68030],
            _ => [CpuModel.M68040, CpuModel.M68060]
        };

    public static IReadOnlyList<FpuModel> GetFpuModels(AmigaConfiguration configuration) =>
        configuration.Cpu.Model switch
        {
            CpuModel.M68000 or CpuModel.M68010 => [FpuModel.None],
            CpuModel.M68040 or CpuModel.M68060 => [FpuModel.None, FpuModel.Internal],
            _ => [FpuModel.None, FpuModel.M68881, FpuModel.M68882]
        };

    /// <summary>
    /// True, if the cpu has 32-bit addressing. JIT and Zorro III need it.
    /// </summary>
    public static bool Is32Bit(AmigaConfiguration configuration) => configuration.Cpu.Model >= CpuModel.M68020;

    public static IReadOnlyList<int> GetChipSizes() => ChipSizes;

    public static IReadOnlyList<int> GetSlowSizes(AmigaConfiguration configuration) =>
        // the other models use some of the address space for other hardware
        configuration.Model is AmigaModel.A500 or AmigaModel.A500Plus or AmigaModel.A1000 or AmigaModel.A2000
            ? [0, 512, 1 * Mb, 1792]
            : [0, 512, 1 * Mb];

    public static IReadOnlyList<int> GetFastSizes(AmigaConfiguration configuration) =>
        HasZorro2(configuration) ? FastSizes : [0];

    public static IReadOnlyList<int> GetZorro3Sizes(AmigaConfiguration configuration) =>
        Is32Bit(configuration) ? Zorro3Sizes : [0];

    public static IReadOnlyList<AcceleratorBoard> GetAcceleratorBoards(AmigaConfiguration configuration) =>
        configuration.Model switch
        {
            AmigaModel.A1200 =>
            [
                AcceleratorBoard.None, AcceleratorBoard.Blizzard1230Iv, AcceleratorBoard.Blizzard1260,
                AcceleratorBoard.BlizzardPpc
            ],
            AmigaModel.A2000 => [AcceleratorBoard.None, AcceleratorBoard.Blizzard2060],
            AmigaModel.A3000 or AmigaModel.A4000 =>
                [AcceleratorBoard.None, AcceleratorBoard.CyberStormMk3, AcceleratorBoard.CyberStormPpc],
            _ => [AcceleratorBoard.None]
        };

    public static IReadOnlyList<int> GetAcceleratorMemorySizes(AmigaConfiguration configuration) =>
        configuration.Accelerator.Board switch
        {
            AcceleratorBoard.None => [0],
            AcceleratorBoard.Blizzard1230Iv or AcceleratorBoard.Blizzard1260 or AcceleratorBoard.BlizzardPpc =>
                [0, .. GetSizes(4 * Mb, 256 * Mb)],
            _ => [0, .. GetSizes(4 * Mb, 128 * Mb)]
        };

    public static IReadOnlyList<GraphicsCardType> GetGraphicsCardTypes(AmigaConfiguration configuration) =>
        Enum.GetValues<GraphicsCardType>().Where(type => type switch
        {
            GraphicsCardType.None => true,
            GraphicsCardType.UaeGfxZorro3 => Is32Bit(configuration),
            GraphicsCardType.Picasso4 => Is32Bit(configuration) || HasZorro2(configuration),
            _ => HasZorro2(configuration)
        }).ToList();

    public static IReadOnlyList<int> GetGraphicsCardMemorySizes(AmigaConfiguration configuration) =>
        configuration.GraphicsCard.Type switch
        {
            GraphicsCardType.None => [0],
            GraphicsCardType.UaeGfxZorro2 => GetSizes(1 * Mb, MaxZorro2),
            GraphicsCardType.UaeGfxZorro3 => GetSizes(1 * Mb, 256 * Mb),
            GraphicsCardType.Picasso4 => [4 * Mb],
            _ => GetSizes(1 * Mb, 2 * Mb)
        };

    /// <summary>
    /// Change the model, and set cpu, memory, accelerator and graphics card to what it was sold with.
    /// The Kickstart rom, floppies, disks and cd-roms are kept.
    /// </summary>
    public static AmigaConfiguration ChangeModel(AmigaConfiguration configuration, AmigaModel model)
    {
        var (cpu, memory) = GetModelDefaults(model);
        return Normalize(configuration with
        {
            Model = model,
            Cpu = cpu,
            Memory = memory,
            Accelerator = new AcceleratorSettings(),
            GraphicsCard = new GraphicsCardSettings()
        });
    }

    /// <summary>
    /// Change the cpu. The fpu inside a 68040 or 68060 is enabled.
    /// </summary>
    public static AmigaConfiguration ChangeCpu(AmigaConfiguration configuration, CpuModel model) =>
        Normalize(configuration with
        {
            Cpu = configuration.Cpu with
            {
                Model = model,
                Fpu = model >= CpuModel.M68040 ? FpuModel.Internal : configuration.Cpu.Fpu
            }
        });

    /// <summary>
    /// Change the accelerator board. The rom file is for the old board, so it's removed.
    /// </summary>
    public static AmigaConfiguration ChangeAccelerator(AmigaConfiguration configuration, AcceleratorBoard board)
    {
        if (board == configuration.Accelerator.Board)
        {
            return configuration;
        }

        var changed = configuration with
        {
            Accelerator = new AcceleratorSettings
            {
                Board = board,
                Memory = board == AcceleratorBoard.None ? 0 : DefaultAcceleratorMemory
            }
        };
        var cpuModels = GetCpuModels(changed);
        return cpuModels.Contains(changed.Cpu.Model) ? Normalize(changed) : ChangeCpu(changed, cpuModels[^1]);
    }

    /// <summary>
    /// True, if the graphics card needs a rom file.
    /// </summary>
    public static bool HasRom(GraphicsCardType type) => type == GraphicsCardType.Picasso4;

    /// <summary>
    /// Change the graphics card. The rom file is for the old card, so it's removed.
    /// </summary>
    public static AmigaConfiguration ChangeGraphicsCard(AmigaConfiguration configuration, GraphicsCardType type) =>
        type == configuration.GraphicsCard.Type
            ? configuration
            : Normalize(configuration with
            {
                GraphicsCard = new GraphicsCardSettings
                {
                    Type = type,
                    Memory = type switch
                    {
                        GraphicsCardType.None => 0,
                        GraphicsCardType.UaeGfxZorro2 or GraphicsCardType.Picasso4 => 4 * Mb,
                        GraphicsCardType.UaeGfxZorro3 => 32 * Mb,
                        _ => 2 * Mb
                    }
                }
            });

    /// <summary>
    /// Create a disk for a directory with the name of the directory as volume name.
    /// </summary>
    public static Disk CreateDirectoryDisk(string path)
    {
        var name = string.Concat(Path.GetFileName(Path.TrimEndingDirectorySeparator(path))
            .Where(IsValidVolumeNameCharacter).Take(MaxVolumeNameLength));
        return new Disk
        {
            Type = DiskType.Directory,
            Path = path,
            VolumeName = string.IsNullOrWhiteSpace(name) ? "Disk" : name
        };
    }

    /// <summary>
    /// Get the device name of a disk: the one that is set, or else an automatic one.
    /// </summary>
    /// <param name="disk">Disk in the configuration.</param>
    /// <param name="index">Index of the disk in the configuration.</param>
    public static string GetDeviceName(Disk disk, int index) =>
        string.IsNullOrWhiteSpace(disk.DeviceName) ? GetAutomaticDeviceName(disk.Type, index) : disk.DeviceName;

    /// <summary>
    /// Get the device name of a disk without one. Directories have other names than the partitions in images,
    /// which often are DH0 and up.
    /// </summary>
    public static string GetAutomaticDeviceName(DiskType type, int index) =>
        type == DiskType.Directory ? $"DIR{index}" : $"DH{index}";

    /// <summary>
    /// Get what is wrong with the device and volume name of a disk.
    /// </summary>
    public static IReadOnlyList<string> GetDiskProblems(Disk disk)
    {
        var problems = new List<string>();
        if (!string.IsNullOrWhiteSpace(disk.DeviceName) && (disk.DeviceName.Length > MaxDeviceNameLength ||
                                                            !disk.DeviceName.All(IsValidDeviceNameCharacter)))
        {
            problems.Add($"Device name '{disk.DeviceName}' is not valid. It must have 1 to {MaxDeviceNameLength} " +
                         "characters: A to Z, digits, _ and -.");
        }

        if (disk.Type == DiskType.Directory &&
            (string.IsNullOrWhiteSpace(disk.VolumeName) || disk.VolumeName.Length > MaxVolumeNameLength ||
             !disk.VolumeName.All(IsValidVolumeNameCharacter)))
        {
            problems.Add($"Volume name '{disk.VolumeName}' is not valid. It must have 1 to {MaxVolumeNameLength} " +
                         "characters without : and /.");
        }

        return problems;
    }

    /// <summary>
    /// Change settings that don't work with the others to the closest ones that do.
    /// </summary>
    public static AmigaConfiguration Normalize(AmigaConfiguration configuration)
    {
        // each step depends on the ones before it
        var result = configuration with { KickstartRom = NormalizePath(configuration.KickstartRom) };

        if (!GetAcceleratorBoards(result).Contains(result.Accelerator.Board))
        {
            result = result with { Accelerator = new AcceleratorSettings() };
        }

        result = result with
        {
            Accelerator = result.Accelerator with
            {
                Memory = GetClosest(GetAcceleratorMemorySizes(result), result.Accelerator.Memory),
                Rom = result.Accelerator.Board == AcceleratorBoard.None
                    ? null
                    : NormalizePath(result.Accelerator.Rom)
            }
        };

        var cpuModels = GetCpuModels(result);
        if (!cpuModels.Contains(result.Cpu.Model))
        {
            result = result with { Cpu = result.Cpu with { Model = cpuModels[^1] } };
        }

        var fpuModels = GetFpuModels(result);
        result = result with
        {
            Cpu = result.Cpu with
            {
                Fpu = fpuModels.Contains(result.Cpu.Fpu) ? result.Cpu.Fpu : fpuModels[^1],
                Jit = result.Cpu.Jit && Is32Bit(result)
            }
        };

        result = result with
        {
            Memory = result.Memory with { Chip = GetClosest(GetChipSizes(), result.Memory.Chip) }
        };
        result = result with
        {
            Memory = result.Memory with
            {
                Slow = GetClosest(GetSlowSizes(result), result.Memory.Slow),
                Fast = GetClosest(GetFastSizes(result), result.Memory.Fast),
                Zorro3 = GetClosest(GetZorro3Sizes(result), result.Memory.Zorro3)
            }
        };

        if (!GetGraphicsCardTypes(result).Contains(result.GraphicsCard.Type))
        {
            result = result with { GraphicsCard = new GraphicsCardSettings() };
        }

        return result with
        {
            GraphicsCard = result.GraphicsCard with
            {
                Memory = GetClosest(GetGraphicsCardMemorySizes(result), result.GraphicsCard.Memory),
                Rom = HasRom(result.GraphicsCard.Type) ? NormalizePath(result.GraphicsCard.Rom) : null
            },
            Floppies = Enumerable.Range(0, FloppyDriveCount)
                .Select(i => i < result.Floppies.Count ? Normalize(result.Floppies[i]) : new FloppyDrive())
                .ToList(),
            Disks = result.Disks.Select(Normalize).ToList(),
            CdRoms = result.CdRoms.Select(drive => drive with { Path = NormalizePath(drive.Path) }).ToList()
        };
    }

    /// <summary>
    /// Get what may prevent the configuration from running. It can still be saved.
    /// </summary>
    public static IReadOnlyList<string> GetWarnings(AmigaConfiguration configuration)
    {
        var warnings = new List<string>();

        if (configuration.KickstartRom is null)
        {
            warnings.Add("No Kickstart rom is selected.");
        }
        else
        {
            CheckFile(configuration.KickstartRom, "Kickstart rom");
        }

        if (configuration.Accelerator.Board != AcceleratorBoard.None)
        {
            if (configuration.Accelerator.Rom is null)
            {
                warnings.Add("No rom is selected for the accelerator.");
            }
            else
            {
                CheckFile(configuration.Accelerator.Rom, "Accelerator rom");
            }
        }

        if (HasRom(configuration.GraphicsCard.Type))
        {
            if (configuration.GraphicsCard.Rom is null)
            {
                warnings.Add("No rom is selected for the graphics card.");
            }
            else
            {
                CheckFile(configuration.GraphicsCard.Rom, "Graphics card rom");
            }
        }

        if (IsZorro2Card(configuration) &&
            configuration.Memory.Fast + configuration.GraphicsCard.Memory > MaxZorro2)
        {
            warnings.Add("Fast RAM and a Zorro II graphics card can't have more than 8 MB together.");
        }

        for (var i = 0; i < configuration.Floppies.Count; i++)
        {
            if (configuration.Floppies[i].Path is { } path)
            {
                CheckFile(path, $"Floppy in DF{i}");
            }
        }

        foreach (var disk in configuration.Disks)
        {
            if (disk.Type == DiskType.Image)
            {
                CheckFile(disk.Path, "Disk image");
            }
            else if (!Directory.Exists(disk.Path))
            {
                warnings.Add($"Disk directory is not found: {disk.Path}");
            }

            warnings.AddRange(GetDiskProblems(disk));
        }

        foreach (var drive in configuration.CdRoms)
        {
            if (drive.Path is not null)
            {
                CheckFile(drive.Path, "Cd-rom image");
            }
        }

        // WinUAE leaves out a disk with the same device name as another
        warnings.AddRange(configuration.Disks
            .Select(GetDeviceName)
            .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => $"More than one disk has the device name '{group.Key}'."));

        warnings.AddRange(configuration.Disks
            .Where(disk => disk.Type == DiskType.Directory && !string.IsNullOrWhiteSpace(disk.VolumeName))
            .GroupBy(disk => disk.VolumeName, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => $"More than one disk has the volume name '{group.Key}'."));

        return warnings;

        void CheckFile(string path, string name)
        {
            if (!File.Exists(path))
            {
                warnings.Add($"{name} is not found: {path}");
            }
        }
    }

    private static (CpuSettings Cpu, MemorySettings Memory) GetModelDefaults(AmigaModel model) => model switch
    {
        AmigaModel.A500 => (new CpuSettings { Model = CpuModel.M68000 }, new MemorySettings { Chip = 512, Slow = 512 }),
        AmigaModel.A1000 => (new CpuSettings { Model = CpuModel.M68000 }, new MemorySettings { Chip = 512 }),
        AmigaModel.A1200 => (new CpuSettings { Model = CpuModel.M68EC020 }, new MemorySettings { Chip = 2 * Mb }),

        // the fast memory is on the mainboard, and Zorro III is the closest of the settings
        AmigaModel.A3000 => (new CpuSettings { Model = CpuModel.M68030, Fpu = FpuModel.M68882 },
            new MemorySettings { Chip = 2 * Mb, Zorro3 = 8 * Mb }),
        AmigaModel.A4000 => (new CpuSettings { Model = CpuModel.M68040, Fpu = FpuModel.Internal },
            new MemorySettings { Chip = 2 * Mb, Zorro3 = 8 * Mb }),
        _ => (new CpuSettings { Model = CpuModel.M68000 }, new MemorySettings { Chip = 1 * Mb })
    };

    private static bool HasZorro2(AmigaConfiguration configuration) =>
        configuration.Memory.Chip <= MaxChipWithZorro2;

    /// <summary>
    /// True, if the graphics card uses the Zorro II address space.
    /// </summary>
    public static bool IsZorro2Card(AmigaConfiguration configuration) => configuration.GraphicsCard.Type switch
    {
        GraphicsCardType.None or GraphicsCardType.UaeGfxZorro3 => false,

        // works in both, and uses Zorro III when it can
        GraphicsCardType.Picasso4 => !Is32Bit(configuration),
        _ => true
    };

    private static FloppyDrive Normalize(FloppyDrive drive) =>
        drive with { Path = drive.Type == FloppyDriveType.None ? null : NormalizePath(drive.Path) };

    /// <summary>
    /// Correct the settings of a disk. A volume name is only for directories, as images have their own.
    /// </summary>
    public static Disk Normalize(Disk disk)
    {
        // the emulators use -128 for a disk that isn't bootable
        var isBootPriority = disk.BootPriority >= Disk.MinBootPriority;
        return disk with
        {
            DeviceName = (disk.DeviceName ?? string.Empty).Trim().TrimEnd(':'),
            VolumeName = disk.Type == DiskType.Image ? string.Empty : disk.VolumeName,
            Bootable = disk.Bootable && isBootPriority,
            BootPriority = isBootPriority ? Math.Min(disk.BootPriority, Disk.MaxBootPriority) : 0
        };
    }

    private static string? NormalizePath(string? path) => string.IsNullOrWhiteSpace(path) ? null : path;

    private static bool IsValidDeviceNameCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '_' or '-';

    private static bool IsValidVolumeNameCharacter(char character) =>
        character is not (':' or '/') && !char.IsControl(character);

    /// <summary>
    /// Get the largest size that isn't larger than the given size, or else the smallest.
    /// </summary>
    private static int GetClosest(IReadOnlyList<int> sizes, int size) =>
        sizes.LastOrDefault(option => option <= size, sizes[0]);

    private static int[] GetSizes(int min, int max)
    {
        var sizes = new List<int>();
        for (var size = min; size <= max; size *= 2)
        {
            sizes.Add(size);
        }

        return [.. sizes];
    }
}
