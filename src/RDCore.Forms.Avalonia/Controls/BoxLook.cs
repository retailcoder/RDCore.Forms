using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

// The border and the background of a TextBox, a ListBox and a ComboBox, which their theme draws. Its border is the theme's, or, where its Appearance
// is Flat and it has a BorderColor of its own, a line of that colour.
internal static class BoxLook
{
    // Whether the property is one of the look's, which is then applied.
    public static bool Apply(TemplatedControl box, ComponentInstance instance, PropertyDefinition property)
    {
        if (ReferenceEquals(property, P.BorderStyle))
            box.BorderThickness = new Thickness(instance.Get(P.BorderStyle) == BorderStyle.None ? 0 : 1);
        else if (ReferenceEquals(property, P.BorderColor) || ReferenceEquals(property, P.Appearance))
        {
            if (instance.IsSet(P.BorderColor) && instance.Get(P.Appearance) == Appearance.Flat)
                box.BorderBrush = ComponentBinding.Brush(box, instance.Get(P.BorderColor));
            else
                box.ClearValue(TemplatedControl.BorderBrushProperty);
        }
        else if (instance.Class.Has(P.BackStyle) && (ReferenceEquals(property, P.BackStyle) || ReferenceEquals(property, P.BackColor)))
            box.Background = instance.Get(P.BackStyle) == BackStyle.Opaque ? ComponentBinding.Brush(box, instance.Get(P.BackColor)) : Brushes.Transparent;
        else
            return false;
        return true;
    }

    // The side its lines are aligned to, which the text of its items inherits.
    public static void Align(Control list, Model.TextAlignment alignment)
    {
        if (alignment == Model.TextAlignment.LeftJustify)
            list.ClearValue(TextBlock.TextAlignmentProperty);
        else
            TextBlock.SetTextAlignment(list, RDFormsTextBox.ToAvalonia(alignment));
    }
}
