using System.Globalization;

namespace RDCore.Forms.Model;

/// <summary>
/// A control's <c>Margin</c>: its distances from the four sides of the room it is in, in pixels.
/// </summary>
/// <param name="Left">The distance from the left side.</param>
/// <param name="Top">The distance from the top.</param>
/// <param name="Right">The distance from the right side.</param>
/// <param name="Bottom">The distance from the bottom.</param>
/// <remarks>
/// Its text, in a document and in code, is one number for four equal distances, as <c>8</c>, or all four, as <c>8, 8, 20, 0</c>: the left, the top, the right
/// and the bottom ones.
/// </remarks>
public readonly record struct ControlMargin(double Left, double Top, double Right, double Bottom)
{
    /// <summary>
    /// The margin a text writes.
    /// </summary>
    /// <param name="text">The text: one number, or four with commas between them, each with a point before its decimals.</param>
    /// <param name="margin">The margin; no margin where the text is not one.</param>
    /// <returns><see langword="true"/> where the text is a margin.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static bool TryParse(string text, out ControlMargin margin)
    {
        ArgumentNullException.ThrowIfNull(text);
        margin = default;
        var parts = text.Split(',');
        var numbers = new double[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]) || !double.IsFinite(numbers[i]))
                return false;
        }

        switch (numbers)
        {
            case [var all]:
                margin = new(all, all, all, all);
                return true;
            case [var left, var top, var right, var bottom]:
                margin = new(left, top, right, bottom);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// The margin's text, as <see cref="TryParse"/> reads it.
    /// </summary>
    /// <returns>One number where the four distances are equal, or all four with commas between them.</returns>
    public override string ToString() => Left == Top && Top == Right && Right == Bottom
        ? Left.ToString("R", CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{Left:R}, {Top:R}, {Right:R}, {Bottom:R}");
}
