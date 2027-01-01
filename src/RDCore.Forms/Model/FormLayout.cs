using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Model;

// An area in the coordinates that a container's children have their Left and Top in, in pixels.
internal readonly record struct LayoutArea(double X, double Y, double Width, double Height);

// What the layout of a form knows of one of its components: how far a control is from the sides of its container that it is held to, and for a container
// the area its children were last placed in.
internal sealed class LayoutPlace
{
    // Whether the distances were taken from the form as it was read, or as the control was added.
    // Also set for a docked control, which has none: it is measured where it is as it is undocked.
    public bool IsLoaded;
    public LayoutAxis X = new();
    public LayoutAxis Y = new();
    public LayoutArea Area;
    // Whether the component's children are to be placed, and how many times it was begun.
    public bool IsDirty;
    public int Passes;
}

// One direction of a control's place: left to right, or top to bottom.
internal struct LayoutAxis()
{
    // Whether the control's Left, or its Top, says where it is; if not, its margin does.
    public bool Counts;
    // Whether Distance is to be measured from where the control is.
    public bool IsToMeasure;
    // From the control to the far side of the room, where it is held to that side; from the middle of the room to the control's, where it is held to neither.
    // Not rounded, so that a size that comes back brings everything back.
    public double Distance;
    // What the layout gave last. A control can take another size than it was given, as a list that shows whole rows: it is not given the same one again.
    public double At = double.NaN;
    public double Size = double.NaN;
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
// A container that places its children itself does so in PlaceChildren, in the room its docked children leave: it is the one place that differs by container.
internal sealed class FormLayout
{
    private const AnchorSides Default = AnchorSides.Left | AnchorSides.Top;

    // What changes the inside of a container, its size apart.
    private static readonly HashSet<PropertyDefinition> InsideProperties =
    [
        P.Caption, P.Font, P.BorderStyle, P.Appearance, P.ScrollWidth, P.ScrollHeight, P.TabStyle, P.TabOrientation, P.MultiRow, P.TabFixedWidth,
        P.TabFixedHeight, P.SelectedIndex,
    ];

    private static readonly HashSet<PropertyDefinition> Followed =
        [P.Left, P.Top, P.Width, P.Height, P.Anchor, P.Margin, P.Dock, P.Visible, .. InsideProperties];

    private readonly ComponentInstance root;
    private readonly Func<ComponentInstance, LayoutArea?>? inside;
    private readonly List<ComponentInstance> dirty = [];
    private int holds;
    private int runs;
    // Whether the next change is one the layout makes, and the control it is placing, or that answers with the size it takes.
    private bool isPlacing;
    private ComponentInstance? placed;

    private FormLayout(FormDefinition form, Func<ComponentInstance, LayoutArea?>? inside)
    {
        root = form.Root;
        this.inside = inside;
        root.Layout = this;
        if (ReferenceEquals(root.Class, ComponentClasses.MDIForm))
        {
            foreach (var box in root.Contents.Where(control => control.Class.Has(P.Align) && EdgeOf(control) == DockSide.None).ToList())
                box.Place(P.Dock, DockSide.Top);
        }
        form.ControlAdded += (_, e) => Changed(e.Container);
        form.ControlRemoved += (_, e) => Changed(e.Container);
        form.ContainerChanged += (_, e) => Moved(e.Control, e.Previous, e.Container);
        foreach (var container in form.Components.Where(component => component.Class.IsContainer).ToList())
            Mark(container);
        Run();
    }

    // The layout of a form in the format 2026.1, made and laid out the first time it is asked for; null for any other form. inside gives the area of a container
    // whose edges the drawing decides, such as a Frame's caption or a MultiPage's tabs, in its children's coordinates: null where the model knows it.
    public static FormLayout? Of(FormDefinition form, Func<ComponentInstance, LayoutArea?>? inside = null) =>
        form.Format == FormFormat.V2026_1 ? form.Root.Layout ?? new FormLayout(form, inside) : null;

    // Whether forms of a format have a property. A document of another format does not take it, and no designer shows it there.
    public static bool Has(FormFormat format, PropertyDefinition property) =>
        ReferenceEquals(property, P.Align) ? format != FormFormat.V2026_1
        : format == FormFormat.V2026_1 || !ReferenceEquals(property, P.Anchor) && !ReferenceEquals(property, P.Margin) && !ReferenceEquals(property, P.Dock)
            && !FormLimits.IsLimit(property);

    // The edge a control is docked to: its Dock, or its Align on a form in another format.
    public static DockSide EdgeOf(ComponentInstance component)
    {
        if (component.Format != FormFormat.V2026_1)
            return component.Class.Has(P.Align) ? (DockSide)component.Get(P.Align) : DockSide.None;
        return IsPlaceable(component) && component.Class.Has(P.Dock) ? component.Stored(P.Dock) : DockSide.None;
    }

    // The edge a control keeps as its Dock is set: a box of an MDI form is always docked.
    public static DockSide Taken(ComponentInstance component, DockSide value)
    {
        if (component.Format != FormFormat.V2026_1)
            return component.Class.Has(P.Align) ? (DockSide)AlignLayout.Taken(component, (Align)value) : value;
        return value == DockSide.None && component.Class.Has(P.Align) && ReferenceEquals(component.Container?.Class, ComponentClasses.MDIForm)
            ? component.Stored(P.Dock) : value;
    }

    // The margin a program reads: on the right and at the bottom, how far a control held to that side is from it.
    public static ControlMargin MarginOf(ComponentInstance component)
    {
        var margin = component.Stored(P.Margin);
        if (component.Held is not { IsLoaded: true } held || component.Container is null || EdgeOf(component) != DockSide.None)
            return margin;
        var anchor = AnchorOf(component);
        return margin with
        {
            Right = anchor.HasFlag(AnchorSides.Right) ? held.X.Distance : margin.Right,
            Bottom = anchor.HasFlag(AnchorSides.Bottom) ? held.Y.Distance : margin.Bottom,
        };
    }

    // Whether the layout decides a control's Left, or its Top, as its size changes: it is held to another side than the left one, or than the top one.
    public static bool Decides(ComponentInstance component, PropertyDefinition<double> place) =>
        component.LayoutOfForm is not null && EdgeOf(component) == DockSide.None
        && SidesOf(component, ReferenceEquals(place, P.Left)) is not (true, false);

    // The size a control takes of the one it was given, as a list that shows whole rows does: its distances are still those it was given.
    public static void Settle(ComponentInstance component, PropertyDefinition<double> size, double value)
    {
        if (component.LayoutOfForm is not { } layout)
        {
            component.Set(size, value);
            return;
        }
        var outer = layout.placed;
        layout.placed = component;
        try
        {
            component.Set(size, value);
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

    // Gives a component other values, which are then read as a document's: what they do not say follows from the rest.
    public void Reload(ComponentInstance component, Action change) => Together(() =>
    {
        change();
        component.Held = null;
        Mark(component.Container ?? component);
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
                if (!isMine && component.Held is { IsLoaded: true } held)
                {
                    if (ReferenceEquals(property, P.Left))
                        held.X.Counts = true;
                    else if (ReferenceEquals(property, P.Top))
                        held.Y.Counts = true;
                }
                continue;
            }
            if (!isMine && component.Container is not null)
                Take(component, property);
            // The inside of what has a size, and of what shows a caption or tabs around it.
            if (component.Class.IsContainer
                && (ReferenceEquals(property, P.Width) || ReferenceEquals(property, P.Height) || InsideProperties.Contains(property)))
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
        var container = component.Container!;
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
            if (SidesOf(component, across: true).Far)
                held.X.Distance = margin.Right;
            if (SidesOf(component, across: false).Far)
                held.Y.Distance = margin.Bottom;
            Mark(container);
        }
        else if (ReferenceEquals(property, P.Visible) && isDocked)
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

    private void Changed(ComponentInstance container)
    {
        Mark(container);
        Run();
    }

    private void Moved(ComponentInstance control, ComponentInstance previous, ComponentInstance container)
    {
        if (control.Held is { } held)
            Measure(held);
        Mark(previous);
        Mark(container);
        // The font it has from its container can be another one.
        if (control.Class.IsContainer)
            Mark(control);
        MarkContainersIn(control);
        Run();
    }

    private static void Measure(LayoutPlace held) => held.X = held.Y = new LayoutAxis { Counts = true, IsToMeasure = true };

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
        if (Dock(container, held, pass) is { } room)
            PlaceChildren(container, held, pass, room);
    }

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
        if (inside?.Invoke(container) is not { } area)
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
    private Room? Dock(ComponentInstance container, LayoutPlace held, int pass)
    {
        var area = held.Area;
        double left = area.X, top = area.Y, right = area.X + area.Width, bottom = area.Y + area.Height;
        for (var i = 0; i < container.Contents.Count; i++)
        {
            var control = container.Contents[i];
            var edge = EdgeOf(control);
            if (edge == DockSide.None)
                continue;
            // Code that undocks it finds it placed: nothing its document says places it then.
            HeldOf(control).IsLoaded = true;
            if (!control.Get(P.Visible))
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
        return new Room(left, top, right, bottom);
    }

    private readonly record struct Room(double Left, double Top, double Right, double Bottom);

    // Places what is not docked in the room, each control by its Anchor.
    private void PlaceChildren(ComponentInstance container, LayoutPlace held, int pass, Room room)
    {
        for (var i = 0; i < container.Contents.Count; i++)
        {
            var control = container.Contents[i];
            if (!IsPlaceable(control) || EdgeOf(control) != DockSide.None)
                continue;
            var place = HeldOf(control);
            var margin = control.Class.Has(P.Margin) ? control.Stored(P.Margin) : default;
            var (x, width) = Place(ref place.X, place.IsLoaded, SidesOf(control, across: true), room.Left, room.Right, margin.Left, margin.Right,
                control.Get(P.Left), control.Get(P.Width), control.IsSet(P.Left), control.IsSet(P.Width));
            var (y, height) = Place(ref place.Y, place.IsLoaded, SidesOf(control, across: false), room.Top, room.Bottom, margin.Top, margin.Bottom,
                control.Get(P.Top), control.Get(P.Height), control.IsSet(P.Top), control.IsSet(P.Height));
            place.IsLoaded = true;
            Give(control, x, y, width, height);
            if (IsInterrupted(held, pass))
                return;
        }
    }

    // One direction of a control's place in the room, from start to end: where it goes and how long it is, which is what it has where nothing changed.
    private static (double At, double Size) Place(ref LayoutAxis axis, bool isLoaded, (bool Near, bool Far) sides, double start, double end,
        double nearMargin, double farMargin, double at, double size, bool isAtWritten, bool isSizeWritten)
    {
        var middle = (start + nearMargin + end - farMargin) / 2;
        var isMeasured = axis.IsToMeasure;
        axis.IsToMeasure = false;
        if (!isLoaded)
        {
            axis.Counts = isAtWritten;
            axis.Distance = sides.Far ? farMargin : 0;
            // A document that says where the control ends wins over its margin.
            isMeasured = sides switch
            {
                (true, true) => isSizeWritten,
                (true, false) => false,
                _ => isAtWritten,
            };
        }
        if (isMeasured)
        {
            var from = axis.Counts || !sides.Near ? at : start + nearMargin;
            axis.Distance = sides.Far ? end - from - size : from + size / 2 - middle;
        }
        var (newAt, newSize) = (at, size);
        if (sides.Near)
        {
            if (!axis.Counts)
                newAt = Whole(start + nearMargin);
            if (sides.Far)
                newSize = Math.Max(0, Whole(end - axis.Distance - newAt));
        }
        else
            newAt = Whole(sides.Far ? end - axis.Distance - size : middle + axis.Distance - size / 2);
        // What was measured is where the control is, to the fraction of a pixel.
        var result = (axis.At == newAt || isMeasured && axis.Counts ? at : newAt, axis.Size == newSize || isMeasured ? size : newSize);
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
    private static bool IsPlaceable(ComponentInstance component) =>
        component.Class is { Kind: ComponentKind.Control, HasExtent: true } type && type.Has(P.Left) && type.Has(P.Width);

    // An MDI form's controls are docked, or stay where they are.
    private static AnchorSides AnchorOf(ComponentInstance component) =>
        !component.Class.Has(P.Anchor) || ReferenceEquals(component.Container?.Class, ComponentClasses.MDIForm) ? Default : component.Get(P.Anchor);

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
