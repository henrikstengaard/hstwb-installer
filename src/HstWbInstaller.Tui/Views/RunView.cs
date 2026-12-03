using System.Collections.ObjectModel;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Emulators;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Saved configuration to run and the emulator to run it in.
/// </summary>
public class RunView : PageView
{
    private readonly ConfigurationRunner _runner;
    private readonly ConfigurationEditor _editor;
    private readonly ListView _settingList;
    private readonly View _messageView;
    private readonly Button _runButton;
    private readonly Label _statusLabel;

    private string? _refreshError;

    public RunView(ConfigurationRunner runner, ConfigurationEditor editor) : base(
        "Run",
        "Run a configuration in an Amiga emulator.")
    {
        _runner = runner;
        _editor = editor;

        _settingList = new ListView
        {
            Y = Pos.Bottom(DescriptionView) + 1,
            Width = Dim.Fill(),
            Height = 2
        };
        _settingList.Accepting += (_, e) =>
        {
            e.Handled = true;
            if (_settingList.SelectedItem == 0)
            {
                SelectConfiguration();
            }
            else
            {
                SelectEmulator();
            }
        };

        _runButton = new Button
        {
            Text = "_Run",
            Y = Pos.Bottom(_settingList) + 1,
            ShadowStyle = null
        };
        _runButton.Accepting += (_, e) =>
        {
            e.Handled = true;
            Run();
        };

        _messageView = new View
        {
            Y = Pos.Bottom(_runButton) + 1,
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

        Add(_settingList, _runButton, _messageView, _statusLabel);

        // configurations and emulators can have changed since the page was shown last
        VisibleChanged += (_, _) =>
        {
            if (Visible)
            {
                Refresh();
            }
        };
    }

    private void Refresh()
    {
        _refreshError = null;
        try
        {
            _runner.Refresh();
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
        _settingList.SetSource(new ObservableCollection<string>(
        [
            $"{"Configuration",-16} {_runner.ConfigurationName ?? "No saved configurations"}",
            $"{"Emulator",-16} {GetEmulatorName() ?? "No emulators found"}"
        ]));
        _settingList.SelectedItem = Math.Max(0, selectedIndex);
        _runButton.Enabled = _runner.CanRun;

        List<string> messages = [];
        if (_refreshError is not null)
        {
            messages.Add(_refreshError);
        }
        else if (_runner.ConfigurationName is null)
        {
            messages.Add("Create a configuration on the Configuration page and save it.");
        }

        if (_runner.Emulator is null)
        {
            messages.Add("Install WinUAE or FS-UAE, or select where it is.");
        }

        try
        {
            messages.AddRange(_runner.GetWarnings().Select(warning => $"! {warning}"));
        }
        catch (IOException e)
        {
            messages.Add(e.Message);
        }

        _messageView.Text = string.Join("\n", messages);
    }

    private string? GetEmulatorName() => _runner.Emulator is { } emulator
        ? _runner.GetEmulatorNames()[_runner.Emulators.ToList().IndexOf(emulator)]
        : null;

    private void SelectConfiguration()
    {
        var names = _runner.ConfigurationNames;
        if (names.Count > 0 && Choose("Configuration", names, names.ToList().IndexOf(_runner.ConfigurationName!)) is
                { } index)
        {
            Try(() => _runner.SelectConfiguration(names[index]));
        }
    }

    private void SelectEmulator()
    {
        var emulators = _runner.Emulators;
        var selectedIndex = _runner.Emulator is { } emulator ? emulators.ToList().IndexOf(emulator) : 0;
        if (Choose("Emulator", [.. _runner.GetEmulatorNames(), "Select another file..."], selectedIndex,
                _runner.Emulator?.Path) is not { } index)
        {
            return;
        }

        if ((index < emulators.Count ? emulators[index].Path : AskPath(ConfigurationFileType.Emulator)) is { } path)
        {
            Try(() => _runner.SelectEmulator(path));
        }
    }

    private void Run()
    {
        if (!_runner.CanRun)
        {
            return;
        }

        if (_runner.HasUnsavedChanges)
        {
            // last button is the default
            var answer = MessageBox.Query(App!, "Unsaved changes",
                $"Do you want to save the changes in\n'{_editor.Name}' before it's run?",
                "_Cancel", "Run _without changes", "_Save and run");
            if (answer is not (1 or 2))
            {
                return;
            }

            // it's selected again after saving, as the name can be one of the changes
            if (answer == 2 && !Try(() =>
                {
                    _editor.Save();
                    _runner.Refresh();
                }))
            {
                return;
            }
        }

        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        var emulatorName = _runner.Emulator?.Name;
        var run = _runner.RunAsync();
        _statusLabel.Text = $"Running '{_runner.ConfigurationName}' in {emulatorName}";
        Update();

        string status;
        string? error = null;
        try
        {
            var exitCode = await run.ConfigureAwait(false);
            status = exitCode == 0 ? $"{emulatorName} has exited" : $"{emulatorName} has exited with code {exitCode}";
        }
        catch (IOException e)
        {
            status = string.Empty;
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

    private bool Try(Action action)
    {
        string? error = null;
        try
        {
            action();
        }
        catch (IOException e)
        {
            error = e.Message;
        }

        Update();
        if (error is null)
        {
            return true;
        }

        ShowError(error);
        return false;
    }

    private void ShowError(string message) => MessageBox.ErrorQuery(App!, "Error", message, "_OK");
}
