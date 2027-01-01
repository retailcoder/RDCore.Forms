using RDCore.Forms.Model;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

// A place in a container where controls can go. X and Y are where a control at Left 0, Top 0 in a free one is. All is in the coordinates that the container's
// controls are drawn in.
internal sealed record PanelSlot(int Number, LayoutArea Zone)
{
    public bool IsFree { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    // The edge that what goes there is docked to, and the cell it is in.
    public DockSide Edge { get; init; }
    public int Row { get; init; }
    public int Column { get; init; }
}

// Where controls go in a slot: themselves, and the others of the container that move.
internal sealed record SlotPreview(IReadOnlyList<LayoutArea> Place, IReadOnlyList<(ComponentInstance Control, LayoutArea Area)> Moves);

// The slots of the containers of a form, and what puts controls in one. The form is its document's, as it was read, and `live` is the same one as it is shown:
// laid out, with the sizes its controls took. Neither changes: what a slot does is tried on a copy of the document's form, changed before it is laid out, as the
// document will be once it is edited.
internal sealed class DesignSlots
{
    // Above this many controls in a container, the slots do not say where they go.
    public const int MostMoves = 40;

    private readonly DesignDocument read;
    private readonly Dictionary<ComponentInstance, ComponentInstance> shown;

    public DesignSlots(DesignDocument read, FormDefinition live)
    {
        this.read = read;
        shown = Pairs(read.Form, live).ToDictionary<ComponentInstance, ComponentInstance>(ReferenceEqualityComparer.Instance);
    }

    // The component shown for one of the document's.
    public ComponentInstance this[ComponentInstance written] => shown[written];

    // The components of two forms of one document, the panels without a name included.
    private static IEnumerable<KeyValuePair<ComponentInstance, ComponentInstance>> Pairs(FormDefinition one, FormDefinition other) =>
        Everything(one).Zip(Everything(other), KeyValuePair.Create);

    private static IEnumerable<ComponentInstance> Everything(FormDefinition form) => form.Root.ArrangedDescendants().Prepend(form.Root)
        .SelectMany(component => component.OwnArea is { } area ? new[] { component, area } : [component]);

    // The slots of a container for controls that are dragged, or added. The first one whose zone has the mouse is meant; client is the part of the container
    // that shows.
    public IReadOnlyList<PanelSlot> In(ComponentInstance into, IReadOnlyList<ComponentInstance> dragged, LayoutArea client)
    {
        if (C.IsStackOrWrap(into.Class))
            return InLines(into, dragged, client);
        // A StatusBar is docked wherever it is, and a page goes after the others.
        if (dragged.All(control => control.Class == C.StatusBar || control.Class == C.Page))
            return [new(0, client) { Edge = DockSide.Bottom }];
        var (x, y) = FormLayout.CornerOf(shown[into]);
        if (into.Class == C.DockPanel && !dragged.All(FormLayout.IsPlaceable))
        {
            // A Line and a Timer have no edge to be docked to.
            return [new(4, client) { IsFree = true, X = x, Y = y }];
        }
        if (into.Class == C.DockPanel)
        {
            double across = Math.Min(28, client.Width / 4), down = Math.Min(28, client.Height / 4);
            var middle = new LayoutArea(client.X + across, client.Y + down, client.Width - 2 * across, client.Height - 2 * down);
            return
            [
                new(0, client with { Height = down }) { Edge = DockSide.Top },
                new(1, client with { Y = client.Y + client.Height - down, Height = down }) { Edge = DockSide.Bottom },
                new(2, middle with { X = client.X, Width = across }) { Edge = DockSide.Left },
                new(3, middle with { X = client.X + client.Width - across, Width = across }) { Edge = DockSide.Right },
                new(4, middle) { IsFree = true, X = x, Y = y },
            ];
        }

        var cells = FormLayout.CellsOf(shown[into]);
        return cells.Count == 0 ? [new(0, client) { IsFree = true, X = x, Y = y }] : InCells(into, cells, client);
    }

    private IReadOnlyList<PanelSlot> InCells(ComponentInstance into, IReadOnlyList<LayoutArea> cells, LayoutArea client)
    {
        var columns = shown[into].Held!.Columns!.Count;
        var used = into.Arranged.Select(control => FormLayout.CellOf(shown[control])).OfType<(int Row, int Column, int)>().Select(cell => (cell.Row, cell.Column)).ToHashSet();
        var inside = FormLayout.CellAreaOf(shown[into]);
        var slots = cells.Select((cell, number) =>
        {
            var (row, column) = (number / columns, number % columns);
            var seen = Seen(cell, isEmpty: !used.Contains((row, column)), inside);
            // What is beside the outer cells is theirs.
            var left = column == 0 ? Math.Min(client.X, seen.X) : seen.X;
            var top = row == 0 ? Math.Min(client.Y, seen.Y) : seen.Y;
            var right = Math.Max(seen.X + seen.Width, column == columns - 1 ? client.X + client.Width : double.NegativeInfinity);
            var bottom = Math.Max(seen.Y + seen.Height, number + columns >= cells.Count ? client.Y + client.Height : double.NegativeInfinity);
            return (IsSmall: seen != cell, Slot: new PanelSlot(number, new(left, top, right - left, bottom - top))
            {
                IsFree = true,
                X = cell.X,
                Y = cell.Y,
                Row = row,
                Column = column,
            });
        });
        // A cell that shows larger than it is lies over those beside it: at the far side, over those before it.
        return [.. slots.OrderByDescending(slot => slot.IsSmall).Select(slot => slot.Slot)];
    }

    // An empty panel or cell is drawn and takes the mouse, however small it is. At the far side of what it is in, it grows the other way.
    public static LayoutArea Seen(LayoutArea area, bool isEmpty, LayoutArea? within = null)
    {
        const double smallest = 16;
        if (!isEmpty)
            return area;
        if (area.Width < smallest)
            area = area with { X = within is { } across ? Math.Max(across.X, Math.Min(area.X, across.X + across.Width - smallest)) : area.X, Width = smallest };
        if (area.Height < smallest)
            area = area with { Y = within is { } down ? Math.Max(down.Y, Math.Min(area.Y, down.Y + down.Height - smallest)) : area.Y, Height = smallest };
        return area;
    }

    // A StackPanel and a WrapPanel have a slot before each child, and one after the last: a zone ends at the middle of a child, as it is now.
    private List<PanelSlot> InLines(ComponentInstance into, IReadOnlyList<ComponentInstance> dragged, LayoutArea client)
    {
        var isDown = IsDown(into);
        var wraps = into.Class == C.WrapPanel;
        var slots = new List<PanelSlot>();
        var lines = LinesOf(into, dragged);
        var (start, end) = isDown ? (client.Y, client.Y + client.Height) : (client.X, client.X + client.Width);
        var (from, last) = isDown ? (client.X, client.X + client.Width) : (client.Y, client.Y + client.Height);
        var number = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var to = !wraps ? last : i + 1 < lines.Count ? (line.End + lines[i + 1].Start) / 2 : line.End + into.Get(P.Spacing) / 2;
            for (var k = 0; k <= line.Kept.Count; k++)
                Add(number + k, k == 0 ? start : MiddleOf(line.Kept[k - 1], isDown), k == line.Kept.Count ? end : MiddleOf(line.Kept[k], isDown), from, to);
            number += line.Kept.Count;
            from = to;
        }

        if (wraps || lines.Count == 0)
            Add(number, start, end, from, last);
        return slots;

        void Add(int slot, double near, double far, double top, double bottom) =>
            slots.Add(new(slot, isDown ? new(top, near, bottom - top, far - near) : new(near, top, far - near, bottom - top)));
    }

    public static bool IsDown(ComponentInstance panel) => panel.Get(P.PanelOrientation) == PanelOrientation.Vertical;

    private double MiddleOf(ComponentInstance control, bool isDown)
    {
        var area = AreaOf(shown[control]);
        return isDown ? area.Y + area.Height / 2 : area.X + area.Width / 2;
    }

    // The lines of a panel as they are, each with the children that are not dragged and where it is across: one line for a StackPanel. None that only has
    // dragged ones.
    private List<(List<ComponentInstance> Kept, double Start, double End)> LinesOf(ComponentInstance into, IReadOnlyList<ComponentInstance> dragged)
    {
        var isDown = IsDown(into);
        var lines = new List<(List<ComponentInstance> Kept, double Start, double End)>();
        var last = double.PositiveInfinity;
        foreach (var child in into.Arranged.Where(FormLayout.IsPlaceable))
        {
            var area = AreaOf(shown[child]);
            var (at, start, end) = isDown ? (area.Y, area.X, area.X + area.Width) : (area.X, area.Y, area.Y + area.Height);
            if (lines.Count == 0 || into.Class == C.WrapPanel && at <= last)
                lines.Add(([], start, end));
            last = at;
            var line = lines[^1];
            if (!dragged.Contains(child))
                line.Kept.Add(child);
            lines[^1] = (line.Kept, Math.Min(line.Start, start), Math.Max(line.End, end));
        }

        lines.RemoveAll(line => line.Kept.Count == 0);
        return lines;
    }

    // Where the layout has a control, or a panel without a name.
    public static LayoutArea AreaOf(ComponentInstance component)
    {
        var (x, y) = FormLayout.OriginOf(component);
        return new(x + component.Get(P.Left), y + component.Get(P.Top), component.Get(P.Width), component.Get(P.Height));
    }

    // The slot that an arrow key takes controls to in a StackPanel or a WrapPanel: one place along the line of the first of them, or the nearest place in the
    // line beside it. Null where there is none that way.
    public PanelSlot? Beside(ComponentInstance into, IReadOnlyList<ComponentInstance> moved, DockSide side)
    {
        var isDown = IsDown(into);
        var step = side is DockSide.Left or DockSide.Top ? -1 : 1;
        var kept = into.Arranged.Where(child => FormLayout.IsPlaceable(child) && !moved.Contains(child)).ToList();
        int number;
        if (isDown == side is DockSide.Top or DockSide.Bottom)
            number = into.Arranged.TakeWhile(child => child != moved[0]).Count(kept.Contains) + step;
        else
        {
            var lines = LinesOf(into, []);
            var at = lines.FindIndex(line => line.Kept.Contains(moved[0])) + step;
            if (at < 0 || at >= lines.Count)
                return null;
            var middle = MiddleOf(moved[0], isDown);
            number = lines.Take(at).SelectMany(line => line.Kept).Count(kept.Contains)
                + lines[at].Kept.Count(child => kept.Contains(child) && MiddleOf(child, isDown) < middle);
        }

        return number < 0 || number > kept.Count ? null : new(number, default);
    }

    // The size that a control takes along: its own where its container decided the size it is shown in, and the one it is shown in where its anchors did.
    public (double Width, double Height) SizeOf(ComponentInstance control)
    {
        if (!shown.TryGetValue(control, out var live))
            return (control.Get(P.Width), control.Get(P.Height));
        if (FormLayout.IsInLine(live) || FormLayout.EdgeOf(live) != DockSide.None)
            return FormLayout.OwnSizeOf(live);
        return (live.Get(P.Width), live.Get(P.Height));
    }

    // The size that a control shows in once it is let go in a free slot: a list that shows whole rows takes less than its own.
    public (double Width, double Height) ShownSizeOf(ComponentInstance control)
    {
        var live = shown[control];
        var (width, height) = SizeOf(control);
        var (isAcross, isDown) = IsStretched(live);
        return (isAcross ? width : live.Get(P.Width), isDown ? height : live.Get(P.Height));
    }

    // Whether the layout decides a control's width, and its height.
    private static (bool Across, bool Down) IsStretched(ComponentInstance live)
    {
        var anchor = FormLayout.AnchorOf(live);
        var edge = FormLayout.EdgeOf(live);
        var isLine = FormLayout.IsInLine(live);
        var isDown = isLine && IsDown(live.Holder!);
        return (edge is DockSide.Top or DockSide.Bottom || edge == DockSide.None && (!isLine || isDown) && anchor.HasFlag(AnchorSides.Left | AnchorSides.Right),
            edge is DockSide.Left or DockSide.Right || edge == DockSide.None && (!isLine || !isDown) && anchor.HasFlag(AnchorSides.Top | AnchorSides.Bottom));
    }

    // The values that change of a control that goes to a slot, null for one that is taken out of the document. `to` is where a free slot has it. The room is
    // needed where the control's margins are to say where it is.
    public List<(PropertyDefinition Property, object? Value)> ValuesOf(ComponentInstance control, ComponentInstance into, PanelSlot slot, LayoutArea to, LayoutRoom? room)
    {
        var values = new List<(PropertyDefinition, object?)>();
        if (!FormLayout.IsPlaceable(control))
        {
            // It counts from the container's corner, also where there are cells.
            var (x, y) = FormLayout.CornerOf(shown[into]);
            foreach (var (property, value) in FormDesign.PlaceOf(control, into.IsUnnamed ? into.Container : into, to.X - x, to.Y - y, to.Width, to.Height))
                Set(property, value);
            return values;
        }

        var live = shown.GetValueOrDefault(control);
        var wasFree = live is not null && !FormLayout.IsInLine(live) && FormLayout.EdgeOf(live) == DockSide.None;
        var isLine = C.IsStackOrWrap(into.Class);
        var unset = control.Class.Has(P.Dock) ? control.Class.DefaultOf(P.Dock) : DockSide.None;
        var edge = slot.IsFree ? unset : slot.Edge;
        var isFree = !isLine && edge == DockSide.None;
        // In the same place as it was but for its Left and its Top.
        var stays = isFree && wasFree && control.Holder == into && (FormLayout.CellOf(live!) is not var (row, column, _) || (row, column) == (slot.Row, slot.Column));
        var margin = control.Class.Has(P.Margin) ? control.Stored(P.Margin) : default;
        var (width, height) = SizeOf(control);
        var (ownWidth, ownHeight) = live is null ? (width, height) : FormLayout.OwnSizeOf(live);

        if (control.Class.Has(P.Dock))
            Set(P.Dock, edge == unset ? null : edge);
        if (control.Class.Has(P.GridRow))
        {
            Set(P.GridRow, isFree && slot.Row > 0 ? (short)slot.Row : null);
            Set(P.GridColumn, isFree && slot.Column > 0 ? (short)slot.Column : null);
        }

        var anchor = control.Class.Has(P.Anchor) ? control.Get(P.Anchor) : AnchorSides.Left | AnchorSides.Top;
        var cells = shown[into].Held;
        var (left, right) = Along(P.Left, P.Width, to.X - slot.X, width, ownWidth, margin.Left, margin.Right, anchor.HasFlag(AnchorSides.Left),
            anchor.HasFlag(AnchorSides.Right), isLine ? IsDown(into) : edge is DockSide.Top or DockSide.Bottom, room?.Right, cells?.Columns?.IsAuto(slot.Column) is true);
        var (top, bottom) = Along(P.Top, P.Height, to.Y - slot.Y, height, ownHeight, margin.Top, margin.Bottom, anchor.HasFlag(AnchorSides.Top),
            anchor.HasFlag(AnchorSides.Bottom), isLine ? !IsDown(into) : edge is DockSide.Left or DockSide.Right, room?.Bottom, cells?.Rows?.IsAuto(slot.Row) is true);
        if (control.Class.Has(P.Margin))
        {
            var changed = new ControlMargin(left, top, right, bottom);
            if (changed != margin)
                Set(P.Margin, changed == default ? null : changed);
        }
        return values;

        // One direction of its place; gives its margins.
        (double Near, double Far) Along(PropertyDefinition<double> place, PropertyDefinition<double> size, double at, double length, double own, double nearMargin,
            double farMargin, bool near, bool far, bool isStretchedThere, double? end, bool isAuto)
        {
            if (!isFree)
            {
                // A margin that said where it was in a free place says nothing of its distance from others.
                if (isLine && wasFree)
                    (nearMargin, farMargin) = (near && !control.IsSet(place) ? 0 : nearMargin, far ? 0 : farMargin);
                Set(place, null);
                if (wasFree && near && far && length != own && !isStretchedThere)
                    Set(size, length);
                return (nearMargin, farMargin);
            }

            if (stays && FormDesign.Number(place, live!.Get(place)) == FormDesign.Number(place, at))
                return (nearMargin, farMargin);
            // Held to the far side alone by its margin, and not by where its document says that it is.
            var isByMargin = far && (near ? !control.IsSet(size) : !(wasFree && control.IsSet(place)));
            var distance = isByMargin && end is { } side ? Math.Round(side - at - length, 2) + 0.0 : farMargin;
            // An Auto cell would grow with the distance from its far side, and a cell that ends before the control does has none: the document says the place
            // and the size instead.
            if (far && (isAuto || isByMargin && distance < 0))
            {
                Set(place, at);
                if (near ? !control.IsSet(size) : control.Get(size) != length)
                    Set(size, length);
                return (nearMargin, isAuto && (stays || !wasFree) ? farMargin : 0);
            }
            Set(place, isByMargin && !near ? null : at);
            // Its place is measured with its size there: that of a label that fits its text can be another one than the document's.
            if (!near && !isByMargin && control.Get(size) != length)
                Set(size, length);
            return (nearMargin, distance);
        }

        void Set(PropertyDefinition property, object? value)
        {
            if (value is double number)
                value = Written(property, number);
            if (value is null ? control.IsSet(property) : !control.IsSet(property) || !Equals(control.GetBoxed(property), value))
                values.Add((property, value));
        }

        static double Written(PropertyDefinition property, double value) =>
            double.Parse(FormDesign.Number(property, value), System.Globalization.CultureInfo.InvariantCulture);
    }

    // The sibling that controls go after in a slot, null for before all of them. False where they stay in the order they are in.
    public bool TryOrder(ComponentInstance into, IReadOnlyList<ComponentInstance> moved, PanelSlot slot, out ComponentInstance? after)
    {
        var kept = into.Arranged.Where(child => !moved.Contains(child) && child.Class.Kind != ComponentKind.Menu).ToList();
        if (C.IsStackOrWrap(into.Class))
            after = slot.Number == 0 ? null : kept.Where(FormLayout.IsPlaceable).ElementAt(slot.Number - 1);
        else if (slot.IsFree)
        {
            after = read.Form.Format == FormFormat.V2026_1 ? kept.LastOrDefault() : null;
            if (moved.All(control => control.Holder == into))
                return false;
        }
        else
            after = kept.FindLast(child => FormLayout.EdgeOf(child) == slot.Edge) ?? kept.FindLast(child => FormLayout.EdgeOf(child) != DockSide.None);

        var order = into.Arranged.Where(child => child.Class.Kind != ComponentKind.Menu).ToList();
        kept.InsertRange(after is null ? 0 : kept.IndexOf(after) + 1, moved);
        return !kept.SequenceEqual(order);
    }

    // Where controls land in each of some slots that are not free, and where the others go.
    public IReadOnlyDictionary<int, SlotPreview> Preview(ComponentInstance into, IReadOnlyList<ComponentInstance> dragged, IReadOnlyList<ComponentInstance> inOrder,
        IEnumerable<PanelSlot> slots)
    {
        var previews = new Dictionary<int, SlotPreview>();
        var others = into.Arranged.Where(child => FormLayout.IsPlaceable(child) && !dragged.Contains(child)).ToList();
        if (others.Count > MostMoves)
            others = [];
        Trial? trial = null;
        foreach (var slot in slots.DistinctBy(slot => slot.Number))
        {
            // In a line, another order is all that is different. Elsewhere a control can be held to what the one before left.
            if (trial is null || !C.IsStackOrWrap(into.Class))
                trial = Try(into, inOrder, slot, control => ValuesOf(control, into, slot, default, null));
            else
                trial.Layout!.Rearrange(trial[into], () => Arrange(trial, into, inOrder, slot));
            var tried = trial;
            var (x, y) = CanvasOf(tried[into]);
            var (wasX, wasY) = CanvasOf(shown[into]);
            previews.Add(slot.Number, new([.. dragged.Select(There)],
                [.. others.Select(control => (control, Area: There(control))).Where(move => move.Area != AreaOf(shown[move.control]))]));

            // The container can move too, as what was before it in another panel leaves.
            LayoutArea There(ComponentInstance control) =>
                AreaOf(tried[control]) is var area ? area with { X = area.X + x - wasX, Y = area.Y + y - wasY } : default;
        }
        return previews;
    }

    // The room that each control has in a free slot, once they are there.
    public Func<ComponentInstance, LayoutRoom> Rooms(ComponentInstance into, IReadOnlyList<ComponentInstance> inOrder, PanelSlot slot, Func<ComponentInstance, LayoutArea> to)
    {
        var trial = Try(into, inOrder, slot, control => ValuesOf(control, into, slot, to(control), null));
        return control => FormLayout.RoomOf(trial[control]);
    }

    // Where the canvas that a container's controls are drawn on is, but for what the containers around it have beside their own.
    private static (double X, double Y) CanvasOf(ComponentInstance container)
    {
        var (x, y) = (0d, 0d);
        for (var around = container.IsUnnamed ? container.Container : container; around is not null; around = around.Container)
        {
            if (!FormLayout.IsPlaceable(around))
                continue;
            var area = AreaOf(around);
            (x, y) = (x + area.X, y + area.Y);
        }
        return (x, y);
    }

    private sealed class Trial(Dictionary<ComponentInstance, ComponentInstance> copies)
    {
        public FormLayout? Layout;

        public ComponentInstance this[ComponentInstance written] => copies[written];
    }

    private Trial Try(ComponentInstance into, IReadOnlyList<ComponentInstance> moved, PanelSlot slot,
        Func<ComponentInstance, List<(PropertyDefinition Property, object? Value)>> valuesOf)
    {
        var form = read.Form.Copy();
        var copies = Pairs(read.Form, form).ToDictionary<ComponentInstance, ComponentInstance>(ReferenceEqualityComparer.Instance);
        var lives = new Dictionary<ComponentInstance, ComponentInstance>(ReferenceEqualityComparer.Instance);
        foreach (var (written, copy) in copies)
        {
            var live = shown[written];
            lives.Add(copy, live);
            if (FormLayout.IsPlaceable(written))
                TakeSize(copy, live);
        }

        foreach (var control in moved.Where(control => !copies.ContainsKey(control)))
        {
            var added = control.IsUnnamed ? ComponentInstance.Unnamed(control.Class) : new ComponentInstance(control.Class, control.Name);
            foreach (var (property, value) in control.SetValues)
                added.TryRead(property, value);
            copies.Add(control, added);
        }

        var trial = new Trial(copies);
        var values = moved.Select(valuesOf).ToList();
        foreach (var (control, changes) in moved.Zip(values))
            Apply(copies[control], changes);
        Arrange(trial, into, moved, slot);
        trial.Layout = FormLayout.Of(form, InsideOf, showsHidden: true);
        return trial;

        // What the drawing knows of a container's edges, at the size it has here.
        LayoutArea? InsideOf(ComponentInstance container)
        {
            if (!lives.TryGetValue(container, out var live) || live.Held is not { } held)
                return null;
            var (sized, was) = container.Class == C.Page ? (container.Container!, live.Container!) : (container, live);
            return held.Area with
            {
                Width = Math.Max(0, held.Area.Width + sized.Get(P.Width) - was.Get(P.Width)),
                Height = Math.Max(0, held.Area.Height + sized.Get(P.Height) - was.Get(P.Height)),
            };
        }
    }

    public static void Apply(ComponentInstance control, IEnumerable<(PropertyDefinition Property, object? Value)> values)
    {
        foreach (var (property, value) in values)
        {
            if (value is null)
                control.Reset(property);
            else
                control.TryRead(property, value);
        }
    }

    // Gives a copy the size its control took as it was drawn, as a label that fits its text does, but where the layout stretches it.
    private static void TakeSize(ComponentInstance copy, ComponentInstance live)
    {
        var (isAcross, isDown) = IsStretched(live);
        if (!isAcross)
            Take(P.Width);
        if (!isDown)
            Take(P.Height);

        void Take(PropertyDefinition<double> size)
        {
            if (copy.Get(size) != live.Get(size))
                copy.TryRead(size, live.Get(size));
        }
    }

    private void Arrange(Trial trial, ComponentInstance into, IReadOnlyList<ComponentInstance> moved, PanelSlot slot)
    {
        if (!TryOrder(into, moved, slot, out var after) && slot.IsFree)
            return;
        var (holder, before) = (trial[into], after is null ? null : trial[after]);
        foreach (var control in moved.Select(control => trial[control]))
        {
            var container = holder.IsUnnamed ? holder.Container! : holder;
            if (!control.IsUnnamed && control.Container != container)
                control.SetContainer(container);
            control.ArrangeIn(holder);
            control.ArrangeIn(holder, before is null ? 0 : IndexOf(holder.Arranged, before) + 1);
            before = control;
        }

        static int IndexOf(IReadOnlyList<ComponentInstance> among, ComponentInstance control)
        {
            var at = 0;
            while (among[at] != control)
                at++;
            return at;
        }
    }

    // What is to be moved of some controls, in the order of the document: one that is in another goes with it.
    public static IReadOnlyList<ComponentInstance> Outermost(DesignDocument read, IReadOnlyList<ComponentInstance> controls) =>
        [.. read.Components.Where(control => controls.Contains(control) && !IsIn(control.Holder, controls))];

    public static bool IsIn(ComponentInstance? component, IReadOnlyList<ComponentInstance> controls)
    {
        for (; component is not null; component = component.Holder)
        {
            if (controls.Contains(component))
                return true;
        }
        return false;
    }
}
