using System.Text.Json.Serialization;

namespace HstWbInstaller.Core.Configurations;

// The json names are used in the configuration files. Don't change them.

public enum AmigaModel
{
    [JsonStringEnumMemberName("a500")] A500,
    [JsonStringEnumMemberName("a500plus")] A500Plus,
    [JsonStringEnumMemberName("a600")] A600,
    [JsonStringEnumMemberName("a1000")] A1000,
    [JsonStringEnumMemberName("a1200")] A1200,
    [JsonStringEnumMemberName("a2000")] A2000,
    [JsonStringEnumMemberName("a3000")] A3000,
    [JsonStringEnumMemberName("a4000")] A4000
}

/// <summary>
/// Ordered from the oldest to the newest, which <see cref="ConfigurationRules"/> depends on.
/// </summary>
public enum CpuModel
{
    [JsonStringEnumMemberName("68000")] M68000,
    [JsonStringEnumMemberName("68010")] M68010,
    [JsonStringEnumMemberName("68ec020")] M68EC020,
    [JsonStringEnumMemberName("68020")] M68020,
    [JsonStringEnumMemberName("68030")] M68030,
    [JsonStringEnumMemberName("68040")] M68040,
    [JsonStringEnumMemberName("68060")] M68060
}

public enum FpuModel
{
    [JsonStringEnumMemberName("none")] None,
    [JsonStringEnumMemberName("68881")] M68881,
    [JsonStringEnumMemberName("68882")] M68882,

    /// <summary>
    /// The fpu inside a 68040 or 68060.
    /// </summary>
    [JsonStringEnumMemberName("internal")] Internal
}

public enum CpuSpeed
{
    /// <summary>
    /// About the same speed as a real Amiga.
    /// </summary>
    [JsonStringEnumMemberName("original")] Original,

    /// <summary>
    /// As fast as the computer can.
    /// </summary>
    [JsonStringEnumMemberName("max")] Max
}

public enum AcceleratorBoard
{
    [JsonStringEnumMemberName("none")] None,
    [JsonStringEnumMemberName("blizzard1230iv")] Blizzard1230Iv,
    [JsonStringEnumMemberName("blizzard1260")] Blizzard1260,
    [JsonStringEnumMemberName("blizzard2060")] Blizzard2060,
    [JsonStringEnumMemberName("blizzardppc")] BlizzardPpc,
    [JsonStringEnumMemberName("cyberstormmk3")] CyberStormMk3,
    [JsonStringEnumMemberName("cyberstormppc")] CyberStormPpc
}

public enum GraphicsCardType
{
    [JsonStringEnumMemberName("none")] None,
    [JsonStringEnumMemberName("uaegfxZorro2")] UaeGfxZorro2,
    [JsonStringEnumMemberName("uaegfxZorro3")] UaeGfxZorro3,
    [JsonStringEnumMemberName("picasso2")] Picasso2,
    [JsonStringEnumMemberName("picasso2plus")] Picasso2Plus,
    [JsonStringEnumMemberName("picasso4")] Picasso4
}

public enum FloppyDriveType
{
    /// <summary>
    /// No drive.
    /// </summary>
    [JsonStringEnumMemberName("none")] None,

    /// <summary>
    /// 3.5" double density.
    /// </summary>
    [JsonStringEnumMemberName("dd")] Dd,

    /// <summary>
    /// 3.5" high density.
    /// </summary>
    [JsonStringEnumMemberName("hd")] Hd
}

public enum DiskType
{
    [JsonStringEnumMemberName("image")] Image,
    [JsonStringEnumMemberName("directory")] Directory
}
