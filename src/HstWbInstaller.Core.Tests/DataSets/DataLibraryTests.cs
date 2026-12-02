using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.Tests.DataSets;

public sealed class DataLibraryTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void DirectoriesAreSavedOnceAndRemoved()
    {
        var first = _directory.GetPath("first");
        var second = _directory.GetPath("second");

        CreateLibrary().AddDirectories([first, second, first + Path.DirectorySeparatorChar]);
        Assert.Equal([first, second], CreateLibrary().Directories);

        CreateLibrary().RemoveDirectory(first);
        Assert.Equal([second], CreateLibrary().Directories);
    }

    [Fact]
    public void BrokenSettingsAreReported()
    {
        _directory.Write("{ broken", "settings.json");

        var library = CreateLibrary();

        Assert.NotNull(library.SettingsError);
        Assert.Empty(library.Directories);
    }

    [Fact]
    public async Task ScanMatchesDataSetsAndCollectsErrors()
    {
        byte[] content = [1, 2, 3];
        _directory.Write(content, "data", "a.adf");
        _directory.Write("{ broken", "data-sets", "broken.json");
        _directory.Write($$"""
                           {
                             "id": "a", "title": "A", "type": "amigaos",
                             "files": [{
                               "id": "x", "filenames": ["x.adf"], "md5": ["{{TemporaryDirectory.GetMd5(content)}}"], "required": true
                             }]
                           }
                           """, "data-sets", "a.json");
        var library = CreateLibrary();
        library.AddDirectories([_directory.GetPath("data"), _directory.GetPath("missing")]);

        var result = await library.ScanAsync();

        Assert.Equal(DataSetStatus.Valid, Assert.Single(result.Matches).Status);
        Assert.Equal(2, result.Errors.Count);
    }

    private DataLibrary CreateLibrary() =>
        new(new SettingsStore(_directory.GetPath("settings.json")), [_directory.GetPath("data-sets")]);
}
