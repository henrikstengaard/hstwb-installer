using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;

namespace HstWbInstaller.Core.Tests.Configurations;

public class ConfigurationRomTests
{
    private static readonly AmigaConfiguration A1200 = ConfigurationRules.Create(AmigaModel.A1200);

    [Theory]
    [InlineData(AmigaModel.A500, "A500")]
    [InlineData(AmigaModel.A500Plus, "A500")]
    [InlineData(AmigaModel.A600, "A600")]
    [InlineData(AmigaModel.A4000, "A4000", "A4000D")]
    [InlineData(AmigaModel.A3000)]
    public void KickstartRomsFitTheModel(AmigaModel model, params string[] expectedNames)
    {
        var matches = Match(new[] { "A500", "A600", "A1200", "A4000", "A4000D", "A4000T", "CDTV" }
            .Select(name => CreateRom(name) with { Models = [name] }));

        var options = ConfigurationRom.Kickstart.GetOptions(ConfigurationRules.Create(model), matches);

        Assert.Equal(expectedNames, options.Select(option => option.Name));
    }

    [Fact]
    public void AcceleratorAndGraphicsCardRomsFitTheBoard()
    {
        var matches = Match(
        [
            CreateRom("1230") with { Boards = ["blizzard1230iv"] },
            CreateRom("1260") with { Boards = ["blizzard1260"] },
            CreateRom("piv") with { Boards = ["picasso4"] },
            CreateRom("kick") with { Models = ["A1200"] }
        ]);
        Assert.False(ConfigurationRom.Accelerator.IsUsed(A1200));
        Assert.False(ConfigurationRom.GraphicsCard.IsUsed(A1200));

        var configuration = ConfigurationRules.ChangeAccelerator(A1200, AcceleratorBoard.Blizzard1260);
        configuration = ConfigurationRules.ChangeGraphicsCard(configuration, GraphicsCardType.Picasso4);

        Assert.True(ConfigurationRom.Accelerator.IsUsed(configuration));
        Assert.True(ConfigurationRom.GraphicsCard.IsUsed(configuration));
        Assert.Equal([new RomOption("1260", "1260.rom")],
            ConfigurationRom.Accelerator.GetOptions(configuration, matches));
        Assert.Equal([new RomOption("piv", "piv.rom")],
            ConfigurationRom.GraphicsCard.GetOptions(configuration, matches));
    }

    [Theory]
    [InlineData(AmigaModel.A1200, AcceleratorBoard.BlizzardPpc, "blizzardppc_040")]
    [InlineData(AmigaModel.A1200, AcceleratorBoard.BlizzardPpc, "blizzardppc_060")]
    [InlineData(AmigaModel.A4000, AcceleratorBoard.CyberStormMk3, "cyberstormmk3")]
    [InlineData(AmigaModel.A4000, AcceleratorBoard.CyberStormPpc, "cyberstormppc")]
    public void EachVersionOfAnAcceleratorRomIsAnOption(AmigaModel model, AcceleratorBoard board, string name)
    {
        string[] paths = [$"{name}_44.67.rom", $"{name}_44.69.rom", $"{name}_44.71.rom", $"{name}.rom"];
        var dataSets = DataSetLoader.Load([AppPaths.DataSetsDirectory]).DataSets;
        var matches = DataSetMatcher.Match(dataSets, paths.Select(path => new ScannedFile(path, null)).ToList());
        var configuration = ConfigurationRules.ChangeAccelerator(ConfigurationRules.Create(model), board);

        var options = ConfigurationRom.Accelerator.GetOptions(configuration, matches);

        Assert.Equal(paths.Order(), options.Select(option => option.Path).Order());
        Assert.Equal(paths.Length, options.Select(option => option.Name).Distinct().Count());
    }

    [Fact]
    public void OnlyRomsWithMatchingChecksumAreOptions()
    {
        var rom = CreateRom("a") with { Models = ["A1200"] };
        DataSetMatch[] matches =
        [
            CreateMatch(new DataSetFileMatch(rom, FileMatchType.Filename, new ScannedFile("a.rom", null))),
            CreateMatch(new DataSetFileMatch(rom, FileMatchType.Missing, null))
        ];

        Assert.Empty(ConfigurationRom.Kickstart.GetOptions(A1200, matches));
    }

    [Fact]
    public void SameRomIsOneOptionAndTheSelectedPathIsKept()
    {
        var rom = CreateRom("a") with { Models = ["A1200"] };
        DataSetMatch[] matches =
        [
            CreateMatch(new DataSetFileMatch(rom, FileMatchType.Checksum, new ScannedFile("first.rom", null))),
            CreateMatch(new DataSetFileMatch(rom, FileMatchType.Checksum, new ScannedFile("second.rom", null)))
        ];

        var options = ConfigurationRom.Kickstart.GetOptions(A1200, matches);
        Assert.Equal([new RomOption("a", "first.rom")], options);
        Assert.Equal(-1, ConfigurationRom.Kickstart.GetSelectedIndex(A1200, options));

        var configuration = ConfigurationRom.Kickstart.SetPath(A1200, "second.rom");
        options = ConfigurationRom.Kickstart.GetOptions(configuration, matches);
        Assert.Equal([new RomOption("a", "second.rom")], options);
        Assert.Equal(0, ConfigurationRom.Kickstart.GetSelectedIndex(configuration, options));
    }

    [Fact]
    public void SelectedRomIsAnOptionWhenItDoesNotFitOrIsNotFound()
    {
        var matches = Match(
        [
            CreateRom("A500 rom") with { Models = ["A500"] },
            CreateRom("A1200 rom") with { Models = ["A1200"] }
        ]);

        var configuration = ConfigurationRom.Kickstart.SetPath(A1200, "A500 rom.rom");
        Assert.Equal(["A1200 rom", "A500 rom"],
            ConfigurationRom.Kickstart.GetOptions(configuration, matches).Select(option => option.Name));

        var path = Path.Combine("other", "kick.rom");
        configuration = ConfigurationRom.Kickstart.SetPath(A1200, path);
        var options = ConfigurationRom.Kickstart.GetOptions(configuration, matches);
        Assert.Equal(new RomOption("kick.rom", path), options[1]);
        Assert.Equal(1, ConfigurationRom.Kickstart.GetSelectedIndex(configuration, options));
    }

    private static DataSetFile CreateRom(string name) =>
        new() { Id = name, Name = name, Filenames = [$"{name}.rom"], Required = false };

    private static IReadOnlyList<DataSetMatch> Match(IEnumerable<DataSetFile> files) =>
    [
        CreateMatch(files.Select(file => new DataSetFileMatch(file, FileMatchType.Checksum,
            new ScannedFile(file.Filenames[0], null))).ToArray())
    ];

    private static DataSetMatch CreateMatch(params DataSetFileMatch[] files) => new(
        new DataSet { Id = "a", Title = "A", Type = DataSetType.Rom, Files = files.Select(file => file.File).ToList() },
        DataSetStatus.Invalid, files);
}
