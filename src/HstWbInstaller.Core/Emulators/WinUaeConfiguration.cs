using System.Text;
using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// Converts a configuration to a .uae file for WinUAE.
/// </summary>
internal static class WinUaeConfiguration
{
    private const int MaxCdRoms = 8;

    public static EmulatorConfiguration Create(AmigaConfiguration configuration)
    {
        var text = new StringBuilder();
        var warnings = new List<string>();

        Add("config_description", string.Concat(configuration.Description.Select(c => char.IsControl(c) ? ' ' : c)));
        Add("config_hardware", "true");
        Add("config_host", "true");
        Add("use_gui", "no");

        AddPath("kickstart_rom_file", configuration.KickstartRom);
        AddPath("cpuboard_rom_file", configuration.Accelerator.Rom);
        AddPath("picassoiv_rom_file", configuration.GraphicsCard.Rom);
        foreach (var (name, value) in UaeHardware.GetOptions(configuration))
        {
            Add(name, value);
        }

        for (var i = 0; i < configuration.Floppies.Count; i++)
        {
            AddPath($"floppy{i}", configuration.Floppies[i].Path);
        }

        for (var i = 0; i < configuration.Disks.Count; i++)
        {
            AddDisk(configuration.Disks[i], i);
        }

        if (configuration.CdRoms.Count > MaxCdRoms)
        {
            warnings.Add($"WinUAE only supports {MaxCdRoms} cd-rom drives. The others are left out.");
        }

        if (configuration.CdRoms.Count > 0)
        {
            // uaescsi.device, and the cd-roms as volumes without a cd-rom file system on the Amiga
            Add("scsi", "true");
            Add("win32.map_cd_drives", "true");
        }

        for (var i = 0; i < Math.Min(configuration.CdRoms.Count, MaxCdRoms); i++)
        {
            // without the type, a comma in the path is read as the end of it
            var path = configuration.CdRoms[i].Path;
            Add($"cdimage{i}", path is null ? string.Empty : $"{Path.GetFullPath(path)},image");
            var unit = configuration.Disks.Count + i;
            Add($"uaehf{unit}", $"cd{i},ro,:,0,0,0,2048,0,,uae{unit}");
        }

        return new EmulatorConfiguration(text.ToString(), warnings);

        void AddDisk(Disk disk, int index)
        {
            var access = disk.ReadOnly ? "ro" : "rw";
            var device = ConfigurationRules.GetDeviceName(disk, index);
            var bootPriority = UaeHardware.GetBootPriority(disk);
            var path = Path.GetFullPath(disk.Path);
            if (path.Contains(','))
            {
                path = $"\"{path}\"";
            }

            if (disk.Type == DiskType.Directory)
            {
                Add("filesystem2", $"{access},{device}:{disk.VolumeName}:{path},{bootPriority}");
                return;
            }

            // no geometry means that it's in the partition table
            var geometry = UaeHardware.IsPartitionImage(disk.Path) ? "32,1,2,512" : "0,0,0,512";
            Add("hardfile2", $"{access},{device}:{path},{geometry},{bootPriority},,uae{index}");
        }

        void AddPath(string name, string? path)
        {
            if (path is not null)
            {
                Add(name, Path.GetFullPath(path));
            }
        }

        // without .utf8, the value is read with the code page of Windows
        void Add(string name, string value) =>
            text.Append(name).Append(Ascii.IsValid(value) ? "=" : ".utf8=").Append(value).Append("\r\n");
    }
}
