using System.Globalization;

namespace RDCore.Forms.Model;

// How a row's height or a column's width is written in a GridPanel's RowHeights and ColumnWidths.
internal enum TrackLengthKind
{
    Pixels,
    // As its controls ask for.
    Auto,
    // A share of what the others leave.
    Share,
}

internal readonly record struct TrackLength(TrackLengthKind Kind, double Value)
{
    public static bool IsList(string text) => Parse(text) is not null;

    // The lengths a text writes, none for an empty one; null where it is not one.
    public static TrackLength[]? Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];
        var parts = text.Split(',');
        var lengths = new TrackLength[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (Read(parts[i].AsSpan().Trim()) is not { } length)
                return null;
            lengths[i] = length;
        }
        return lengths;
    }

    private static TrackLength? Read(ReadOnlySpan<char> part)
    {
        if (part.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            return new(TrackLengthKind.Auto, 0);
        var isShare = part.EndsWith("*");
        if (isShare)
            part = part[..^1].TrimEnd();
        var value = 1d;
        if (!(isShare && part.IsEmpty) && !double.TryParse(part, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
            || !double.IsFinite(value) || isShare && value == 0)
            return null;
        return new(isShare ? TrackLengthKind.Share : TrackLengthKind.Pixels, value);
    }
}

// The rows of a GridPanel from top to bottom, or its columns from left to right: where each starts in the panel's area, and how long it is.
internal sealed class GridTracks
{
    private string? text;
    private TrackLength[] lengths = [];

    public double[] Starts { get; private set; } = [0];

    public double[] Sizes { get; private set; } = [0];

    public int Count => Sizes.Length;

    public bool HasAuto { get; private set; }

    // Takes the text of the lengths, which is read again only where it is another one.
    public void Read(string written)
    {
        if (written == text)
            return;
        text = written;
        lengths = TrackLength.Parse(written) ?? [];
        HasAuto = Array.Exists(lengths, length => length.Kind == TrackLengthKind.Auto);
        (Starts, Sizes) = (new double[Math.Max(1, lengths.Length)], new double[Math.Max(1, lengths.Length)]);
    }

    // The one that a control's GridRow, or its GridColumn, names.
    public int IndexOf(int written) => Math.Min(written, Count - 1);

    // Whether one is as large as its controls ask for.
    public bool IsAuto(int index) => index < lengths.Length && lengths[index].Kind == TrackLengthKind.Auto;

    // Before the controls of the Auto ones ask.
    public void Clear() => Array.Clear(Sizes);

    public void Ask(int index, double size)
    {
        if (IsAuto(index))
            Sizes[index] = Math.Max(Sizes[index], Math.Ceiling(size));
    }

    // Shares an area out, once every control has asked. The last share takes what the whole pixels of the others leave.
    public void Share(double area)
    {
        if (lengths.Length == 0)
        {
            Sizes[0] = area;
            return;
        }
        double rest = area, shares = 0;
        var last = -1;
        for (var i = 0; i < lengths.Length; i++)
        {
            if (lengths[i].Kind == TrackLengthKind.Share)
            {
                shares += lengths[i].Value;
                last = i;
                continue;
            }
            if (lengths[i].Kind == TrackLengthKind.Pixels)
                Sizes[i] = Math.Round(lengths[i].Value, MidpointRounding.AwayFromZero);
            rest -= Sizes[i];
        }
        rest = Math.Max(0, rest);
        var left = rest;
        var start = 0d;
        for (var i = 0; i < lengths.Length; i++)
        {
            if (lengths[i].Kind == TrackLengthKind.Share)
            {
                Sizes[i] = i == last ? left : Math.Floor(rest * lengths[i].Value / shares);
                left -= Sizes[i];
            }
            Starts[i] = start;
            start += Sizes[i];
        }
    }
}
