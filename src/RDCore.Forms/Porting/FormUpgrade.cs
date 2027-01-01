using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Porting;

// How the controls of a form that is read from a legacy file are stacked.
internal enum LegacyStack
{
    // In each container, the windowless controls are under the others, and of each kind the file's first is on top. Code lists the controls in the
    // file's order, which each one says where the stack can't.
    FirstOnTopInTwoPlanes,

    // In each container, the ListBoxes are over the Frames and the MultiPages, and those over every other control; in each layer the file's last is on top.
    // Measured in MS-VBA. Code lists the controls in the order they were made in, which the reader of the file knows.
    LastOnTopInThreeLayers,
}

// Gives a form that means what a form in a former format or a VB6 form means the format 2026.1, with the same picture. It changes the form.
internal static class FormUpgrade
{
    private static readonly PropertyDefinition<double>[] Sizes = [P.Width, P.Height];
    private static readonly PropertyDefinition<double>[] Places = [P.Left, P.Top];

    // The ends of a VB6 form's Lines in a Frame must be in pixels already (FormDefinition.LinesFromTwips). aligned has the controls of the form that its code
    // aligns to an edge, which the file says nothing of.
    public static void Apply(FormDefinition form, LegacyStack stack, IReadOnlyCollection<ComponentInstance>? aligned = null)
    {
        var root = form.Root;
        // What each component has, before the format gives what nothing sets another value.
        var had = form.Components.Select(component => (Component: component, Look: Look.Of(component))).ToList();
        NameTheDialogButtons(root);
        if (stack == LegacyStack.FirstOnTopInTwoPlanes)
        {
            var listed = form.Controls;
            Reverse(form, InDockOrder(form, aligned ?? []));
            ListAs(form, listed);
        }
        else
            Layer(form);
        var edges = root.Contents.Where(AlignLayout.IsBox).ToDictionary(box => box, box => EdgeOf(root, box));
        root.Format = FormFormat.V2026_1;
        // At the size it is drawn at, which the document's reader gives it too.
        if (root.Class.Has(P.Font) && root.HeldFont(P.Font) is { } font)
            root.Set(P.Font, font);
        foreach (var (component, look) in had)
        {
            if (component.Class.Has(P.Align))
            {
                component.Reset(P.Align);
                var edge = edges.GetValueOrDefault(component);
                if (component.Class.Has(P.Dock) && edge != component.Class.DefaultOf(P.Dock))
                    component.Set(P.Dock, edge);
            }

            look.GiveTo(component);
        }
    }

    // Keeps the order code lists the controls in, whatever the stack says: where the form's own order is another one, each control says its place. A null
    // stands for a control that is kept as text.
    public static void ListAs(FormDefinition form, IEnumerable<ComponentInstance?> controls)
    {
        var listed = controls.Where(control => control is null || FormDefinition.IsStacked(control)).ToList();
        if (listed.OfType<ComponentInstance>().SequenceEqual(form.Controls.Where(FormDefinition.IsStacked)))
            return;
        for (var i = 0; i < listed.Count; i++)
        {
            if (listed[i] is { } control)
                control.ControlsIndex = i;
        }
    }

    // Gives each control that would follow its container, as code sets a property of the container, that property of its own. In a former format and in VB6 such
    // code changes the container alone.
    public static void KeepFrom(ComponentInstance container, PropertyDefinition property)
    {
        if (!property.IsInheritable)
            return;
        foreach (var component in container.Descendants().Where(component => InheritedProperties.IsInherited(component.Class, property)))
        {
            var isReached = true;
            for (var around = component; isReached && !ReferenceEquals(around, container); around = around.Container!)
                isReached = ReferenceEquals(property, P.Font) ? around.HeldFont(property) is not { Inherited: FormFontParts.None } : !around.IsSet(property);
            if (isReached)
                component.TryRead(property, component.GetBoxed(property));
        }
    }

    // The values that the format 2026.1 reads otherwise where nothing sets them.
    private sealed record Look(IReadOnlyList<(PropertyDefinition<double> Property, double Value)> Unwritten, IReadOnlyList<(PropertyDefinition Property, object? Value)> Inheritable)
    {
        public static Look Of(ComponentInstance component) => new([.. Lengths(component).Where(length => component.Class.Has(length) && !component.IsSet(length))
                .Select(length => (length, component.Get(length)))],
            [.. InheritedProperties.All.Where(property => InheritedProperties.IsInherited(component.Class, property))
                .Select(property => (property, component.GetBoxed(property)))]);

        // Unwritten, a size is the class's usual one, and a place is where the room in the container starts: below a Frame's caption, or beside a docked box.
        private static IEnumerable<PropertyDefinition<double>> Lengths(ComponentInstance component) =>
            [.. UsualSizes.Of(component.Class) is null ? [] : Sizes, .. component.Class is { Kind: ComponentKind.Control, HasExtent: true } ? Places : []];

        // Containers come before what they hold, so that what a component inherits is settled.
        public void GiveTo(ComponentInstance component)
        {
            var isDocked = component.Class.Has(P.Dock) && component.Get(P.Dock) != DockSide.None;
            foreach (var (length, value) in Unwritten)
            {
                if (!isDocked || Sizes.Contains(length))
                    component.TryRead(length, value);
            }
            foreach (var (property, value) in Inheritable)
            {
                component.Reset(property);
                if (value is FormFont font)
                    GiveFont(component, property, font.AsHeld());
                else if (!Equals(component.GetBoxed(property), value))
                    component.TryRead(property, value);
            }
        }

        private static void GiveFont(ComponentInstance component, PropertyDefinition property, FormFont font)
        {
            var around = ((FormFont)component.GetBoxed(property)!).AsHeld();
            var own = Differences(around, font);
            if (own == FormFontParts.None)
                return;
            component.TryRead(property, (font with { Inherited = FormFontParts.All & ~own }).AsHeld());
            // A name alone, or a size alone, can be drawn at another size than the two together.
            if ((FormFont)component.GetBoxed(property)! != font)
                component.TryRead(property, (font with { Inherited = FormFontParts.All & ~(own | FormFontParts.Name | FormFontParts.Size) }).AsHeld());
        }

        private static FormFontParts Differences(FormFont one, FormFont other)
        {
            static FormFontParts If(bool isOwn, FormFontParts part) => isOwn ? part : FormFontParts.None;
            return If(one.Name != other.Name, FormFontParts.Name) | If(one.Size != other.Size, FormFontParts.Size)
                | If(one.Weight != other.Weight, FormFontParts.Weight) | If(one.Italic != other.Italic, FormFontParts.Italic)
                | If(one.Underline != other.Underline, FormFontParts.Underline) | If(one.Strikethrough != other.Strikethrough, FormFontParts.Strikethrough)
                | If(one.Charset != other.Charset, FormFontParts.Charset);
        }
    }

    // The first button that says it is the default one, or the cancel one, is named by the form. A root that can't name one, such as an MDIForm, leaves
    // it to the buttons.
    private static void NameTheDialogButtons(ComponentInstance root)
    {
        foreach (var (name, flag) in new[] { (P.DefaultButtonName, P.Default), (P.CancelButtonName, P.Cancel) })
        {
            if (!root.Class.Has(name))
                continue;
            if (!root.IsSet(name) && DialogButtons.Flagged(root, flag) is { Length: > 0 } button)
                root.Set(name, button);
            foreach (var component in root.Descendants().Where(component => component.Class.Has(flag)))
                component.Reset(flag);
        }
    }

    // The edge VB6 docks a box to: one of an MDI form is at the top unless its file says otherwise.
    private static DockSide EdgeOf(ComponentInstance root, ComponentInstance box) => (DockSide)box.Get(P.Align) is var edge
        && edge == DockSide.None && ReferenceEquals(root.Class, ComponentClasses.MDIForm) ? DockSide.Top : edge;

    // The form's own controls that have a window, from the bottom one to the top one, where VB6's docked boxes are in the order the format docks them in: those
    // at the top and the bottom, then those that code aligns, then those on the left and the right, and on each edge the file's last one first. One order says
    // both who docks first and who is on top: a box changes places with a control it doesn't overlap, where that is enough.
    private static List<ComponentInstance> InDockOrder(FormDefinition form, IReadOnlyCollection<ComponentInstance> aligned)
    {
        var root = form.Root;
        List<ComponentInstance> stacked = [.. root.Contents.Where(component => FormDefinition.IsStacked(component) && !component.Class.IsWindowless).Reverse()];
        int? RankOf(ComponentInstance control) => !AlignLayout.IsBox(control) ? null : EdgeOf(root, control) switch
        {
            DockSide.Top or DockSide.Bottom => 0,
            DockSide.Left or DockSide.Right => 2,
            _ => aligned.Contains(control) ? 1 : null,
        };
        var docked = new Queue<ComponentInstance>(stacked.Where(control => RankOf(control) is not null).OrderBy(RankOf));
        if (docked.Count == 0)
            return stacked;

        var others = new Queue<ComponentInstance>(stacked.Where(control => RankOf(control) is null));
        var placeOf = PlacesOf(form);
        var before = stacked.Select((control, at) => (control, at)).ToDictionary(entry => entry.control, entry => entry.at);
        var ordered = new List<ComponentInstance>(stacked.Count);
        while (docked.TryPeek(out var box) && others.TryPeek(out var other))
        {
            // Each of the two can come next where nothing that it is over, of the other kind, is still to come.
            var boxCan = !others.Any(under => IsUnder(under, box));
            var otherCan = !docked.Any(under => IsUnder(under, other));
            ordered.Add(!otherCan || boxCan && before[box] < before[other] ? docked.Dequeue() : others.Dequeue());
        }
        return [.. ordered, .. docked, .. others];

        bool IsUnder(ComponentInstance one, ComponentInstance other) => before[one] < before[other] && placeOf[one].Overlaps(placeOf[other]);
    }

    private readonly record struct Area(double Left, double Top, double Width, double Height)
    {
        public bool Overlaps(Area other) =>
            Left < other.Left + other.Width && other.Left < Left + Width && Top < other.Top + other.Height && other.Top < Top + Height;
    }

    // Where the form's own controls are once its boxes are docked. The form isn't laid out: a copy is.
    private static Dictionary<ComponentInstance, Area> PlacesOf(FormDefinition form)
    {
        var copy = form.Copy();
        AlignLayout.Of(copy);
        return form.Root.Contents.Zip(copy.Root.Contents).ToDictionary(pair => pair.First, pair => pair.Second.Class is { HasExtent: true } type && type.Has(P.Left)
            ? new Area(pair.Second.Get(P.Left), pair.Second.Get(P.Top), pair.Second.Get(P.Width), pair.Second.Get(P.Height))
            : default);
    }

    // Turns each container's order round: the windowless controls from the last one to the first, then the others, those of the form as they are given. Code
    // still lists the controls from the one on top.
    private static void Reverse(FormDefinition form, IReadOnlyList<ComponentInstance> windowed)
    {
        foreach (var container in Containers(form))
        {
            var before = container.Contents.ToList();
            var stacked = before.Where(FormDefinition.IsStacked).Reverse().ToList();
            List<ComponentInstance> after = [.. stacked.Where(control => control.Class.IsWindowless),
                .. ReferenceEquals(container, form.Root) ? windowed : stacked.Where(control => !control.Class.IsWindowless),
                .. before.Where(component => !FormDefinition.IsStacked(component))];
            Place(container, after);
            // A component that is kept as text stays just over the control that it was just over.
            var kept = container.UnmodelledContents.Select(component => component with
            {
                Position = before.Skip(component.Position).FirstOrDefault(FormDefinition.IsStacked) is { } under ? after.IndexOf(under) + 1 : 0,
            }).Reverse().ToList();
            container.UnmodelledContents.Clear();
            container.UnmodelledContents.AddRange(kept);
        }
        form.ListsFrontToBack = true;
    }

    private static void Layer(FormDefinition form)
    {
        foreach (var container in Containers(form))
        {
            var before = container.Contents.ToList();
            List<ComponentInstance> after = [.. before.OrderBy(LayerOf)];
            Place(container, after);
            // As above, where the one under it is the one before it.
            for (var i = 0; i < container.UnmodelledContents.Count; i++)
            {
                var kept = container.UnmodelledContents[i];
                container.UnmodelledContents[i] = kept with { Position = kept.Position == 0 ? 0 : after.IndexOf(before[kept.Position - 1]) + 1 };
            }
        }
    }

    // A UserForm's TabStrip is in the layer of a TextBox, though it is read as a MultiPage.
    private static int LayerOf(ComponentInstance control) => control.LegacyClass == FormsPortMap.TabStripClass ? 0
        : ReferenceEquals(control.Class, ComponentClasses.ListBox) ? 2
        : ReferenceEquals(control.Class, ComponentClasses.Frame) || ReferenceEquals(control.Class, ComponentClasses.MultiPage) ? 1 : 0;

    private static List<ComponentInstance> Containers(FormDefinition form) => [.. form.Components.Where(component => component.Contents.Count > 0)];

    private static void Place(ComponentInstance container, List<ComponentInstance> contents)
    {
        foreach (var component in contents)
            component.SetContainer(container);
    }
}
