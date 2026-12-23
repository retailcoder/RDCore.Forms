namespace RDCore.Forms.Model;

/// <summary>
/// One column of a DataGrid: an item of its <see cref="Properties.Columns"/>. It shows the column at the same position of the rows a
/// program assigns to <see cref="Methods.ItemsSource"/>. Two are equal where all their members are.
/// </summary>
/// <param name="Caption">The text the column's header shows.</param>
public sealed record DataGridColumn(string Caption)
{
    /// <summary>
    /// The column's name; none where it is empty. No two columns of a grid have the same name, compared without regard to case.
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
}
