using HstWbInstaller.Core.Emulators;

namespace HstWbInstaller.Core.Tests.Emulators;

public sealed class EmulatorTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData("fs-uae")]
    [InlineData("fs-uae.exe")]
    [InlineData("FS-UAE.EXE")]
    public void FsUaeIsKnownByItsFilename(string filename)
    {
        var path = _directory.Write("", filename);

        Assert.Equal(new Emulator(EmulatorType.FsUae, path, "FS-UAE"), Emulator.Create(path));
    }

    [Theory]
    [InlineData("winuae.exe")]
    [InlineData("WinUAE64.exe")]
    public void WinUaeOnlyWorksOnWindows(string filename)
    {
        var path = _directory.Write("", "Amiga Forever", filename);

        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(new Emulator(EmulatorType.WinUae, path, "WinUAE (Amiga Forever)"), Emulator.Create(path));
        }
        else
        {
            Assert.Contains("Windows", Assert.Throws<IOException>(() => Emulator.Create(path)).Message);
        }
    }

    [Fact]
    public void FsUaeIsFoundInAppDirectory()
    {
        var path = _directory.Write("", "FS-UAE.app", "Contents", "MacOS", "fs-uae");

        Assert.Equal(path, Emulator.Create(_directory.GetPath("FS-UAE.app")).Path);
    }

    [Fact]
    public void OtherAndMissingFilesAreNotEmulators()
    {
        Assert.Throws<IOException>(() => Emulator.Create(_directory.GetPath("fs-uae")));
        Assert.Throws<IOException>(() => Emulator.Create(_directory.Write("", "fs-uae-launcher.exe")));
    }

    [Fact]
    public void FindReturnsTheFirstFileInEachGroup()
    {
        var first = _directory.Write("", "a", "fs-uae");
        var second = _directory.Write("", "b", "fs-uae");
        var missing = _directory.GetPath("c", "fs-uae");

        var emulators = EmulatorFinder.Find([[missing, first, second], [missing], [second], [first]]);

        Assert.Equal([first, second], emulators.Select(emulator => emulator.Path));
    }

    [Fact]
    public void StartInfoHasTheConfiguration()
    {
        var winUae = new Emulator(EmulatorType.WinUae, _directory.GetPath("winuae.exe"), "").CreateStartInfo("a b.uae");
        var fsUae = new Emulator(EmulatorType.FsUae, _directory.GetPath("fs-uae"), "").CreateStartInfo("a b.fs-uae");

        Assert.Equal(["-f", "a b.uae"], winUae.ArgumentList.TakeLast(2));
        Assert.Equal("a b.fs-uae", fsUae.ArgumentList[^1]);
        Assert.Equal(_directory.Path, fsUae.WorkingDirectory);
        Assert.Contains(_directory.GetPath("fs-uae"), fsUae.ArgumentList.Prepend(fsUae.FileName));
    }
}
