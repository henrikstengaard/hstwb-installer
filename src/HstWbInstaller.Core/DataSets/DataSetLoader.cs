using System.Text.Json;
using System.Text.Json.Serialization;

namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Data sets, and why some could not be loaded.
/// </summary>
public record DataSetLoadResult(IReadOnlyList<DataSet> DataSets, IReadOnlyList<string> Errors);

/// <summary>
/// Loads data sets from json files.
/// </summary>
public static class DataSetLoader
{
    private const int Md5HexLength = 32;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    /// <summary>
    /// Load the data sets in the directories. A data set replaces one with the same id from an earlier directory.
    /// Directories that don't exist are skipped.
    /// </summary>
    public static DataSetLoadResult Load(IEnumerable<string> directories)
    {
        var dataSets = new Dictionary<string, DataSet>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        foreach (var directory in directories.Where(Directory.Exists))
        {
            var directoryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var path in GetJsonFiles(directory, errors))
            {
                try
                {
                    var dataSet = Read(path);
                    if (!directoryIds.Add(dataSet.Id))
                    {
                        throw new InvalidDataException($"Another data set in the directory has the id '{dataSet.Id}'.");
                    }

                    dataSets[dataSet.Id] = dataSet;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                              or InvalidDataException)
                {
                    errors.Add($"Failed to load data set '{path}': {e.Message}");
                }
            }
        }

        return new DataSetLoadResult(dataSets.Values.ToList(), errors);
    }

    private static string[] GetJsonFiles(string directory, List<string> errors)
    {
        try
        {
            var files = Directory.GetFiles(directory, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Failed to read directory '{directory}': {e.Message}");
            return [];
        }
    }

    private static DataSet Read(string path)
    {
        var dataSet = JsonSerializer.Deserialize<DataSet>(File.ReadAllText(path), JsonOptions)
                      ?? throw new InvalidDataException("The file has no data set.");

        Check(!string.IsNullOrWhiteSpace(dataSet.Id), "The id is empty.");
        Check(!string.IsNullOrWhiteSpace(dataSet.Title), "The title is empty.");
        Check(dataSet.Files.Count > 0, "The data set has no files.");

        var fileIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < dataSet.Files.Count; i++)
        {
            // json null in a list is not stopped by the nullable annotations
            var file = dataSet.Files[i];
            Check(file is not null, $"File {i + 1} is empty.");
            Check(!string.IsNullOrWhiteSpace(file!.Id), $"The id of file {i + 1} is empty.");
            Check(fileIds.Add(file.Id), $"File {i + 1} has the same id as another file: '{file.Id}'.");
            Check(file.Filenames.Count > 0 && !file.Filenames.Any(string.IsNullOrWhiteSpace),
                $"File {i + 1} has no filenames or an empty filename.");
            Check(!file.Models.Any(string.IsNullOrWhiteSpace), $"File {i + 1} has an empty model.");
            Check(!file.Boards.Any(string.IsNullOrWhiteSpace), $"File {i + 1} has an empty board.");
            Check(file.Md5Checksums.All(IsMd5), $"File {i + 1} has an MD5 checksum that isn't 32 hex characters.");
        }

        return dataSet;
    }

    private static bool IsMd5(string? value) =>
        value is { Length: Md5HexLength } && value.All(char.IsAsciiHexDigit);

    private static void Check(bool isValid, string message)
    {
        if (!isValid)
        {
            throw new InvalidDataException(message);
        }
    }
}
