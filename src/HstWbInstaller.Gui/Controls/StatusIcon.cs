using Avalonia;
using Optris.Icons.Avalonia;

namespace HstWbInstaller.Gui.Controls;

public enum Status
{
    None,
    Valid,
    Warning,
    Error
}

/// <summary>
/// Icon showing a status. Colors are defined in App.axaml by the style class status,
/// together with valid, warning or error.
/// </summary>
public class StatusIcon : Icon
{
    public static readonly StyledProperty<Status> StatusProperty =
        AvaloniaProperty.Register<StatusIcon, Status>(nameof(Status));

    public StatusIcon()
    {
        Classes.Add("status");
        Update();
    }

    public Status Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Icon);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == StatusProperty)
        {
            Update();
        }
    }

    private void Update()
    {
        Value = Status switch
        {
            Status.Valid => "fa-solid fa-circle-check",
            Status.Warning => "fa-solid fa-triangle-exclamation",
            Status.Error => "fa-solid fa-circle-xmark",
            _ => "fa-solid fa-circle-minus"
        };
        Classes.Set("valid", Status == Status.Valid);
        Classes.Set("warning", Status == Status.Warning);
        Classes.Set("error", Status == Status.Error);
    }
}
