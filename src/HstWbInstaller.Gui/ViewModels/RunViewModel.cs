using System.Reactive;
using HstWbInstaller.Core.Configurations;
using HstWbInstaller.Core.Emulators;
using HstWbInstaller.Gui.Controls;
using ReactiveUI;
using ReactiveUI.Reactive;

namespace HstWbInstaller.Gui.ViewModels;

/// <summary>
/// Saved configuration to run and the emulator to run it in.
/// </summary>
public class RunViewModel : ViewModelBase
{
    private readonly ConfigurationRunner _runner;
    private readonly ConfigurationEditor _editor;
    private readonly IDialogs _dialogs;

    private string? _errorText;
    private string _statusText = string.Empty;

    public RunViewModel(ConfigurationRunner runner, ConfigurationEditor editor, IDialogs dialogs)
    {
        _runner = runner;
        _editor = editor;
        _dialogs = dialogs;

        SelectConfigurationCommand = ReactiveCommand.Create<int>(index =>
        {
            var name = _runner.ConfigurationNames[index];
            Change(() => _runner.SelectConfiguration(name));
        });
        SelectEmulatorCommand = ReactiveCommand.Create<int>(index =>
        {
            var path = _runner.Emulators[index].Path;
            Change(() => _runner.SelectEmulator(path));
        });
        BrowseEmulatorCommand = ReactiveCommand.CreateFromTask(BrowseEmulatorAsync);
        RunCommand = ReactiveCommand.CreateFromTask(RunAsync, this.WhenAnyValue(x => x.CanRun));
    }

    public OptionList Configurations { get; private set; } = OptionList.Empty;
    public bool HasConfigurations => Configurations.Options.Count > 0;

    public OptionList Emulators { get; private set; } = OptionList.Empty;
    public bool HasEmulators => Emulators.Options.Count > 0;
    public string? EmulatorPath => _runner.Emulator?.Path;

    public bool CanRun => _runner.CanRun;

    public string WarningText { get; private set; } = string.Empty;

    public string? ErrorText
    {
        get => _errorText;
        private set => this.RaiseAndSetIfChanged(ref _errorText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    public ReactiveCommand<int, Unit> SelectConfigurationCommand { get; }
    public ReactiveCommand<int, Unit> SelectEmulatorCommand { get; }
    public ReactiveCommand<Unit, Unit> BrowseEmulatorCommand { get; }
    public ReactiveCommand<Unit, Unit> RunCommand { get; }

    /// <summary>
    /// Find emulators and configurations, which can have changed since the page was shown last.
    /// </summary>
    public void OnShown() => Change(_runner.Refresh);

    private async Task BrowseEmulatorAsync()
    {
        if (await _dialogs.PickFileAsync(ConfigurationFileType.Emulator) is { } path)
        {
            Change(() => _runner.SelectEmulator(path));
        }
    }

    private async Task RunAsync()
    {
        ErrorText = null;

        if (_runner.HasUnsavedChanges)
        {
            var answer = await _dialogs.AskAsync("Unsaved changes",
                $"Do you want to save the changes in '{_editor.Name}' before it's run?",
                "Save and run", "Run without changes", "Cancel");
            if (answer is not (0 or 1))
            {
                return;
            }

            // it's selected again after saving, as the name can be one of the changes
            if (answer == 0 && !Change(() =>
                {
                    _editor.Save();
                    _runner.Refresh();
                }))
            {
                return;
            }
        }

        var emulatorName = _runner.Emulator?.Name;
        try
        {
            var run = _runner.RunAsync();
            StatusText = $"Running '{_runner.ConfigurationName}' in {emulatorName}";
            RefreshProperties();

            var exitCode = await run;
            StatusText = exitCode == 0 ? $"{emulatorName} has exited" : $"{emulatorName} has exited with code {exitCode}";
        }
        catch (IOException e)
        {
            StatusText = string.Empty;
            ErrorText = e.Message;
        }

        RefreshProperties();
    }

    /// <summary>
    /// Change what is selected. Returns false, if it fails.
    /// </summary>
    private bool Change(Action change)
    {
        ErrorText = null;
        try
        {
            change();
        }
        catch (IOException e)
        {
            ErrorText = e.Message;
        }

        // also when it fails, as the list then has another option selected
        Configurations = new OptionList(_runner.ConfigurationNames,
            _runner.ConfigurationName is { } name ? _runner.ConfigurationNames.ToList().IndexOf(name) : -1);
        Emulators = new OptionList(_runner.GetEmulatorNames(),
            _runner.Emulator is { } emulator ? _runner.Emulators.ToList().IndexOf(emulator) : -1);

        var isChanged = ErrorText is null;
        WarningText = string.Empty;
        try
        {
            WarningText = string.Join(Environment.NewLine, _runner.GetWarnings());
        }
        catch (IOException e)
        {
            ErrorText ??= e.Message;
        }

        RefreshProperties();
        return isChanged;
    }

    private void RefreshProperties()
    {
        string[] properties =
        [
            nameof(Configurations), nameof(HasConfigurations), nameof(Emulators), nameof(HasEmulators),
            nameof(EmulatorPath), nameof(CanRun), nameof(WarningText)
        ];
        foreach (var property in properties)
        {
            this.RaisePropertyChanged(property);
        }
    }
}
