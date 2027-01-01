using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Model;

// The smallest and the largest size of a form in the format 2026.1, which bound the Width and the Height that code sets. A document's size is read as it is
// written, until a window shows the form, and a size the window system gives is taken as it is: 0 while the form is minimised.
internal static class FormLimits
{
    public static readonly IReadOnlyList<PropertyDefinition<double>> All = [P.MinWidth, P.MinHeight, P.MaxWidth, P.MaxHeight];

    public static bool IsLimit(PropertyDefinition property) =>
        ReferenceEquals(property, P.MinWidth) || ReferenceEquals(property, P.MinHeight) || ReferenceEquals(property, P.MaxWidth) || ReferenceEquals(property, P.MaxHeight);

    // The size a limit bounds.
    public static PropertyDefinition<double> SizeOf(PropertyDefinition limit) =>
        ReferenceEquals(limit, P.MinWidth) || ReferenceEquals(limit, P.MaxWidth) ? P.Width : P.Height;

    // The limits of a form's Width or Height: 0 and infinity where it has none. A smallest size above the largest one wins.
    public static (double Min, double Max) Of(ComponentInstance form, PropertyDefinition<double> size)
    {
        if (!form.Class.Has(P.MinWidth) || form.Format != FormFormat.V2026_1)
            return (0, double.PositiveInfinity);
        var isAcross = ReferenceEquals(size, P.Width);
        double min = form.Get(isAcross ? P.MinWidth : P.MinHeight), max = form.Get(isAcross ? P.MaxWidth : P.MaxHeight);
        return (min, max == 0 ? double.PositiveInfinity : Math.Max(min, max));
    }

    // The size a component takes of the one it is given.
    public static double Within(ComponentInstance component, PropertyDefinition<double> size, double value)
    {
        // Only a form has limits, and every control's size comes by here.
        if (component.Container is not null)
            return value;
        var (min, max) = Of(component, size);
        return Math.Min(Math.Max(value, min), max);
    }
}
