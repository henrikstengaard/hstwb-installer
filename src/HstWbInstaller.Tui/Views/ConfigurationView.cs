using System.Collections.ObjectModel;
using HstWbInstaller.Core;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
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
    private readonly DiskCreator _diskCreator;
    private readonly Button _copyButton;
    private readonly Button _saveButton;
    private readonly Button _deleteButton;
    private readonly ListView _settingList;
    private readonly Label _statusLabel;

    private IReadOnlyList<Setting> _settings = [];

    public ConfigurationView(ConfigurationEditor editor, DataLibrary library, DiskCreator diskCreator) : base(
        "Configuration",
        "Edit Amiga configurations for running in an emulator or installing packages.")
    {
        _editor = editor;
        _library = library;
        _diskCreator = diskCreator;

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

        // the partition bars fit the width of the list
        var listWidth = _settingList.Viewport.Width;
        _settingList.ViewportChanged += (_, _) =>
        {
            if (_settingList.Viewport.Width != listWidth)
            {
                listWidth = _settingList.Viewport.Width;
                Update();
            }
        };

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
            if (disk.Type == DiskType.Image)
            {
                foreach (var setting in GetPartitionSettings(index, disk))
                {
                    yield return setting;
                }
            }
        }

        yield return new Setting("Add disk", "Image, new image or directory", AddDisk);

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

    /// <summary>
    /// Rows with a bar for each partition table of a disk image, like Hst Imager shows them.
    /// </summary>
    private IEnumerable<Setting> GetPartitionSettings(int index, Disk disk)
    {
        // titles are unique, so the selected row is kept when the list is updated
        var title = $"  Disk {index + 1}";
        DiskOverview overview;
        try
        {
            // images that haven't changed aren't read again
            overview = DiskOverviewReader.Read(disk.Path);
        }
        catch (IOException e)
        {
            return [new Setting(title, e.Message, () => EditDisk(index, disk))];
        }

        if (overview.Tables.Count == 0)
        {
            return [new Setting(title, "Not partitioned", () => EditDisk(index, disk))];
        }

        var width = Math.Max(MinBarWidth, _settingList.Viewport.Width - SettingTitleWidth - 1);
        return overview.Tables
            .SelectMany(table => FormatBars(table, width))
            .Select(row => new Setting($"{title} {row.Name}", row.Bar, () => EditDisk(index, disk)));
    }

    private const int MinBarWidth = 20;

    /// <summary>
    /// Space for a device name in brackets, for example "[DH0]".
    /// </summary>
    private const int MinPartWidth = 5;

    /// <summary>
    /// Bar with each part of a partition table as wide as its share, for example "[RDB][DH0 1 GB][DH1 PFS3 3 GB    ]".
    /// Space that isn't used is filled with ░. The bar of a partition table inside a partition is after it,
    /// indented to be below the partition and with the same width as it.
    /// </summary>
    internal static IEnumerable<(string Name, string Bar)> FormatBars(DiskOverviewTable table, int width, int indent = 0)
    {
        if (table.Parts.Count == 0)
        {
            return [];
        }

        var widths = table.Parts
            .Select(part => Math.Max(GetMinBarWidth(part), (int)Math.Round(part.Percent / 100 * width)))
            .ToArray();

        // the largest part gets what is left after rounding
        var left = width - widths.Sum();
        if (left > 0)
        {
            widths[Array.IndexOf(widths, widths.Max())] += left;
        }

        // the parts with most space to spare make room for the small ones
        for (; left < 0; left++)
        {
            var spare = widths.Select((partWidth, i) => partWidth - GetMinBarWidth(table.Parts[i])).ToArray();
            if (spare.Max() <= 0)
            {
                break;
            }

            widths[Array.IndexOf(spare, spare.Max())]--;
        }

        var bar = new System.Text.StringBuilder(new string(' ', indent));
        var nestedBars = new List<(string Name, string Bar)>();
        foreach (var (part, partWidth) in table.Parts.Zip(widths))
        {
            if (part.Table is { } nestedTable)
            {
                nestedBars.AddRange(FormatBars(nestedTable, partWidth, bar.Length));
            }

            var inner = partWidth - 2;
            var size = DiskFormatTexts.FormatPartSize(part.Size);

            // the name of an MBR or GPT partition can be its file system
            string[] texts = part.Type == DiskOverviewPartType.PartitionTable ? [part.Name]
                : part.FileSystem.Length == 0 || part.FileSystem == part.Name ? [$"{part.Name} {size}", part.Name]
                : [$"{part.Name} {part.FileSystem} {size}", $"{part.Name} {size}", part.Name];
            var text = texts.FirstOrDefault(candidate => candidate.Length <= inner) ?? part.Name[..Math.Min(part.Name.Length, inner)];
            var fill = part.Type == DiskOverviewPartType.Unallocated ? '░' : ' ';
            bar.Append('[').Append(text.PadRight(inner, fill)).Append(']');
        }

        return [(table.Name, bar.ToString()), .. nestedBars];
    }

    /// <summary>
    /// A partition table shows its whole name, and a partition has space for the partition table inside it.
    /// </summary>
    private static int GetMinBarWidth(DiskOverviewPart part) =>
        part.Type == DiskOverviewPartType.PartitionTable ? part.Name.Length + 2
        : part.Table is { Parts.Count: > 0 } table ? table.Parts.Sum(GetMinBarWidth)
        : MinPartWidth;

    private static string GetDiskText(Disk disk)
    {
        var text = disk.Type == DiskType.Directory
            ? $"{disk.VolumeName}: {disk.Path}"
            : Path.GetFileName(disk.Path);
        return disk.ReadOnly ? $"{text} (read only)" : text;
    }

    private void AddDisk()
    {
        switch (Choose("Add disk", ["Hard disk image", "Create hard disk image", "Directory"], 0))
        {
            case 0 when AskPath(ConfigurationFileType.DiskImage) is { } path:
                Change(() => _editor.AddDisk(new Disk { Type = DiskType.Image, Path = path }));
                break;
            case 1 when ShowDiskDialog(null) is { } path:
                if (_editor.Configuration?.Disks.Any(disk => AppPaths.PathComparer.Equals(disk.Path, path)) == false)
                {
                    Change(() => _editor.AddDisk(new Disk { Type = DiskType.Image, Path = path }));
                }

                break;
            case 2 when AskPath(null) is { } path:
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
        List<(string Text, Action Edit)> actions =
        [
            (disk.ReadOnly ? "Allow writing" : "Make read only",
                () => ChangeDisk(current => current with { ReadOnly = !disk.ReadOnly })),
            ("Remove from configuration", () => Change(() => _editor.RemoveDisk(index))),
            ($"Change device name: {ConfigurationRules.GetDeviceName(disk, index)}", EditDeviceName)
        ];
        if (disk.Type == DiskType.Directory)
        {
            actions.Add(($"Change volume name: {disk.VolumeName}", EditVolumeName));
        }

        actions.Add((disk.Bootable ? "Make not bootable" : "Make bootable",
            () => ChangeDisk(current => current with { Bootable = !disk.Bootable })));
        if (disk.Bootable)
        {
            actions.Add(($"Change boot priority: {disk.BootPriority}", EditBootPriority));
        }

        if (disk is { Type: DiskType.Image, ReadOnly: false })
        {
            actions.Add(("Partition and format", () => ShowDiskDialog(disk.Path)));
        }

        // the emulator only uses the names and priorities in an image with a partition table
        var description = disk.Type == DiskType.Directory
            ? disk.Path
            : $"{disk.Path}\nDevice name and boot priority are only used without a partition table.";
        if (Choose($"Disk {index + 1}", actions.Select(action => action.Text).ToList(), 0, description) is { } selected)
        {
            actions[selected].Edit();
        }

        return;

        void ChangeDisk(Func<Disk, Disk> change) => Change(() => _editor.ChangeDisk(index, change));

        void EditDeviceName()
        {
            // an empty name is automatic
            if (AskText("Device name", disk.DeviceName) is { } deviceName)
            {
                ChangeName(disk with { DeviceName = deviceName });
            }
        }

        void EditVolumeName()
        {
            if (AskText("Volume name", disk.VolumeName) is { } volumeName)
            {
                ChangeName(disk with { VolumeName = volumeName });
            }
        }

        void ChangeName(Disk changed)
        {
            // the other name can already be wrong, and doesn't prevent this one from being changed
            var problems = ConfigurationRules.GetDiskProblems(ConfigurationRules.Normalize(changed))
                .Except(ConfigurationRules.GetDiskProblems(disk)).ToList();
            if (problems.Count > 0)
            {
                MessageBox.ErrorQuery(App!, "Error", string.Join("\n", problems), "_OK");
                return;
            }

            ChangeDisk(_ => changed);
        }

        void EditBootPriority()
        {
            if (AskText($"Boot priority ({Disk.MinBootPriority} to {Disk.MaxBootPriority})",
                    disk.BootPriority.ToString()) is not { } text)
            {
                return;
            }

            if (int.TryParse(text, out var bootPriority) &&
                bootPriority is >= Disk.MinBootPriority and <= Disk.MaxBootPriority)
            {
                ChangeDisk(current => current with { BootPriority = bootPriority });
            }
            else
            {
                MessageBox.ErrorQuery(App!, "Error",
                    $"'{text}' is not a number from {Disk.MinBootPriority} to {Disk.MaxBootPriority}.", "_OK");
            }
        }
    }

    /// <summary>
    /// Show how a disk is partitioned and formatted, let the user change it, and create the disk image or partition
    /// and format it. Returns the path of the created image, or null if none is created.
    /// </summary>
    /// <param name="path">Disk image to partition and format, or null to create a new one.</param>
    private string? ShowDiskDialog(string? path)
    {
        if (_diskCreator.IsBusy)
        {
            MessageBox.ErrorQuery(App!, "Error", "Wait until the installation is done, as it can use the same disk.",
                "_OK");
            return null;
        }

        var format = DiskCreator.GetDefaultFormat(path);
        var log = new List<string>();
        var status = string.Empty;
        string? error = null;
        string? createdPath = null;
        CancellationTokenSource? cancellation = null;

        // the dialog stays open when it's done, so the log can be read
        var isDone = false;
        List<(string Text, Action Edit)> rows = [];

        using var dialog = new Dialog
        {
            Title = path is null ? "Create hard disk image" : "Partition and format",
            Width = Dim.Percent(80)
        };
        var descriptionView = CreateTextView(path is null
            ? "Create a new hard disk image, partition and format it, and add it to the configuration."
            : $"Partition and format '{path}'. Everything on it is deleted.");
        var list = new ListView { Y = Pos.Bottom(descriptionView) + 1, Width = Dim.Fill(), Height = 5 };
        var infoView = new View { Y = Pos.Bottom(list) + 1, Width = Dim.Fill(), Height = 10 };
        infoView.TextFormatter.WordWrap = true;
        var startButton = new Button
        {
            Text = path is null ? "C_reate" : "_Partition and format",
            Y = Pos.Bottom(infoView) + 1,
            IsDefault = true,
            ShadowStyle = null
        };
        var cancelButton = new Button
        {
            Text = "_Cancel",
            X = Pos.Right(startButton) + 1,
            Y = Pos.Top(startButton),
            ShadowStyle = null
        };
        dialog.Add(descriptionView, list, infoView, startButton, cancelButton);

        list.Accepting += (_, e) =>
        {
            e.Handled = true;
            if (cancellation is null && !isDone && list.SelectedItem is { } index && index >= 0 && index < rows.Count)
            {
                rows[index].Edit();
                error = null;
                UpdateDialog();
            }
        };
        startButton.Accepting += (_, e) =>
        {
            e.Handled = true;
            Start();
        };
        cancelButton.Accepting += (_, e) =>
        {
            e.Handled = true;
            if (cancellation is not null)
            {
                cancellation.Cancel();
            }
            else
            {
                App!.RequestStop(dialog);
            }
        };

        // the disk is written until it's stopped, so it's stopped first and the dialog stays open until then
        dialog.IsRunningChanging += (_, e) =>
        {
            if (!e.NewValue && cancellation is not null)
            {
                e.Cancel = true;
                cancellation.Cancel();
            }
        };

        UpdateDialog();
        list.SetFocus();
        App!.Run(dialog);
        return createdPath;

        void UpdateDialog()
        {
            var name = DiskFormatter.GetFileSystemInfo(format.FileSystem).Name;
            rows =
            [
                (FormatRow("Type", DiskFormatTexts.GetTitle(format.Layout)), EditLayout),
                (FormatRow("Size", DiskFormatTexts.FormatSize(format.Size)), EditSize),
                (FormatRow("File system", DiskFormatTexts.GetOption(format.FileSystem)), EditFileSystem)
            ];
            if (DiskCreator.GetDownload(format.FileSystem) is not null)
            {
                rows.Add((FormatRow("Download", format.Download ? "From Aminet" : "No, select a file"),
                    () => format = format with { Download = !format.Download }));
            }

            if (!format.IsDownloaded)
            {
                rows.Add((FormatRow("File", format.FileSystemPath.Length > 0 ? format.FileSystemPath
                    : format.FileSystem.IsFfs() && !format.FileSystem.HasLongFileNames() ? DiskCreator.FfsDefaultSource
                    : $"Select a file with {name}"), EditFile));
            }

            var selectedIndex = list.SelectedItem ?? 0;
            list.SetSource(new ObservableCollection<string>(rows.Select(row => row.Text)));
            list.SelectedItem = Math.Clamp(selectedIndex, 0, rows.Count - 1);
            list.Enabled = cancellation is null && !isDone;

            var problems = _diskCreator.GetProblems(format);
            List<string> messages;
            if (cancellation is not null || log.Count > 0)
            {
                // the last lines, when there isn't room for all of them
                messages = [.. log.TakeLast(Math.Max(1, infoView.Viewport.Height - 2))];
                messages.AddRange(new[] { status, error }.OfType<string>().Where(text => text.Length > 0));
            }
            else
            {
                messages = DiskPartitioner.GetProblems(format).Count == 0
                    ? [DiskFormatTexts.DescribePartitions(format)]
                    : [];
                messages.AddRange(problems);
                messages.AddRange(_diskCreator.GetWarnings(format).Select(warning => $"! {warning}"));
            }

            infoView.Text = string.Join("\n", messages);
            startButton.Enabled = cancellation is null && !isDone && problems.Count == 0;
            cancelButton.Text = isDone ? "_Close" : "_Cancel";
        }

        void EditLayout()
        {
            if (Choose("Type", DiskFormatTexts.Layouts.Select(DiskFormatTexts.GetTitle).ToList(),
                    DiskFormatTexts.Layouts.ToList().IndexOf(format.Layout)) is { } index)
            {
                format = format with { Layout = DiskFormatTexts.Layouts[index] };
            }
        }

        void EditSize()
        {
            if (AskText("Size in GB", DiskFormatTexts.FormatGigabytes(format.Size)) is not { } text)
            {
                return;
            }

            if (DiskFormatTexts.ParseGigabytes(text) is { } size)
            {
                format = format with { Size = size };
            }
            else
            {
                MessageBox.ErrorQuery(App!, "Error", $"'{text}' is not a size in GB.", "_OK");
            }
        }

        void EditFileSystem()
        {
            if (Choose("File system", DiskFormatTexts.FileSystems.Select(DiskFormatTexts.GetOption).ToList(),
                    DiskFormatTexts.FileSystems.ToList().IndexOf(format.FileSystem)) is { } index)
            {
                format = format with { FileSystem = DiskFormatTexts.FileSystems[index] };
            }
        }

        void EditFile()
        {
            // a file that is already selected can also be cleared
            var action = format.FileSystemPath.Length == 0
                ? 0
                : Choose("File system", ["Select another file", "Clear"], 0, format.FileSystemPath);
            if (action == 1)
            {
                format = format with { FileSystemPath = string.Empty };
            }
            else if (action == 0 && AskPath(ConfigurationFileType.FileSystem) is { } filePath)
            {
                format = format with { FileSystemPath = filePath };
            }
        }

        void Start()
        {
            if (cancellation is not null || isDone || _diskCreator.GetProblems(format).Count > 0)
            {
                return;
            }

            var startFormat = format;
            if (path is null)
            {
                if (AskSavePath("Create hard disk image", ConfigurationFileType.DiskImage) is not { } newPath)
                {
                    return;
                }

                var newName = Path.GetFileName(newPath);
                _ = RunAsync((progress, token) => _diskCreator.CreateAsync(newPath, startFormat, progress, token),
                    $"Creating {newName}", $"Creating the disk image is stopped. {newName} is deleted.",
                    "Creating the disk image failed", $"{newName} is created, partitioned and formatted.",
                    () => createdPath = Path.GetFullPath(newPath));
                return;
            }

            // last button is the default
            if (MessageBox.Query(App!, "Partition and format",
                    $"Everything on '{path}' is deleted.\nDo you want to partition and format it?",
                    "_Cancel", "_Partition and format") != 1)
            {
                return;
            }

            var name = Path.GetFileName(path);
            _ = RunAsync((progress, token) => _diskCreator.FormatAsync(path, startFormat, progress, token),
                $"Partitioning and formatting {name}", $"Partitioning is stopped. {name} is only partly formatted.",
                "Partitioning failed", $"{name} is partitioned and formatted.", () => { });
        }

        async Task RunAsync(Func<IProgress<string>, CancellationToken, Task> work, string busyStatus,
            string stoppedStatus, string failedStatus, string doneStatus, Action done)
        {
            using var tokenSource = new CancellationTokenSource();
            cancellation = tokenSource;
            log.Clear();
            status = busyStatus;
            error = null;
            UpdateDialog();

            var succeeded = false;
            try
            {
                await work(new InvokeProgress(line => App?.Invoke(() =>
                {
                    log.Add(line);
                    UpdateDialog();
                })), tokenSource.Token).ConfigureAwait(false);
                succeeded = true;
            }
            catch (OperationCanceledException)
            {
                status = stoppedStatus;
            }
            catch (IOException e)
            {
                status = failedStatus;
                error = e.Message;
            }

            App?.Invoke(() =>
            {
                cancellation = null;
                if (succeeded)
                {
                    done();
                    isDone = true;
                    status = doneStatus;
                    cancelButton.SetFocus();
                }

                UpdateDialog();
            });
        }
    }

    private static string FormatRow(string title, string value) => $"{title,-12} {value}";

    private void Change(Action change)
    {
        change();
        Update();
    }

    private const int SettingTitleWidth = 16;

    /// <summary>
    /// Row in the list of settings.
    /// </summary>
    private record Setting(string Title, string Value, Action Edit)
    {
        public override string ToString() => $"{Title,-SettingTitleWidth} {Value}";
    }
}
