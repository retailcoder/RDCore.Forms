using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    // How far a pasted control goes from one that is already at its place.
    private const double Beside = 8;

    /// <summary>
    /// The text that copies controls, for <see cref="Paste"/>: their elements, with all that is in them, in the order of the document.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls. One that is in another of them is copied once, with it.</param>
    /// <param name="culture">The culture of the sentence that says why there is none.</param>
    /// <returns>The text, in which each element says the namespace of the document; empty, and a problem, for the form, a page and a menu item.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static DesignCopy Copy(string document, IReadOnlyList<DesignControl> controls, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var elements = "";
        var copied = Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var found, out var missing))
                return NotFound(missing);
            if (found.FirstOrDefault(control => !HasPlace(control)) is { } other)
                return Refused("CannotCopy", TextOf(other));
            var texts = DesignSlots.Outermost(read, found).Select(read.ElementOf).OrderBy(element => editor.SpanOf(element).Start)
                .Select(element => editor.TextOf(element, () => editor.WriteNamespaces(element)));
            elements = string.Join(editor.NewLine, texts);
            return Done(editor, []);
        });
        return new(elements, copied.Problem);
    }

    /// <summary>
    /// Adds the controls of a text to a container, in front of its others.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="elements">The text, as <see cref="Copy"/> gives it, of this form or another.</param>
    /// <param name="container">The container; <see langword="null"/> for the form.</param>
    /// <param name="page">The page of a MultiPage, from 0; <see langword="null"/> for the one it shows.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements, and the new controls to select; a problem, and none, for a text that is not of controls the container can hold.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/>, <paramref name="elements"/> or <paramref name="culture"/> is <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// A control whose name the form has gets the next free one, and none has an index or a <c>ControlsIndex</c>. The controls are last in the tab order. Where a control is already
    /// at the very place of one of them, they all go 8 pixels to the right and down.
    /// </remarks>
    public static DesignEdit Paste(string document, string elements, DesignControl? container, int? page, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(elements);
        return Edit(document, culture, (read, editor) =>
        {
            if (Pasted(read, elements, out var from) is { } refused)
                return refused;
            var pasted = from!.Form.Root.Arranged;
            var into = read.Form.Root;
            foreach (var control in pasted)
            {
                if (!HasPlace(control))
                    return Refused("NotControls");
                if (HolderOf(read, container, page, control.Class, out into) is { } cannot)
                    return cannot;
                if (C.IsStackOrWrap(into.Class) && !FormLayout.IsPlaceable(control))
                    return Refused("CannotHold", TextOf(into), control.Class.ClassName);
            }

            var writer = new DesignTextEditor(from);
            var (names, menus, tab) = (NamesIn(read), read.Form.Components.Where(c => c.Class.Kind == ComponentKind.Menu).Select(c => c.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase), LastTab(read));
            var given = new Dictionary<ComponentInstance, string>(ReferenceEqualityComparer.Instance);
            foreach (var control in from.Components.Where(c => c != from.Form.Root && !c.IsUnnamed))
            {
                given[control] = names.Add(control.Name) ? control.Name : NextName(names, control.Name);
                names.Add(given[control]);
            }

            var by = C.IsStackOrWrap(into.Class) ? 0 : Shift(into, pasted);
            var (owner, after) = editor.EndOf(into, last: read.Form.Format == FormFormat.V2026_1);
            var texts = pasted.Select(control => (control, writer.TextOf(from.ElementOf(control), () =>
            {
                writer.RemoveAttributes(from.ElementOf(control), attribute => attribute.IsNamespaceDeclaration
                    && (attribute.Name.Namespace == XNamespace.None ? owner.GetDefaultNamespace() : owner.GetNamespaceOfPrefix(attribute.Name.LocalName)) == attribute.Value);
                foreach (var each in from.Components.Where(c => c == control || c.HoldersOf().Contains(control)))
                    WriteNew(each);
                WritePlace(control);
            }))).ToList();
            editor.Paste(from, texts, owner, after);
            return Done(editor, pasted.Select(control => control.IsUnnamed ? read.ControlOf(control) : new(given[control], null)));

            void WriteNew(ComponentInstance control)
            {
                if (control.IsUnnamed)
                    return;
                var element = from.ElementOf(control);
                if (given[control] != control.Name)
                    writer.WriteName(element, given[control]);
                writer.RemoveAttributes(element, attribute =>
                    attribute.Name.LocalName.Equals("Index", StringComparison.OrdinalIgnoreCase) || attribute.Name.LocalName.Equals(FormXaml.ControlsIndex, StringComparison.OrdinalIgnoreCase));
                if (control.Class.Has(P.TabIndex))
                    writer.Write(control, (P.TabIndex, FormXamlValues.Format((short)Math.Min(++tab, short.MaxValue))));
                if (control.Class.Has(P.ContextMenu) && control.Get(P.ContextMenu) is { Length: > 0 } menu && !menus.Contains(menu))
                    writer.Write(control, (P.ContextMenu, null));
            }

            // What its container reads of a control's place, as for one that is dropped there.
            void WritePlace(ComponentInstance control)
            {
                var hasCells = into.Class == C.GridPanel || into.OwnArea is not null;
                var isLine = C.IsStackOrWrap(into.Class);
                var unread = new PropertyDefinition[] { P.Left, P.Top, P.Dock, P.GridRow, P.GridColumn }.Where(property => control.Class.Has(property) && control.IsSet(property)
                    && (isLine || !hasCells && (property == P.GridRow || property == P.GridColumn)));
                writer.Write(control, [.. unread.Select(property => (property, (string?)null))]);
                if (by == 0 || FormLayout.DockOf(control) != DockSide.None)
                    return;
                if (control.Class == C.Line)
                {
                    var (x1, y1, x2, y2) = MovedEnds(into, control, by);
                    writer.Write(control, [.. new[] { (P.X1, x1), (P.Y1, y1), (P.X2, x2), (P.Y2, y2) }.Select(end =>
                        ((PropertyDefinition)end.Item1, (string?)Number(end.Item1, read.InText(C.Line, into, end.Item2))))]);
                    return;
                }

                var (left, top, right, bottom) = Moved(control, by);
                var margin = control.Class.Has(P.Margin) ? control.Stored(P.Margin) : default;
                var changed = margin with { Right = right, Bottom = bottom };
                List<(PropertyDefinition, string?)> values = [];
                if (left is { } toLeft)
                    values.Add((P.Left, Number(P.Left, toLeft)));
                if (top is { } toTop)
                    values.Add((P.Top, Number(P.Top, toTop)));
                if (changed != margin)
                    values.Add((P.Margin, FormXamlValues.Format(changed)));
                writer.Write(control, [.. values]);
            }
        });
    }

    // How far the controls go, together, so that none is at the very place of one that the container has.
    private static double Shift(ComponentInstance into, IReadOnlyList<ComponentInstance> pasted)
    {
        var taken = into.Arranged.Where(IsFree).Select(control => PlaceOf(control, 0)).ToHashSet();
        var by = 0.0;
        // In a scale of its own, 8 pixels can be too little to write: each place that is taken is then left once at most.
        for (var tries = taken.Count * pasted.Count; tries > 0 && pasted.Where(IsFree).Any(control => taken.Contains(PlaceOf(control, by))); tries--)
            by += Beside;
        return by;

        static bool IsFree(ComponentInstance control) => control.Class == C.Line || control.Class.Has(P.Left) && FormLayout.DockOf(control) == DockSide.None;

        ((int, int), bool, (double?, double?, double, double)) PlaceOf(ComponentInstance control, double by) =>
            (CellOf(control), control.Class == C.Line, control.Class == C.Line ? MovedEnds(into, control, by) : Moved(control, by));

        (int, int) CellOf(ComponentInstance control) => (into.Class == C.GridPanel || into.OwnArea is not null) && control.Class.Has(P.GridRow)
            ? (control.Get(P.GridRow), control.Get(P.GridColumn)) : default;
    }

    // The ends of a Line that is moved to the right and down, in the units of its container.
    private static (double X1, double Y1, double X2, double Y2) MovedEnds(ComponentInstance into, ComponentInstance line, double by)
    {
        var scale = Drawing.DrawingScale.Of(into.IsUnnamed ? into.Container : into);
        // Only the distance: FromTwips counts from the scale's corner.
        var (from, to) = (scale.FromTwips(0, 0), scale.FromTwips(Units.ToTwips(by), Units.ToTwips(by)));
        var (x, y) = (to.X - from.X, to.Y - from.Y);
        return (End(P.X1, x), End(P.Y1, y), End(P.X2, x), End(P.Y2, y));

        double End(PropertyDefinition<double> end, double moved) => Math.Round(line.Get(end) + moved, 4);
    }

    // Where a document has a control that is moved to the right and down: one held to the far side alone by its margin has no left, and comes nearer to that side.
    private static (double? Left, double? Top, double Right, double Bottom) Moved(ComponentInstance control, double by)
    {
        var (anchor, margin) = (control.Class.Has(P.Anchor) ? control.Get(P.Anchor) : AnchorSides.Left | AnchorSides.Top, control.Class.Has(P.Margin) ? control.Stored(P.Margin) : default);
        var (left, right) = Along(P.Left, AnchorSides.Left, AnchorSides.Right, margin.Left, margin.Right, control.IsSet(P.Width));
        var (top, bottom) = Along(P.Top, AnchorSides.Top, AnchorSides.Bottom, margin.Top, margin.Bottom, control.Class.Has(P.Height) && control.IsSet(P.Height));
        return (left, top, right, bottom);

        (double?, double) Along(PropertyDefinition<double> place, AnchorSides near, AnchorSides far, double from, double distance, bool isSized)
        {
            var (isNear, isFar) = (anchor.HasFlag(near), anchor.HasFlag(far));
            if (isFar && !isNear && !control.IsSet(place))
                return (null, distance - by);
            return ((control.IsSet(place) ? control.Get(place) : from) + by, isFar && !isSized ? distance - by : distance);
        }
    }

    // Reads a text as the controls of an empty form in the document's format. A refusal where it is anything else.
    private static DesignEdit? Pasted(DesignDocument read, string elements, out DesignDocument? from)
    {
        from = null;
        List<XElement> copied;
        try
        {
            var all = FormXaml.Load($"<Copied>{elements}</Copied>").Root!;
            copied = [.. all.Elements()];
            if (copied.Count == 0 || all.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                return Refused("NotControls");
        }
        catch (XmlException)
        {
            return Refused("NotControls");
        }

        var root = XElement.Parse(EmptyForm("Copied", read.Form.Format));
        if (copied.FirstOrDefault(element => element.Name.Namespace != root.Name.Namespace) is { } other)
            return Refused(other.Name.NamespaceName.Contains("/rdforms", StringComparison.Ordinal) ? "OtherFormat" : "NotControls");
        if (copied.Any(element => element.Name.LocalName.Contains('.')))
            return Refused("NotControls");
        var version = string.Concat(read.ElementOf(read.Form.Root).Attributes("FormatVersion").Select(attribute => $" FormatVersion=\"{Escaped(attribute.Value)}\""));
        from = DesignDocument.ReadToEdit($"<Form xmlns=\"{root.Name.NamespaceName}\"{version} Name=\"{NameBeside(elements)}\">{elements}</Form>", out var problem);
        if (from is null)
            return Refused(problem ?? "NotControls");
        // A class that RDForms does not have, or a second control of one name.
        if (from.Components.SelectMany(component => component.UnmodelledContents).FirstOrDefault() is { } unknown)
            return Refused("NoClass", unknown.TypeName);
        return from.Form.Root.Arranged.Count == copied.Count ? null : Refused("NotControls");

        static string Escaped(string value) => DesignTextEditor.Escaped(value, '"');

        // A name that none of the controls has.
        static string NameBeside(string text)
        {
            var name = "Copied";
            while (text.Contains(name, StringComparison.OrdinalIgnoreCase))
                name += "_";
            return name;
        }
    }

    private static int LastTab(DesignDocument read) =>
        read.Form.Components.Where(c => c.Class.Has(P.TabIndex)).Select(c => (int)c.Get(P.TabIndex)).DefaultIfEmpty(-1).Max();

    // The name with the next free number: Command2 for Command1, and cmdOK1 for cmdOK.
    private static string NextName(HashSet<string> used, string name)
    {
        var stem = name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        var number = int.TryParse(name.AsSpan(stem.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var last) && last < int.MaxValue / 2 ? last : 0;
        if (number == 0)
            stem = name;
        while (used.Contains(stem + (++number).ToString(CultureInfo.InvariantCulture)))
            ;
        return stem + number.ToString(CultureInfo.InvariantCulture);
    }

    // What directly holds a component, and what holds that, outwards.
    private static IEnumerable<ComponentInstance> HoldersOf(this ComponentInstance component)
    {
        for (var holder = component.Holder; holder is not null; holder = holder.Holder)
            yield return holder;
    }
}
