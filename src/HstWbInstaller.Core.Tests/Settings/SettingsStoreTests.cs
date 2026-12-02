using HstWbInstaller.Core.Settings;

namespace HstWbInstaller.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void LoadReturnsDefaultsWhenFileDoesNotExist()
    {
        Assert.Empty(new SettingsStore(_directory.GetPath("settings.json")).Load().DataDirectories);
    }

    [Fact]
    public void SaveCreatesDirectoryAndLoadReadsTheSameSettings()
    {
        var path = _directory.GetPath("new", "settings.json");

        new SettingsStore(path).Save(new AppSettings { DataDirectories = ["a", "b"] });

        Assert.Equal(["a", "b"], new SettingsStore(path).Load().DataDirectories);
        Assert.Single(Directory.GetFiles(_directory.GetPath("new")));
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("""{ "dataDirectories": null }""")]
    public void BrokenFileIsReportedAndKeptWhenSaving(string text)
    {
        var path = _directory.Write(text, "settings.json");
        var store = new SettingsStore(path);

        Assert.Contains(path, Assert.Throws<IOException>(store.Load).Message);
        Assert.Equal(text, File.ReadAllText(path));

        store.Save(new AppSettings { DataDirectories = ["a"] });

        Assert.Equal(text, File.ReadAllText(path + ".bak"));
        Assert.Equal(["a"], store.Load().DataDirectories);
    }
}
