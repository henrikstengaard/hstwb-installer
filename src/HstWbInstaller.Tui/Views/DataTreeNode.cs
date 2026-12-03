using HstWbInstaller.Core.DataSets;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

public enum DataTreeStatus
{
    None,
    Valid,
    Warning,
    Error
}

/// <summary>
/// Node in the tree of data sets. The key identifies the node, when the tree is built again after a scan.
/// </summary>
public class DataTreeNode : TreeNode
{
    private DataTreeNode(string key, string text, DataTreeStatus status, IEnumerable<DataTreeNode> children)
    {
        Text = text;
        Key = key;
        Status = status;
        Children = children.Cast<ITreeNode>().ToList();
    }

    public string Key { get; }
    public DataTreeStatus Status { get; }

    public static DataTreeNode CreateErrors(IReadOnlyList<string> errors) =>
        new("errors", $"Errors ({errors.Count})", DataTreeStatus.Error,
            errors.Select((error, i) => CreateText($"errors/{i}", error)));

    public static DataTreeNode CreateGroup(DataSetType type, IEnumerable<DataTreeNode> dataSets) =>
        new($"group/{type}", type == DataSetType.AmigaOs ? "Amiga OS" : "Roms", DataTreeStatus.None, dataSets);

    /// <summary>
    /// Create a node for a data set, which isn't matched with scanned files yet.
    /// </summary>
    public static DataTreeNode Create(DataSet dataSet) =>
        Create(dataSet, DataTreeStatus.None, "The directories are not scanned yet.",
            dataSet.Files.Select((file, i) => CreateFile(dataSet, i, file, null)));

    public static DataTreeNode Create(DataSetMatch match)
    {
        var status = match.Status switch
        {
            DataSetStatus.Valid => DataTreeStatus.Valid,
            DataSetStatus.ValidWithWarning => DataTreeStatus.Warning,
            _ => DataTreeStatus.Error
        };
        return Create(match.DataSet, status, GetReason(match),
            match.Files.Select((file, i) => CreateFile(match.DataSet, i, file.File, file)));
    }

    private static DataTreeNode Create(DataSet dataSet, DataTreeStatus status, string reason,
        IEnumerable<DataTreeNode> files)
    {
        var key = $"set/{dataSet.Id}";
        var texts = new List<DataTreeNode> { CreateText($"{key}/reason", reason) };
        if (!string.IsNullOrWhiteSpace(dataSet.Description))
        {
            texts.Insert(0, CreateText($"{key}/description", dataSet.Description));
        }

        return new DataTreeNode(key, $"{GetSymbol(status)} {dataSet.Title}", status, [.. texts, .. files]);
    }

    private static DataTreeNode CreateFile(DataSet dataSet, int index, DataSetFile file, DataSetFileMatch? match)
    {
        var key = $"set/{dataSet.Id}/{index}";
        var status = match?.MatchType switch
        {
            FileMatchType.Checksum => DataTreeStatus.Valid,
            FileMatchType.Filename => DataTreeStatus.Warning,
            FileMatchType.Missing when file.Required => DataTreeStatus.Error,
            _ => DataTreeStatus.None
        };

        var children = new List<DataTreeNode> { CreateText($"{key}/result", GetResultText(file, match)) };
        if (match?.ScannedFile is { } scannedFile)
        {
            children.Add(CreateText($"{key}/path", $"Found at: {scannedFile.DisplayPath}"));
        }

        children.AddRange(file.Filenames.Select((name, i) => CreateText($"{key}/filename/{i}", $"Filename: {name}")));
        children.AddRange(file.Md5Checksums.Select((md5, i) => CreateText($"{key}/md5/{i}", $"MD5: {md5}")));

        var optionalText = file.Required ? string.Empty : " (optional)";
        return new DataTreeNode(key, $"{GetSymbol(status)} {file.DisplayName}{optionalText}", status, children);
    }

    private static DataTreeNode CreateText(string key, string text) => new(key, text, DataTreeStatus.None, []);

    private static string GetSymbol(DataTreeStatus status) => status switch
    {
        DataTreeStatus.Valid => "✓",
        DataTreeStatus.Warning => "!",
        DataTreeStatus.Error => "✗",
        _ => "-"
    };

    private static string GetReason(DataSetMatch match)
    {
        if (match.Files.All(file => file.MatchType == FileMatchType.Missing))
        {
            return "Not valid: None of the files are found.";
        }

        return match.Status switch
        {
            DataSetStatus.Valid => "Valid: All files that are found match.",
            DataSetStatus.ValidWithWarning => "Valid, but only found by filename: " +
                                              match.Files.Count(file => file.MatchType == FileMatchType.Filename),
            _ => "Not valid: Required files missing: " + match.Files.Count(file =>
                file.File.Required && file.MatchType == FileMatchType.Missing)
        };
    }

    private static string GetResultText(DataSetFile file, DataSetFileMatch? match) => match switch
    {
        null => "Not scanned yet.",
        { MatchType: FileMatchType.Missing } => file.Required ? "Missing." : "Not found, but not required.",
        { MatchType: FileMatchType.Checksum } => file.Md5Checksums.Count == 0
            ? "Found by filename. No MD5 to compare with."
            : "Found, and the MD5 matches.",
        _ => match.ScannedFile?.ChecksumState switch
        {
            ChecksumState.RomKeyMissing => "Encrypted rom without rom.key in its directory.",
            ChecksumState.TooLarge => "Found by filename, but too large to check.",
            ChecksumState.Unreadable => "Found by filename, but can't be read.",
            _ => $"MD5 doesn't match: {match.ScannedFile?.Md5Checksum}"
        }
    };
}
