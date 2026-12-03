namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// The settings with options to choose from. Use them with normalized configurations.
/// </summary>
public static class ConfigurationChoices
{
    private const int Mb = 1024;

    public static ConfigurationChoice Model { get; } = new ConfigurationChoice<AmigaModel>("Model",
        _ => Enum.GetValues<AmigaModel>(),
        model => model == AmigaModel.A500Plus ? "Amiga 500+" : $"Amiga {model.ToString()[1..]}",
        configuration => configuration.Model,
        ConfigurationRules.ChangeModel);

    public static ConfigurationChoice Cpu { get; } = new ConfigurationChoice<CpuModel>("CPU",
        ConfigurationRules.GetCpuModels,
        model => model.ToString()[1..],
        configuration => configuration.Cpu.Model,
        ConfigurationRules.ChangeCpu);

    public static ConfigurationChoice Fpu { get; } = new ConfigurationChoice<FpuModel>("FPU",
        ConfigurationRules.GetFpuModels,
        model => model switch
        {
            FpuModel.None => "None",
            FpuModel.Internal => "Inside the CPU",
            _ => model.ToString()[1..]
        },
        configuration => configuration.Cpu.Fpu,
        (configuration, value) => configuration with { Cpu = configuration.Cpu with { Fpu = value } });

    public static ConfigurationChoice Jit { get; } = new ConfigurationChoice<bool>("JIT",
        configuration => ConfigurationRules.Is32Bit(configuration) ? [false, true] : [false],
        isOn => isOn ? "On" : "Off",
        configuration => configuration.Cpu.Jit,
        (configuration, value) => configuration with { Cpu = configuration.Cpu with { Jit = value } });

    public static ConfigurationChoice Speed { get; } = new ConfigurationChoice<CpuSpeed>("CPU speed",
        _ => Enum.GetValues<CpuSpeed>(),
        speed => speed == CpuSpeed.Max ? "Fastest possible" : "Original",
        configuration => configuration.Cpu.Speed,
        (configuration, value) => configuration with { Cpu = configuration.Cpu with { Speed = value } });

    public static ConfigurationChoice ChipMemory { get; } = CreateMemory("Chip RAM",
        _ => ConfigurationRules.GetChipSizes(),
        configuration => configuration.Memory.Chip,
        (configuration, value) => configuration with { Memory = configuration.Memory with { Chip = value } });

    public static ConfigurationChoice SlowMemory { get; } = CreateMemory("Slow RAM",
        ConfigurationRules.GetSlowSizes,
        configuration => configuration.Memory.Slow,
        (configuration, value) => configuration with { Memory = configuration.Memory with { Slow = value } });

    public static ConfigurationChoice FastMemory { get; } = CreateMemory("Fast RAM",
        ConfigurationRules.GetFastSizes,
        configuration => configuration.Memory.Fast,
        (configuration, value) => configuration with { Memory = configuration.Memory with { Fast = value } });

    public static ConfigurationChoice Zorro3Memory { get; } = CreateMemory("Zorro III RAM",
        ConfigurationRules.GetZorro3Sizes,
        configuration => configuration.Memory.Zorro3,
        (configuration, value) => configuration with { Memory = configuration.Memory with { Zorro3 = value } });

    public static ConfigurationChoice Accelerator { get; } = new ConfigurationChoice<AcceleratorBoard>("Accelerator",
        ConfigurationRules.GetAcceleratorBoards,
        board => board switch
        {
            AcceleratorBoard.Blizzard1230Iv => "Blizzard 1230 IV",
            AcceleratorBoard.Blizzard1260 => "Blizzard 1260",
            AcceleratorBoard.Blizzard2060 => "Blizzard 2060",
            AcceleratorBoard.BlizzardPpc => "Blizzard PPC",
            AcceleratorBoard.CyberStormMk3 => "CyberStorm MK III",
            AcceleratorBoard.CyberStormPpc => "CyberStorm PPC",
            _ => "None"
        },
        configuration => configuration.Accelerator.Board,
        ConfigurationRules.ChangeAccelerator);

    public static ConfigurationChoice AcceleratorMemory { get; } = CreateMemory("Accelerator RAM",
        ConfigurationRules.GetAcceleratorMemorySizes,
        configuration => configuration.Accelerator.Memory,
        (configuration, value) => configuration with
        {
            Accelerator = configuration.Accelerator with { Memory = value }
        });

    public static ConfigurationChoice GraphicsCard { get; } = new ConfigurationChoice<GraphicsCardType>("Graphics card",
        ConfigurationRules.GetGraphicsCardTypes,
        type => type switch
        {
            GraphicsCardType.UaeGfxZorro2 => "UAEGFX Zorro II",
            GraphicsCardType.UaeGfxZorro3 => "UAEGFX Zorro III",
            GraphicsCardType.Picasso2 => "Picasso II",
            GraphicsCardType.Picasso2Plus => "Picasso II+",
            GraphicsCardType.Picasso4 => "Picasso IV",
            _ => "None"
        },
        configuration => configuration.GraphicsCard.Type,
        ConfigurationRules.ChangeGraphicsCard);

    public static ConfigurationChoice GraphicsCardMemory { get; } = CreateMemory("Graphics RAM",
        ConfigurationRules.GetGraphicsCardMemorySizes,
        configuration => configuration.GraphicsCard.Memory,
        (configuration, value) => configuration with
        {
            GraphicsCard = configuration.GraphicsCard with { Memory = value }
        });

    /// <summary>
    /// The type of each floppy drive from DF0.
    /// </summary>
    public static IReadOnlyList<ConfigurationChoice> FloppyDrives { get; } =
        Enumerable.Range(0, ConfigurationRules.FloppyDriveCount).Select(CreateFloppyDrive).ToList();

    private static ConfigurationChoice CreateFloppyDrive(int index) => new ConfigurationChoice<FloppyDriveType>(
        $"DF{index}",
        _ => Enum.GetValues<FloppyDriveType>(),
        type => type switch
        {
            FloppyDriveType.Dd => "3.5\" DD",
            FloppyDriveType.Hd => "3.5\" HD",
            _ => "No drive"
        },
        configuration => configuration.Floppies[index].Type,
        (configuration, value) => configuration with
        {
            Floppies = configuration.Floppies
                .Select((drive, i) => i == index ? drive with { Type = value } : drive)
                .ToList()
        });

    private static ConfigurationChoice CreateMemory(string title,
        Func<AmigaConfiguration, IReadOnlyList<int>> getSizes,
        Func<AmigaConfiguration, int> getSize,
        Func<AmigaConfiguration, int, AmigaConfiguration> change) =>
        new ConfigurationChoice<int>(title, getSizes, GetSizeName, getSize, change);

    private static string GetSizeName(int size) => size switch
    {
        0 => "None",
        1792 => "1.8 MB",
        < Mb => $"{size} KB",
        _ => $"{size / Mb} MB"
    };
}
