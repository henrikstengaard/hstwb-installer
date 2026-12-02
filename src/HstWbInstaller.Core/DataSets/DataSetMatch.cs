namespace HstWbInstaller.Core.DataSets;

public enum FileMatchType
{
    Missing,

    /// <summary>
    /// A file with a matching filename is found, but its MD5 checksum doesn't match or isn't known.
    /// </summary>
    Filename,

    /// <summary>
    /// A file with a matching MD5 checksum is found,
    /// or one with a matching filename if the data set has no checksums for the file.
    /// </summary>
    Checksum
}

public enum DataSetStatus
{
    /// <summary>
    /// A required file is missing, or none of the files are found.
    /// </summary>
    Invalid,

    /// <summary>
    /// Valid, but one or more files only match by filename.
    /// </summary>
    ValidWithWarning,

    Valid
}

/// <summary>
/// File in a data set and the scanned file that matches it best.
/// </summary>
public record DataSetFileMatch(DataSetFile File, FileMatchType MatchType, ScannedFile? ScannedFile);

/// <summary>
/// Data set and how its files match the scanned files.
/// </summary>
public record DataSetMatch(DataSet DataSet, DataSetStatus Status, IReadOnlyList<DataSetFileMatch> Files);
