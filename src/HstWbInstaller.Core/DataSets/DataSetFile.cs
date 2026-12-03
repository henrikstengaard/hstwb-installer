using System.Text.Json.Serialization;

namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// File in a data set.
/// </summary>
public record DataSetFile
{
    /// <summary>
    /// Identifies the file when installing. Unique in the data set, but the same file can be in several data sets.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Name shown to the user. Optional, see <see cref="DisplayName"/>.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Version of a rom, for example 3.1. Null, if it isn't known and for other files.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Amiga models a Kickstart rom is for, for example A1200. Empty for other files.
    /// </summary>
    public IReadOnlyList<string> Models { get; init; } = [];

    /// <summary>
    /// Accelerators or graphics cards a rom is for, with the same names as in configurations, for example picasso4.
    /// Empty for other files.
    /// </summary>
    public IReadOnlyList<string> Boards { get; init; } = [];

    /// <summary>
    /// Filenames the file is known by. Has at least one.
    /// </summary>
    public required IReadOnlyList<string> Filenames { get; init; }

    /// <summary>
    /// MD5 checksums in hex of the known versions of the file. Can be empty.
    /// For encrypted Kickstart roms it's the checksum of the decrypted rom.
    /// </summary>
    [JsonPropertyName("md5")]
    public IReadOnlyList<string> Md5Checksums { get; init; } = [];

    public required bool Required { get; init; }

    /// <summary>
    /// The name, or the first filename if the file has no name.
    /// </summary>
    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Filenames[0] : Name;
}
