namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Set of Amiga OS or Kickstart rom files to scan for. Read from a json file.
/// </summary>
public record DataSet
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required DataSetType Type { get; init; }
    public string Description { get; init; } = string.Empty;
    public required IReadOnlyList<DataSetFile> Files { get; init; }
}
