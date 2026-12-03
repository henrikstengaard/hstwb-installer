using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace HstWbInstaller.Gui.Controls;

/// <summary>
/// Options and the index of the selected one, or -1. Create a new one to update the control,
/// also when nothing has changed and the user's selection must be undone.
/// </summary>
public sealed class OptionList(IReadOnlyList<string> options, int selectedIndex)
{
    public static OptionList Empty { get; } = new([], -1);

    public IReadOnlyList<string> Options { get; } = options;
    public int SelectedIndex { get; } = selectedIndex;
}

/// <summary>
/// Combo box for options that change. A two-way binding of the selection isn't reliable for that: the combo box
/// changes its selection when the items are replaced, and the binding can then skip the next change by the user.
/// </summary>
public class OptionComboBox : ComboBox
{
    public static readonly StyledProperty<OptionList> OptionsProperty =
        AvaloniaProperty.Register<OptionComboBox, OptionList>(nameof(Options), OptionList.Empty);

    public static readonly StyledProperty<ICommand?> SelectCommandProperty =
        AvaloniaProperty.Register<OptionComboBox, ICommand?>(nameof(SelectCommand));

    private bool _isUpdating;

    public OptionComboBox()
    {
        SelectionChanged += (_, _) =>
        {
            if (!_isUpdating && SelectedIndex >= 0 && SelectedIndex != Options.SelectedIndex)
            {
                SelectCommand?.Execute(SelectedIndex);
            }
        };
    }

    public OptionList Options
    {
        get => GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    /// <summary>
    /// Command to run when the user selects an option. The parameter is its index.
    /// </summary>
    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(ComboBox);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        // scroll the page instead of selecting another option, when the list isn't open
        if (IsDropDownOpen)
        {
            base.OnPointerWheelChanged(e);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property != OptionsProperty)
        {
            return;
        }

        _isUpdating = true;
        if (ItemsSource is not IReadOnlyList<string> items || !items.SequenceEqual(Options.Options))
        {
            ItemsSource = Options.Options;
        }

        SelectedIndex = Options.SelectedIndex;
        _isUpdating = false;
    }
}
