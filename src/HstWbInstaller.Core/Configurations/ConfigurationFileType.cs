namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// Type of file to select for a configuration.
/// </summary>
/// <param name="Title">What to select.</param>
/// <param name="Name">Name of the type.</param>
/// <param name="Extensions">File extensions with a dot in lower case. Other files can be selected too.</param>
public record ConfigurationFileType(string Title, string Name, IReadOnlyList<string> Extensions)
{
    public static ConfigurationFileType KickstartRom { get; } =
        new("Select Kickstart rom", "Kickstart roms", [".rom", ".bin"]);

    public static ConfigurationFileType AcceleratorRom { get; } =
        new("Select accelerator rom", "Accelerator roms", [".rom", ".bin"]);

    public static ConfigurationFileType GraphicsCardRom { get; } =
        new("Select graphics card rom", "Graphics card roms", [".rom", ".bin"]);

    public static ConfigurationFileType Floppy { get; } =
        new("Select floppy disk image", "Floppy disk images", [".adf", ".adz", ".dms", ".ipf", ".zip"]);

    public static ConfigurationFileType DiskImage { get; } =
        new("Select hard disk image", "Hard disk images", [".hdf", ".vhd", ".img"]);

    public static ConfigurationFileType CdRom { get; } =
        new("Select cd-rom image", "Cd-rom images", [".iso", ".cue", ".ccd", ".mds", ".nrg", ".chd"]);
}
