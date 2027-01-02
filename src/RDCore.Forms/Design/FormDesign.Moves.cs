using System.Globalization;
using RDCore.Forms.Model;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

// The edits that need the form as it is shown, which DesignForm has. Places are in the coordinates that the container's controls are drawn in.
public static partial class FormDesign
{
    // What goes in a container: the controls that are dragged, in the order they are given, or a new one. A refusal where they cannot.
    internal static DesignEdit? DraggedTo(DesignDocument read, DesignControl? container, int? page, IReadOnlyList<DesignControl> controls, ComponentInstance? added,
        out ComponentInstance into, out IReadOnlyList<ComponentInstance> dragged)
    {
        into = read.Form.Root;
        dragged = added is null ? [] : [added];
        if (added is null)
        {
            if (!read.TryFind(controls, out dragged, out var missing))
                return NotFound(missing);
            if (dragged.FirstOrDefault(c => c.Class.Kind != ComponentKind.Control || c.Class == C.Page || c.IsOwnArea) is { } fixedOne)
                return Refused("CannotMove", fixedOne.IsUnnamed ? LabelOf(fixedOne) : fixedOne);
        }

        foreach (var control in dragged)
        {
            if (HolderOf(read, container, page, control.Class, out into) is { } refused)
                return refused;
            // A panel that places its controls has no place for one that has no size.
            if (C.IsStackOrWrap(into.Class) && !FormLayout.IsPlaceable(control))
                return Refused("CannotHold", into.IsUnnamed ? LabelOf(into) : into, control.Class.ClassName);
        }
        return DesignSlots.IsIn(into, dragged) ? Refused("IntoItself") : null;
    }

    // Moves controls to a slot, each to where `to` has it in a free one.
    internal static DesignEdit Move(string document, FormDefinition live, IReadOnlyList<DesignControl> controls, DesignControl? container, int? page, int? slot,
        Func<ComponentInstance, LayoutArea> to, CultureInfo culture) => Edit(document, culture, (read, editor) =>
    {
        if (DraggedTo(read, container, page, controls, null, out var into, out var dragged) is { } refused)
            return refused;
        var slots = new DesignSlots(read, live);
        var moved = DesignSlots.Outermost(read, dragged);
        return slots.In(into, dragged, default).FirstOrDefault(s => s.Number == slot) is { } found
            ? Put(read, editor, slots, into, moved, found, control => to(slots[control])) ?? Done(editor, dragged.Select(read.ControlOf))
            : Refused("NoSlot");
    });

    // Moves controls one place in the direction of an arrow key: the ones that the container of the first one places.
    internal static DesignEdit Step(string document, FormDefinition live, IReadOnlyList<DesignControl> controls, DockSide side, CultureInfo culture) =>
        Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var found, out var missing))
                return NotFound(missing);
            var slots = new DesignSlots(read, live);
            var into = found[0].Holder;
            IReadOnlyList<ComponentInstance> moved = [.. read.Components.Where(c => c.Holder == into && found.Contains(c) && FormLayout.IsPlaceable(c))];
            if (into is not null && moved.Count > 0 && side != DockSide.None)
            {
                if (FormLayout.IsInLine(moved[0]))
                {
                    if (slots.Beside(into, moved, side) is { } slot && Put(read, editor, slots, into, moved, slot, _ => default) is { } refused)
                        return refused;
                }
                else
                {
                    foreach (var control in moved.Where(c => FormLayout.EdgeOf(c) != DockSide.None && c.Class != C.StatusBar && FormLayout.EdgeOf(c) != side))
                        editor.Write(control, (P.Dock, side.ToString()));
                }
            }
            return Done(editor, found.Select(read.ControlOf));
        });

    // Adds a control in a slot, or, where there is none, after the others of a panel that places them, and at `at` anywhere else.
    internal static DesignEdit AddIn(string document, FormDefinition live, string className, DesignControl? container, int? page, int? slot,
        Func<ComponentInstance, (double X, double Y)> at, double? width, double? height, CultureInfo culture) => Edit(document, culture, (read, editor) =>
    {
        if (New(read, className, width, height, out var size) is not { } added)
            return Refused("NoClass", className);
        if (DraggedTo(read, container, page, [], added, out var into, out _) is { } refused)
            return refused;
        if (added.Class == C.Page)
        {
            editor.Add(added, into, last: true, ElementOf(read, editor, into, added));
            return Done(editor, [DesignDocument.PageOf(into, into.Contents.Count)]);
        }

        var slots = new DesignSlots(read, live);
        var (x, y) = at(slots[into]);
        var all = slots.In(into, [added], default);
        var found = slot is { } number ? all.FirstOrDefault(s => s.Number == number)
            : C.IsStackOrWrap(into.Class) ? all.MaxBy(s => s.Number)
            : all.FirstOrDefault(s => s.IsFree && x >= s.Zone.X && y >= s.Zone.Y && x < s.Zone.X + s.Zone.Width && y < s.Zone.Y + s.Zone.Height)
                ?? all.FirstOrDefault(s => s.IsFree) ?? all[0];
        if (found is null)
            return Refused("NoSlot");
        var values = slots.ValuesOf(added, into, found, new(x, y, size.Width, size.Height), null);
        if (RefusalOf(values) is { } refusal)
            return Refused(refusal);
        DesignSlots.Apply(added, values.Select(v => (v.Property, v.Value is double end ? read.InText(added.Class, into, end) : v.Value)));
        slots.TryOrder(into, [added], found, out var after);
        var (owner, before) = PlaceIn(read, into, [added], after);
        editor.Add(added, owner, before, ElementOf(read, editor, into, added));
        return Done(editor, [read.ControlOf(added)]);
    });

    private static DesignEdit? Put(DesignDocument read, DesignTextEditor editor, DesignSlots slots, ComponentInstance into, IReadOnlyList<ComponentInstance> moved,
        PanelSlot slot, Func<ComponentInstance, LayoutArea> to)
    {
        var isByMargin = slot.IsFree && moved.Any(control => control.IsSet(P.Anchor));
        var rooms = isByMargin ? slots.Rooms(into, moved, slot, to) : null;
        var changes = moved.ToDictionary(control => control, control => slots.ValuesOf(control, into, slot, to(control), rooms?.Invoke(control)));
        if (changes.Values.Select(RefusalOf).FirstOrDefault(refusal => refusal is not null) is { } problem)
            return Refused(problem);

        if (!slots.TryOrder(into, moved, slot, out var after))
        {
            foreach (var control in moved)
                Write(control);
            return null;
        }
        var (owner, before) = PlaceIn(read, into, moved, after);
        editor.Move([.. moved.Select(control => (control, (Action)(() => Write(control))))], owner, before);
        return null;

        void Write(ComponentInstance control) => editor.Write(control, [.. changes[control].Select(change => (change.Property, change.Value switch
        {
            null => null,
            double number => Number(change.Property, read.InText(control.Class, into, number)),
            var value => Xaml.FormXamlValues.Format(change.Property.ValueType, value),
        }))]);
    }

    private static string? RefusalOf(List<(PropertyDefinition Property, object? Value)> values) => values.Where(v => v.Value is double)
        .Select(v => v.Property.RefusalOf(Number(v.Property, (double)v.Value!))).FirstOrDefault(refusal => refusal is not null);

    // The element that holds what goes after a child of a container: the container's own area, where its other children are in it or there are none.
    private static (System.Xml.Linq.XElement Owner, System.Xml.Linq.XElement? After) PlaceIn(DesignDocument read, ComponentInstance into,
        IReadOnlyList<ComponentInstance> moved, ComponentInstance? after)
    {
        if (after is not null)
            return (read.ElementOf(after).Parent!, read.ElementOf(after));
        var first = into.Arranged.FirstOrDefault(child => !moved.Contains(child) && child.Class.Kind != ComponentKind.Menu);
        return (first is null ? read.ElementOf(into.OwnArea ?? into) : read.ElementOf(first).Parent!, null);
    }
}
