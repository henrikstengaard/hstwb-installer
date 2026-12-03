using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// Hardware options that WinUAE and FS-UAE both have, as FS-UAE is based on WinUAE.
/// </summary>
internal static class UaeHardware
{
    private const int Mb = 1024;
    private const int JitCacheSize = 8192;

    /// <summary>
    /// Get the options in the order to write them. An option can reset the ones before it.
    /// </summary>
    public static IEnumerable<(string Name, string Value)> GetOptions(AmigaConfiguration configuration)
    {
        var cpu = configuration.Cpu;
        var memory = configuration.Memory;

        yield return ("cpu_model", GetCpuModel(cpu.Model));
        yield return ("fpu_model", cpu.Fpu switch
        {
            FpuModel.None => "0",
            FpuModel.M68881 => "68881",
            FpuModel.M68882 => "68882",
            _ => GetCpuModel(cpu.Model)
        });
        yield return ("mmu_model", "0");
        yield return ("cpu_24bit_addressing", GetBoolean(!ConfigurationRules.Is32Bit(configuration)));
        yield return ("cachesize", cpu.Jit ? $"{JitCacheSize}" : "0");
        yield return ("compfpu", GetBoolean(cpu.Jit));

        // JIT only has an approximate speed, and a Blizzard PPC may not start with exact instructions.
        // Exact timing of a 68030 or better is too slow.
        var isOriginal = cpu is { Speed: CpuSpeed.Original, Jit: false } &&
                         configuration.Accelerator.Board is not (AcceleratorBoard.BlizzardPpc
                             or AcceleratorBoard.CyberStormPpc);
        yield return ("cpu_speed", cpu.Speed == CpuSpeed.Max ? "max" : "real");
        yield return ("cpu_compatible", GetBoolean(isOriginal));
        yield return ("cycle_exact", GetBoolean(isOriginal && cpu.Model <= CpuModel.M68020));

        // times the 3.5 MHz clock of the chipset
        yield return ("cpu_multiplier", cpu.Model switch
        {
            CpuModel.M68000 or CpuModel.M68010 => "2",
            CpuModel.M68EC020 or CpuModel.M68020 => "4",
            _ => "8"
        });

        // sets the mainboard, for example ide, clock and memory controllers, and some of it depends on the cpu
        yield return ("chipset_compatible", configuration.Model switch
        {
            AmigaModel.A500 => "A500",
            AmigaModel.A500Plus => "A500+",
            AmigaModel.A600 => "A600",
            AmigaModel.A1000 => "A1000",
            AmigaModel.A1200 => "A1200",
            AmigaModel.A2000 => "A2000",
            AmigaModel.A3000 => "A3000",
            _ => "A4000"
        });
        yield return ("chipset", configuration.Model switch
        {
            AmigaModel.A1200 or AmigaModel.A4000 => "aga",
            AmigaModel.A500Plus or AmigaModel.A600 or AmigaModel.A3000 => "ecs",
            AmigaModel.A2000 => "ecs_agnus",

            // the original chips only have 512 KB
            _ => memory.Chip > 512 ? "ecs_agnus" : "ocs"
        });

        yield return ("chipmem_size", $"{memory.Chip / 512}");
        yield return ("bogomem_size", $"{memory.Slow / 256}");
        yield return memory.Fast is > 0 and < Mb
            ? ("fastmem_size_k", $"{memory.Fast}")
            : ("fastmem_size", $"{memory.Fast / Mb}");
        yield return ("a3000mem_size", "0");
        yield return ("z3mem_size", $"{memory.Zorro3 / Mb}");

        yield return ("cpuboard_type", configuration.Accelerator.Board switch
        {
            AcceleratorBoard.Blizzard1230Iv => "Blizzard1230IV",
            AcceleratorBoard.Blizzard1260 => "Blizzard1260",
            AcceleratorBoard.Blizzard2060 => "Blizzard2060",
            AcceleratorBoard.BlizzardPpc => "BlizzardPPC",
            AcceleratorBoard.CyberStormMk3 => "CyberStormMK3",
            AcceleratorBoard.CyberStormPpc => "CyberStormPPC",
            _ => "none"
        });
        yield return ("cpuboardmem1_size", $"{configuration.Accelerator.Memory / Mb}");

        if (configuration.GraphicsCard.Type != GraphicsCardType.None)
        {
            yield return ("gfxcard_type", configuration.GraphicsCard.Type switch
            {
                GraphicsCardType.UaeGfxZorro2 => "ZorroII",
                GraphicsCardType.UaeGfxZorro3 => "ZorroIII",
                GraphicsCardType.Picasso2 => "PicassoII",
                GraphicsCardType.Picasso2Plus => "PicassoII+",
                _ => ConfigurationRules.IsZorro2Card(configuration) ? "PicassoIV_Z2" : "PicassoIV_Z3"
            });
        }

        yield return ("gfxcard_size", $"{configuration.GraphicsCard.Memory / Mb}");

        yield return ("nr_floppies", $"{GetFloppyDriveCount(configuration)}");
        for (var i = 0; i < configuration.Floppies.Count; i++)
        {
            yield return ($"floppy{i}type", configuration.Floppies[i].Type switch
            {
                FloppyDriveType.Dd => "0",
                FloppyDriveType.Hd => "1",
                _ => "-1"
            });
        }
    }

    /// <summary>
    /// Get the device name of a disk. Directories have other names than the partitions in images, which often are DH0 and up.
    /// </summary>
    public static string GetDeviceName(Disk disk, int index) =>
        disk.Type == DiskType.Directory ? $"DIR{index}" : $"DH{index}";

    /// <summary>
    /// True, if the image only is a partition. Others have a partition table, or get one when they're partitioned.
    /// </summary>
    public static bool IsPartitionImage(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var header = new byte[3];
            return stream.ReadAtLeast(header, header.Length, false) == header.Length && header.SequenceEqual("DOS"u8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // ConfigurationRules warns about missing files
            return false;
        }
    }

    private static int GetFloppyDriveCount(AmigaConfiguration configuration)
    {
        // a drive that isn't connected counts, if there is one after it
        var count = configuration.Floppies.Count;
        while (count > 0 && configuration.Floppies[count - 1].Type == FloppyDriveType.None)
        {
            count--;
        }

        return count;
    }

    private static string GetCpuModel(CpuModel model) => model switch
    {
        CpuModel.M68000 => "68000",
        CpuModel.M68010 => "68010",

        // a 68EC020 is a 68020 with 24-bit addressing
        CpuModel.M68EC020 or CpuModel.M68020 => "68020",
        CpuModel.M68030 => "68030",
        CpuModel.M68040 => "68040",
        _ => "68060"
    };

    private static string GetBoolean(bool value) => value ? "true" : "false";
}
