namespace RDCore.Forms.Model;

/// <summary>
/// One column header of a ListView: an item of its <see cref="Properties.ColumnHeaders"/>, as MSComctlLib's ColumnHeader. Two are equal
/// where all their members are.
/// </summary>
/// <param name="Caption">The text the header shows: RDForms' name for MSComctlLib's <c>ColumnHeader.Text</c>.</param>
public sealed record ColumnHeader(string Caption)
{
    /// <summary>
    /// How the column's text is aligned: <see cref="TextAlignment.LeftJustify"/> (0, MSComctlLib's <c>lvwColumnLeft</c>) by default,
    /// <see cref="TextAlignment.RightJustify"/> (1, <c>lvwColumnRight</c>) or <see cref="TextAlignment.Center"/> (2, <c>lvwColumnCenter</c>).
    /// </summary>
    public TextAlignment Alignment { get; init; }

    /// <summary>
    /// The column's width, kept as the number the form gives; 0 by default. The model gives it no unit.
    /// </summary>
    public double Width { get; init; }

    /// <summary>
    /// The text a program finds the column by; none where it is empty.
    /// </summary>
    public string Key { get; init; } = "";

    /// <summary>
    /// What a program keeps on the column for its own use.
    /// </summary>
    public string Tag { get; init; } = "";

    /// <summary>
    /// The key of the picture the header shows, in the ImageList that <see cref="Properties.ColumnHeaderIcons"/> names; none where it is
    /// empty. A number is kept as its text.
    /// </summary>
    public string Icon { get; init; } = "";
}
