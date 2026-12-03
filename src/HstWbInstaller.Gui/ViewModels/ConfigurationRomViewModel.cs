using System.Reactive;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Setting with a rom file. It can be one that is found in the data directories or any other file.
/// </summary>
public class ConfigurationRomViewModel : ViewModelBase
{
    private readonly ConfigurationRom _rom;
    private readonly DataLibrary _library;
    private readonly Func<AmigaConfiguration?> _getConfiguration;

    private IReadOnlyList<RomOption> _roms = [];

    /// <param name="rom">The setting.</param>
    /// <param name="library">Roms found in the data directories.</param>
    /// <param name="file">Selects any other file, and removes it.</param>
    /// <param name="getConfiguration">Gets the open configuration.</param>
    /// <param name="setPath">Sets the path in the configuration.</param>
    public ConfigurationRomViewModel(ConfigurationRom rom, DataLibrary library, ConfigurationFileViewModel file,
        Func<AmigaConfiguration?> getConfiguration, Action<string?> setPath)
    {
        _rom = rom;
        _library = library;
        _getConfiguration = getConfiguration;
        File = file;
        SelectCommand = ReactiveCommand.Create<int>(index => setPath(_roms[index].Path));
    }

    public ConfigurationFileViewModel File { get; }

    public OptionList Options { get; private set; } = OptionList.Empty;

    public bool HasOptions => _roms.Count > 0;

    public string PlaceholderText => HasOptions ? "Select a rom" : "No roms found for it";

    /// <summary>
    /// False, if the hardware in the configuration has no rom.
    /// </summary>
    public bool IsUsed => _getConfiguration() is { } configuration && _rom.IsUsed(configuration);

    public ReactiveCommand<int, Unit> SelectCommand { get; }

    public void Refresh()
    {
        File.Refresh();
        if (_getConfiguration() is { } configuration)
        {
            _roms = _rom.GetOptions(configuration, _library.Matches);
            Options = new OptionList(_roms.Select(rom => rom.Name).ToList(),
                _rom.GetSelectedIndex(configuration, _roms));
        }

        string[] properties = [nameof(Options), nameof(HasOptions), nameof(PlaceholderText), nameof(IsUsed)];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
