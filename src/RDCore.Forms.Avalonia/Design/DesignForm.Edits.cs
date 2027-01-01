using System.Globalization;
using Avalonia;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Design;

// What a designer asks with the mouse and the arrow keys, in the coordinates of the picture. Each asks with the text that the picture was drawn from.
public sealed partial class DesignForm
{
    // The text of the form shown and what the reader made of it, and what it was read as for the slots of a drag: null where nothing was asked of it yet.
    private string? text;
    private FormXamlRead? shownRead;
    private DesignDocument? source;
    private DesignSlots? slots;

    /// <summary>
    /// Says where controls can go in a container. The document doesn't change, and the form is not read again.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="container">The container; <see langword="null"/> for the form.</param>
    /// <param name="page">The page of a MultiPage, from 0; <see langword="null"/> for the one the document shows.</param>
    /// <param name="controls">The controls that are dragged. They are not read where a class is given.</param>
    /// <param name="className">The class of <see cref="FormDesign.Classes"/> of a control that is added; <see langword="null"/> for the controls.</param>
    /// <param name="culture">The culture of the sentence that says why they cannot go there.</param>
    /// <returns>The slots; a problem, and none, where the container cannot hold them, and where the text is not the one shown.</returns>
    public DesignDrop Drop(string document, DesignControl? container, int? page, IReadOnlyList<DesignControl> controls, string? className, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        DesignDrop? drop = null;
        var refused = Ask(document, culture, () =>
        {
            ComponentInstance? added = null;
            if (className is not null && (added = FormDesign.New(Source, className, null, null, out _)) is null)
                return FormDesign.Refused("NoClass", className);
            if (FormDesign.DraggedTo(Source, container, page, controls, added, out var into, out var dragged) is { } problem)
                return problem;
            drop = new(SlotsOf(into, dragged, added is not null), null);
            return null;
        });
        return drop ?? new([], refused?.Problem);
    }

    /// <summary>
    /// Moves controls to a slot of a container.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="controls">The controls. One that is in another of them goes along with it.</param>
    /// <param name="container">The container; <see langword="null"/> for the form.</param>
    /// <param name="page">The page of a MultiPage, from 0; <see langword="null"/> for the one the document shows.</param>
    /// <param name="slot">The <see cref="DesignSlot.Number"/> of a slot that <see cref="Drop"/> gave for the same text, container and controls.</param>
    /// <param name="left">In a free slot, the left edge in the picture of the box around the controls, which keep their distances.</param>
    /// <param name="top">In a free slot, its top edge.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>
    /// The replacements, and the controls to select, as the changed text names them; a problem, and none, where the controls cannot go there, and where the text
    /// is not the one shown.
    /// </returns>
    /// <remarks>
    /// An element keeps its text, its comments and the order of its attributes. A control that leaves a StackPanel or an edge has its own size again.
    /// </remarks>
    public DesignEdit Move(string document, IReadOnlyList<DesignControl> controls, DesignControl? container, int? page, int? slot, double left, double top,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return Ask(document, culture, () =>
        {
            if (FormDesign.DraggedTo(Source, container, page, controls, null, out var into, out var dragged) is { } refused)
                return refused;
            var boxes = dragged.Select(control => placeOf[Slots[control]].Bounds).ToList();
            var by = new Vector(left - boxes.Min(box => box.X), top - boxes.Min(box => box.Y)) - (Vector)CanvasOf(Slots[into]).Corner;
            return FormDesign.Move(document, view!.Form, controls, container, page, slot, live => AreaOf(placeOf[live].Bounds.Translate(by)), culture);
        })!;
    }

    /// <summary>
    /// Moves controls that their container places by one place, as an arrow key does.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="controls">The controls. Those that are not directly in the same container as the first one stay where they are.</param>
    /// <param name="side">The direction. A docked control is docked to that side.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements, none where there is no place that way; a problem where the form has no such control, or the text is not the one shown.</returns>
    public DesignEdit Step(string document, IReadOnlyList<DesignControl> controls, DockSide side, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return Ask(document, culture, () => FormDesign.Step(document, view!.Form, controls, side, culture))!;
    }

    /// <summary>
    /// Aligns controls, gives them one size, or makes the gaps between them equal.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="controls">
    /// The controls; the others follow the last one. Only those directly in the same container as it are aligned or spaced; the size of every one is changed.
    /// </param>
    /// <param name="arrangement">What to do.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements; a problem, and none, where no control can follow, and where the text is not the one shown.</returns>
    /// <remarks>
    /// A control that cannot follow stays as it is, such as one in another column of a GridPanel than the one it is to align its left edge with.
    /// </remarks>
    public DesignEdit Arrange(string document, IReadOnlyList<DesignControl> controls, DesignArrangement arrangement, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return Ask(document, culture, () => FormDesign.Arrange(document, view!.Form, controls, arrangement,
            live => AreaOf(placeOf[live].Bounds.Translate(-(Vector)CanvasOf(live.Holder!).Corner)), culture))!;
    }

    /// <summary>
    /// Sets the sides that controls hold on to, where they are: none of them moves, and each keeps its size.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="controls">The controls.</param>
    /// <param name="value">The sides, as a document writes an <c>Anchor</c>; <see langword="null"/> for the class's default.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements; a problem, and none, where a control has no <c>Anchor</c> or the value is none, and where the text is not the one shown.</returns>
    /// <remarks>
    /// The distance from the right or the bottom is written in the <c>Margin</c>. <see cref="FormDesign.SetsWithPicture"/> says which property is set here.
    /// </remarks>
    public DesignEdit SetAnchor(string document, IReadOnlyList<DesignControl> controls, string? value, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return Ask(document, culture, () => FormDesign.SetAnchor(document, view!.Form, controls, value, culture))!;
    }

    /// <summary>
    /// Adds a control to a container, as <see cref="FormDesign.Add"/> does.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="className">A class of <see cref="FormDesign.Classes"/>.</param>
    /// <param name="container">The container; <see langword="null"/> for the form.</param>
    /// <param name="page">The page of a MultiPage, from 0; <see langword="null"/> for the one the document shows.</param>
    /// <param name="slot">
    /// The slot, which <see cref="Drop"/> gave for the same text, container and class. <see langword="null"/> is the last place of a StackPanel or a WrapPanel,
    /// and anywhere else the point, in the cell it is in.
    /// </param>
    /// <param name="left">The control's left edge in the picture, where its container does not decide it.</param>
    /// <param name="top">The control's top edge in the picture, where its container does not decide it.</param>
    /// <param name="width">The control's width; <see langword="null"/> for the class's.</param>
    /// <param name="height">The control's height; <see langword="null"/> for the class's.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements, and the new control to select; a problem, and none, where it cannot go there, and where the text is not the one shown.</returns>
    public DesignEdit Add(string document, string className, DesignControl? container, int? page, int? slot, double left, double top, double? width, double? height,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(className);
        return Ask(document, culture, () => FormDesign.AddIn(document, view!.Form, className, container, page, slot,
            into => CanvasOf(into).Corner is var corner ? (left - corner.X, top - corner.Y) : default, width, height, culture))!;
    }

    /// <summary>
    /// Places and sizes controls where they are, as <see cref="FormDesign.Place"/> does.
    /// </summary>
    /// <param name="document">The document's text, which is the one shown.</param>
    /// <param name="moves">The controls, each with its place in the picture. One that its container places is given its size alone.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements; a problem, and none, where one of the controls cannot be placed, and where the text is not the one shown.</returns>
    public DesignEdit Place(string document, IReadOnlyList<DesignMove> moves, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(moves);
        return Ask(document, culture, () =>
        {
            // How far each goes in the picture. What its container places stays there, whatever is asked.
            var going = new Dictionary<ComponentInstance, Vector>(ReferenceEqualityComparer.Instance);
            foreach (var move in moves)
            {
                if (PlaceOf(move) is var (written, place) && !place.IsPlaced)
                    going[written] = new Point(move.Left, move.Top) - place.Bounds.Position;
            }
            return FormDesign.Place(document, [.. moves.Select(move => InContainer(move, going))], culture);
        })!;
    }

    // The control that is to be placed, and where it is. None for the form, and for one that the form does not have, which is refused later.
    private (ComponentInstance Written, DesignPlace Place)? PlaceOf(DesignMove move) =>
        move.Control is not null && Source.TryFind([move.Control], out var found, out _) && placeOf.TryGetValue(Slots[found[0]], out var place) ? (found[0], place) : null;

    // A place in the picture as the control's container counts it, once the containers that go too are where they are asked to be.
    private DesignMove InContainer(DesignMove move, Dictionary<ComponentInstance, Vector> going)
    {
        if (PlaceOf(move) is not var (written, place))
            return move;
        var live = Slots[written];
        var corner = CanvasOf(live.Holder!).Corner;
        // The nearest one that goes says where its contents are: its own containers are counted in its place.
        for (var around = written.Holder; around is not null; around = around.Holder)
        {
            if (going.TryGetValue(around, out var by))
            {
                corner += by;
                break;
            }
        }
        var (x, y) = FormLayout.OriginOf(live);
        // A size that the container decides is not the control's own, nor is the one that a list of whole rows or a label that fits its text takes. Where the
        // control is held to any side but the left or the top one, its place is measured with its size, and the document has to have the one shown.
        if (written.Class.Has(P.Width))
        {
            var anchor = FormLayout.AnchorOf(live);
            move = move with
            {
                Width = move.Width == place.Bounds.Width && IsOwn(AnchorSides.Left, AnchorSides.Right) ? written.Get(P.Width) : move.Width,
                Height = move.Height == place.Bounds.Height && IsOwn(AnchorSides.Top, AnchorSides.Bottom) ? written.Get(P.Height) : move.Height,
            };

            bool IsOwn(AnchorSides near, AnchorSides far) => place.IsPlaced || (anchor & (near | far)) == near;
        }
        return move with { Left = move.Left - corner.X - x, Top = move.Top - corner.Y - y };
    }

    // Answers for the text that is shown. Any other would have the numbers of other slots and panels, and its controls at other places.
    private DesignEdit? Ask(string document, CultureInfo culture, Func<DesignEdit?> answer)
    {
        Check();
        ArgumentNullException.ThrowIfNull(document);
        return DesignTexts.In(culture, () => text is null || document != text ? FormDesign.Refused("Stale") : answer());
    }

    private DesignDocument Source => source ??= DesignDocument.Read(text!, out _)!;

    private DesignSlots Slots => slots ??= new(Source, view!.Form);

    // The canvas that what a container holds is drawn on, and the part of the container that shows.
    private (Point Corner, Rect Client) CanvasOf(ComponentInstance container)
    {
        var (corner, client) = canvases.GetValueOrDefault(container.IsUnnamed ? container.Container! : container);
        return (corner, placeOf.GetValueOrDefault(container)?.Client ?? client);
    }

    private IReadOnlyList<DesignSlot> SlotsOf(ComponentInstance into, IReadOnlyList<ComponentInstance> dragged, bool isNew)
    {
        var (corner, client) = CanvasOf(Slots[into]);
        var all = Slots.In(into, dragged, AreaOf(client.Translate(-(Vector)corner)))
            .Select(slot => (Slot: slot, Zone: InPicture(slot.Zone).Intersect(client))).Where(slot => slot.Zone.Width > 0 && slot.Zone.Height > 0).ToList();
        // A page is a tab, and has no place.
        var previews = dragged[0].Class == ComponentClasses.Page ? new Dictionary<int, SlotPreview>()
            : Slots.Preview(into, dragged, isNew ? dragged : DesignSlots.Outermost(Source, dragged), all.Select(slot => slot.Slot).Where(slot => !slot.IsFree));
        IReadOnlyList<DesignLanding> now = isNew ? [] : [.. dragged.Select(Now)];
        return [.. all.Select(slot => previews.GetValueOrDefault(slot.Slot.Number) is { } preview
            ? new DesignSlot(slot.Slot.Number, slot.Zone, false, null, [.. dragged.Zip(preview.Place, (control, area) => Landing(control, area))],
                [.. preview.Moves.Select(move => Landing(move.Control, move.Area))])
            : new DesignSlot(slot.Slot.Number, slot.Zone, slot.Slot.IsFree, slot.Slot.IsFree ? corner + new Point(slot.Slot.X, slot.Slot.Y) : null,
                slot.Slot.IsFree ? now : [], []))];

        Rect InPicture(LayoutArea area) => new(corner.X + area.X, corner.Y + area.Y, area.Width, area.Height);

        DesignLanding Landing(ComponentInstance control, LayoutArea area) => new(isNew && control == dragged[0] ? null : Source.ControlOf(control),
            InPicture(DesignSlots.Seen(area, ComponentClasses.IsPanel(control.Class) && control.Arranged.Count == 0)));

        // Where a control is, in the size it takes along.
        DesignLanding Now(ComponentInstance control)
        {
            var bounds = placeOf[Slots[control]].Bounds;
            return new(Source.ControlOf(control), FormLayout.IsPlaceable(control) && Slots.ShownSizeOf(control) is var (width, height)
                ? new Rect(bounds.Position, new Size(width, height)) : bounds);
        }
    }

    private static LayoutArea AreaOf(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
}
