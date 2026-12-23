using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// The rows of a DataGrid: a list of row numbers, whose panel makes a container for the rows in view only, each with the cells of its row.
// The focus and the keys are the grid's, so neither the list nor its rows take the focus.
internal sealed class DataGridRows : ListBox
{
    private IReadOnlyList<DataGridColumn> columns = [];
    // The lines between the columns; none where the grid shows none.
    private IBrush? lines;

    public DataGridRows()
    {
        Focusable = false;
        Background = Brushes.Transparent;
        BorderThickness = default;
        Padding = default;
        // The lines between the columns move with them.
        AddHandler(ScrollViewer.ScrollChangedEvent, (_, _) => InvalidateVisual());
    }

    protected override Type StyleKeyOverride => typeof(ListBox);

    public string[,]? Texts { get; private set; }

    // How many columns are shown: the grid's, or its source's where the grid has none.
    private int ColumnCount => columns.Count > 0 ? columns.Count : Texts?.GetLength(1) ?? 0;

    // Replaces every row, with none selected.
    public void ShowRows(string[,]? texts)
    {
        SelectedIndex = -1;
        Texts = texts;
        ItemsSource = texts is null ? null : Enumerable.Range(0, texts.GetLength(0)).ToArray();
        InvalidateVisual();
    }

    public void ShowColumns(IReadOnlyList<DataGridColumn> columns, IBrush? lines)
    {
        this.columns = columns;
        this.lines = lines;
        // Columns that share the width there is never scroll sideways.
        ScrollViewer.SetHorizontalScrollBarVisibility(this, columns.Count > 0 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        foreach (var row in GetRealizedContainers())
            ShowCells(row, IndexFromContainer(row));
        InvalidateVisual();
    }

    // A left press selects the row. Another button, a release and a modifier do nothing more.
    public override bool UpdateSelectionFromEvent(Control container, RoutedEventArgs eventArgs)
    {
        if (eventArgs is PointerPressedEventArgs { Properties.PointerUpdateKind: PointerUpdateKind.LeftButtonPressed })
            SelectedIndex = IndexFromContainer(container);
        return false;
    }

    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        container.Focusable = false;
        ((ListBoxItem)container).Padding = default;
        ShowCells(container, index);
    }

    private void ShowCells(Control row, int index)
    {
        var cells = new DataGridColumns();
        cells.Show(columns, Enumerable.Range(0, ColumnCount).Select(column =>
            DataGridColumns.Text(TextAt(index, column), columns.Count > 0 ? columns[column].Alignment : Model.TextAlignment.LeftJustify)));
        ((ListBoxItem)row).Content = cells;
    }

    // A cell's text, from row 0 and column 0 whatever the bounds of the source; "" in a column past the source's.
    private string TextAt(int row, int column) =>
        Texts is { } texts && column < texts.GetLength(1) ? texts[texts.GetLowerBound(0) + row, texts.GetLowerBound(1) + column] : "";

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (lines is null)
            return;
        var (offset, view) = Scroll is { } scroll ? (scroll.Offset.X, scroll.Viewport.Width) : (0, Bounds.Width);
        var x = -offset;
        for (var i = 0; i < ColumnCount; i++)
        {
            x += DataGridColumns.WidthOf(columns, i, ColumnCount, view);
            context.FillRectangle(lines, new Rect(x - 1, 0, 1, Bounds.Height));
        }
    }
}
