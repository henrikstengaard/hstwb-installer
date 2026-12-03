using System.Text;
using HstWbInstaller.Core.Configurations;

namespace HstWbInstaller.Core.Emulators;

/// <summary>
/// Configuration in the format of an emulator.
/// </summary>
/// <param name="Text">Content of the configuration file.</param>
/// <param name="Warnings">What the emulator doesn't support, and is left out.</param>
public record EmulatorConfiguration(string Text, IReadOnlyList<string> Warnings)
{
    /// <summary>
    /// Convert a configuration. Settings that don't work together are corrected first.
    /// </summary>
    public static EmulatorConfiguration Create(EmulatorType emulator, AmigaConfiguration configuration)
    {
        var normalized = ConfigurationRules.Normalize(configuration);
        return emulator switch
        {
            EmulatorType.WinUae => WinUaeConfiguration.Create(normalized),
            EmulatorType.FsUae => FsUaeConfiguration.Create(normalized),
            _ => throw new ArgumentOutOfRangeException(nameof(emulator), emulator, null)
        };
    }

    /// <summary>
    /// Get the file extension of the configuration files of an emulator.
    /// </summary>
    public static string GetFileExtension(EmulatorType emulator) => emulator switch
    {
        EmulatorType.WinUae => ".uae",
        EmulatorType.FsUae => ".fs-uae",
        _ => throw new ArgumentOutOfRangeException(nameof(emulator), emulator, null)
    };

    /// <exception cref="IOException">The file can't be written.</exception>
    public void Save(string path)
    {
        try
        {
            // the emulators read a byte order mark as part of the first option
            File.WriteAllText(path, Text, new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Failed to write emulator configuration '{path}': {e.Message}", e);
        }
    }
}
