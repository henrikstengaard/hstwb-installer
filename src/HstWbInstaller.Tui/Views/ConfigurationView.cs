using System.Collections.ObjectModel;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Buttons for the saved configurations, and a list with the settings of the open one.
/// </summary>
public class ConfigurationView : PageView
{
    private readonly ConfigurationEditor _editor;
    private readonly DataLibrary _library;
    private readonly Button _copyButton;
    private readonly Button _saveButton;
    private readonly Button _deleteButton;
    private readonly ListView _settingList;
    private readonly Label _statusLabel;

    private IReadOnlyList<Setting> _settings = [];

    public ConfigurationView(ConfigurationEditor editor, DataLibrary library) : base(
        "Configuration",
        "Edit Amiga configurations for running in an emulator or installing packages.")
    {
        _editor = editor;
        _library = library;

        var openButton = CreateButton("_Open", null, Open);
        var newButton = CreateButton("_New", openButton, () => OpenOther(_editor.New));
        _copyButton = CreateButton("_Copy", newButton, () => OpenOther(_editor.Duplicate));
        _saveButton = CreateButton("_Save", _copyButton, () => Save());
        _deleteButton = CreateButton("_Delete", _saveButton, Delete);

        _settingList = new ListView
        {
            Y = Pos.Bottom(openButton) + 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1)
        };
        _settingList.Accepting += (_, e) =>
        {
            e.Handled = true;
            if (_settingList.SelectedItem is { } index && index >= 0 && index < _settings.Count)
            {
                _settings[index].Edit();
            }
        };

        _statusLabel = new Label
        {
            Y = Pos.AnchorEnd(1),
            Width = Dim.Fill(),
            Height = 1
        };

        Add(openButton, newButton, _copyButton, _saveButton, _deleteButton, _settingList, _statusLabel);
        Update();

        // files can have changed outside the application since the page was shown last
        VisibleChanged += (_, _) =>
        {
            if (!Visible)
            {
                return;
            }

            Update();
            if (App is not null)
            {
                // find roms to select. Errors are shown on the data page
                _ = _library.EnsureScannedAsync();
            }
        };
        _library.Scanned += () => App?.Invoke(Update);
    }

    public bool IsModified => _editor.IsModified;

    /// <summary>
    /// Ask what to do with unsaved changes. Returns true, if they are saved or can be lost.
    /// </summary>
    public bool ConfirmUnsavedChanges()
    {
        if (!IsModified)
        {
            return true;
        }

        // last button is the default
        return MessageBox.Query(App!, "Unsaved changes", $"Do you want to save the changes in\n'{_editor.Name}'?",
            "_Cancel", "_Discard", "_Save") switch
        {
            2 => Save(),
            1 => true,
            _ => false
        };
    }

    private Button CreateButton(string text, View? previous, Action action)
    {
        var button = new Button
        {
            Text = text,
            X = previous is null ? 0 : Pos.Right(previous) + 1,
            Y = Pos.Bottom(DescriptionView) + 1,
            ShadowStyle = null
        };
        button.Accepting += (_, e) =>
        {
            e.Handled = true;
            action();
        };
        return button;
    }

    private void Open()
    {
        IReadOnlyList<string> names = [];
        if (!Try(() => names = _editor.GetSavedNames()))
        {
            return;
        }

        if (names.Count == 0)
        {
            MessageBox.Query(App!, "Open", "There are no saved configurations.", "_OK");
            return;
        }

        var selectedIndex = _editor.SavedName is { } savedName ? names.ToList().IndexOf(savedName) : 0;
        if (Choose("Open configuration", names, selectedIndex) is { } index)
        {
            OpenOther(() => _editor.Open(names[index]));
        }
    }

    private void OpenOther(Action open)
    {
        if (!ConfirmUnsavedChanges())
        {
            return;
        }

        var isOpened = Try(open);
        Update();

        if (isOpened)
        {
            _settingList.SelectedItem = 0;
            _settingList.SetFocus();
        }
    }

    private bool Save()
    {
        var isSaved = Try(_editor.Save);
        Update();
        return isSaved;
    }

    private void Delete()
    {
        // last button is the default
        if (MessageBox.Query(App!, "Delete",
                $"Do you want to delete the configuration\n'{_editor.SavedName ?? _editor.Name}'?\n" +
                "Its roms and disks are not deleted.", "_Cancel", "_Delete") == 1)
        {
            Try(_editor.Delete);
            Update();
        }
    }

    private bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (IOException e)
        {
            MessageBox.ErrorQuery(App!, "Error", e.Message, "_OK");
            return false;
        }
    }

    private void Update()
    {
        _copyButton.Enabled = _editor.SavedName is not null;
        _saveButton.Enabled = _editor.CanSave;
        _deleteButton.Enabled = _editor.Configuration is not null;
        _statusLabel.Text = _editor switch
        {
            { Configuration: null } => "Open a saved configuration, or create a new one.",
            { IsModified: true } => "Unsaved changes",
            { SavedName: null } => "Not saved yet",
            _ => "Saved"
        };

        var oldIndex = _settingList.SelectedItem ?? -1;
        var selectedTitle = oldIndex >= 0 && oldIndex < _settings.Count ? _settings[oldIndex].Title : null;

        _settings = _editor.Configuration is { } configuration ? GetSettings(configuration).ToList() : [];
        _settingList.SetSource(new ObservableCollection<Setting>(_settings));
        if (_settings.Count > 0)
        {
            var selectedIndex = _settings.ToList().FindIndex(setting => setting.Title == selectedTitle);

            // the row can be gone, for example when a disk is removed
            _settingList.SelectedItem = selectedIndex >= 0
                ? selectedIndex
                : Math.Clamp(oldIndex, 0, _settings.Count - 1);
            _settingList.EnsureSelectedItemVisible();
        }
    }

    private IEnumerable<Setting> GetSettings(AmigaConfiguration configuration)
    {
        yield return new Setting("Name", _editor.Name, () =>
        {
            if (AskText("Name", _editor.Name) is { } name)
            {
                Change(() => _editor.Name = name);
            }
        });
        yield return new Setting("Description", configuration.Description, () =>
        {
            if (AskText("Description", configuration.Description) is { } description)
            {
                Change(() => _editor.Update(current => current with { Description = description }));
            }
        });

        var warnings = ConfigurationRules.GetWarnings(configuration);
        if (warnings.Count > 0)
        {
            yield return new Setting("! Warnings", warnings.Count == 1 ? warnings[0] : $"{warnings.Count} warnings",
                () => MessageBox.Query(App!, "Warnings", string.Join("\n", warnings), "_OK"));
        }

        yield return CreateChoice(ConfigurationChoices.Model);
        yield return CreateRom(ConfigurationRom.Kickstart);
        yield return CreateChoice(ConfigurationChoices.Cpu);
        yield return CreateChoice(ConfigurationChoices.Fpu);
        yield return CreateChoice(ConfigurationChoices.Jit);
        yield return CreateChoice(ConfigurationChoices.Speed);
        yield return CreateChoice(ConfigurationChoices.ChipMemory);
        yield return CreateChoice(ConfigurationChoices.SlowMemory);
        yield return CreateChoice(ConfigurationChoices.FastMemory);
        yield return CreateChoice(ConfigurationChoices.Zorro3Memory);

        yield return CreateChoice(ConfigurationChoices.Accelerator);
        if (configuration.Accelerator.Board != AcceleratorBoard.None)
        {
            yield return CreateChoice(ConfigurationChoices.AcceleratorMemory);
            yield return CreateRom(ConfigurationRom.Accelerator);
        }

        yield return CreateChoice(ConfigurationChoices.GraphicsCard);
        if (configuration.GraphicsCard.Type != GraphicsCardType.None)
        {
            yield return CreateChoice(ConfigurationChoices.GraphicsCardMemory);
        }

        if (ConfigurationRom.GraphicsCard.IsUsed(configuration))
        {
            yield return CreateRom(ConfigurationRom.GraphicsCard);
        }

        for (var i = 0; i < configuration.Floppies.Count; i++)
        {
            var index = i;
            yield return CreateChoice(ConfigurationChoices.FloppyDrives[i]);
            if (configuration.Floppies[i].Type != FloppyDriveType.None)
            {
                yield return CreateFile($"DF{i} floppy", configuration.Floppies[i].Path, ConfigurationFileType.Floppy,
                    path => _editor.SetFloppyPath(index, path));
            }
        }

        for (var i = 0; i < configuration.Disks.Count; i++)
        {
            var index = i;
            var disk = configuration.Disks[i];
            yield return new Setting($"Disk {i + 1}", GetDiskText(disk), () => EditDisk(index, disk));
        }

        yield return new Setting("Add disk", "Image or directory", AddDisk);

        for (var i = 0; i < configuration.CdRoms.Count; i++)
        {
            var index = i;
            var path = configuration.CdRoms[i].Path;
            yield return new Setting($"CD-ROM {i + 1}", path is null ? "Empty drive" : Path.GetFileName(path),
                () => EditCdRom(index, path));
        }

        yield return new Setting("Add CD-ROM", "Image or empty drive", AddCdRom);
        yield break;

        Setting CreateChoice(ConfigurationChoice choice) => new(choice.Title, choice.GetSelectedOption(configuration),
            () =>
            {
                if (Choose(choice.Title, choice.GetOptions(configuration), choice.GetSelectedIndex(configuration)) is
                    { } index)
                {
                    Change(() => _editor.Update(current => choice.Select(current, index)));
                }
            });

        Setting CreateRom(ConfigurationRom rom)
        {
            var path = rom.GetPath(configuration);
            var options = rom.GetOptions(configuration, _library.Matches);
            var selectedIndex = rom.GetSelectedIndex(configuration, options);
            return new Setting(rom.Title, selectedIndex < 0 ? "No file" : options[selectedIndex].Name, () =>
            {
                // the roms that are found are first, then the actions
                List<string> actions = [.. options.Select(option => option.Name), "Select another file..."];
                if (path is not null)
                {
                    actions.Add("Remove from configuration");
                }

                if (Choose(rom.Title, actions, selectedIndex, path) is not { } index)
                {
                    return;
                }

                if (index < options.Count && !Try(options[index].CopyFromImage))
                {
                    return;
                }

                var newPath = index < options.Count ? options[index].Path
                    : index == options.Count ? AskPath(rom.FileType)
                    : null;
                if (newPath is not null || index > options.Count)
                {
                    Change(() => _editor.Update(current => rom.SetPath(current, newPath)));
                }
            });
        }

        Setting CreateFile(string title, string? path, ConfigurationFileType fileType, Action<string?> setPath) =>
            new(title, path is null ? "No file" : Path.GetFileName(path), () =>
            {
                // a file that is already selected can also be removed
                var action = path is null ? 0 : Choose(title, ["Select another file", "Remove from configuration"], 0, path);
                if (action == 1)
                {
                    Change(() => setPath(null));
                }
                else if (action == 0 && AskPath(fileType) is { } newPath)
                {
                    Change(() => setPath(newPath));
                }
            });
    }

    private static string GetDiskText(Disk disk)
    {
        var text = disk.Type == DiskType.Directory
            ? $"{disk.VolumeName}: {disk.Path}"
            : Path.GetFileName(disk.Path);
        return disk.ReadOnly ? $"{text} (read only)" : text;
    }

    private void AddDisk()
    {
        switch (Choose("Add disk", ["Hard disk image", "Directory"], 0))
        {
            case 0 when AskPath(ConfigurationFileType.DiskImage) is { } path:
                Change(() => _editor.AddDisk(new Disk { Type = DiskType.Image, Path = path }));
                break;
            case 1 when AskPath(null) is { } path:
                Change(() => _editor.AddDisk(ConfigurationRules.CreateDirectoryDisk(path)));
                break;
        }
    }

    private void AddCdRom()
    {
        switch (Choose("Add CD-ROM", ["Cd-rom image", "Empty drive"], 0))
        {
            case 0 when AskPath(ConfigurationFileType.CdRom) is { } path:
                Change(() => _editor.AddCdRom(path));
                break;
            case 1:
                Change(() => _editor.AddCdRom(null));
                break;
        }
    }

    private void EditCdRom(int index, string? path)
    {
        switch (Choose($"CD-ROM {index + 1}", ["Select another image", "Remove from configuration"], 0, path))
        {
            case 0 when AskPath(ConfigurationFileType.CdRom) is { } newPath:
                Change(() => _editor.SetCdRomPath(index, newPath));
                break;
            case 1:
                Change(() => _editor.RemoveCdRom(index));
                break;
        }
    }

    private void EditDisk(int index, Disk disk)
    {
        string[] actions = [disk.ReadOnly ? "Allow writing" : "Make read only", "Remove from configuration"];
        if (disk.Type == DiskType.Directory)
        {
            actions =
            [
                .. actions, $"Change volume name: {disk.VolumeName}", $"Change boot priority: {disk.BootPriority}"
            ];
        }

        switch (Choose($"Disk {index + 1}", actions, 0, disk.Path))
        {
            case 0:
                Change(() => _editor.ChangeDisk(index, current => current with { ReadOnly = !disk.ReadOnly }));
                break;
            case 1:
                Change(() => _editor.RemoveDisk(index));
                break;
            case 2 when AskText("Volume name", disk.VolumeName) is { } volumeName:
                Change(() => _editor.ChangeDisk(index, current => current with { VolumeName = volumeName }));
                break;
            case 3 when AskText($"Boot priority ({Disk.MinBootPriority} to {Disk.MaxBootPriority})",
                disk.BootPriority.ToString()) is { } text:
                if (int.TryParse(text, out var bootPriority))
                {
                    Change(() => _editor.ChangeDisk(index, current => current with { BootPriority = bootPriority }));
                }
                else
                {
                    MessageBox.ErrorQuery(App!, "Error", $"'{text}' is not a number.", "_OK");
                }

                break;
        }
    }

    private void Change(Action change)
    {
        change();
        Update();
    }

    /// <summary>
    /// Ask the user for one of the options. Returns null, if the user cancels.
    /// </summary>
    private int? Choose(string title, IReadOnlyList<string> options, int selectedIndex, string? text = null)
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
    /// Ask the user for a text. Returns null, if the user cancels.
    /// </summary>
    private string? AskText(string title, string text)
    {
        using var dialog = new Dialog { Title = title, Width = Dim.Percent(70) };
        var textField = new TextField { Text = text, Width = Dim.Fill() };
        dialog.Add(textField);

        // the text field doesn't handle Enter, so it presses the default button
        return RunDialog(dialog, textField) ? textField.Text : null;
    }

    /// <summary>
    /// Run a dialog with Cancel and OK. Returns true, if the user selects OK.
    /// </summary>
    private bool RunDialog(Dialog dialog, View focusedView)
    {
        // last button is the default
        dialog.AddButton(new Button { Text = "_Cancel" });
        dialog.AddButton(new Button { Text = "_OK" });
        focusedView.SetFocus();

        App!.Run(dialog);
        return dialog.Result == 1;
    }

    /// <summary>
    /// Ask the user for a file, or for a directory without a file type. Returns null, if the user cancels.
    /// </summary>
    private string? AskPath(ConfigurationFileType? fileType)
    {
        using var dialog = new OpenDialog
        {
            Title = fileType?.Title ?? "Select directory",
            OpenMode = fileType is null ? OpenMode.Directory : OpenMode.File,
            MustExist = true
        };
        if (fileType is not null)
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

    /// <summary>
    /// Row in the list of settings.
    /// </summary>
    private record Setting(string Title, string Value, Action Edit)
    {
        public override string ToString() => $"{Title,-16} {Value}";
    }
}
