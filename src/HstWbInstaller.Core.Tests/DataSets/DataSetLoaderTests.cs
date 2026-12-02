using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Tests.DataSets;

public sealed class DataSetLoaderTests : IDisposable
{
    private const string Md5 = "0123456789abcdef0123456789ABCDEF";

    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void LoadReadsAllProperties()
    {
        _directory.Write($$"""
                           {
                             "id": "test", "title": "Test", "type": "kickstart", "description": "About test",
                             "files": [
                               { "id": "rom", "name": "Rom", "filenames": ["a.rom", "b.rom"], "md5": ["{{Md5}}"], "required": true },
                               { "id": "c", "filenames": ["c.rom"], "required": false }
                             ]
                           }
                           """, "test.json");

        var result = DataSetLoader.Load([_directory.Path]);

        Assert.Empty(result.Errors);
        var dataSet = Assert.Single(result.DataSets);
        Assert.Equal(("test", "Test", DataSetType.Kickstart, "About test"),
            (dataSet.Id, dataSet.Title, dataSet.Type, dataSet.Description));
        Assert.Equal(["rom", "c"], dataSet.Files.Select(file => file.Id));
        Assert.Equal("Rom", dataSet.Files[0].DisplayName);
        Assert.Equal(["a.rom", "b.rom"], dataSet.Files[0].Filenames);
        Assert.Equal([Md5], dataSet.Files[0].Md5Checksums);
        Assert.True(dataSet.Files[0].Required);
        Assert.Equal("c.rom", dataSet.Files[1].DisplayName);
        Assert.Empty(dataSet.Files[1].Md5Checksums);
        Assert.False(dataSet.Files[1].Required);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("null")]
    [InlineData("""{ "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": ["a"], "required": true }] }""")]
    [InlineData("""{ "id": "", "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": ["a"], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "other", "files": [{ "id": "a", "filenames": ["a"], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [null] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": [], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": [null], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": ["a"] }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": ["a"], "md5": ["1"], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "filenames": ["a"], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "id": " ", "filenames": ["a"], "required": true }] }""")]
    [InlineData("""{ "id": "i", "title": "T", "type": "amigaos", "files": [{ "id": "a", "filenames": ["a"], "required": true }, { "id": "A", "filenames": ["b"], "required": true }] }""")]
    public void BrokenFileIsReportedAndOthersAreLoaded(string text)
    {
        var path = _directory.Write(text, "broken.json");
        WriteDataSet("good", "Good", "good.json");

        var result = DataSetLoader.Load([_directory.Path]);

        Assert.Contains(path, Assert.Single(result.Errors));
        Assert.Equal("good", Assert.Single(result.DataSets).Id);
    }

    [Fact]
    public void DataSetReplacesOneWithTheSameIdFromEarlierDirectory()
    {
        WriteDataSet("a", "Shipped A", "shipped", "a.json");
        WriteDataSet("b", "Shipped B", "shipped", "b.json");
        WriteDataSet("A", "User A", "user", "other.json");

        var result = DataSetLoader.Load(
            [_directory.GetPath("shipped"), _directory.GetPath("user"), _directory.GetPath("missing")]);

        Assert.Empty(result.Errors);
        Assert.Equal(["Shipped B", "User A"], result.DataSets.Select(dataSet => dataSet.Title).Order());
    }

    [Fact]
    public void SameIdInOneDirectoryIsReported()
    {
        WriteDataSet("a", "First", "1.json");
        var path = WriteDataSet("a", "Second", "2.json");

        var result = DataSetLoader.Load([_directory.Path]);

        Assert.Contains(path, Assert.Single(result.Errors));
        Assert.Equal("First", Assert.Single(result.DataSets).Title);
    }

    [Fact]
    public void ShippedDataSetsAreValid()
    {
        var result = DataSetLoader.Load([AppPaths.DataSetsDirectory]);

        Assert.Empty(result.Errors);
        Assert.Equal(4, result.DataSets.Count(dataSet => dataSet.Type == DataSetType.AmigaOs));
        Assert.Equal(7, result.DataSets.Count(dataSet => dataSet.Type == DataSetType.Kickstart));
        Assert.All(result.DataSets, dataSet => Assert.NotEmpty(dataSet.Description));
    }

    private string WriteDataSet(string id, string title, params string[] names) =>
        _directory.Write($$"""
                           {
                             "id": "{{id}}", "title": "{{title}}", "type": "amigaos",
                             "files": [{ "id": "a", "filenames": ["a.adf"], "required": true }]
                           }
                           """, names);
}
