using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace RDCore.Forms.Avalonia.Controls;

// The theme gives the box of a Standard CheckBox, and the circle of an OptionButton, one size whatever the control's height, and the
// control clips what does not fit it: VB6's usual height of the two, 17 pixels, is less than the theme's box, and a CheckBox with no
// caption is often 13 pixels wide. In a lower or narrower control the box stays square, as large as the smaller of the two, and its mark
// shrinks with it. A Graphical one is drawn with a push button's template, which has no box.
internal static class CheckBoxSize
{
    public static void Fit(TemplatedControl control)
    {
        // The template's own box and marks. None before the template is applied.
        var parts = control.GetVisualDescendants().OfType<Control>()
            .Where(part => part.Name is "border" or "checkMark" or "indeterminateMark")
            .ToList();
        if (parts.FirstOrDefault(part => part.Name == "border") is not { } box)
            return;
        // The theme's sizes again, which the template sets below a local value.
        foreach (var part in parts)
        {
            part.ClearValue(Layoutable.WidthProperty);
            part.ClearValue(Layoutable.HeightProperty);
        }
        var scale = Math.Min(control.Height, control.Width) / box.Height;
        if (!(scale < 1))
            return;
        foreach (var part in parts)
        {
            part.Width *= scale;
            part.Height *= scale;
        }
    }
}
