using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Porting;

// The lengths of a form in whole pixels: its places and sizes, the area it scrolls and where it is scrolled to, its tabs, columns and status bar
// items, and the ends of each Line that are in pixels. Each is rounded on its own, so that controls of one size stay one size; a half goes down,
// and a size above 0 is at least 1. A scale's own properties and a font's size in points are not lengths in pixels, and stay.
internal static class WholePixels
{
    private static readonly PropertyDefinition<double>[] Places = [P.Left, P.Top, P.ScrollLeft, P.ScrollTop];

    private static readonly PropertyDefinition<double>[] Sizes =
        [P.Width, P.Height, P.ScrollWidth, P.ScrollHeight, P.TabFixedWidth, P.TabFixedHeight, P.ListWidth];

    // + 0 turns the -0 that Ceiling gives for -0.3 into 0, which is written "0".
    private static double PlaceOf(double pixels) => Math.Ceiling(pixels - 0.5) + 0;

    private static double SizeOf(double pixels) => pixels > 0 ? Math.Max(1, PlaceOf(pixels)) : pixels;

    // Rounds a form in place. A VB6 form's Lines in a Frame must be in pixels already (FormDefinition.LinesFromTwips).
    public static void Round(FormDefinition form)
    {
        foreach (var component in form.Components)
        {
            foreach (var property in Places)
                Round(component, property, PlaceOf);
            foreach (var property in Sizes)
                Round(component, property, SizeOf);
            if (ReferenceEquals(component.Class, ComponentClasses.Line) && IsInPixels(component.Container!))
            {
                foreach (var end in new[] { P.X1, P.Y1, P.X2, P.Y2 })
                    Round(component, end, PlaceOf);
            }

            if (component.Class.Has(P.Columns) && component.IsSet(P.Columns))
                component.TryRead(P.Columns, component.Get(P.Columns).Select(column => column with { Width = SizeOf(column.Width) }).ToArray());
            if (component.Class.Has(P.StatusBarItems) && component.IsSet(P.StatusBarItems))
                component.TryRead(P.StatusBarItems, component.Get(P.StatusBarItems).Select(item => item with { Width = SizeOf(item.Width) }).ToArray());
        }
    }

    private static void Round(ComponentInstance component, PropertyDefinition<double> property, Func<double, double> rounded)
    {
        if (component.Class.Has(property) && component.IsSet(property))
            component.TryRead(property, rounded(component.Get(property)));
    }

    // A container with no ScaleMode, such as a Frame, holds its Lines in pixels.
    private static bool IsInPixels(ComponentInstance container) =>
        !container.Class.Has(P.ScaleMode) || container.Get(P.ScaleMode) == ScaleMode.Pixel;
}
