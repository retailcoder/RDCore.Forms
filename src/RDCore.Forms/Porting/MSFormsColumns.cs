using System.Globalization;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Porting;

// The columns of an MSForms ListBox or ComboBox, as its ColumnCount, ColumnWidths, BoundColumn, TextColumn and ColumnHeads say them, and the
// Columns, ValueMember and DisplayMember of RDForms they are.
internal sealed record MSFormsColumns
{
    // A column's width where its text states no unit, and the narrowest one MSForms gives a column that has no width: 72 points.
    private const double PixelsPerPoint = 96 / 72.0;
    private const double Narrowest = 96;

    // A list's border, on both sides.
    private const double Border = 4;

    public static readonly MSFormsColumns Default = new();

    // -1 shows every column the rows have.
    public int Count { get; init; } = 1;

    // In points; none for a column whose width the file or the program does not state.
    public IReadOnlyList<double?> Widths { get; init; } = [];

    // The column of the list's Value, from 1; 0 for the row's index.
    public int Bound { get; init; } = 1;

    // The column of the list's Text, from 1; 0 for the row's index, -1 for the first column shown.
    public int Text { get; init; } = -1;

    // Kept, and not drawn: MSForms takes the titles from the row above a RowSource.
    public bool HasHeads { get; init; }

    // The columns of the array the list was given; none for one filled by AddItem, which has its own number, whatever its ColumnCount.
    public int? OfArray { get; init; }

    // The columns List and Column reach.
    public int Held => OfArray ?? 10;

    public static MSFormsColumns Of(ComponentInstance list) => list.MSFormsColumns ?? Default;

    // Gives a list the columns, whose rows have a number of cells. A column past ColumnCount that the value or the text comes from is hidden.
    public void ApplyTo(ComponentInstance list, int cells = 1)
    {
        list.MSFormsColumns = this;
        var shown = Count < 0 ? Math.Max(1, cells) : Count;
        IReadOnlyList<Column> columns = shown == 1 && Bound <= 1 && Text <= 1 && WidthAt(0) is null
            ? []
            : [.. Enumerable.Range(0, Math.Max(Math.Max(1, shown), Math.Max(Bound, Text)))
                .Select(at => new Column { Name = NameOf(at + 1), Width = at < shown ? PixelsAt(at, shown, list.Get(P.Width) - Border) : 0 })];
        SetIfChanged(list, P.ValueMember, columns.Count > 0 && Bound > 0 ? NameOf(Bound) : "");
        SetIfChanged(list, P.DisplayMember, columns.Count > 0 && Text > 0 ? NameOf(Text) : "");
        if (!list.Get(P.Columns).SequenceEqual(columns))
            list.Set(P.Columns, columns);
    }

    // The widths as the designer writes them, in whole twips: "72 pt;0 pt", and nothing for a column with none.
    public string WidthsText => string.Join(";", Widths.Select(width =>
        width is { } points ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(points * 20) / 20:0.##} pt") : ""));

    // Widths separated by semicolons, or by commas where a comma is not the decimal separator, in points or with their unit (pt, in, cm). A blank
    // or a negative one is a column with none, and a last separator adds no column. False for any other text.
    public static bool TryParseWidths(string text, out IReadOnlyList<double?> widths)
    {
        var read = new List<double?>();
        widths = read;
        if (text.Trim().Length == 0)
            return true;
        text = text.Trim();
        char[] separators = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator == "," ? [';'] : [';', ','];
        if (separators.Contains(text[^1]))
            text = text[..^1];
        foreach (var part in text.Split(separators))
        {
            var number = part.Trim();
            var points = 1d;
            foreach (var (unit, size) in new[] { ("pt", 1d), ("in", 72d), ("cm", 72 / 2.54) })
            {
                if (!number.EndsWith(unit, StringComparison.OrdinalIgnoreCase))
                    continue;
                (number, points) = (number[..^unit.Length].TrimEnd(), size);
                break;
            }

            if (number.Length == 0 && points == 1)
            {
                read.Add(null);
                continue;
            }

            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.CurrentCulture, out var width)
                && !double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out width)
                || !double.IsFinite(width))
                return false;
            read.Add(width < 0 ? null : width * points);
        }

        return true;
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
