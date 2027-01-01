namespace RDCore.Forms.Model;

/// <summary>
/// One column of a DataGrid, a ListBox or a ComboBox: an item of its <see cref="Properties.Columns"/>. It shows the cells at the same
/// position of the rows: those of the array a program assigns to a DataGrid's <see cref="Methods.ItemsSource"/>, or the
/// <see cref="ListItem.Cells"/> of a list's items. Two are equal where all their members are.
/// </summary>
/// <param name="Caption">The text the column's header shows in a DataGrid. A ListBox and a ComboBox show no headers.</param>
public sealed record Column(string Caption = "")
{
    /// <summary>
    /// The column's name; none where it is empty. No two columns of a control have the same name, compared without regard to case.
    /// </summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// How the texts of the column and of its header are aligned: <see cref="TextAlignment.LeftJustify"/> by default.
    /// </summary>
    public TextAlignment Alignment { get; init; }

    /// <summary>
    /// The column's width, in DIP (1/96 inch); 0 by default, which shows nothing of the column.
    /// </summary>
    public double Width { get; init; }

    /// <summary>
    /// What a form's designer keeps on the column for its own use.
    /// </summary>
    public string Tag { get; init; } = "";

    // The index of the column of a name, compared without regard to case, or -1.
    internal static int IndexOf(IReadOnlyList<Column> columns, string name)
    {
        for (var at = 0; name.Length > 0 && at < columns.Count; at++)
            if (string.Equals(columns[at].Name, name, StringComparison.OrdinalIgnoreCase))
                return at;
        return -1;
    }

    // The index of the column whose cells are a list's texts: its DisplayMember, else the first with a width, else the first.
    internal static int TextIndexOf(ComponentInstance list)
    {
        var columns = list.Get(Properties.Columns);
        if (IndexOf(columns, list.Get(Properties.DisplayMember)) is >= 0 and var named)
            return named;
        for (var at = 0; at < columns.Count; at++)
            if (columns[at].Width > 0)
                return at;
        return 0;
    }
}
