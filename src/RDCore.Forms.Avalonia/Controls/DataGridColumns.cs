using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// One cell for each column of a DataGrid, side by side: the grid's headers, or the cells of one row. A column is as wide as its Width. A
// grid with no Columns shares the width it has equally between the columns of its source.
internal sealed class DataGridColumns : Panel
{
    private IReadOnlyList<DataGridColumn> columns = [];

    public void Show(IReadOnlyList<DataGridColumn> columns, IEnumerable<Control> cells)
    {
        this.columns = columns;
        Children.Clear();
        Children.AddRange(cells);
    }

    // The width of the column at an index, of a grid that shows the count of columns in a total width.
    public static double WidthOf(IReadOnlyList<DataGridColumn> columns, int index, int count, double total) =>
        columns.Count > 0 ? columns[index].Width : total / count;

    // The column's header, in the colours of the owner's theme.
    public static Border Header(Control owner, DataGridColumn column)
    {
        var text = Text(column.Caption, column.Alignment);
        text.Foreground = ComponentBinding.Brush(owner, SystemColor.ButtonText);
        return new Border
        {
            Background = ComponentBinding.Brush(owner, SystemColor.ButtonFace),
            BorderBrush = ComponentBinding.Brush(owner, SystemColor.ButtonShadow),
            BorderThickness = new Thickness(0, 0, 1, 1),
            Child = text,
        };
    }

    // One line of text, whatever line breaks it has, so that every row is as high.
    public static TextBlock Text(string text, Model.TextAlignment alignment) => new()
    {
        Text = text,
        TextAlignment = RDFormsTextBox.ToAvalonia(alignment),
        TextTrimming = TextTrimming.CharacterEllipsis,
        MaxLines = 1,
        Margin = new Thickness(4, 1),
        VerticalAlignment = VerticalAlignment.Center,
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = 0, height = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var cell = WidthOf(columns, i, Children.Count, availableSize.Width);
            Children[i].Measure(new Size(cell, double.PositiveInfinity));
            // A list measures a row it scrolls to in no width of its own: a column that shares the width is then as wide as its text.
            width += double.IsInfinity(cell) ? Children[i].DesiredSize.Width : cell;
            height = Math.Max(height, Children[i].DesiredSize.Height);
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0d;
        for (var i = 0; i < Children.Count; i++)
        {
            var cell = WidthOf(columns, i, Children.Count, finalSize.Width);
            Children[i].Arrange(new Rect(x, 0, cell, finalSize.Height));
            x += cell;
        }
        return finalSize;
    }
}
