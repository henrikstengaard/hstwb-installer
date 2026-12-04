using System.Text.Json;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// Install scripts, and why some could not be loaded.
/// </summary>
public record InstallScriptLoadResult(IReadOnlyList<InstallScript> Scripts, IReadOnlyList<string> Errors);

/// <summary>
/// Loads install scripts. Each one has its own directory.
/// </summary>
public static class InstallScriptLoader
{
    public const string InfoFilename = "install.json";
    public const string ScriptFilename = "install.js";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true
    };

    /// <summary>
    /// Load the scripts in the directories. A script replaces one with the same id from an earlier directory.
    /// Directories that don't exist are skipped, and so are the ones without a script.
    /// </summary>
    public static InstallScriptLoadResult Load(IEnumerable<string> directories)
    {
        var scripts = new Dictionary<string, InstallScript>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        foreach (var directory in directories.Where(Directory.Exists))
        {
            var directoryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var path in GetInfoFiles(directory, errors))
            {
                try
                {
                    var script = Read(path);
                    Check(directoryIds.Add(script.Id), $"Another script in the directory has the id '{script.Id}'.");
                    scripts[script.Id] = script;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                              or InvalidDataException)
                {
                    errors.Add($"Failed to load install script '{path}': {e.Message}");
                }
            }
        }

        return new InstallScriptLoadResult(
            scripts.Values.OrderBy(script => script.Title, StringComparer.CurrentCultureIgnoreCase).ToList(), errors);
    }

    private static List<string> GetInfoFiles(string directory, List<string> errors)
    {
        try
        {
            return Directory.GetDirectories(directory)
                .Order(StringComparer.Ordinal)
                .Select(scriptDirectory => Path.Combine(scriptDirectory, InfoFilename))
                .Where(File.Exists)
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Failed to read directory '{directory}': {e.Message}");
            return [];
        }
    }

    private static InstallScript Read(string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var script = JsonSerializer.Deserialize<InstallScript>(File.ReadAllText(path), JsonOptions)
                     ?? throw new InvalidDataException("The file has no script.");

        Check(!string.IsNullOrWhiteSpace(script.Id), "The id is empty.");
        Check(!string.IsNullOrWhiteSpace(script.Title), "The title is empty.");
        Check(!string.IsNullOrWhiteSpace(script.DataSet), "The data set is empty.");
        Check(File.Exists(Path.Combine(directory, ScriptFilename)), $"The directory has no {ScriptFilename}.");

        var optionIds = new HashSet<string>();
        foreach (var option in script.Options)
        {
            // json null in a list is not stopped by the nullable annotations
            Check(option is not null && !string.IsNullOrWhiteSpace(option.Id), "An option has no id.");
            Check(optionIds.Add(option!.Id), $"Two options have the id '{option.Id}'.");
            Check(option.Choices.Count > 0, $"The option '{option.Id}' has no choices.");
            Check(option.Choices.All(choice => choice is not null && !string.IsNullOrWhiteSpace(choice.Id)),
                $"The option '{option.Id}' has a choice without an id.");
            Check(option.Choices.DistinctBy(choice => choice.Id).Count() == option.Choices.Count,
                $"The option '{option.Id}' has two choices with the same id.");
        }

        return script with { Directory = directory };
    }

    private static void Check(bool isValid, string message)
    {
        if (!isValid)
        {
            throw new InvalidDataException(message);
        }
    }
}
