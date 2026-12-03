using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Tests.Configurations;

public sealed class ConfigurationEditorTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly ConfigurationEditor _editor;

    public ConfigurationEditorTests()
    {
        _editor = new ConfigurationEditor(new ConfigurationStore(_directory.Path));
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void NothingIsOpenToBeginWith()
    {
        Assert.Null(_editor.Configuration);
        Assert.False(_editor.IsModified);
        Assert.False(_editor.CanSave);
    }

    [Fact]
    public void NewConfigurationCanBeSavedButHasNoChangesToLose()
    {
        _editor.New();

        Assert.False(_editor.IsModified);
        Assert.True(_editor.CanSave);
        Assert.Empty(_editor.GetSavedNames());

        _editor.Save();

        Assert.False(_editor.CanSave);
        Assert.Equal([_editor.Name], _editor.GetSavedNames());

        // the name is used now
        _editor.New();
        Assert.Equal("New configuration 2", _editor.Name);
    }

    [Fact]
    public void IsModifiedFollowsChanges()
    {
        _editor.New();
        _editor.Save();

        _editor.Update(configuration => configuration with { Description = "Changed" });
        Assert.True(_editor.IsModified);
        _editor.Update(configuration => configuration with { Description = "" });
        Assert.False(_editor.IsModified);

        _editor.Name = "Renamed";
        Assert.True(_editor.IsModified);
        _editor.Save();

        Assert.False(_editor.IsModified);
        Assert.Equal("Renamed", _editor.SavedName);
        Assert.Equal(["Renamed"], _editor.GetSavedNames());
    }

    [Fact]
    public void ChangesAreKeptWhenSavingFails()
    {
        _editor.New();
        _editor.Name = "a/b";
        _editor.Update(configuration => configuration with { Description = "Changed" });

        Assert.Throws<IOException>(_editor.Save);

        Assert.True(_editor.IsModified);
        Assert.Null(_editor.SavedName);
        Assert.Equal("Changed", _editor.Configuration!.Description);
    }

    [Fact]
    public void CurrentConfigurationIsKeptWhenOpeningFails()
    {
        _directory.Write("broken", "Broken.json");
        _editor.New();
        _editor.Name = "Current";

        Assert.Throws<IOException>(() => _editor.Open("Broken"));

        Assert.Equal("Current", _editor.Name);
        Assert.NotNull(_editor.Configuration);
    }

    [Fact]
    public void CorrectedConfigurationIsModified()
    {
        _directory.Write(
            """{ "model": "a500", "cpu": { "model": "68000", "jit": true }, "memory": { "chip": 512 } }""", "A.json");

        _editor.Open("A");

        Assert.False(_editor.Configuration!.Cpu.Jit);
        Assert.True(_editor.IsModified);
    }

    [Fact]
    public void DuplicateCopiesTheSavedConfiguration()
    {
        _editor.New();
        _editor.Name = "A";
        _editor.Update(configuration => configuration with { Description = "Saved" });
        _editor.Save();
        _editor.Update(configuration => configuration with { Description = "Changed" });

        _editor.Duplicate();

        Assert.Equal("A copy", _editor.Name);
        Assert.Equal("Saved", _editor.Configuration!.Description);
        _editor.Save();
        Assert.Equal(["A", "A copy"], _editor.GetSavedNames());
    }

    [Fact]
    public void DeleteClosesTheConfiguration()
    {
        _editor.New();
        _editor.Save();

        _editor.Delete();

        Assert.Null(_editor.Configuration);
        Assert.False(_editor.IsModified);
        Assert.Empty(_editor.GetSavedNames());
    }

    [Fact]
    public void CdRomsAreChangedByIndex()
    {
        _editor.New();

        _editor.AddCdRom(null);
        _editor.AddCdRom("b.iso");
        _editor.SetCdRomPath(0, "a.iso");
        Assert.Equal(["a.iso", "b.iso"], _editor.Configuration!.CdRoms.Select(drive => drive.Path));

        _editor.RemoveCdRom(0);
        Assert.Equal("b.iso", Assert.Single(_editor.Configuration.CdRoms).Path);
    }

    [Fact]
    public void FloppiesAndDisksAreChangedByIndex()
    {
        _editor.New();
        _editor.SetFloppyPath(0, "a.adf");
        _editor.SetFloppyPath(1, "b.adf");
        _editor.AddDisk(new Disk { Type = DiskType.Image, Path = "a.hdf" });
        _editor.AddDisk(new Disk { Type = DiskType.Image, Path = "b.hdf" });
        _editor.ChangeDisk(1, disk => disk with { ReadOnly = true });
        _editor.RemoveDisk(0);

        Assert.Equal("a.adf", _editor.Configuration!.Floppies[0].Path);

        // there is no drive to put it in
        Assert.Null(_editor.Configuration.Floppies[1].Path);
        Assert.Equal([new Disk { Type = DiskType.Image, Path = "b.hdf", ReadOnly = true }],
            _editor.Configuration.Disks);
    }
}
