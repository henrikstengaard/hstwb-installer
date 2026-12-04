using System.Text.Json.Serialization;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// Script that installs Amiga OS. Read from an install.json file, which is next to the script.
/// </summary>
public record InstallScript
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Id of the data set with the files to install.
    /// </summary>
    public required string DataSet { get; init; }

    public IReadOnlyList<InstallOption> Options { get; init; } = [];

    /// <summary>
    /// Directory with the script and its files.
    /// </summary>
    [JsonIgnore]
    public string Directory { get; init; } = string.Empty;
}

/// <summary>
/// Choice for the user to make before installing. The first choice is the default.
/// </summary>
public record InstallOption
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required IReadOnlyList<InstallOptionChoice> Choices { get; init; }
}

public record InstallOptionChoice
{
    public required string Id { get; init; }
    public required string Title { get; init; }
}
