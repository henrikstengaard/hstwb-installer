using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Gui.Controls;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// File in the details of a data set.
/// </summary>
/// <param name="file">File in the data set.</param>
/// <param name="match">How the file matches the scanned files. Null, if the directories aren't scanned yet.</param>
public class DataSetFileViewModel(DataSetFile file, DataSetFileMatch? match)
{
    public string Name { get; } = file.DisplayName;
    public string RequiredText { get; } = file.Required ? "Required" : "Optional";
    public string Filenames { get; } = string.Join(", ", file.Filenames);

    public string Md5Checksums { get; } =
        file.Md5Checksums.Count == 0 ? "None" : string.Join(Environment.NewLine, file.Md5Checksums);

    public Status Status { get; } = match?.MatchType switch
    {
        FileMatchType.Checksum => Status.Valid,
        FileMatchType.Filename => Status.Warning,
        FileMatchType.Missing when file.Required => Status.Error,
        _ => Status.None
    };

    public string ResultText { get; } = GetResultText(file, match);
    public string? FoundPath { get; } = match?.ScannedFile?.DisplayPath;

    private static string GetResultText(DataSetFile file, DataSetFileMatch? match) => match switch
    {
        null => "Not scanned yet.",
        { MatchType: FileMatchType.Missing } => file.Required ? "Missing." : "Not found, but not required.",
        { MatchType: FileMatchType.Checksum } => file.Md5Checksums.Count == 0
            ? "Found by filename. The set has no MD5 checksum to compare with."
            : "Found, and the MD5 checksum matches.",
        _ => match.ScannedFile?.ChecksumState switch
        {
            ChecksumState.RomKeyMissing =>
                "Found by filename, but the rom is encrypted and there is no rom.key in the same directory to check it with.",
            ChecksumState.TooLarge => "Found by filename, but the file is too large to be checked.",
            ChecksumState.Unreadable => "Found by filename, but the file can't be read.",
            _ => $"Found by filename, but the MD5 checksum {match.ScannedFile?.Md5Checksum} doesn't match."
        }
    };
}
