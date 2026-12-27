using System.Text;
using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// Converts a configuration to a .fs-uae file for FS-UAE.
/// </summary>
internal static class FsUaeConfiguration
{
    private const int MaxDisks = 10;

    public static EmulatorConfiguration Create(AmigaConfiguration configuration)
    {
        var text = new StringBuilder("[fs-uae]\n");
        var warnings = new List<string>();

        // defaults for what the hardware options below don't set
        Add("amiga_model", configuration.Model switch
        {
            AmigaModel.A500Plus => "A500+",
            AmigaModel.A600 => "A600",
            AmigaModel.A1000 => "A1000",
            AmigaModel.A1200 => "A1200",
            AmigaModel.A3000 => "A3000",
            AmigaModel.A4000 => "A4000",

            // there is no A2000, and it's almost the same
            _ => "A500"
        });

        // without it, FS-UAE ignores the size of the JIT cache
        if (configuration.Cpu.Jit)
        {
            Add("jit_compiler", "1");
        }

        AddPath("kickstart_file", configuration.KickstartRom);
        AddPath("accelerator_rom", configuration.Accelerator.Rom);
        AddPath("graphics_card_rom", configuration.GraphicsCard.Rom);

        for (var i = 0; i < configuration.Floppies.Count; i++)
        {
            AddPath($"floppy_drive_{i}", configuration.Floppies[i].Path);
        }

        if (configuration.Disks.Count > MaxDisks)
        {
            warnings.Add($"FS-UAE only supports {MaxDisks} disks. The others are left out.");
        }

        for (var i = 0; i < Math.Min(configuration.Disks.Count, MaxDisks); i++)
        {
            AddDisk(configuration.Disks[i], i);
        }

        if (configuration.CdRoms.Count > 0)
        {
            if (configuration.CdRoms.Count > 1)
            {
                warnings.Add("FS-UAE only supports one cd-rom drive. The others are left out.");
            }

            Add("cdrom_drive_count", "1");
            AddPath("cdrom_drive_0", configuration.CdRoms[0].Path);
        }

        // set after all other options
        foreach (var (name, value) in UaeHardware.GetOptions(configuration))
        {
            Add($"uae_{name}", value);
        }

        return new EmulatorConfiguration(text.ToString(), warnings);

        void AddDisk(Disk disk, int index)
        {
            var name = $"hard_drive_{index}";
            if (disk.Path.Contains(','))
            {
                warnings.Add($"FS-UAE can't use a disk with a comma in its path. It's left out: {disk.Path}");
                return;
            }

            if (!AddPath(name, disk.Path))
            {
                return;
            }

            if (disk.ReadOnly)
            {
                Add($"{name}_read_only", "1");
            }

            Add($"{name}_priority", $"{UaeHardware.GetBootPriority(disk)}");
            if (disk.Type == DiskType.Directory)
            {
                Add($"{name}_device", ConfigurationRules.GetDeviceName(disk, index));
                Add($"{name}_label", disk.VolumeName);
            }
            else if (!UaeHardware.IsPartitionImage(disk.Path))
            {
                // FS-UAE can only see it, if the image already has a partition table
                Add($"{name}_type", "rdb");
            }
            else if (!string.IsNullOrEmpty(disk.DeviceName))
            {
                // it has no option for the name of a single partition
                var deviceName = ConfigurationRules.GetAutomaticDeviceName(disk.Type, index);
                if (!disk.DeviceName.Equals(deviceName, StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add($"FS-UAE can't change the device name of an image. {disk.DeviceName} is {deviceName}.");
                }
            }
        }

        bool AddPath(string name, string? path)
        {
            if (path is null)
            {
                return false;
            }

            var fullPath = Path.GetFullPath(path);
            if (IsCutShort(fullPath))
            {
                warnings.Add($"FS-UAE can't use a path with a space before a semicolon. It's left out: {path}");
                return false;
            }

            // a backslash is only a separator on Windows
            Add(name, fullPath.Replace(Path.DirectorySeparatorChar, '/'));
            return true;
        }

        void Add(string name, string value) => text.Append(name).Append(" = ").Append(value).Append('\n');
    }

    // the rest of the line is read as a comment
    private static bool IsCutShort(string value) =>
        value.Zip(value.Skip(1)).Any(pair => char.IsWhiteSpace(pair.First) && pair.Second == ';');
}
