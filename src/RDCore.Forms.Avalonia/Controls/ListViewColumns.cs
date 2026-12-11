using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// The report view of a ListView: its column headers in a row along the top, and the lines between its columns below them.
internal sealed class ListViewColumns : Control
{
    private readonly List<Border> headers = [];
    private IReadOnlyList<ColumnHeader> columns = [];
    private IBrush? lines;
    private double headerHeight;

    public ListViewColumns() => ClipToBounds = true;

    // Shows the headers where there are some to show, and the lines between the columns where asked; a view that is not the report
    // shows neither. The colours are those of the owner's theme.
    public void Show(Control owner, IReadOnlyList<ColumnHeader> columns, bool showHeaders, bool gridLines)
    {
        foreach (var header in headers)
        {
            VisualChildren.Remove(header);
            LogicalChildren.Remove(header);
        }
        headers.Clear();
        this.columns = columns;
        lines = gridLines ? ComponentBinding.Brush(owner, SystemColor.ButtonFace) : null;
        if (showHeaders)
            foreach (var column in columns)
            {
                var header = Header(owner, column);
                headers.Add(header);
                VisualChildren.Add(header);
                LogicalChildren.Add(header);
            }
        InvalidateMeasure();
        InvalidateVisual();
    }

    private static Border Header(Control owner, ColumnHeader column) => new()
    {
        Width = column.Width,
        Background = ComponentBinding.Brush(owner, SystemColor.ButtonFace),
        BorderBrush = ComponentBinding.Brush(owner, SystemColor.ButtonShadow),
        BorderThickness = new Thickness(0, 0, 1, 1),
        Child = new TextBlock
        {
            Text = column.Caption,
            TextAlignment = RDFormsTextBox.ToAvalonia(column.Alignment),
            Foreground = ComponentBinding.Brush(owner, SystemColor.ButtonText),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        headerHeight = 0;
        foreach (var header in headers)
        {
            header.Measure(new Size(header.Width, double.PositiveInfinity));
            headerHeight = Math.Max(headerHeight, header.DesiredSize.Height);
        }
        return new Size(0, headerHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0d;
        foreach (var header in headers)
        {
            header.Arrange(new Rect(x, 0, header.DesiredSize.Width, headerHeight));
            x += header.DesiredSize.Width;
        }
        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        if (lines is null)
            return;
        var x = 0d;
        foreach (var column in columns)
        {
            x += column.Width;
            context.FillRectangle(lines, new Rect(x - 1, headerHeight, 1, Math.Max(0, Bounds.Height - headerHeight)));
        }
    }
}
