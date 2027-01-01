using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Model;

// An area in the coordinates that a container's children have their Left and Top in, in pixels.
internal readonly record struct LayoutArea(double X, double Y, double Width, double Height)
{
    // The part of this area that is in another one, which can be empty.
    public LayoutArea In(LayoutArea other)
    {
        var (x, y) = (Math.Max(X, other.X), Math.Max(Y, other.Y));
        return new(x, y, Math.Max(0, Math.Min(X + Width, other.X + other.Width) - x), Math.Max(0, Math.Min(Y + Height, other.Y + other.Height) - y));
    }
}

// The sides of what a control is held in, from the corner that its Left and Top count from.
internal readonly record struct LayoutRoom(double Left, double Top, double Right, double Bottom);

// What the layout of a form knows of one of its components: how far a control is from the sides of its container that it is held to, and for a container
// the area its children were last placed in.
internal sealed class LayoutPlace
{
    // Whether the distances were taken from the form as it was read, or as the control was added.
    // Also set for a docked control, which has none: it is measured where it is as it is undocked.
    public bool IsLoaded;
    public LayoutAxis X = new();
    public LayoutAxis Y = new();
    // Whether the control's height is the one its caption takes, as its document writes none: it follows a width that the layout gives.
    public bool IsHeightFitted;
    // The corner that the control's Left and Top count from, in the coordinates its container's controls are drawn in.
    public double OriginX;
    public double OriginY;
    // What a panel without a name shows of the control, in the same coordinates: null where no such panel holds it.
    public LayoutArea? Shown;
    public LayoutArea Area;
    // The corner that the children count from, where no cell says otherwise, and the area less its padding, from that corner.
    public double CornerX;
    public double CornerY;
    public LayoutArea Inside;
    // What the docked children leave of it, from that corner.
    public LayoutRoom Room;
    // Where its rows end, from that corner: where a StatusBar at the bottom starts, which is the one docked control that the cells stop at.
    public double RowsEnd;
    // The cells, where the container has rows or columns.
    public GridTracks? Rows;
    public GridTracks? Columns;
    // Whether the component's children are to be placed, and how many times it was begun.
    public bool IsDirty;
    public int Passes;
}

// One direction of a control's place: left to right, or top to bottom.
internal struct LayoutAxis()
{
    // Whether the document or code gave the control's Left, or its Top, which then says where it is; if not, its distance from the near side does.
    public bool Counts;
    // Whether Distance is to be measured from where the control is, and whether Near is, where the control has no Left that counts.
    public bool IsToMeasure;
    public bool IsNearToMeasure;
    // From the control to the far side of the room, where it is held to that side; from the middle of the room to the control's, where it is held to neither.
    // Not rounded, so that a size that comes back brings everything back.
    public double Distance;
    // What the layout gave last. A control can take another size than it was given, as a list that shows whole rows: it is not given the same one again.
    public double At = double.NaN;
    public double Size = double.NaN;
    // The size that the document, a program or a user gave it, which a stretched one asks for and takes back.
    public double Own = double.NaN;
    // Where its Left, or its Top, was put, if that counts; if not, its distance from the near side of the room: its margin's, or what was measured since.
    public double Near;
    // Whether a StackPanel or a WrapPanel stretches it across.
    public bool IsStretched;
}

// The layout of a form in the format 2026.1. In each container, docked children take the edges in the order of the document, the first one outermost, and
// what they leave is the room; every other control keeps its distances from the sides of the room that its Anchor names. A form in another format, and a VB6
// form that is not ported, has none: AlignLayout places its aligned controls.
//
// It follows the form from the moment it is made: a change is laid out before the assignment that makes it returns, and before the PropertyChanged of that
// change, so what handles one reads final places. The changes it makes itself are told as each control is placed: what handles one of those can read a control
// that is placed after it, or one inside it, where it was. A handler that changes the form meanwhile is laid out too, and the pass it interrupts starts again.
// It goes from the form in: a container is sized, its inside is asked, and what it holds is placed.
//
// It goes over the layout's tree (ComponentInstance.Arranged), which has the panels without a name. A StackPanel and a WrapPanel place their children in
// PlaceInLines; every other container docks them first, and PlaceChildren places the others in the room that is left, or in the part of it in their cell.
// A Left and a Top count from the corner of what directly holds the control, and OriginOf says where that corner is for what draws it.
internal sealed class FormLayout
{
    private const AnchorSides Default = AnchorSides.Left | AnchorSides.Top;

    // What changes the inside of a container, its size apart.
    private static readonly HashSet<PropertyDefinition> InsideProperties =
    [
        P.Caption, P.Font, P.BorderStyle, P.Appearance, P.ScrollWidth, P.ScrollHeight, P.TabStyle, P.TabOrientation, P.MultiRow, P.TabFixedWidth,
        P.TabFixedHeight, P.SelectedIndex, P.Padding, P.Spacing, P.PanelOrientation, P.RowHeights, P.ColumnWidths,
    ];

    private static readonly HashSet<PropertyDefinition> Followed =
        [P.Left, P.Top, P.Width, P.Height, P.Anchor, P.Margin, P.Dock, P.GridRow, P.GridColumn, P.Visible, .. InsideProperties];

    private readonly ComponentInstance root;
    private readonly Func<ComponentInstance, LayoutArea?>? inside;
    private readonly bool showsHidden;
    private readonly List<ComponentInstance> dirty = [];
    private int holds;
    private int runs;
    // Whether the next change is one the layout makes, and the control it is placing, or that answers with the size it takes.
    private bool isPlacing;
    private ComponentInstance? placed;

    private FormLayout(FormDefinition form, Func<ComponentInstance, LayoutArea?>? inside, bool showsHidden)
    {
        root = form.Root;
        this.inside = inside;
        this.showsHidden = showsHidden;
        root.Layout = this;
        if (ReferenceEquals(root.Class, ComponentClasses.MDIForm))
        {
            foreach (var box in root.Arranged.Where(control => control.Class.Has(P.Align) && EdgeOf(control) == DockSide.None).ToList())
                box.Place(P.Dock, DockSide.Top);
        }
        form.ControlAdded += (_, e) => Changed(e.Holder ?? e.Container);
        form.ControlRemoved += (_, e) => Changed(e.Holder ?? e.Container);
        form.ContainerChanged += (_, e) => Moved(e.Control, e.PreviousHolder);
        foreach (var container in root.ArrangedDescendants().Prepend(root).Where(component => component.Class.IsContainer).ToList())
            Mark(container);
        Run();
    }

    // The layout of a form in the format 2026.1, made and laid out the first time it is asked for; null for any other form. inside gives the area of a container
    // whose edges the drawing decides, such as a Frame's caption or a MultiPage's tabs, in its children's coordinates:
    // null where the model knows it. A designer shows hidden controls, which take their room there.
    public static FormLayout? Of(FormDefinition form, Func<ComponentInstance, LayoutArea?>? inside = null, bool showsHidden = false) =>
        form.Format == FormFormat.V2026_1 ? form.Root.Layout ?? new FormLayout(form, inside, showsHidden) : null;

    // Whether forms of a format have a property. A document of another format does not take it, and no designer shows it there.
    public static bool Has(FormFormat format, PropertyDefinition property) =>
        ReferenceEquals(property, P.Align) || ReferenceEquals(property, P.Default) || ReferenceEquals(property, P.Cancel) ? format != FormFormat.V2026_1
        : ReferenceEquals(property, P.DefaultButtonName) || ReferenceEquals(property, P.CancelButtonName) ? format != FormFormat.VB6
        : format == FormFormat.V2026_1 || !ReferenceEquals(property, P.Anchor) && !ReferenceEquals(property, P.Margin) && !ReferenceEquals(property, P.Dock)
            && !ReferenceEquals(property, P.GridRow) && !ReferenceEquals(property, P.GridColumn) && !FormLimits.IsLimit(property);

    // Whether a StackPanel or a WrapPanel places a control, after the one before it.
    public static bool IsInLine(ComponentInstance component) => component.Holder is { } holder && ComponentClasses.IsStackOrWrap(holder.Class);

    // The corner that a component's Left and Top, or the ends of a Line, count from, in the coordinates its container's controls are drawn in.
    public static (double X, double Y) OriginOf(ComponentInstance component) => component.Held is { } held ? (held.OriginX, held.OriginY) : default;

    // What the panels without a name around a component show of it, in the coordinates its container's controls are drawn in; null where none holds it.
    public static LayoutArea? ShownOf(ComponentInstance component) => component.Held?.Shown;

    // What a panel without a name shows of what it holds, in the same coordinates: what is in it, and in the ones around it.
    public static LayoutArea ShownIn(ComponentInstance panel)
    {
        var area = AreaDrawn(panel);
        return ShownOf(panel) is { } around ? area.In(around) : area;
    }

    // Where a panel is drawn, in the coordinates its container's controls are drawn in.
    public static LayoutArea AreaDrawn(ComponentInstance panel)
    {
        var (x, y) = OriginOf(panel);
        return new(x + panel.Get(P.Left), y + panel.Get(P.Top), panel.Get(P.Width), panel.Get(P.Height));
    }

    // The area of a container less its padding, in the coordinates the container's controls are drawn in.
    public static LayoutArea InsideOf(ComponentInstance container)
    {
        if (container.Held is not { } held)
            return default;
        var (x, y) = CornerOf(container, held);
        return held.Inside with { X = x + held.Inside.X, Y = y + held.Inside.Y };
    }

    // The part of that area that the container's cells share, in the same coordinates.
    public static LayoutArea CellAreaOf(ComponentInstance container) => container.Held is { } held
        ? InsideOf(container) with { Height = held.RowsEnd - held.Inside.Y } : default;

    // The size that a control has of its own, whatever stretches it now: what it takes along to another place.
    public static (double Width, double Height) OwnSizeOf(ComponentInstance component) =>
        (Own(component.Held?.X.Own, component.Get(P.Width)), Own(component.Held?.Y.Own, component.Get(P.Height)));

    private static double Own(double? own, double now) => own is { } size && !double.IsNaN(size) ? size : now;

    // The cells of a container that has rows or columns, row by row, in the coordinates the container's controls are drawn in; none for any other.
    public static IReadOnlyList<LayoutArea> CellsOf(ComponentInstance container)
    {
        if (container.Held is not { Rows: { } rows, Columns: { } columns } held)
            return [];
        var (x, y) = CornerOf(container, held);
        var cells = new List<LayoutArea>(rows.Count * columns.Count);
        for (var row = 0; row < rows.Count; row++)
        {
            for (var column = 0; column < columns.Count; column++)
                cells.Add(new(x + columns.Starts[column], y + rows.Starts[row], columns.Sizes[column], rows.Sizes[row]));
        }
        return cells;
    }

    // The corner that what a container holds counts from, where no cell says otherwise, in the coordinates the container's controls are drawn in.
    public static (double X, double Y) CornerOf(ComponentInstance container) => container.Held is { } held ? CornerOf(container, held) : default;

    // Where a container's corner is drawn: what a panel without a name holds is drawn on the container around it.
    private static (double X, double Y) CornerOf(ComponentInstance container, LayoutPlace held) => container.IsUnnamed
        ? (held.OriginX + container.Get(P.Left) + held.CornerX, held.OriginY + container.Get(P.Top) + held.CornerY)
        : (held.CornerX, held.CornerY);

    // The edge a control is docked to, which it is not where its container reads no Dock.
    public static DockSide EdgeOf(ComponentInstance component) => IsInLine(component) ? DockSide.None : DockOf(component);

    // A control's Dock, or its Align on a form in another format.
    public static DockSide DockOf(ComponentInstance component)
    {
        if (component.Format != FormFormat.V2026_1)
            return component.Class.Has(P.Align) ? (DockSide)component.Get(P.Align) : DockSide.None;
        return IsPlaceable(component) && component.Class.Has(P.Dock) ? component.Stored(P.Dock) : DockSide.None;
    }

    // Whether the layout gives a control its width (across) or its height: it is docked along that side, or held to both of its edges. A StackPanel and a
    // WrapPanel give neither along their lines.
    public static bool Stretches(ComponentInstance component, bool across)
    {
        if (component.LayoutOfForm is null)
            return false;
        if (IsInLine(component) && across != (component.Holder!.Get(P.PanelOrientation) == PanelOrientation.Vertical))
            return false;
        var edge = EdgeOf(component);
        if (edge != DockSide.None)
            return across ? edge is DockSide.Top or DockSide.Bottom : edge is DockSide.Left or DockSide.Right;
        var (near, far) = SidesOf(component, across);
        return near && far;
    }

    // The edge a control keeps as its Dock is set: a box of an MDI form is always docked.
    public static DockSide Taken(ComponentInstance component, DockSide value)
    {
        if (component.Format != FormFormat.V2026_1)
            return component.Class.Has(P.Align) ? (DockSide)AlignLayout.Taken(component, (Align)value) : value;
        return value == DockSide.None && component.Class.Has(P.Align) && ReferenceEquals(component.Holder?.Class, ComponentClasses.MDIForm)
            ? component.Stored(P.Dock) : value;
    }

    // The margin a program reads: how far a control is from the sides it is held to. Where its Left counts, the margin's left is what was set.
    public static ControlMargin MarginOf(ComponentInstance component)
    {
        var margin = component.Stored(P.Margin);
        if (component.Held is not { IsLoaded: true } held || component.Container is null || EdgeOf(component) != DockSide.None)
            return margin;
        var anchor = AnchorOf(component);
        return margin with
        {
            Left = anchor.HasFlag(AnchorSides.Left) && !held.X.Counts ? held.X.Near : margin.Left,
            Top = anchor.HasFlag(AnchorSides.Top) && !held.Y.Counts ? held.Y.Near : margin.Top,
            Right = anchor.HasFlag(AnchorSides.Right) ? held.X.Distance : margin.Right,
            Bottom = anchor.HasFlag(AnchorSides.Bottom) ? held.Y.Distance : margin.Bottom,
        };
    }

    // Whether the layout decides a control's Left, or its Top, as its size changes: it is held to another side than the left one, or than the top one, or a
    // panel places it.
    public static bool Decides(ComponentInstance component, PropertyDefinition<double> place) =>
        component.LayoutOfForm is not null && (IsInLine(component) || EdgeOf(component) == DockSide.None
            && SidesOf(component, ReferenceEquals(place, P.Left)) is not (true, false));

    // The size a control takes of the one it was given, as a list that shows whole rows does: its distances are still those it was given.
    public static void Settle(ComponentInstance component, PropertyDefinition<double> size, double value) => Settle(component, () => component.Set(size, value));

    public static void Settle(ComponentInstance component, Action change)
    {
        if (component.LayoutOfForm is not { } layout)
        {
            change();
            return;
        }
        var outer = layout.placed;
        layout.placed = component;
        try
        {
            change();
        }
        finally
        {
            layout.placed = outer;
        }
    }

    // What a component's change does, once its values are stored and before anything else is told.
    public static void Changed(ComponentInstance component, IReadOnlyList<(PropertyDefinition Property, object? Value)> step, object?[] before)
    {
        for (var i = 0; i < step.Count; i++)
        {
            if (!Followed.Contains(step[i].Property))
                continue;
            component.LayoutOfForm?.Follow(component, step, before);
            return;
        }
    }

    // Whether changes are being made together or laid out: some of the form's controls may not have their place yet.
    public bool IsBusy => holds > 0 || runs > 0;

    // Everything is in its place, and the change that moved it has not been told of yet.
    public event Action? Placed;

    // Makes changes to a component that are laid out once, after the last one, where its form has a layout.
    public static void Together(ComponentInstance component, Action change)
    {
        if (component.LayoutOfForm is { } layout)
            layout.Together(change);
        else
            change();
    }

    // Makes changes that are laid out once, after the last one.
    public void Together(Action change)
    {
        holds++;
        try
        {
            change();
        }
        finally
        {
            holds--;
            Run();
        }
    }

    // Lays a container out again after a change to what it holds.
    public void Rearrange(ComponentInstance container, Action change) => Together(() =>
    {
        change();
        Mark(container);
    });

    // Gives a component other values, which are then read as a document's: what they do not say follows from the rest.
    public void Reload(ComponentInstance component, Action change) => Together(() =>
    {
        change();
        component.Held = null;
        Mark(component.Holder ?? component);
    });

    private void Follow(ComponentInstance component, IReadOnlyList<(PropertyDefinition Property, object? Value)> step, object?[] before)
    {
        var isMine = isPlacing;
        isPlacing = false;
        for (var i = 0; i < step.Count; i++)
        {
            var property = step[i].Property;
            if (!Followed.Contains(property))
                continue;
            if (CodeUnits.IsExtent(property) && Equals(before[i], step[i].Value))
            {
                // A Left or a Top that code sets counts from then on, also where its margin had put the control there already.
                if (!isMine && !IsInLine(component) && EdgeOf(component) == DockSide.None && component.Held is { IsLoaded: true } held)
                {
                    if (ReferenceEquals(property, P.Left))
                        (held.X.Counts, held.X.Near) = (true, component.Get(P.Left));
                    else if (ReferenceEquals(property, P.Top))
                        (held.Y.Counts, held.Y.Near) = (true, component.Get(P.Top));
                }
                continue;
            }
            if (!isMine && component.Container is not null)
                Take(component, property);
            // The inside of what has a size, and of what shows a caption or tabs around it.
            if (component.Class.IsContainer
                && (ReferenceEquals(property, P.Width) || ReferenceEquals(property, P.Height) || InsideProperties.Contains(property)
                    // What a panel without a name holds is drawn from its place.
                    || component.IsUnnamed && (ReferenceEquals(property, P.Left) || ReferenceEquals(property, P.Top))))
                Mark(component);
            if (ReferenceEquals(property, P.Font))
                MarkContainersIn(component);
        }
        if (!isMine)
            Run();
    }

    // A control's change that a program, a user or the control itself makes.
    private void Take(ComponentInstance component, PropertyDefinition property)
    {
        var container = component.Holder!;
        // A page's tab.
        if (ReferenceEquals(component.Class, ComponentClasses.Page))
        {
            if (ReferenceEquals(property, P.Visible) || ReferenceEquals(property, P.Caption))
                Mark(container);
            return;
        }
        if (!IsPlaceable(component))
            return;
        if (component.Held is not { IsLoaded: true } held)
        {
            Mark(container);
            return;
        }
        // A size that a control takes in place of the one it was given isn't its own.
        if (!ReferenceEquals(placed, component))
        {
            if (ReferenceEquals(property, P.Width))
                held.X.Own = component.Get(P.Width);
            else if (ReferenceEquals(property, P.Height))
                (held.Y.Own, held.IsHeightFitted) = (component.Get(P.Height), false);
        }
        if (IsInLine(component))
        {
            TakeInLine(component, property, held);
            Mark(container);
            return;
        }
        var isDocked = EdgeOf(component) != DockSide.None;
        if (ReferenceEquals(property, P.Left) || ReferenceEquals(property, P.Width))
            TakeExtent(ref held.X, SidesOf(component, across: true), isPlace: ReferenceEquals(property, P.Left));
        else if (ReferenceEquals(property, P.Top) || ReferenceEquals(property, P.Height))
            TakeExtent(ref held.Y, SidesOf(component, across: false), isPlace: ReferenceEquals(property, P.Top));
        else if (ReferenceEquals(property, P.Anchor) || ReferenceEquals(property, P.Dock))
        {
            // It stays where it is.
            Measure(held);
            Mark(container);
        }
        else if (ReferenceEquals(property, P.Margin))
        {
            var margin = component.Stored(P.Margin);
            if (!held.X.Counts)
                held.X.Near = margin.Left;
            if (!held.Y.Counts)
                held.Y.Near = margin.Top;
            if (SidesOf(component, across: true).Far)
                held.X.Distance = margin.Right;
            if (SidesOf(component, across: false).Far)
                held.Y.Distance = margin.Bottom;
            Mark(container);
        }
        else if (ReferenceEquals(property, P.Visible) && isDocked || ReferenceEquals(property, P.GridRow) || ReferenceEquals(property, P.GridColumn))
            Mark(container);
        // An Auto row or column is as large as its controls ask for.
        if (container.Held is { } around && (around.Rows is { HasAuto: true } || around.Columns is { HasAuto: true }))
            Mark(container);

        void TakeExtent(ref LayoutAxis axis, (bool Near, bool Far) sides, bool isPlace)
        {
            if (isDocked)
            {
                Mark(container);
                return;
            }
            if (isPlace)
                axis.Counts = axis.IsToMeasure = true;
            else if (sides is (true, true))
                // A size it takes in place of the one it was given is not measured.
                axis.IsToMeasure |= !ReferenceEquals(placed, component);
            // What is held to the left and the top alone moves nothing but itself.
            if (sides is not (true, false))
                Mark(container);
        }
    }

    // In a StackPanel or a WrapPanel, a size measures how far a stretched control is from the other side, and a margin says it.
    private void TakeInLine(ComponentInstance component, PropertyDefinition property, LayoutPlace held)
    {
        if (ReferenceEquals(property, P.Width))
            held.X.IsToMeasure |= !ReferenceEquals(placed, component);
        else if (ReferenceEquals(property, P.Height))
            held.Y.IsToMeasure |= !ReferenceEquals(placed, component);
        else if (ReferenceEquals(property, P.Margin))
        {
            var margin = component.Stored(P.Margin);
            (held.X.Near, held.Y.Near, held.X.Distance, held.Y.Distance) = (margin.Left, margin.Top, margin.Right, margin.Bottom);
        }
    }

    private void Changed(ComponentInstance container)
    {
        Mark(container);
        Run();
    }

    private void Moved(ComponentInstance control, ComponentInstance previous)
    {
        var container = control.Holder!;
        // It is where it was, on top.
        if (ReferenceEquals(previous, container))
            return;
        if (control.Held is { IsLoaded: true } held)
            Measure(held);
        Mark(previous);
        Mark(container);
        // The font it has from its container can be another one.
        if (control.Class.IsContainer)
            Mark(control);
        MarkContainersIn(control);
        Run();
    }

    // The control stays where it is, and its distances are measured there. That gives it no Left and no Top of its own: a margin set later still moves it.
    private static void Measure(LayoutPlace held)
    {
        held.X = Measured(held.X);
        held.Y = Measured(held.Y);

        static LayoutAxis Measured(in LayoutAxis axis) =>
            new() { Counts = axis.Counts, IsToMeasure = true, IsNearToMeasure = true, Own = axis.Own, Near = axis.Near };
    }

    private static LayoutPlace HeldOf(ComponentInstance component) => component.Held ??= new LayoutPlace();

    private void Mark(ComponentInstance container)
    {
        var held = HeldOf(container);
        if (held.IsDirty)
            return;
        held.IsDirty = true;
        dirty.Add(container);
    }

    private void MarkContainersIn(ComponentInstance component)
    {
        if (!component.Class.IsContainer)
            return;
        foreach (var container in component.Descendants().Where(held => held.Class.IsContainer))
            Mark(container);
    }

    private void Run()
    {
        if (holds > 0)
            return;
        runs++;
        try
        {
            RunAll();
        }
        finally
        {
            runs--;
        }
        if (!IsBusy)
            Placed?.Invoke();
    }

    private void RunAll()
    {
        while (holds == 0 && dirty.Count > 0)
        {
            var container = dirty[0];
            dirty.RemoveAt(0);
            var held = HeldOf(container);
            held.IsDirty = false;
            // It can have been removed since.
            if (!ReferenceEquals(container.LayoutOfForm, this))
                continue;
            var isDone = false;
            try
            {
                LayOut(container, held);
                isDone = true;
            }
            finally
            {
                // A handler's error leaves the rest for the next change.
                if (!isDone)
                    Mark(container);
            }
        }
    }

    private void LayOut(ComponentInstance container, LayoutPlace held)
    {
        var pass = ++held.Passes;
        // Its pages fill it.
        if (ReferenceEquals(container.Class, ComponentClasses.MultiPage))
        {
            foreach (var page in container.Contents)
                Mark(page);
            return;
        }
        held.Area = AreaOf(container, held.Area);
        Pad(container, held);
        var (x, y) = CornerOf(container, held);
        LayoutArea? shown = container.IsUnnamed ? ShownIn(container) : null;
        for (var i = 0; i < container.Arranged.Count; i++)
        {
            var control = container.Arranged[i];
            if (IsPlaceable(control))
                Meet(control);
            // What is in a cell counts from it: PlaceChildren says where that is.
            if (held.Columns is null || !IsPlaceable(control) || EdgeOf(control) != DockSide.None)
                CountFrom(control, x, y, shown);
        }
        if (IsInterrupted(held, pass))
            return;
        if (ComponentClasses.IsStackOrWrap(container.Class))
            PlaceInLines(container, held, pass);
        else if (Dock(container, held, pass) is { } room)
        {
            held.Room = room;
            PlaceChildren(container, held, pass);
        }
    }

    // Takes the padding off a container's area, and finds its cells and the corner that what it holds counts from: that of the area inside the padding, or, for
    // a form, a Frame, a PictureBox or a page with no rows, columns or padding, the container's own.
    private static void Pad(ComponentInstance container, LayoutPlace held)
    {
        var area = held.Area;
        var panel = ComponentClasses.IsPanel(container.Class) ? container : container.OwnArea;
        if (panel is null)
        {
            held.Inside = area;
            return;
        }
        var padding = panel.Get(P.Padding);
        var hasCells = panel.Class.Has(P.RowHeights) && (panel.Get(P.RowHeights).Length > 0 || panel.Get(P.ColumnWidths).Length > 0);
        if (hasCells)
        {
            (held.Rows ??= new()).Read(panel.Get(P.RowHeights));
            (held.Columns ??= new()).Read(panel.Get(P.ColumnWidths));
        }
        else
            held.Rows = held.Columns = null;
        var isPlain = ReferenceEquals(panel, container.OwnArea) && !hasCells && padding == default;
        (held.CornerX, held.CornerY) = isPlain ? (0, 0) : (area.X + padding.Left, area.Y + padding.Top);
        held.Inside = new(area.X + padding.Left - held.CornerX, area.Y + padding.Top - held.CornerY,
            Math.Max(0, area.Width - padding.Left - padding.Right), Math.Max(0, area.Height - padding.Top - padding.Bottom));
    }

    // The first time the layout meets a control, it has the size of its document, and the Left and the Top if they are written.
    private static void Meet(ComponentInstance control)
    {
        var held = HeldOf(control);
        if (!held.IsLoaded)
        {
            (held.X.Counts, held.Y.Counts) = (control.IsSet(P.Left), control.IsSet(P.Top));
            (held.X.Near, held.Y.Near) = (MarginsOf(control).Left, MarginsOf(control).Top);
        }
        if (double.IsNaN(held.X.Own))
            held.X.Own = control.Get(P.Width);
        if (double.IsNaN(held.Y.Own))
            held.Y.Own = control.Get(P.Height);
    }

    // Says which corner a control's Left and Top count from, and what the panels without a name around it show of it, which its Left tells too.
    private void CountFrom(ComponentInstance control, double x, double y, LayoutArea? shown)
    {
        var held = HeldOf(control);
        var (isAcross, isDown) = (held.OriginX != x || held.Shown != shown, held.OriginY != y);
        if (!isAcross && !isDown)
            return;
        (held.OriginX, held.OriginY, held.Shown) = (x, y, shown);
        if (control.IsUnnamed)
        {
            Mark(control);
            return;
        }
        if (isAcross)
            control.RaiseMoved(across: true);
        if (isDown)
            control.RaiseMoved(across: false);
    }

    private bool IsShown(ComponentInstance control) => showsHidden || control.IsUnnamed || control.Get(P.Visible);

    // Whether the children of a container have been placed again since a pass began, or are to be: a handler changed something meanwhile.
    private static bool IsInterrupted(LayoutPlace held, int pass) => held.IsDirty || held.Passes != pass;

    private LayoutArea AreaOf(ComponentInstance container, LayoutArea last)
    {
        double width, height;
        if (ReferenceEquals(container.Class, ComponentClasses.Page))
            (width, height) = (container.Container!.Get(P.Width), container.Container.Get(P.Height));
        else
            (width, height) = (container.Get(P.Width), container.Get(P.Height));
        // A minimised window has no size, and what is on it keeps its place.
        if (width == 0 && height == 0 && container.Class.Has(P.WindowState) && container.Get(P.WindowState) == WindowState.Minimized)
            return last;
        if (ComponentClasses.IsPanel(container.Class) || inside?.Invoke(container) is not { } area)
        {
            if (ReferenceEquals(container.Class, ComponentClasses.PictureBox))
            {
                var (across, down) = Drawing.DrawingScale.InsideOf(container);
                (width, height) = (Units.FromTwips(across), Units.FromTwips(down));
            }
            area = new LayoutArea(0, 0, width, height);
        }
        // What scrolls is laid out in the whole area it scrolls.
        return !container.Class.Has(P.ScrollWidth) ? area : area with
        {
            Width = Math.Max(area.Width, container.Get(P.ScrollWidth) - area.X),
            Height = Math.Max(area.Height, container.Get(P.ScrollHeight) - area.Y),
        };
    }

    // Places the docked children of a container, and gives the room they leave; null where the pass was interrupted. A hidden one keeps its place and takes no
    // room.
    private LayoutRoom? Dock(ComponentInstance container, LayoutPlace held, int pass)
    {
        var area = held.Inside;
        double left = area.X, top = area.Y, right = area.X + area.Width, bottom = area.Y + area.Height;
        held.RowsEnd = bottom;
        for (var i = 0; i < container.Arranged.Count; i++)
        {
            var control = container.Arranged[i];
            var edge = EdgeOf(control);
            if (edge == DockSide.None)
                continue;
            // Code that undocks it finds it placed: nothing its document says places it then.
            HeldOf(control).IsLoaded = true;
            if (!IsShown(control))
                continue;
            double across = Math.Max(0, right - left), down = Math.Max(0, bottom - top);
            double width = control.Get(P.Width), height = control.Get(P.Height);
            switch (edge)
            {
                case DockSide.Top:
                    Give(control, left, top, across, height);
                    top += Pixels(height);
                    break;
                case DockSide.Bottom:
                    bottom -= Pixels(height);
                    if (ReferenceEquals(control.Class, ComponentClasses.StatusBar))
                        held.RowsEnd = Math.Max(area.Y, bottom);
                    Give(control, left, bottom, across, height);
                    break;
                case DockSide.Left:
                    Give(control, left, top, width, down);
                    left += Pixels(width);
                    break;
                default:
                    right -= Pixels(width);
                    Give(control, right, top, width, down);
                    break;
            }
            if (IsInterrupted(held, pass))
                return null;
        }
        return new LayoutRoom(left, top, right, bottom);
    }

    // Places what is not docked in the room, each control by its Anchor: in a container with cells, in the part of the room that is in the control's.
    private void PlaceChildren(ComponentInstance container, LayoutPlace held, int pass)
    {
        if (held is { Rows: { } rows, Columns: { } columns })
            Share(container, held.Inside with { Height = held.RowsEnd - held.Inside.Y }, rows, columns);
        else
            (rows, columns) = (null, null);
        var (cornerX, cornerY) = CornerOf(container, held);
        LayoutArea? shown = container.IsUnnamed ? ShownIn(container) : null;
        for (var i = 0; i < container.Arranged.Count; i++)
        {
            var control = container.Arranged[i];
            if (!IsPlaceable(control) || EdgeOf(control) != DockSide.None)
                continue;
            var place = HeldOf(control);
            var margin = MarginsOf(control);
            if (rows is not null && columns is not null)
            {
                var (row, column) = CellOf(control, rows, columns);
                CountFrom(control, cornerX + columns.Starts[column], cornerY + rows.Starts[row], shown);
            }
            var room = RoomOf(control, held);
            var (x, width) = Place(ref place.X, place.IsLoaded, SidesOf(control, across: true), room.Left, room.Right, margin.Left, margin.Right,
                control.Get(P.Left), control.Get(P.Width), control.IsSet(P.Width));
            var (y, height) = Place(ref place.Y, place.IsLoaded, SidesOf(control, across: false), room.Top, room.Bottom, margin.Top, margin.Bottom,
                control.Get(P.Top), control.Get(P.Height), control.IsSet(P.Height));
            place.IsLoaded = true;
            Give(control, x, y, width, height);
            if (IsInterrupted(held, pass))
                return;
        }
    }

    // The room that a control which is not docked is held in: its container's, or the part of it that is in its cell.
    public static LayoutRoom RoomOf(ComponentInstance control) => control.Holder?.Held is { } held ? RoomOf(control, held) : default;

    private static LayoutRoom RoomOf(ComponentInstance control, LayoutPlace held)
    {
        var whole = held.Room;
        if (held is not { Rows: { } rows, Columns: { } columns })
            return whole;
        var (row, column) = CellOf(control, rows, columns);
        var (left, top) = (columns.Starts[column], rows.Starts[row]);
        return new(Math.Max(0, whole.Left - left), Math.Max(0, whole.Top - top),
            Math.Min(columns.Sizes[column], whole.Right - left), Math.Min(rows.Sizes[row], whole.Bottom - top));
    }

    // The row and the column of a container's cells that a control is in; null outside cells.
    public static (int Row, int Column, int Columns)? CellOf(ComponentInstance control)
    {
        if (!IsPlaceable(control) || EdgeOf(control) != DockSide.None || control.Holder?.Held is not { Rows: { } rows, Columns: { } columns })
            return null;
        var (row, column) = CellOf(control, rows, columns);
        return (row, column, columns.Count);
    }

    // Whether the column of a control's cell, and its row, are as large as their controls ask for.
    public static (bool Column, bool Row) IsInAuto(ComponentInstance control) =>
        CellOf(control) is var (row, column, _) && control.Holder!.Held is { Rows: { } rows, Columns: { } columns } ? (columns.IsAuto(column), rows.IsAuto(row)) : default;

    private static ControlMargin MarginsOf(ComponentInstance control) => control.Class.Has(P.Margin) ? control.Stored(P.Margin) : default;

    private static (int Row, int Column) CellOf(ComponentInstance control, GridTracks rows, GridTracks columns) =>
        (rows.IndexOf(control.Class.Has(P.GridRow) ? control.Get(P.GridRow) : 0), columns.IndexOf(control.Class.Has(P.GridColumn) ? control.Get(P.GridColumn) : 0));

    // Shares the area of a container out to its rows and columns. An Auto one is as large as its largest control asks for.
    private void Share(ComponentInstance container, LayoutArea area, GridTracks rows, GridTracks columns)
    {
        rows.Clear();
        columns.Clear();
        if (rows.HasAuto || columns.HasAuto)
        {
            for (var i = 0; i < container.Arranged.Count; i++)
            {
                var control = container.Arranged[i];
                if (!IsPlaceable(control) || EdgeOf(control) != DockSide.None || !IsShown(control))
                    continue;
                var place = HeldOf(control);
                var margin = MarginsOf(control);
                var (row, column) = CellOf(control, rows, columns);
                columns.Ask(column, AskOf(place.X, place.IsLoaded, SidesOf(control, across: true), margin.Right, control.Get(P.Left), control.Get(P.Width)));
                rows.Ask(row, AskOf(place.Y, place.IsLoaded, SidesOf(control, across: false), margin.Bottom, control.Get(P.Top), control.Get(P.Height)));
            }
        }
        columns.Share(area.Width);
        rows.Share(area.Height);
    }

    // What a control asks of an Auto column, or row: its size and its margins, with its Left in place of the left one where it was put there, or its
    // distance from there where that was measured. The distance measured to the other side isn't asked for, nor a size it is stretched to.
    private static double AskOf(in LayoutAxis axis, bool isLoaded, (bool Near, bool Far) sides, double farMargin, double at, double size)
    {
        var near = axis.IsNearToMeasure || axis.Counts && (axis.IsToMeasure || !isLoaded) ? at : axis.Near;
        return near + (sides is (true, true) ? axis.Own : size) + farMargin;
    }

    // Places the children of a StackPanel or a WrapPanel one after the other, in their order. A StackPanel has one line, as wide as it is; a WrapPanel starts
    // another where one is full, and each is as high as its highest control. A hidden one has no place in them.
    private void PlaceInLines(ComponentInstance container, LayoutPlace held, int pass)
    {
        var isDown = container.Get(P.PanelOrientation) == PanelOrientation.Vertical;
        var wraps = ReferenceEquals(container.Class, ComponentClasses.WrapPanel);
        var spacing = container.Get(P.Spacing);
        var (along, across) = isDown ? (held.Inside.Height, held.Inside.Width) : (held.Inside.Width, held.Inside.Height);
        var start = 0d;
        for (var first = 0; first < container.Arranged.Count;)
        {
            var (end, high) = LineFrom(container, first, isDown, spacing, wraps ? along : double.PositiveInfinity);
            var lineEnd = wraps ? start + high : across;
            var at = 0d;
            for (var i = first; i < end; i++)
            {
                var control = container.Arranged[i];
                if (!IsPlaceable(control))
                    continue;
                var place = HeldOf(control);
                // Code can take it elsewhere before it is ever shown here.
                place.IsLoaded = true;
                if (!IsShown(control))
                    continue;
                var margin = MarginsOf(control);
                var sides = SidesOf(control, across: isDown);
                double x, y, width = control.Get(P.Width), height = control.Get(P.Height);
                if (isDown)
                {
                    (x, width) = PlaceAcross(ref place.X, sides, start, lineEnd, margin.Left, margin.Right, control.Get(P.Left), width);
                    y = PlaceAlong(ref place.Y, ref at, margin.Top, margin.Bottom, height);
                }
                else
                {
                    (y, height) = PlaceAcross(ref place.Y, sides, start, lineEnd, margin.Top, margin.Bottom, control.Get(P.Top), height);
                    x = PlaceAlong(ref place.X, ref at, margin.Left, margin.Right, width);
                }
                at += spacing;
                Give(control, x, y, width, height);
                if (IsInterrupted(held, pass))
                    return;
            }
            first = end;
            start = lineEnd + spacing;
        }
    }

    // Where the line that starts at a child ends, before a child or after the last one, and how high it is.
    private (int End, double High) LineFrom(ComponentInstance container, int first, bool isDown, double spacing, double room)
    {
        double at = 0, high = 0;
        var isEmpty = true;
        for (var i = first; i < container.Arranged.Count; i++)
        {
            var control = container.Arranged[i];
            if (!IsPlaceable(control) || !IsShown(control))
                continue;
            var margin = MarginsOf(control);
            var place = HeldOf(control);
            // One that is stretched across asks for its own size.
            var wide = margin.Left + (isDown && place.X.IsStretched ? place.X.Own : control.Get(P.Width)) + margin.Right;
            var tall = margin.Top + (!isDown && place.Y.IsStretched ? place.Y.Own : control.Get(P.Height)) + margin.Bottom;
            at += (isEmpty ? 0 : spacing) + (isDown ? tall : wide);
            if (!isEmpty && at > room)
                return (i, high);
            isEmpty = false;
            high = Math.Max(high, isDown ? wide : tall);
        }
        return (container.Arranged.Count, high);
    }

    private static double PlaceAlong(ref LayoutAxis axis, ref double at, double nearMargin, double farMargin, double size)
    {
        axis = new LayoutAxis { Counts = axis.Counts, Own = axis.Own, Near = nearMargin, Distance = farMargin };
        var place = Whole(at + nearMargin);
        at += nearMargin + size + farMargin;
        return place;
    }

    // Across the line, a control is where its Anchor and its margins say. Nothing else does: its own place is not read, and only a size set while it is
    // stretched measures how far it is from the other side.
    private static (double At, double Size) PlaceAcross(ref LayoutAxis axis, (bool Near, bool Far) sides, double start, double end, double nearMargin,
        double farMargin, double at, double size)
    {
        var isStretched = sides is (true, true);
        if (!isStretched || !axis.IsStretched)
        {
            if (axis.IsStretched)
                size = axis.Own;
            (axis.IsToMeasure, axis.Distance) = (false, sides.Far ? farMargin : 0);
        }
        var counts = axis.Counts;
        (axis.IsStretched, axis.Counts, axis.IsNearToMeasure, axis.Near) = (isStretched, false, false, nearMargin);
        var place = Place(ref axis, isLoaded: true, sides, start, end, nearMargin, farMargin, at, size, isSizeWritten: false);
        // Once it is out of the line, whether it was ever given a Left matters again.
        axis.Counts = counts;
        return place;
    }

    // One direction of a control's place in the room, from start to end: where it goes and how long it is, which is what it has where nothing changed.
    private static (double At, double Size) Place(ref LayoutAxis axis, bool isLoaded, (bool Near, bool Far) sides, double start, double end,
        double nearMargin, double farMargin, double at, double size, bool isSizeWritten)
    {
        var middle = (start + nearMargin + end - farMargin) / 2;
        var (isMeasured, isNearMeasured) = (axis.IsToMeasure, axis.IsNearToMeasure);
        axis.IsToMeasure = axis.IsNearToMeasure = false;
        if (!isLoaded)
        {
            axis.Distance = sides.Far ? farMargin : 0;
            // A document that says where the control ends wins over its margin.
            isMeasured = sides switch
            {
                (true, true) => isSizeWritten,
                (true, false) => false,
                _ => axis.Counts,
            };
        }
        if (axis.Counts)
        {
            if (!isLoaded || isMeasured)
                axis.Near = at;
        }
        // A distance that the control already keeps isn't measured again: its place was rounded.
        else if (isNearMeasured && at != Whole(start + axis.Near))
            axis.Near = at - start;
        if (isMeasured)
        {
            var from = axis.Counts || !sides.Near ? at : start + axis.Near;
            axis.Distance = sides.Far ? end - from - size : from + size / 2 - middle;
        }
        var (newAt, newSize) = (at, size);
        if (sides.Near)
        {
            if (!axis.Counts)
                newAt = Whole(start + axis.Near);
            if (sides.Far)
                newSize = Math.Max(0, Whole(end - axis.Distance - newAt));
        }
        else
            newAt = Whole(sides.Far ? end - axis.Distance - size : middle + axis.Distance - size / 2);
        // What was measured is where the control is, to the fraction of a pixel.
        var result = (axis.At == newAt || isNearMeasured || isMeasured && axis.Counts ? at : newAt, axis.Size == newSize || isMeasured ? size : newSize);
        (axis.At, axis.Size) = (newAt, newSize);
        return result;
    }

    // Gives a control its place, in one change.
    private void Give(ComponentInstance control, double left, double top, double width, double height)
    {
        List<(PropertyDefinition, object?)>? step = null;
        Add(P.Left, left);
        Add(P.Top, top);
        Add(P.Width, width);
        Add(P.Height, height);
        if (step is null)
            return;
        var outer = placed;
        (placed, isPlacing) = (control, true);
        try
        {
            control.Place(step);
        }
        finally
        {
            placed = outer;
        }

        void Add(PropertyDefinition<double> property, double value)
        {
            if (control.Get(property) != value)
                (step ??= new(4)).Add((property, value));
        }
    }

    // A control with a place and a size of its own: not a Line, a page or a component a form does not show.
    public static bool IsPlaceable(ComponentInstance component) =>
        component.Class is { Kind: ComponentKind.Control, HasExtent: true } type && type.Has(P.Left) && type.Has(P.Width);

    // An MDI form's controls are docked, or stay where they are.
    public static AnchorSides AnchorOf(ComponentInstance component) =>
        !component.Class.Has(P.Anchor) || ReferenceEquals(component.Holder?.Class, ComponentClasses.MDIForm) ? Default : component.Get(P.Anchor);

    // Whether a control is held to its left and its right side, or to its top and its bottom one.
    private static (bool Near, bool Far) SidesOf(ComponentInstance component, bool across)
    {
        var anchor = AnchorOf(component);
        return across
            ? ((anchor & AnchorSides.Left) != 0, (anchor & AnchorSides.Right) != 0)
            : ((anchor & AnchorSides.Top) != 0, (anchor & AnchorSides.Bottom) != 0);
    }

    // A place that falls on half a pixel is rounded down. Never -0, which a document would write.
    private static double Whole(double value) => Math.Ceiling(value - 0.5) + 0d;

    // How many pixels of its container's edge a docked control takes.
    private static double Pixels(double value) => Math.Round(value, MidpointRounding.AwayFromZero);
}
