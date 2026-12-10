using System.Collections.ObjectModel;
using HstWbInstaller.Core.Configurations;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Page shown in the content area of the main window, with the page title in the border and a short description.
/// </summary>
public abstract class PageView : FrameView
{
    protected PageView(string title, string description)
    {
        Title = title;
        Description = description;
        Width = Dim.Fill();
        Height = Dim.Fill();

        // a frame is a tab group by default, which Tab does not leave
        TabStop = TabBehavior.TabStop;

        DescriptionView = CreateTextView(description);
        Add(DescriptionView);
    }

    public string Description { get; }

    /// <summary>
    /// View with the description. Place page content below it.
    /// </summary>
    protected View DescriptionView { get; }

    /// <summary>
    /// Create a view with word-wrapped text, which is as high as the text.
    /// </summary>
    protected static View CreateTextView(string text, int indent = 0)
    {
        var textView = new View
        {
            Text = text,
            X = indent,
            Width = Dim.Fill()
        };
        textView.TextFormatter.WordWrap = true;

        // Dim.Auto keeps the old height when the terminal gets narrower, so count the wrapped lines in each layout
        textView.Height = Dim.Func(_ => CountLines(text, (textView.SuperView?.Viewport.Width ?? 0) - indent));
        return textView;
    }

    /// <summary>
    /// Ask the user for one of the options. Returns null, if the user cancels.
    /// </summary>
    protected int? Choose(string title, IReadOnlyList<string> options, int selectedIndex, string? text = null)
    {
        using var dialog = new Dialog { Title = title, Width = Dim.Percent(70) };
        var list = new ListView
        {
            Width = Dim.Fill(),
            Height = Math.Min(options.Count, 12)
        };
        if (text is not null)
        {
            var label = CreateTextView(text);
            dialog.Add(label);
            list.Y = Pos.Bottom(label) + 1;
        }

        list.SetSource(new ObservableCollection<string>(options));
        list.SelectedItem = Math.Max(0, selectedIndex);

        int? result = null;
        list.Accepting += (_, e) =>
        {
            e.Handled = true;
            result = list.SelectedItem;
            App!.RequestStop(dialog);
        };

        dialog.Add(list);
        return RunDialog(dialog, list) ? list.SelectedItem : result;
    }

    /// <summary>
    /// Run a dialog with Cancel and OK. Returns true, if the user selects OK.
    /// </summary>
    protected bool RunDialog(Dialog dialog, View focusedView)
    {
        // last button is the default
        dialog.AddButton(new Button { Text = "_Cancel" });
        dialog.AddButton(new Button { Text = "_OK" });
        focusedView.SetFocus();

        App!.Run(dialog);
        return dialog.Result == 1;
    }

    /// <summary>
    /// Ask the user for a text. Returns null, if the user cancels.
    /// </summary>
    protected string? AskText(string title, string text)
    {
        using var dialog = new Dialog { Title = title, Width = Dim.Percent(70) };
        var textField = new TextField { Text = text, Width = Dim.Fill() };
        dialog.Add(textField);

        // the text field doesn't handle Enter, so it presses the default button
        return RunDialog(dialog, textField) ? textField.Text : null;
    }

    /// <summary>
    /// Ask the user where to save a new file, and if an existing file can be replaced. Returns null, if the user cancels.
    /// </summary>
    protected string? AskSavePath(string title, ConfigurationFileType fileType)
    {
        using var dialog = new SaveDialog { Title = title };
        if (fileType.Extensions.Count > 0)
        {
            dialog.AllowedTypes =
            [
                new AllowedType(fileType.Name, [.. fileType.Extensions]),
                new AllowedTypeAny()
            ];
        }

        App!.Run(dialog);
        if (dialog.Canceled || string.IsNullOrWhiteSpace(dialog.Path))
        {
            return null;
        }

        var path = Path.GetFullPath(dialog.Path);
        if (Path.GetExtension(path).Length == 0 && fileType.Extensions.Count > 0)
        {
            path += fileType.Extensions[0];
        }

        // last button is the default
        return !File.Exists(path) ||
               MessageBox.Query(App!, "Replace file", $"'{path}' already exists. Do you want to replace it?",
                   "_Cancel", "_Replace") == 1
            ? path
            : null;
    }

    /// <summary>
    /// Ask the user for a file, or for a directory without a file type. Returns null, if the user cancels.
    /// </summary>
    protected string? AskPath(ConfigurationFileType? fileType)
    {
        using var dialog = new OpenDialog
        {
            Title = fileType?.Title ?? "Select directory",
            OpenMode = fileType is null ? OpenMode.Directory : OpenMode.File,
            MustExist = true
        };
        if (fileType is { Extensions.Count: > 0 })
        {
            dialog.AllowedTypes =
            [
                new AllowedType(fileType.Name, [.. fileType.Extensions]),
                new AllowedTypeAny()
            ];
        }

        App!.Run(dialog);
        return dialog.Canceled || dialog.FilePaths.Count == 0 ? null : Path.GetFullPath(dialog.FilePaths[0]);
    }

    private static int CountLines(string text, int width) =>
        width <= 0
            ? 1
            : text.Split('\n').Sum(line => Math.Max(1, TextFormatter.WordWrapText(line, width).Count));
}
