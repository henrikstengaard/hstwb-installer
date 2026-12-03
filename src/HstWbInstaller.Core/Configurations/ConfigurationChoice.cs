namespace HstWbInstaller.Core.Configurations;

/// <summary>
/// Setting with a list of options to choose from. The options depend on the rest of the configuration.
/// </summary>
public abstract class ConfigurationChoice(string title)
{
    public string Title { get; } = title;

    /// <summary>
    /// Get the names of the options.
    /// </summary>
    public abstract IReadOnlyList<string> GetOptions(AmigaConfiguration configuration);

    public abstract int GetSelectedIndex(AmigaConfiguration configuration);

    /// <summary>
    /// Get the configuration with another option selected, and other settings changed to work with it.
    /// </summary>
    public abstract AmigaConfiguration Select(AmigaConfiguration configuration, int index);

    public string GetSelectedOption(AmigaConfiguration configuration) =>
        GetOptions(configuration)[GetSelectedIndex(configuration)];
}

internal class ConfigurationChoice<T>(
    string title,
    Func<AmigaConfiguration, IReadOnlyList<T>> getValues,
    Func<T, string> getName,
    Func<AmigaConfiguration, T> getValue,
    Func<AmigaConfiguration, T, AmigaConfiguration> change) : ConfigurationChoice(title)
{
    public override IReadOnlyList<string> GetOptions(AmigaConfiguration configuration) =>
        getValues(configuration).Select(getName).ToList();

    public override int GetSelectedIndex(AmigaConfiguration configuration) =>
        getValues(configuration).ToList().IndexOf(getValue(configuration));

    public override AmigaConfiguration Select(AmigaConfiguration configuration, int index) =>
        ConfigurationRules.Normalize(change(configuration, getValues(configuration)[index]));
}
