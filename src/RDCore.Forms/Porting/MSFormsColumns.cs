using System.Globalization;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Porting;

// The columns of an MSForms ListBox or ComboBox, as its ColumnCount, ColumnWidths, BoundColumn, TextColumn and ColumnHeads say them, and the
// Columns, ValueMember and DisplayMember of RDForms they are.
internal sealed record MSFormsColumns
{
    // A column's width is in points, and the narrowest one MSForms gives a column that has no width is 72 of them.
    private const double PixelsPerPoint = 96 / 72.0;
    private const double Narrowest = 96;

    // A list's border, on both sides.
    private const double Border = 4;

    // -1 shows every column the rows have.
    public int Count { get; init; } = 1;

    // In points; none for a column whose width the file does not state.
    public IReadOnlyList<double?> Widths { get; init; } = [];

    // The column of the list's Value, from 1; 0 for the row's index.
    public int Bound { get; init; } = 1;

    // The column of the list's Text, from 1; 0 for the row's index, -1 for the first column shown.
    public int Text { get; init; } = -1;

    // Gives a list the columns. A column past ColumnCount that the value or the text comes from is hidden.
    public void ApplyTo(ComponentInstance list)
    {
        var shown = Count < 0 ? 1 : Count;
        IReadOnlyList<Column> columns = shown == 1 && Bound <= 1 && Text <= 1 && WidthAt(0) is null
            ? []
            : [.. Enumerable.Range(0, Math.Max(Math.Max(1, shown), Math.Max(Bound, Text)))
                .Select(at => new Column { Name = NameOf(at + 1), Width = at < shown ? PixelsAt(at, shown, list.Get(P.Width) - Border) : 0 })];
        SetIfChanged(list, P.ValueMember, columns.Count > 0 && Bound > 0 ? NameOf(Bound) : "");
        SetIfChanged(list, P.DisplayMember, columns.Count > 0 && Text > 0 ? NameOf(Text) : "");
        if (!list.Get(P.Columns).SequenceEqual(columns))
            list.Set(P.Columns, columns);
    }

    private double? WidthAt(int column) => column < Widths.Count ? Widths[column] : null;

    // Columns with no width share what the others leave of the control's.
    private double PixelsAt(int column, int shown, double available)
    {
        if (WidthAt(column) is { } stated)
            return stated * PixelsPerPoint;
        var widths = Enumerable.Range(0, shown).Select(WidthAt).ToList();
        var share = (available - widths.Sum(width => width ?? 0) * PixelsPerPoint) / widths.Count(width => width is null);
        return Math.Max(shown == 1 ? 1 : Narrowest, share);
    }

    private static string NameOf(int column) => string.Create(CultureInfo.InvariantCulture, $"Column{column}");

    private static void SetIfChanged(ComponentInstance list, PropertyDefinition<string> property, string value)
    {
        if (list.Get(property) != value)
            list.Set(property, value);
    }
}
