using System.Collections.ObjectModel;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.DataSets;
using HstWbInstaller.Core.Disks;
using HstWbInstaller.Core.Installation;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// What to install and the disk to install it to, and how to partition and format a disk.
/// </summary>
public class InstallView : PageView
{
    private readonly Installer _installer;
    private readonly DataLibrary _library;
    private readonly ListView _settingList;
    private readonly View _messageView;
    private readonly Button _installButton;
    private readonly Button _diskButton;
    private readonly Label _statusLabel;
    private readonly List<string> _log = [];

    private string? _refreshError;
    private DiskFormat? _format;

    public InstallView(Installer installer, DataLibrary library) : base(
        "Install",
        "Install Amiga OS or packages to a configuration.")
    {
        _installer = installer;
        _library = library;

        _settingList = new ListView
        {
            Y = Pos.Bottom(DescriptionView) + 1,
            Width = Dim.Fill(),
            Height = 3
        };
        _settingList.Accepting += (_, e) =>
        {
            e.Handled = true;
            SelectSetting(_settingList.SelectedItem ?? 0);
        };

        _installButton = new Button
        {
            Text = "_Install",
            Y = Pos.Bottom(_settingList) + 1,
            ShadowStyle = null
        };
        _installButton.Accepting += (_, e) =>
        {
            e.Handled = true;
            if (_installer.IsInstalling)
            {
                _ = _installer.StopAsync();
            }
            else
            {
                Install();
            }
        };

        _diskButton = new Button
        {
            Text = "_Partition disk",
            X = Pos.Right(_installButton) + 2,
            Y = Pos.Top(_installButton),
            ShadowStyle = null
        };
        _diskButton.Accepting += (_, e) =>
        {
            e.Handled = true;
            ShowDiskDialog();
        };

        _messageView = new View
        {
            Y = Pos.Bottom(_installButton) + 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1)
        };
        _messageView.TextFormatter.WordWrap = true;

        _statusLabel = new Label
        {
            Y = Pos.AnchorEnd(1),
            Width = Dim.Fill(),
            Height = 1
        };

        Add(_settingList, _installButton, _diskButton, _messageView, _statusLabel);

        // scripts, configurations and the disk can have changed since the page was shown last
        VisibleChanged += (_, _) =>
        {
            if (Visible && !_installer.IsInstalling)
            {
                Refresh();
                _ = _library.EnsureScannedAsync();
            }
        };
        _library.Scanned += () => App?.Invoke(Update);
    }

    public bool IsInstalling => _installer.IsInstalling;

    /// <summary>
    /// Ask to stop, if it's installing or formatting. Returns true when nothing is being done.
    /// </summary>
    public bool ConfirmStop()
    {
        if (!_installer.IsInstalling)
        {
            return true;
        }

        // last button is the default
        if (MessageBox.Query(App!, "Installing",
                "Do you want to stop?\nThe disk is then only partly installed or formatted.",
                "_Cancel", "_Stop") != 1)
        {
            return false;
        }

        _installer.StopAsync().GetAwaiter().GetResult();
        return true;
    }

    private void Refresh()
    {
        ClearResult();
        _refreshError = null;
        try
        {
            _installer.Refresh();
        }
        catch (IOException e)
        {
            _refreshError = e.Message;
        }

        Update();
    }

    private void Update()
    {
        var selectedIndex = _settingList.SelectedItem ?? 0;
        List<string> settings =
        [
            FormatSetting("Install", _installer.Script?.Title ?? "No install scripts"),
            FormatSetting("Configuration", _installer.ConfigurationName ?? "No saved configurations"),
            FormatSetting("Disk", _installer.Disk?.Path ?? "No hard disk images")
        ];
        settings.AddRange((_installer.Script?.Options ?? []).Select(option =>
            FormatSetting(option.Title, option.Choices[_installer.GetChoiceIndex(option)].Title)));

        _settingList.SetSource(new ObservableCollection<string>(settings));
        _settingList.Height = settings.Count;
        _settingList.SelectedItem = Math.Clamp(selectedIndex, 0, settings.Count - 1);
        _settingList.Enabled = !_installer.IsInstalling;
        _installButton.Text = _installer.IsInstalling ? "_Cancel" : "_Install";
        _installButton.Enabled = _installer.IsInstalling || _installer.CanInstall;
        _diskButton.Enabled = !_installer.IsInstalling;
        UpdateMessages();
    }

    private void UpdateMessages()
    {
        if (_log.Count > 0 || _installer.IsInstalling)
        {
            // the last lines, when there isn't room for all of them
            _messageView.Text = string.Join("\n", _log.TakeLast(Math.Max(1, _messageView.Viewport.Height)));
            return;
        }

        List<string> messages = _refreshError is null ? [] : [_refreshError];
        messages.AddRange(_installer.GetProblems());
        messages.AddRange(_installer.GetWarnings().Select(warning => $"! {warning}"));
        _messageView.Text = string.Join("\n", messages);
    }

    private static string FormatSetting(string title, string value) => $"{title,-16} {value}";

    private void SelectSetting(int setting)
    {
        if (_installer.IsInstalling)
        {
            return;
        }

        switch (setting)
        {
            case 0:
                Select("Install", _installer.Scripts.Select(script => script.Title).ToList(),
                    _installer.Scripts.ToList().FindIndex(script => script == _installer.Script),
                    _installer.SelectScript);
                break;
            case 1:
                Select("Configuration", _installer.ConfigurationNames,
                    _installer.ConfigurationNames.ToList().FindIndex(name => name == _installer.ConfigurationName),
                    index => _installer.SelectConfiguration(_installer.ConfigurationNames[index]));
                break;
            case 2:
                Select("Disk", _installer.Disks.Select(disk => disk.Path).ToList(),
                    _installer.Disks.ToList().FindIndex(disk => disk == _installer.Disk), _installer.SelectDisk);
                break;
            default:
                var option = _installer.Script!.Options[setting - 3];
                Select(option.Title, option.Choices.Select(choice => choice.Title).ToList(),
                    _installer.GetChoiceIndex(option), index => _installer.SelectChoice(option, index));
                break;
        }
    }

    private void Select(string title, IReadOnlyList<string> options, int selectedIndex, Action<int> select)
    {
        if (options.Count == 0 || Choose(title, options, selectedIndex) is not { } index)
        {
            return;
        }

        string? error = null;
        try
        {
            select(index);
        }
        catch (IOException e)
        {
            error = e.Message;
        }

        ClearResult();
        Update();
        if (error is not null)
        {
            ShowError(error);
        }
    }

    private void Install()
    {
        if (!_installer.CanInstall)
        {
            return;
        }

        // last button is the default
        if (_installer.Target?.SystemPartition is { HasFiles: true } partition &&
            MessageBox.Query(App!, "Disk has files",
                $"There are already files on {partition.DeviceName}. Do you want to install\n" +
                "to it and replace the files with the same names?",
                "_Cancel", "_Install") != 1)
        {
            return;
        }

        _ = InstallAsync();
    }

    private Task InstallAsync()
    {
        var title = _installer.Script!.Title;
        return RunAsync(log => _installer.InstallAsync(log), $"Installing {title}",
            $"{title} is installed. Run the configuration to start it.",
            "The installation is stopped. The disk is only partly installed.",
            "The installation failed");
    }

    /// <summary>
    /// Show how a disk is partitioned and formatted, and let the user change it and create or partition a disk.
    /// </summary>
    private void ShowDiskDialog()
    {
        if (_installer.IsInstalling)
        {
            return;
        }

        var format = _format ?? _installer.GetDefaultFormat();
        using var dialog = new Dialog { Title = "Partition and format", Width = Dim.Percent(80) };
        var list = new ListView { Width = Dim.Fill(), Height = 3 };
        var infoView = new View { Y = Pos.Bottom(list) + 1, Width = Dim.Fill(), Height = 8 };
        infoView.TextFormatter.WordWrap = true;

        // last button is the default
        var formatButton = new Button { Text = "_Partition and format" };
        var createButton = new Button { Text = "C_reate disk" };
        dialog.Add(list, infoView);
        dialog.AddButton(new Button { Text = "_Cancel" });
        dialog.AddButton(formatButton);
        dialog.AddButton(createButton);

        UpdateDialog();
        list.Accepting += (_, e) =>
        {
            e.Handled = true;
            switch (list.SelectedItem ?? 0)
            {
                case 0:
                    if (Choose("Type", DiskFormatTexts.Layouts.Select(DiskFormatTexts.GetTitle).ToList(),
                            DiskFormatTexts.Layouts.ToList().IndexOf(format.Layout)) is { } layout)
                    {
                        format = format with { Layout = DiskFormatTexts.Layouts[layout] };
                    }

                    break;
                case 1:
                    if (AskText("Size in GB", (format.Size / DiskPartitioner.Gigabyte).ToString()) is { } text &&
                        long.TryParse(text.Trim(), out var size) && size > 0)
                    {
                        format = format with { Size = size * DiskPartitioner.Gigabyte };
                    }

                    break;
                default:
                    if (Choose("File system", DiskFormatTexts.FileSystems.Select(DiskFormatTexts.GetTitle).ToList(),
                            DiskFormatTexts.FileSystems.ToList().IndexOf(format.FileSystem)) is { } fileSystem)
                    {
                        format = format with { FileSystem = DiskFormatTexts.FileSystems[fileSystem] };
                    }

                    break;
            }

            _format = format;
            UpdateDialog();
        };

        list.SetFocus();
        App!.Run(dialog);

        switch (dialog.Result)
        {
            case 1:
                FormatDisk(format);
                break;
            case 2:
                CreateDisk(format);
                break;
        }

        return;

        void UpdateDialog()
        {
            var selectedIndex = list.SelectedItem ?? 0;
            list.SetSource(new ObservableCollection<string>(
            [
                FormatSetting("Type", DiskFormatTexts.GetTitle(format.Layout)),
                FormatSetting("Size", DiskFormatTexts.FormatSize(format.Size)),
                FormatSetting("File system", DiskFormatTexts.GetTitle(format.FileSystem))
            ]));
            list.SelectedItem = selectedIndex;

            var problems = _installer.GetFormatProblems(format);
            List<string> messages = DiskPartitioner.GetProblems(format).Count == 0
                ? [DiskFormatTexts.DescribePartitions(format)]
                : [];
            messages.AddRange(problems);
            messages.AddRange(_installer.GetFormatWarnings(format).Select(warning => $"! {warning}"));
            infoView.Text = string.Join("\n", messages);
            formatButton.Enabled = problems.Count == 0 && _installer.CanFormatDisk;
            createButton.Enabled = problems.Count == 0 && _installer.CanCreateDisk;
        }
    }

    private void CreateDisk(DiskFormat format)
    {
        if (AskSavePath("Create hard disk image", ConfigurationFileType.DiskImage) is not { } path)
        {
            return;
        }

        var name = Path.GetFileName(path);
        _ = RunAsync(log => _installer.CreateDiskAsync(path, format, log), $"Creating {name}",
            $"{name} is created and added to the configuration.",
            $"Creating the disk image is stopped. {name} is deleted.",
            "Creating the disk image failed");
    }

    private void FormatDisk(DiskFormat format)
    {
        var path = _installer.Disk!.Path;

        // last button is the default
        if (MessageBox.Query(App!, "Partition and format",
                $"Everything on '{path}' is deleted.\nDo you want to partition and format it?",
                "_Cancel", "_Partition and format") != 1)
        {
            return;
        }

        var name = Path.GetFileName(path);
        _ = RunAsync(log => _installer.FormatDiskAsync(format, log), $"Partitioning and formatting {name}",
            $"{name} is partitioned and formatted.",
            $"Partitioning is stopped. {name} is only partly formatted.",
            "Partitioning failed");
    }

    /// <summary>
    /// Run work on the selected disk, and show its log and status.
    /// </summary>
    private async Task RunAsync(Func<IProgress<string>, Task> work, string busyStatus, string doneStatus,
        string stoppedStatus, string failedStatus)
    {
        ClearResult();

        var task = work(new InvokeProgress(line => App?.Invoke(() =>
        {
            _log.Add(line);
            UpdateMessages();
        })));
        _statusLabel.Text = busyStatus;
        Update();

        string status;
        string? error = null;
        try
        {
            await task.ConfigureAwait(false);
            status = doneStatus;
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
            _statusLabel.Text = status;
            Update();
            if (error is not null)
            {
                ShowError(error);
            }
        });
    }

    private void ClearResult()
    {
        _log.Clear();
        _statusLabel.Text = string.Empty;
    }

    private void ShowError(string message) => MessageBox.ErrorQuery(App!, "Error", message, "_OK");

    private class InvokeProgress(Action<string> report) : IProgress<string>
    {
        public void Report(string value) => report(value);
    }
}
