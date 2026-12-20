using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using HstWbInstaller.Core.Disks;

namespace HstWbInstaller.Gui.Controls;

/// <summary>
/// Bar with the parts of a partition table, each as wide as its share of the table, like Hst Imager shows them.
/// A partition table inside a partition is a bar below the partition, with the same width as it.
/// Colors are defined in App.axaml by the style class disk-part, together with table, partition or unallocated.
/// </summary>
public class DiskPartitionBar : Grid
{
    /// <summary>
    /// Smallest width of a part, so a small partition can still be seen and FAT32 fits in it.
    /// </summary>
    private const double MinPartWidth = 52;

    public static readonly StyledProperty<DiskOverviewTable?> TableProperty =
        AvaloniaProperty.Register<DiskPartitionBar, DiskOverviewTable?>(nameof(Table));

    public DiskPartitionBar()
    {
        ColumnSpacing = 4;
        RowSpacing = 4;
        RowDefinitions = new RowDefinitions("Auto,Auto");
    }

    public DiskOverviewTable? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TableProperty)
        {
            Update();
        }
    }

    private void Update()
    {
        Children.Clear();
        ColumnDefinitions.Clear();
        if (Table is not { } table)
        {
            return;
        }

        foreach (var part in table.Parts)
        {
            ColumnDefinitions.Add(new ColumnDefinition(new GridLength(Math.Max(part.Percent, 0.01), GridUnitType.Star))
            {
                MinWidth = GetMinWidth(part)
            });

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = part.Name });
            if (part.Type != DiskOverviewPartType.PartitionTable)
            {
                text.Children.Add(new TextBlock { Text = DiskFormatTexts.FormatPartSize(part.Size) });
            }

            var border = new Border { Child = text };
            border.Classes.Add("disk-part");
            border.Classes.Add(part.Type switch
            {
                DiskOverviewPartType.PartitionTable => "table",
                DiskOverviewPartType.Partition => "partition",
                _ => "unallocated"
            });
            var number = part.Number is { } partitionNumber ? $"Partition {partitionNumber}: " : string.Empty;
            var description = number + DiskFormatTexts.DescribePart(part);
            ToolTip.SetTip(border, description);
            AutomationProperties.SetName(border, description);
            SetColumn(border, ColumnDefinitions.Count - 1);
            Children.Add(border);

            if (part.Table is { } nestedTable)
            {
                var title = new TextBlock { Text = nestedTable.Title };
                title.Classes.Add("detail");
                var nested = new StackPanel
                {
                    Spacing = 2,
                    Children = { title, new DiskPartitionBar { Table = nestedTable } }
                };
                SetColumn(nested, ColumnDefinitions.Count - 1);
                SetRow(nested, 1);
                Children.Add(nested);
            }
        }
    }

    /// <summary>
    /// A partition is at least as wide as the parts of the partition table inside it.
    /// </summary>
    private double GetMinWidth(DiskOverviewPart part) => part.Table is { Parts.Count: > 0 } table
        ? table.Parts.Sum(GetMinWidth) + (table.Parts.Count - 1) * ColumnSpacing
        : MinPartWidth;
}
