using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Tests.DataSets;

public class DataSetMatcherTests
{
    private const string Md5A = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string Md5B = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Md5Other = "cccccccccccccccccccccccccccccccc";

    private static readonly DataSetFile RequiredA = CreateFile("a.adf", true, Md5A);
    private static readonly DataSetFile RequiredB = CreateFile("b.adf", true, Md5B);
    private static readonly DataSetFile OptionalB = CreateFile("b.adf", false, Md5B);

    [Fact]
    public void AllChecksumsMatchIsValid()
    {
        var match = Match([RequiredA, RequiredB], ("renamed.adf", Md5A.ToUpperInvariant()), ("b.adf", Md5B));

        Assert.Equal(DataSetStatus.Valid, match.Status);
        Assert.Equal("renamed.adf", Path.GetFileName(match.Files[0].ScannedFile?.Path));
    }

    [Fact]
    public void AnyOfSeveralChecksumsAndFilenamesMatches()
    {
        var file = new DataSetFile
        {
            Id = "a", Filenames = ["a.adf", "b.adf"], Md5Checksums = [Md5A, Md5B], Required = true
        };

        Assert.Equal(FileMatchType.Checksum, Match([file], ("x.adf", Md5B)).Files[0].MatchType);
        Assert.Equal(FileMatchType.Filename, Match([file], ("b.adf", Md5Other)).Files[0].MatchType);
    }

    [Fact]
    public void AllFilenamesMatchIsValidWithWarning()
    {
        Assert.Equal(DataSetStatus.ValidWithWarning,
            Match([RequiredA, RequiredB], ("A.ADF", Md5Other), ("b.adf", null)).Status);
    }

    [Fact]
    public void MixOfChecksumsAndFilenamesIsValidWithWarning()
    {
        var match = Match([RequiredA, RequiredB], ("renamed.adf", Md5A), ("b.adf", Md5Other));

        Assert.Equal(DataSetStatus.ValidWithWarning, match.Status);
        Assert.Equal([FileMatchType.Checksum, FileMatchType.Filename], match.Files.Select(file => file.MatchType));
    }

    [Fact]
    public void MissingRequiredFileIsInvalid()
    {
        var match = Match([RequiredA, RequiredB], ("a.adf", Md5A), ("other.adf", Md5Other));

        Assert.Equal(DataSetStatus.Invalid, match.Status);
        Assert.Equal(FileMatchType.Missing, match.Files[1].MatchType);
        Assert.Null(match.Files[1].ScannedFile);
    }

    [Fact]
    public void MissingOptionalFileIsIgnored()
    {
        Assert.Equal(DataSetStatus.Valid, Match([RequiredA, OptionalB], ("a.adf", Md5A)).Status);
    }

    [Fact]
    public void OptionalFileOnlyMatchingFilenameGivesWarning()
    {
        Assert.Equal(DataSetStatus.ValidWithWarning,
            Match([RequiredA, OptionalB], ("a.adf", Md5A), ("b.adf", Md5Other)).Status);
    }

    [Fact]
    public void SetWithoutRequiredFilesNeedsOneFile()
    {
        var optionalA = RequiredA with { Required = false };

        Assert.Equal(DataSetStatus.Invalid, Match([optionalA, OptionalB]).Status);
        Assert.Equal(DataSetStatus.Valid, Match([optionalA, OptionalB], ("b.adf", Md5B)).Status);
    }

    [Fact]
    public void FilenameIsEnoughWhenFileHasNoChecksums()
    {
        Assert.Equal(DataSetStatus.Valid, Match([CreateFile("a.adf", true)], ("a.adf", Md5Other)).Status);
    }

    [Fact]
    public void FileWithMatchingFilenameIsPreferred()
    {
        var match = Match([RequiredA], ("copy.adf", Md5A), ("a.adf", Md5A));

        Assert.Equal("a.adf", Path.GetFileName(match.Files[0].ScannedFile?.Path));
    }

    [Theory]
    [InlineData(Md5A)]
    [InlineData(Md5B)]
    public void EncryptedRomMatchesChecksumOfDecryptedRomAndFile(string md5)
    {
        var dataSet = new DataSet
        {
            Id = "test", Title = "Test", Type = DataSetType.Rom, Files = [CreateFile("kick.rom", true, md5)]
        };

        var match = DataSetMatcher.Match([dataSet],
            [new ScannedFile("renamed.rom", Md5A, EncryptedMd5Checksum: Md5B)]).Single();

        Assert.Equal(DataSetStatus.Valid, match.Status);
        Assert.Equal(FileMatchType.Checksum, match.Files[0].MatchType);
    }

    private static DataSetFile CreateFile(string filename, bool required, params string[] md5Checksums) =>
        new() { Id = filename, Filenames = [filename], Md5Checksums = md5Checksums, Required = required };

    private static DataSetMatch Match(IReadOnlyList<DataSetFile> files, params (string Name, string? Md5)[] scanned)
    {
        var dataSet = new DataSet { Id = "test", Title = "Test", Type = DataSetType.AmigaOs, Files = files };
        return DataSetMatcher.Match([dataSet],
            scanned.Select(file => new ScannedFile(Path.Combine("data", file.Name), file.Md5)).ToList()).Single();
    }
}
