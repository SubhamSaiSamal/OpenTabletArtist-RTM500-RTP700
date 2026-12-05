using Avalonia;
using Avalonia.Controls;

namespace OpenTabletArtist.Controls;

/// <summary>
/// Lays visible children into <see cref="Columns"/> equal-width columns where each row sizes
/// dynamically to its own tallest child (unlike <c>UniformGrid</c>, which stretches every row in
/// the grid to match the single tallest child).
/// </summary>
public sealed class DynamicColumnsPanel : Panel
{
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<DynamicColumnsPanel, int>(nameof(Columns), 2);

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<DynamicColumnsPanel, double>(nameof(ColumnSpacing), 0);

    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<DynamicColumnsPanel, double>(nameof(RowSpacing), 0);

    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    static DynamicColumnsPanel() =>
        AffectsMeasure<DynamicColumnsPanel>(ColumnsProperty, ColumnSpacingProperty, RowSpacingProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        var items = VisibleChildren();
        int cols = Math.Max(1, Columns);
        if (items.Count == 0) return new Size(0, 0);

        double colSpacing = Math.Max(0, ColumnSpacing);
        double rowSpacing = Math.Max(0, RowSpacing);
        bool unbounded = double.IsInfinity(availableSize.Width);
        double colWidth = unbounded
            ? double.PositiveInfinity
            : Math.Max(0, (availableSize.Width - (cols - 1) * colSpacing) / cols);

        double maxDesiredColWidth = 0;
        double totalHeight = 0;
        int rows = (items.Count + cols - 1) / cols;

        for (int r = 0; r < rows; r++)
        {
            double rowHeight = 0;
            int start = r * cols;
            int end = Math.Min(items.Count, start + cols);
            for (int i = start; i < end; i++)
            {
                items[i].Measure(new Size(colWidth, double.PositiveInfinity));
                maxDesiredColWidth = Math.Max(maxDesiredColWidth, items[i].DesiredSize.Width);
                rowHeight = Math.Max(rowHeight, items[i].DesiredSize.Height);
            }
            totalHeight += rowHeight + (r > 0 ? rowSpacing : 0);
        }

        double totalWidth = unbounded
            ? cols * maxDesiredColWidth + (cols - 1) * colSpacing
            : availableSize.Width;
        return new Size(totalWidth, totalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var items = VisibleChildren();
        int cols = Math.Max(1, Columns);
        if (items.Count == 0) return finalSize;

        double colSpacing = Math.Max(0, ColumnSpacing);
        double rowSpacing = Math.Max(0, RowSpacing);
        double colWidth = Math.Max(0, (finalSize.Width - (cols - 1) * colSpacing) / cols);

        double y = 0;
        int rows = (items.Count + cols - 1) / cols;

        for (int r = 0; r < rows; r++)
        {
            int start = r * cols;
            int end = Math.Min(items.Count, start + cols);
            double rowHeight = 0;
            for (int i = start; i < end; i++)
                rowHeight = Math.Max(rowHeight, items[i].DesiredSize.Height);

            for (int i = start; i < end; i++)
            {
                int col = i - start;
                double x = col * (colWidth + colSpacing);
                items[i].Arrange(new Rect(x, y, colWidth, rowHeight));
            }
            y += rowHeight + rowSpacing;
        }

        return finalSize;
    }

    private List<Control> VisibleChildren() => Children.Where(c => c.IsVisible).ToList();
}
