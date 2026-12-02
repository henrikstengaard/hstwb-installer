using System.Collections.ObjectModel;
using HstWbInstaller.Core.DataSets;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace HstWbInstaller.Tui.Views;

/// <summary>
/// Directories to scan and a tree of the data sets found in them.
/// </summary>
public class DataView : PageView
{
    private readonly DataLibrary _library;
    private readonly ListView _directoryList;
    private readonly Button _scanButton;
    private readonly CheckBox _onlyMatchingCheckBox;
    private readonly TreeView _tree;
    private readonly Label _statusLabel;

    // nodes the user has expanded or collapsed, kept when the tree is built again
    private readonly Dictionary<string, bool> _expandedNodes = [];

    private IReadOnlyList<(DataSet DataSet, DataTreeNode Node)> _dataSets;
    private IReadOnlyList<string> _scanErrors;
    private string? _settingsError;
    private CancellationTokenSource? _scanCancellation;
    private bool _isScanStarted;

    public DataView(DataLibrary library) : base("Data", "Set up Amiga OS and Kickstart rom sources and emulators.")
    {
        _library = library;
        _settingsError = library.SettingsError;

        var loadResult = library.LoadDataSets();
        _dataSets = loadResult.DataSets.Select(dataSet => (dataSet, DataTreeNode.Create(dataSet))).ToList();
        _scanErrors = loadResult.Errors;

        var directoriesLabel = new Label { Text = "Directories:", Y = Pos.Bottom(DescriptionView) + 1 };
        var addButton = CreateButton("_Add", directoriesLabel, AddDirectory);
        var removeButton = CreateButton("_Remove", addButton, RemoveDirectory);
        _scanButton = CreateButton("_Scan", removeButton, ToggleScan);

        _directoryList = new ListView
        {
            Y = Pos.Bottom(directoriesLabel),
            Width = Dim.Fill(),
            Height = 3
        };

        _onlyMatchingCheckBox = new CheckBox
        {
            Text = "_Only show matching sets",
            Y = Pos.Bottom(_directoryList) + 1
        };
        _onlyMatchingCheckBox.ValueChanged += (_, _) => UpdateTree();

        _tree = new TreeView
        {
            Y = Pos.Bottom(_onlyMatchingCheckBox),
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
            MultiSelect = false,
            ColorGetter = GetScheme
        };
        _tree.Accepted += (_, _) => ToggleSelectedNode();
        _tree.MouseEvent += (_, e) =>
        {
            // the tree itself only expands and collapses when the + or - symbol is clicked
            if (e.Flags.HasFlag(MouseFlags.LeftButtonClicked) && e.Position is { } position &&
                _tree.GetObjectOnRow(position.Y) is { } node)
            {
                e.Handled = true;
                _tree.SetFocus();
                _tree.SelectedObject = node;
                ToggleSelectedNode();
            }
        };

        _statusLabel = new Label
        {
            Y = Pos.AnchorEnd(1),
            Width = Dim.Fill(),
            Height = 1
        };

        Add(directoriesLabel, addButton, removeButton, _scanButton, _directoryList, _onlyMatchingCheckBox, _tree,
            _statusLabel);

        UpdateDirectories();
        UpdateTree();

        VisibleChanged += (_, _) =>
        {
            // scan when the page is shown the first time
            if (Visible && App is not null && !_isScanStarted)
            {
                StartScan();
            }
        };
    }

    private static Button CreateButton(string text, View previous, Action action)
    {
        var button = new Button
        {
            Text = text,
            X = Pos.Right(previous) + 1,
            Y = Pos.Top(previous),
            ShadowStyle = null
        };
        button.Accepting += (_, e) =>
        {
            e.Handled = true;
            action();
        };
        return button;
    }

    private void AddDirectory()
    {
        using var dialog = new OpenDialog
        {
            Title = "Add directory",
            OpenMode = OpenMode.Directory,
            MustExist = true
        };
        App!.Run(dialog);

        if (!dialog.Canceled && dialog.FilePaths.Count > 0)
        {
            ChangeDirectories(() => _library.AddDirectories(dialog.FilePaths));
        }
    }

    private void RemoveDirectory()
    {
        if (_directoryList.SelectedItem is { } index && index >= 0 && index < _library.Directories.Count)
        {
            ChangeDirectories(() => _library.RemoveDirectory(_library.Directories[index]));
        }
    }

    private void ChangeDirectories(Action change)
    {
        try
        {
            change();
            _settingsError = null;
        }
        catch (IOException e)
        {
            _settingsError = e.Message;
        }

        UpdateDirectories();
        UpdateTree();
        StartScan();
    }

    private void UpdateDirectories()
    {
        _directoryList.SetSource(new ObservableCollection<string>(_library.Directories));
        if (_library.Directories.Count > 0)
        {
            _directoryList.SelectedItem = 0;
        }
    }

    private void ToggleScan()
    {
        if (_scanCancellation is null)
        {
            StartScan();
            return;
        }

        _scanCancellation.Cancel();
        EndScan("Scan cancelled. Scan again to update the sets.");
    }

    private void StartScan()
    {
        _isScanStarted = true;

        // a new scan replaces the current one, for example when a directory is added while scanning
        _scanCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _scanCancellation = cancellation;
        _scanButton.Text = "_Cancel";
        _statusLabel.Text = "Scanning...";

        _ = ScanAsync(cancellation);
    }

    private async Task ScanAsync(CancellationTokenSource cancellation)
    {
        var progress = new InvokeProgress(value => InvokeIfCurrent(cancellation, () =>
            _statusLabel.Text = value.TotalFiles == 0
                ? "Searching for files..."
                : $"Scanning {value.ScannedFiles + 1} of {value.TotalFiles}: {Path.GetFileName(value.Path)}"));

        try
        {
            var result = await _library.ScanAsync(progress, cancellation.Token).ConfigureAwait(false);
            InvokeIfCurrent(cancellation, () => ShowResult(result));
        }
        catch (OperationCanceledException)
        {
            // keep the sets from the last scan
        }
        finally
        {
            cancellation.Dispose();
        }
    }

    /// <summary>
    /// Run an action in the main loop, unless the scan is cancelled or replaced by a new one.
    /// </summary>
    private void InvokeIfCurrent(CancellationTokenSource cancellation, Action action) =>
        App?.Invoke(() =>
        {
            if (_scanCancellation == cancellation)
            {
                action();
            }
        });

    private void ShowResult(DataLibraryScanResult result)
    {
        _dataSets = result.Matches.Select(match => (match.DataSet, DataTreeNode.Create(match))).ToList();
        _scanErrors = result.Errors;

        EndScan($"{_dataSets.Count(dataSet => IsMatching(dataSet.Node))} of {_dataSets.Count} sets match.");
        UpdateTree();
    }

    private void EndScan(string status)
    {
        _scanCancellation = null;
        _scanButton.Text = "_Scan";
        _statusLabel.Text = status;
    }

    private static bool IsMatching(DataTreeNode node) => node.Status is DataTreeStatus.Valid or DataTreeStatus.Warning;

    private void UpdateTree()
    {
        foreach (var node in GetNodes(_tree.Objects ?? []))
        {
            _expandedNodes[node.Key] = _tree.IsExpanded(node);
        }

        var selectedKey = (_tree.SelectedObject as DataTreeNode)?.Key;
        var showOnlyMatching = _onlyMatchingCheckBox.Value == CheckState.Checked;

        var roots = _dataSets
            .Where(dataSet => !showOnlyMatching || IsMatching(dataSet.Node))
            .GroupBy(dataSet => dataSet.DataSet.Type)
            .OrderBy(group => group.Key)
            .Select(group => DataTreeNode.CreateGroup(group.Key, group
                .OrderBy(dataSet => dataSet.DataSet.Title, StringComparer.CurrentCultureIgnoreCase)
                .Select(dataSet => dataSet.Node)))
            .ToList();

        IReadOnlyList<string> errors = _settingsError is null ? _scanErrors : [_settingsError, .. _scanErrors];
        if (errors.Count > 0)
        {
            roots.Insert(0, DataTreeNode.CreateErrors(errors));
        }

        _tree.ClearObjects();
        _tree.AddObjects(roots);

        // parents come before their children, which can only be expanded when the parent is
        foreach (var node in GetNodes(roots))
        {
            if (_expandedNodes.GetValueOrDefault(node.Key, node.Key.StartsWith("group/")))
            {
                _tree.Expand(node);
            }
        }

        _tree.SelectedObject = GetNodes(roots).FirstOrDefault(node => node.Key == selectedKey) ?? roots.FirstOrDefault();
        _tree.SetNeedsDraw();
    }

    private static IEnumerable<DataTreeNode> GetNodes(IEnumerable<ITreeNode> nodes) =>
        nodes.OfType<DataTreeNode>().SelectMany(node => GetNodes(node.Children).Prepend(node));

    private void ToggleSelectedNode()
    {
        if (_tree.SelectedObject is { } node)
        {
            _tree.Toggle(node);
        }
    }

    private Scheme? GetScheme(ITreeNode node)
    {
        ColorName16? color = (node as DataTreeNode)?.Status switch
        {
            DataTreeStatus.Valid => ColorName16.BrightGreen,
            DataTreeStatus.Warning => ColorName16.BrightYellow,
            DataTreeStatus.Error => ColorName16.BrightRed,
            _ => null
        };
        if (color is null)
        {
            return null;
        }

        var scheme = _tree.GetScheme();
        return new Scheme(scheme) { Normal = new Attribute(new Color(color.Value), scheme.Normal.Background) };
    }

    private class InvokeProgress(Action<ScanProgress> report) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => report(value);
    }
}
