using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Installation;

namespace HstWbInstaller.Core.Tests.Installation;

public sealed class InstallScriptLoaderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void UserScriptReplacesScriptWithSameId()
    {
        Write("app", "one", """{ "id": "one", "title": "One", "dataSet": "data" }""");
        Write("app", "two", """{ "id": "two", "title": "Two", "dataSet": "data" }""");
        Write("user", "changed", """{ "id": "ONE", "title": "Changed", "dataSet": "data" }""");
        _directory.Write("", "app", "shared", "startup.js");

        var (scripts, errors) = Load();

        Assert.Empty(errors);
        Assert.Equal(["Changed", "Two"], scripts.Select(script => script.Title));
        Assert.Equal(_directory.GetPath("user", "changed"), scripts[0].Directory);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{ "id": "", "title": "One", "dataSet": "data" }""")]
    [InlineData("""{ "id": "one", "title": "One" }""")]
    [InlineData("""{ "id": "one", "title": "One", "dataSet": "data", "options": [null] }""")]
    [InlineData("""{ "id": "one", "title": "One", "dataSet": "data", "options": [{ "id": "a", "title": "A", "choices": [] }] }""")]
    public void InvalidScriptIsAnError(string json)
    {
        Write("app", "bad", json);
        Write("app", "good", """{ "id": "good", "title": "Good", "dataSet": "data" }""");

        var (scripts, errors) = Load();

        Assert.Equal("Good", Assert.Single(scripts).Title);
        Assert.Contains("install.json", Assert.Single(errors));
    }

    [Fact]
    public void InfoWithoutScriptIsAnError()
    {
        _directory.Write("""{ "id": "one", "title": "One", "dataSet": "data" }""", "app", "one", "install.json");

        Assert.Contains("install.js", Assert.Single(Load().Errors));
    }

    [Fact]
    public void ScriptsOfTheApplicationAreValid()
    {
        var (scripts, errors) = InstallScriptLoader.Load([AppPaths.InstallScriptsDirectory]);
        var dataSets = DataSetLoader.Load([AppPaths.DataSetsDirectory]).DataSets;

        Assert.Empty(errors);
        Assert.NotEmpty(scripts);
        Assert.All(scripts, script => Assert.Contains(dataSets, dataSet => dataSet.Id == script.DataSet));
    }

    private InstallScriptLoadResult Load() => InstallScriptLoader.Load([
        _directory.GetPath("app"), _directory.GetPath("user"), _directory.GetPath("missing")
    ]);

    private void Write(string directory, string name, string json)
    {
        _directory.Write(json, directory, name, "install.json");
        _directory.Write("", directory, name, "install.js");
    }
}
