namespace HstWbInstaller.Core.DataSets;

/// <summary>
/// Matches data sets with scanned files.
/// </summary>
public static class DataSetMatcher
{
    public static IReadOnlyList<DataSetMatch> Match(IEnumerable<DataSet> dataSets,
        IReadOnlyCollection<ScannedFile> scannedFiles)
    {
        // an encrypted rom matches both data sets with original roms and with roms from Cloanto Amiga Forever
        var filesByChecksum = scannedFiles
            .SelectMany(file => new[] { file.Md5Checksum, file.EncryptedMd5Checksum }
                .OfType<string>()
                .Select(checksum => (Checksum: checksum, File: file)))
            .ToLookup(item => item.Checksum, item => item.File, StringComparer.OrdinalIgnoreCase);
        var filesByFilename = scannedFiles
            .ToLookup(file => Path.GetFileName(file.Path), StringComparer.OrdinalIgnoreCase);

        return dataSets
            .Select(dataSet =>
            {
                var files = dataSet.Files.Select(file => MatchFile(file, filesByChecksum, filesByFilename)).ToList();
                return new DataSetMatch(dataSet, GetStatus(files), files);
            })
            .ToList();
    }

    private static DataSetFileMatch MatchFile(DataSetFile file, ILookup<string, ScannedFile> filesByChecksum,
        ILookup<string, ScannedFile> filesByFilename)
    {
        var checksumMatches = file.Md5Checksums.SelectMany(checksum => filesByChecksum[checksum]).ToList();
        if (checksumMatches.Count > 0)
        {
            // the same file can be found more than once, so prefer one outside iso files and with a matching filename
            var scannedFile = checksumMatches
                .OrderBy(match => match.ImagePath is not null)
                .ThenByDescending(match =>
                    file.Filenames.Contains(Path.GetFileName(match.Path), StringComparer.OrdinalIgnoreCase))
                .First();
            return new DataSetFileMatch(file, FileMatchType.Checksum, scannedFile);
        }

        var filenameMatch = file.Filenames
            .SelectMany(filename => filesByFilename[filename])
            .OrderBy(match => match.ImagePath is not null)
            .FirstOrDefault();
        if (filenameMatch is null)
        {
            return new DataSetFileMatch(file, FileMatchType.Missing, null);
        }

        // the filename is all there is to check, when the data set has no checksums for the file
        var matchType = file.Md5Checksums.Count == 0 ? FileMatchType.Checksum : FileMatchType.Filename;
        return new DataSetFileMatch(file, matchType, filenameMatch);
    }

    private static DataSetStatus GetStatus(List<DataSetFileMatch> files)
    {
        // missing files that aren't required are ignored, but a set without any files found is not valid
        if (files.Any(file => file.File.Required && file.MatchType == FileMatchType.Missing) ||
            files.All(file => file.MatchType == FileMatchType.Missing))
        {
            return DataSetStatus.Invalid;
        }

        return files.Any(file => file.MatchType == FileMatchType.Filename)
            ? DataSetStatus.ValidWithWarning
            : DataSetStatus.Valid;
    }
}
