namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// Amiga to run in an emulator. It doesn't depend on the emulator. All memory sizes are in KB.
/// </summary>
public record AmigaConfiguration
{
    public string Description { get; init; } = string.Empty;
    public required AmigaModel Model { get; init; }

    /// <summary>
    /// Path of the Kickstart rom file.
    /// </summary>
    public string? KickstartRom { get; init; }

    public required CpuSettings Cpu { get; init; }
    public required MemorySettings Memory { get; init; }
    public AcceleratorSettings Accelerator { get; init; } = new();
    public GraphicsCardSettings GraphicsCard { get; init; } = new();

    /// <summary>
    /// Floppy drives from DF0.
    /// </summary>
    public IReadOnlyList<FloppyDrive> Floppies { get; init; } = [];

    public IReadOnlyList<Disk> Disks { get; init; } = [];
    public IReadOnlyList<CdRomDrive> CdRoms { get; init; } = [];
}

public record CpuSettings
{
    public required CpuModel Model { get; init; }
    public FpuModel Fpu { get; init; }
    public bool Jit { get; init; }
    public CpuSpeed Speed { get; init; }
}

public record MemorySettings
{
    public required int Chip { get; init; }
    public int Slow { get; init; }

    /// <summary>
    /// Zorro II fast memory.
    /// </summary>
    public int Fast { get; init; }

    /// <summary>
    /// Zorro III fast memory.
    /// </summary>
    public int Zorro3 { get; init; }
}

public record AcceleratorSettings
{
    public AcceleratorBoard Board { get; init; }
    public int Memory { get; init; }

    /// <summary>
    /// Path of the rom file of the board.
    /// </summary>
    public string? Rom { get; init; }
}

public record GraphicsCardSettings
{
    public GraphicsCardType Type { get; init; }
    public int Memory { get; init; }

    /// <summary>
    /// Path of the rom file of the card. Only some cards have one.
    /// </summary>
    public string? Rom { get; init; }
}

public record FloppyDrive
{
    public FloppyDriveType Type { get; init; }

    /// <summary>
    /// Path of the disk image in the drive. Null, if the drive is empty.
    /// </summary>
    public string? Path { get; init; }
}

public record CdRomDrive
{
    /// <summary>
    /// Path of the cd-rom image in the drive. Null, if the drive is empty.
    /// </summary>
    public string? Path { get; init; }
}

/// <summary>
/// Hard disk image or a directory, which is a volume on the Amiga.
/// </summary>
public record Disk
{
    public const int MinBootPriority = -127;
    public const int MaxBootPriority = 127;

    public required DiskType Type { get; init; }
    public required string Path { get; init; }
    public bool ReadOnly { get; init; }

    /// <summary>
    /// Device name, for example DH0. Empty for an automatic one, see <see cref="ConfigurationRules.GetDeviceName"/>.
    /// The emulator only uses it for a directory, or an image that is a single partition without a partition table.
    /// </summary>
    public string DeviceName { get; init; } = string.Empty;

    /// <summary>
    /// Volume name of a directory. Images have their own volume names.
    /// </summary>
    public string VolumeName { get; init; } = string.Empty;

    /// <summary>
    /// True, if the Amiga can boot from it. If it's false, it applies to all partitions in an image.
    /// </summary>
    public bool Bootable { get; init; } = true;

    /// <summary>
    /// Boot priority, if it's bootable. The partitions in an image with a partition table have their own.
    /// </summary>
    public int BootPriority { get; init; }
}
