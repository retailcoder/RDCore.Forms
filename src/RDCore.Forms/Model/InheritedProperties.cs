using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Model;

// A value a component has from its container, or can have.
internal readonly record struct InheritedValue(ComponentInstance Component, PropertyDefinition Property, object? Value);

// What a control has from its container where it does not set it, on a form in the format 2026.1. The tables are the format's, and complete: a class that is not
// in one has the property's default of its class. MousePointer is not here: Default means "as my container", which the pointer shown follows
// (ComponentBinding.ShowPointer), and code reads Default.
internal static class InheritedProperties
{
    private static readonly HashSet<ComponentClass> WithText =
    [
        C.CommandButton, C.TextBox, C.Label, C.CheckBox, C.OptionButton, C.ToggleButton, C.Frame, C.ListBox, C.ComboBox, C.DriveListBox, C.DirListBox,
        C.FileListBox, C.PictureBox, C.DataGrid, C.TreeView, C.StatusBar, C.Data, C.MultiPage, C.TabStrip, C.StackPanel, C.WrapPanel, C.DockPanel, C.GridPanel,
    ];

    private static readonly HashSet<ComponentClass> InTheColoursAround =
    [
        C.Label, C.CheckBox, C.OptionButton, C.Frame, C.PictureBox, C.MultiPage, C.TabStrip, C.StackPanel, C.WrapPanel, C.DockPanel, C.GridPanel,
    ];

    private static readonly HashSet<ComponentClass> InTheDirectionAround = [C.Label, C.CheckBox, C.OptionButton, C.ListBox, C.ComboBox, C.Data];

    private static readonly PropertyDefinition[] All = [P.Font, P.BackColor, P.ForeColor, P.RightToLeft];

    // Whether a control of a class has a property from its container where it does not set it.
    public static bool IsInherited(ComponentClass componentClass, PropertyDefinition property) =>
        property.IsInheritable && (ReferenceEquals(property, P.Font) ? WithText
            : ReferenceEquals(property, P.RightToLeft) ? InTheDirectionAround
            : InTheColoursAround).Contains(componentClass);

    // The component whose own value of a property a component has: itself, or the nearest container that sets it; null where that is the default.
    public static ComponentInstance? HolderOf(ComponentInstance component, PropertyDefinition property)
    {
        if (component.IsSet(property))
            return component;
        if (!IsInherited(component.Class, property))
            return null;
        ComponentInstance? holder = null;
        var root = component;
        while (root.Container is { } container)
        {
            root = container;
            if (holder is null && Gives(container, property))
                holder = container;
        }
        return root.Format == FormFormat.V2026_1 ? holder : null;
    }

    // The font a component has: the parts it sets, and each other one from the nearest container that sets it, or the default.
    public static FormFont FontOf(ComponentInstance component, PropertyDefinition property)
    {
        var held = component.HeldFont(property);
        if (held is { Inherited: FormFontParts.None } whole)
            return whole;
        if (held is null && (!IsInherited(component.Class, property) || component.Container is null))
            return (FormFont)component.Class.DefaultOf(property)!;

        const FormFontParts drawn = FormFontParts.Name | FormFontParts.Size;
        var font = held ?? FormFont.Default with { Inherited = FormFontParts.All };
        // The name and the size of one component go together, at the size it holds. A size with a name from elsewhere is drawn as that name draws it.
        var isMixed = (font.Inherited & drawn) is not (FormFontParts.None or drawn);
        if (IsInherited(component.Class, property) && component.Format == FormFormat.V2026_1)
        {
            for (var container = component.Container; container is not null && font.Inherited != FormFontParts.None; container = container.Container)
            {
                if (!Gives(container, property) || container.HeldFont(property) is not { } around)
                    continue;
                var given = font.Inherited & ~around.Inherited;
                isMixed |= (given & drawn) is not (FormFontParts.None or drawn);
                font = font.With(around, given);
            }
        }
        // What is left is the form's own default.
        font = font.With(FormFont.Default, font.Inherited);
        return isMixed ? font.AtDrawnSize() : font;
    }

    // An MDIForm's background is the empty workspace's, which no control is drawn on.
    private static bool Gives(ComponentInstance container, PropertyDefinition property) =>
        container.IsSet(property) && !(ReferenceEquals(container.Class, C.MDIForm) && (ReferenceEquals(property, P.BackColor) || ReferenceEquals(property, P.ForeColor)));

    // What the components a container holds have of a property, for each that something follows and that inherits it; null on a form that has no
    // inheritance.
    public static List<InheritedValue>? Followed(ComponentInstance container, PropertyDefinition property)
    {
        if (container.Format != FormFormat.V2026_1)
            return null;
        List<InheritedValue>? followed = null;
        foreach (var component in container.Descendants())
            Add(component, property, ref followed);
        return followed;
    }

    // What a component about to change container, and those it holds, have of each property that is inherited.
    public static List<InheritedValue>? Followed(ComponentInstance moved)
    {
        if (moved.Format != FormFormat.V2026_1)
            return null;
        List<InheritedValue>? followed = null;
        foreach (var component in moved.Descendants().Prepend(moved))
            foreach (var property in All)
                Add(component, property, ref followed);
        return followed;
    }

    private static void Add(ComponentInstance component, PropertyDefinition property, ref List<InheritedValue>? followed)
    {
        if (component.IsFollowed && IsInherited(component.Class, property))
            (followed ??= []).Add(new(component, property, component.GetBoxed(property)));
    }
}
