using System.Globalization;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    /// <summary>
    /// Brings controls to the front, or sends them to the back, each among the controls of its own container. Several of one container keep their order.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls.</param>
    /// <param name="toFront">Whether they go to the front.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements; a problem, and none, for a control whose container places it by its order, as a StackPanel does.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// The element moves with its text: the last one is in front in the format 2026.1, and the first one in a former document, where a Label stays
    /// behind a CommandButton all the same.
    /// </remarks>
    public static DesignEdit Order(string document, IReadOnlyList<DesignControl> controls, bool toFront, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var found, out var missing))
                return NotFound(missing);
            foreach (var control in found)
            {
                if (!HasPlace(control))
                    return Refused("CannotMove", TextOf(control));
                if (FormLayout.IsInLine(control) || FormLayout.EdgeOf(control) != DockSide.None)
                    return Refused("CannotOrder", TextOf(control));
            }

            var isLast = toFront == (read.Form.Format == FormFormat.V2026_1);
            OrderIn(null);
            return Done(editor, found.Select(read.ControlOf));

            // The controls whose nearest container among those found is this one: what goes in an element that goes too is changed in the text that goes.
            void OrderIn(ComponentInstance? around)
            {
                foreach (var group in found.Where(control => Around(control) == around).GroupBy(control => control.Holder!).ToList())
                {
                    var all = group.Key.Arranged.Where(child => child.Class.Kind != ComponentKind.Menu).ToList();
                    var moved = all.Where(group.Contains).ToList();
                    if ((isLast ? all.TakeLast(moved.Count) : all.Take(moved.Count)).SequenceEqual(moved))
                    {
                        moved.ForEach(OrderIn);
                        continue;
                    }

                    var (owner, after) = PlaceIn(read, group.Key, moved, isLast ? all.Last(child => !moved.Contains(child)) : null);
                    editor.Move([.. moved.Select(control => (control, (Action)(() => OrderIn(control))))], owner, after);
                }
            }

            ComponentInstance? Around(ComponentInstance control)
            {
                var around = control.Holder;
                while (around is not null && !found.Contains(around))
                    around = around.Holder;
                return around;
            }
        });
    }

    // Not the form, a menu item, a page or the own area of one.
    private static bool HasPlace(ComponentInstance component) => component.Class.Kind == ComponentKind.Control && component.Class != C.Page && !component.IsOwnArea;

    private static string TextOf(ComponentInstance component) => component.IsUnnamed ? LabelOf(component) : component.ToString();

    // Arranges controls of the form as it is shown, each where `at` has it in its container.
    internal static DesignEdit Arrange(string document, FormDefinition live, IReadOnlyList<DesignControl> controls, DesignArrangement arrangement,
        Func<ComponentInstance, LayoutArea> at, CultureInfo culture) => Edit(document, culture, (read, editor) =>
    {
        if (arrangement is <= DesignArrangement.None or > DesignArrangement.SpaceDown)
            return Refused("NoArrangement");
        if (!read.TryFind(controls, out var found, out var missing))
            return NotFound(missing);
        if (found.Count < 2 || found.Contains(read.Form.Root))
            return Refused("ArrangeTwo");
        var slots = new DesignSlots(read, live);
        return (arrangement is DesignArrangement.Widths or DesignArrangement.Heights or DesignArrangement.Sizes ? Size(editor, slots, found, arrangement, at)
            : Align(read, editor, slots, found, arrangement, at)) ?? Done(editor, controls);
    });

    // A docked control has its thickness alone to change. A Line has ends, and no size.
    private static DesignEdit? Size(DesignTextEditor editor, DesignSlots slots, IReadOnlyList<ComponentInstance> found, DesignArrangement arrangement,
        Func<ComponentInstance, LayoutArea> at)
    {
        if (!HasSize(found[^1]))
            return Refused("ArrangeNone");
        var size = at(slots[found[^1]]);
        var isAny = false;
        foreach (var control in found.SkipLast(1).Where(HasSize))
        {
            var edge = FormLayout.EdgeOf(slots[control]);
            var now = at(slots[control]);
            var values = new List<(PropertyDefinition, string?)>();
            Add(arrangement != DesignArrangement.Heights && edge is not (DockSide.Top or DockSide.Bottom), P.Width, now.Width, size.Width);
            Add(arrangement != DesignArrangement.Widths && edge is not (DockSide.Left or DockSide.Right), P.Height, now.Height, size.Height);
            editor.Write(control, [.. values]);

            void Add(bool isOwn, PropertyDefinition<double> property, double was, double value)
            {
                isAny |= isOwn;
                if (isOwn && Number(property, was) != Number(property, value))
                    values.Add((property, Number(property, value)));
            }
        }
        return isAny ? null : Refused("ArrangeNone");

        static bool HasSize(ComponentInstance control) => HasPlace(control) && control.Class.Has(P.Width);
    }

    private static DesignEdit? Align(DesignDocument read, DesignTextEditor editor, DesignSlots slots, IReadOnlyList<ComponentInstance> found,
        DesignArrangement arrangement, Func<ComponentInstance, LayoutArea> at)
    {
        var leader = found[^1];
        var into = leader.Holder;
        var beside = found.Where(control => control.Holder == into && HasPlace(control)).ToList();
        if (into is null || !HasPlace(leader))
            return Refused("ArrangeNone");
        var isAcross = arrangement is DesignArrangement.Lefts or DesignArrangement.Centers or DesignArrangement.Rights or DesignArrangement.SpaceAcross;
        var isSpace = arrangement is DesignArrangement.SpaceAcross or DesignArrangement.SpaceDown;
        if (C.IsStackOrWrap(into.Class))
        {
            // Across its line, a control is where its Anchor says.
            if (isSpace || isAcross != DesignSlots.IsDown(into))
                return Refused("ArrangePanel");
            if (beside.Count < 2)
                return Refused("ArrangeNone");
            var (both, side) = isAcross ? (AnchorSides.Left | AnchorSides.Right, arrangement switch
            {
                DesignArrangement.Lefts => AnchorSides.Left,
                DesignArrangement.Rights => AnchorSides.Right,
                _ => AnchorSides.None,
            }) : (AnchorSides.Top | AnchorSides.Bottom, arrangement switch
            {
                DesignArrangement.Tops => AnchorSides.Top,
                DesignArrangement.Bottoms => AnchorSides.Bottom,
                _ => AnchorSides.None,
            });
            foreach (var control in beside.Where(control => control.Class.Has(P.Anchor)))
            {
                var anchor = control.Get(P.Anchor);
                if ((anchor & both) != side)
                    editor.Write(control, (P.Anchor, FormXamlValues.Format(anchor & ~both | side)));
            }
            return null;
        }

        if (FormLayout.EdgeOf(slots[leader]) != DockSide.None)
            return Refused("ArrangePlaced");
        // One in another column would leave its cell if its left edge followed.
        var cell = FormLayout.CellOf(slots[leader]);
        var free = beside.Where(control => FormLayout.EdgeOf(slots[control]) == DockSide.None && FormLayout.CellOf(slots[control]) is var its
            && (its?.Column == cell?.Column || !isAcross && !isSpace) && (its?.Row == cell?.Row || isAcross && !isSpace)).ToList();
        if (free.Count < (isSpace ? 3 : 2))
            return Refused(isSpace ? "SpaceThree" : "ArrangeNone");

        var places = free.ToDictionary(control => control, control => at(slots[control]));
        var target = places[leader];
        if (isSpace)
            Space();
        foreach (var control in isSpace ? [] : free.Where(control => control != leader))
        {
            var area = places[control];
            places[control] = arrangement switch
            {
                DesignArrangement.Lefts => area with { X = target.X },
                DesignArrangement.Centers => area with { X = Whole(target.X + (target.Width - area.Width) / 2) },
                DesignArrangement.Rights => area with { X = target.X + target.Width - area.Width },
                DesignArrangement.Tops => area with { Y = target.Y },
                DesignArrangement.Middles => area with { Y = Whole(target.Y + (target.Height - area.Height) / 2) },
                _ => area with { Y = target.Y + target.Height - area.Height },
            };
        }

        foreach (var group in free.Where(control => places[control] != at(slots[control])).GroupBy(control => FormLayout.CellOf(slots[control])).ToList())
        {
            var moved = group.ToList();
            var slot = slots.In(into, moved, default).First(each => each.IsFree && (group.Key is not var (row, column, _) || (each.Row, each.Column) == (row, column)));
            if (Put(read, editor, slots, into, moved, slot, control => places[control]) is { } refused)
                return refused;
        }
        return null;

        // The two at the ends stay, and what is left between them is shared in whole pixels.
        void Space()
        {
            var order = free.OrderBy(control => Start(places[control])).ThenBy(control => Start(places[control]) + Length(places[control])).ToList();
            var held = order.Skip(1).SkipLast(1).Sum(control => Length(places[control]));
            var start = Start(places[order[0]]) + Length(places[order[0]]);
            var gap = (Start(places[order[^1]]) - start - held) / (order.Count - 1);
            foreach (var control in order.Skip(1).SkipLast(1))
            {
                start += gap;
                places[control] = isAcross ? places[control] with { X = Whole(start) } : places[control] with { Y = Whole(start) };
                start += Length(places[control]);
            }
        }

        double Start(LayoutArea area) => isAcross ? area.X : area.Y;

        double Length(LayoutArea area) => isAcross ? area.Width : area.Height;

        // To the nearest pixel, and a half goes down.
        static double Whole(double value) => Math.Ceiling(value - 0.5);
    }

    /// <summary>
    /// Whether a property is set on the form as it is shown, by a function of <c>DesignForm</c>, and not by <see cref="Set(string, IReadOnlyList{DesignControl}, string, string?, CultureInfo)"/>:
    /// <c>Anchor</c>, whose controls stay where they are.
    /// </summary>
    /// <param name="property">The property's name, without regard to case.</param>
    /// <returns>Whether it is.</returns>
    public static bool SetsWithPicture(string? property) => string.Equals(property, P.Anchor.Name, StringComparison.OrdinalIgnoreCase);

    // Sets the sides that controls hold on to, and writes their places so that none moves.
    internal static DesignEdit SetAnchor(string document, FormDefinition live, IReadOnlyList<DesignControl> controls, string? value, CultureInfo culture) =>
        Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var found, out var missing))
                return NotFound(missing);
            object? parsed = null;
            if (value is not null && P.Anchor.RefusalOf(value) is { } refusal)
                return Refused(refusal);
            if (value is not null)
                FormXamlValues.TryParse(typeof(AnchorSides), value, out parsed);
            var slots = new DesignSlots(read, live);
            foreach (var control in found)
            {
                if (!control.Class.Has(P.Anchor) || control.IsOwnArea || !IsListed(P.Anchor, control.Format))
                    return Refused("NoProperty", TextOf(control), P.Anchor.Name);
                var anchor = parsed is AnchorSides sides ? sides : (AnchorSides)control.Class.DefaultOf(P.Anchor)!;
                var values = new List<(PropertyDefinition, string?)> { (P.Anchor, value is null ? null : FormXamlValues.Format(anchor)) };
                var shown = slots[control];
                if (FormLayout.IsPlaceable(control) && !FormLayout.IsInLine(shown) && FormLayout.EdgeOf(shown) == DockSide.None)
                {
                    var (room, was, margin, own) = (FormLayout.RoomOf(shown), control.Get(P.Anchor), control.Stored(P.Margin), FormLayout.OwnSizeOf(shown));
                    var (isAutoColumn, isAutoRow) = FormLayout.IsInAuto(shown);
                    var right = Along(P.Left, P.Width, AnchorSides.Left, AnchorSides.Right, room.Right, own.Width, margin.Right, isAutoColumn);
                    var bottom = Along(P.Top, P.Height, AnchorSides.Top, AnchorSides.Bottom, room.Bottom, own.Height, margin.Bottom, isAutoRow);
                    var changed = new ControlMargin(margin.Left, margin.Top, right, bottom);
                    if (changed != margin)
                        values.Add((P.Margin, changed == default ? null : FormXamlValues.Format(changed)));

                    // One direction; gives the distance from the far side.
                    double Along(PropertyDefinition<double> place, PropertyDefinition<double> size, AnchorSides near, AnchorSides far, double end, double ownLength, double distance, bool isAuto)
                    {
                        if ((was & (near | far)) == (anchor & (near | far)))
                            return distance;
                        var (isNear, isFar, start, length) = (anchor.HasFlag(near), anchor.HasFlag(far), shown.Get(place), shown.Get(size));
                        var left = Math.Round(end - start - length, 2) + 0.0;
                        // As where a control is moved (DesignSlots.ValuesOf): the place and the size are written, and no distance.
                        if (isFar && (isAuto || left < 0))
                        {
                            Write(place, start, control.IsSet(place));
                            if (control.Class.Has(size))
                                Write(size, length, control.IsSet(size));
                            return isAuto ? distance : 0;
                        }
                        // Held to the far side alone, it is where its margin says; to both, its size is what is left.
                        Write(place, isFar && !isNear ? null : start, control.IsSet(place));
                        if (control.Class.Has(size))
                            Write(size, isFar && isNear ? null : length, control.IsSet(size) || Number(size, length) == Number(size, ownLength));
                        return isFar ? left : 0;
                    }

                    void Write(PropertyDefinition<double> property, double? number, bool isSaid)
                    {
                        if (number is null ? control.IsSet(property) : !isSaid || Number(property, control.Get(property)) != Number(property, number.Value))
                            values.Add((property, number is { } written ? Number(property, written) : null));
                    }
                }
                editor.Write(control, [.. values]);
            }
            return Done(editor, controls);
        });
}
