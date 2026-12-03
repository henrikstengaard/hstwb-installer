using Avalonia;
using Avalonia.Controls;

namespace HstWbInstaller.Gui.Controls;

/// <summary>
/// Card with an icon and a title above a setting. Template is defined in App.axaml.
/// </summary>
public class SettingCard : ContentControl
{
    public static readonly StyledProperty<string> IconProperty =
        AvaloniaProperty.Register<SettingCard, string>(nameof(Icon), string.Empty);

    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<SettingCard, string?>(nameof(Title));

    /// <summary>
    /// Name of a FontAwesome icon.
    /// </summary>
    public string Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
}
