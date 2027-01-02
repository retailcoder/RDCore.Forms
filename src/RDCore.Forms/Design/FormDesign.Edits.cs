using System.Globalization;
using System.Xml;
using RDCore.Forms.Drawing;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    /// <summary>
    /// Where each control's element is in a document's text, and its place in the tab order, the form's, the menu items' and the panels' without a name included.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <returns>The elements, in the document's order, the form's first; none where the text holds no form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<DesignElement> Elements(string document)
    {
        if (DesignDocument.Read(document, out _) is not { } read)
            return [];
        var editor = new DesignTextEditor(read);
        var tabIndexes = TabOrder.Of(read.Form.Controls).Index().ToDictionary(place => place.Item, place => place.Index);
        return [.. read.Components.Where(read.IsWritten).Select(component =>
        {
            var span = editor.SpanOf(read.ElementOf(component));
            return new DesignElement(component == read.Form.Root ? null : read.ControlOf(component), span.Start, span.End - span.Start)
            {
                TabIndex = tabIndexes.TryGetValue(component, out var index) ? index : null,
                IsTabStop = component.Class.Has(P.TabStop) && component.Get(P.TabStop),
            };
        })];
    }

    /// <summary>
    /// Places and sizes controls. A number that stays the same is not written.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="moves">The controls, each with its place in its container. A component with no size keeps none.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements; a problem, and none, where one of the controls cannot be placed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Numbers are written with two decimals at most, and a negative size as 0. A Line keeps the direction it is drawn in. A control whose place its
    /// container decides, in a StackPanel or docked, is given its size alone.
    /// </remarks>
    public static DesignEdit Place(string document, IReadOnlyList<DesignMove> moves, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(moves);
        return Edit(document, culture, (read, editor) =>
        {
            foreach (var move in moves)
            {
                if (!read.TryFind(move.Control is null ? [] : [move.Control], out var found, out var missing))
                    return NotFound(missing);
                var component = found[0];
                var values = PlaceOf(component, component.Container, move.Left, move.Top, move.Width, move.Height);
                // A page's own area with a place of its own would be a panel like any other.
                if (values.Length == 0 || component.IsOwnArea)
                    return Refused("CannotMove", component.IsOwnArea ? LabelOf(component) : component);
                if (FormLayout.IsInLine(component) || component.Format == FormFormat.V2026_1 && FormLayout.EdgeOf(component) != DockSide.None)
                    values = [.. values.Where(v => v.Property != P.Left && v.Property != P.Top)];
                foreach (var (property, value) in values)
                {
                    if (property.RefusalOf(Number(property, value)) is { } refusal)
                        return Refused(refusal);
                }

                editor.Write(component, [.. values.Where(v => Number(v.Property, component.Get(v.Property)) != Number(v.Property, v.Value))
                    .Select(v => ((PropertyDefinition)v.Property, (string?)Number(v.Property, read.InText(component.Class, component.Container, v.Value))))]);
            }

            return Done(editor, moves.Select(move => move.Control).OfType<DesignControl>());
        });
    }

    /// <summary>
    /// Adds a control to a container, on top of its others: it gets a free name, such as <c>TextBox1</c>, and the last place in the tab order. A panel gets
    /// no name.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="className">A class of <see cref="Classes"/>.</param>
    /// <param name="container">The container; <see langword="null"/> for the form.</param>
    /// <param name="page">The page of a MultiPage, from 0; <see langword="null"/> for the one it shows.</param>
    /// <param name="left">The control's left edge in the container, in pixels.</param>
    /// <param name="top">The control's top edge in the container, in pixels.</param>
    /// <param name="width">The control's width; <see langword="null"/> for the class's.</param>
    /// <param name="height">The control's height; <see langword="null"/> for the class's.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements, and the new control to select; a problem, and none, where the container cannot hold it.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/>, <paramref name="className"/> or <paramref name="culture"/> is <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// A control with a caption shows its name. A MultiPage comes with two pages, and a page is added after the others.
    /// </remarks>
    public static DesignEdit Add(string document, string className, DesignControl? container, int? page, double left, double top,
        double? width, double? height, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(className);
        return Edit(document, culture, (read, editor) =>
        {
            if (Array.Find(Toolbox, e => string.Equals(e.Class.ClassName, className, StringComparison.OrdinalIgnoreCase)) is not { } entry)
                return Refused("NoClass", className);
            if (HolderOf(read, container, page, entry.Class, out var holder) is { } refused)
                return refused;

            var added = New(read, entry);
            foreach (var (property, value) in PlaceOf(added, holder, left, top, width ?? entry.Width, height ?? entry.Height))
            {
                if (property.RefusalOf(Number(property, value)) is { } refusal)
                    return Refused(refusal);
                if (entry.Class != C.StatusBar || property == P.Height)
                    added.Set(property, read.InText(entry.Class, holder, value));
            }

            editor.Add(added, holder, last: entry.Class == C.Page || read.Form.Format == FormFormat.V2026_1, ElementOf(read, editor, holder, added));
            // A page goes after the others.
            return Done(editor, [added.Class == C.Page ? DesignDocument.PageOf(holder, holder.Contents.Count) : read.ControlOf(added)]);
        });
    }

    // What directly holds a control of a class that goes in a container: the container, or a page of it. A refusal where none does.
    internal static DesignEdit? HolderOf(DesignDocument read, DesignControl? container, int? page, ComponentClass held, out ComponentInstance holder)
    {
        holder = read.Form.Root;
        if (!read.TryFind(container is null ? [] : [container], out var found, out var missing))
            return NotFound(missing);
        // What the own area of a page holds is the page's.
        holder = found[0].IsOwnArea ? found[0].Container! : found[0];
        if (holder.Class == C.MultiPage && held != C.Page)
        {
            if (holder.Contents.ElementAtOrDefault(page ?? Math.Max(holder.Get(P.SelectedIndex), 0)) is not { } shown)
                return Refused("NoPage", holder);
            holder = shown;
        }

        return C.CanHold(holder.Class, held) && (!C.IsPanel(held) || read.Form.Format == FormFormat.V2026_1)
            ? null : Refused("CannotHold", holder.IsUnnamed ? LabelOf(holder) : holder, held.ClassName);
    }

    // A new control of a class, which has all but its place: a panel has no name, and a distance between what it will hold.
    private static ComponentInstance New(DesignDocument read, ToolboxEntry entry)
    {
        if (C.IsPanel(entry.Class))
        {
            var panel = ComponentInstance.Unnamed(entry.Class).Set(P.Padding, new ControlMargin(8, 8, 8, 8));
            return C.IsStackOrWrap(entry.Class) ? panel.Set(P.Spacing, 8) : panel;
        }

        var added = new ComponentInstance(entry.Class, FreeName(read, entry.Class, 1));
        if (entry.Class.Has(P.TabIndex))
        {
            added.Set(P.TabIndex, (short)Math.Min(LastTab(read) + 1, short.MaxValue));
        }

        return added;
    }

    // The same, with its size, for a document that a designer shows; null for a class the toolbox does not have.
    internal static ComponentInstance? New(DesignDocument read, string className, double? width, double? height, out (double Width, double Height) size)
    {
        size = default;
        if (Array.Find(Toolbox, e => string.Equals(e.Class.ClassName, className, StringComparison.OrdinalIgnoreCase)) is not { } entry)
            return null;
        size = (width ?? entry.Width, height ?? entry.Height);
        var added = New(read, entry);
        // A form in another format has no Dock to give it.
        added.Format = read.Form.Format;
        if (entry.Class.Has(P.Width) && entry.Class != C.StatusBar)
            added.Set(P.Width, Math.Max(width ?? entry.Width, 0));
        if (entry.Class.Has(P.Height))
            added.Set(P.Height, Math.Max(height ?? entry.Height, 0));
        return added;
    }

    // Writes the element of a new component beside those of its holder. A MultiPage comes with two pages.
    internal static Func<string?, string, string> ElementOf(DesignDocument read, DesignTextEditor editor, ComponentInstance holder, ComponentInstance added)
    {
        var quote = editor.QuoteOf(holder);
        return (indent, prefix) =>
        {
            var tag = prefix + added.Class.ClassName;
            if (added.Class != C.MultiPage)
                return $"<{tag}{Attributes(added, quote)} />";
            var pages = new[] { 1, 2 }.Select(number =>
                $"<{prefix}Page{Attributes(new ComponentInstance(C.Page, FreeName(read, C.Page, number)), quote)} />");
            return editor.Element(tag, Attributes(added, quote), [.. pages.Select(text => (Func<string?, string>)(_ => text))], indent);
        };
    }

    /// <summary>
    /// Deletes controls, with the controls they hold.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>The replacements; a problem, and none, where one of the controls is not in the form, or is the form.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static DesignEdit Delete(string document, IReadOnlyList<DesignControl> controls, CultureInfo culture) =>
        Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var components, out var missing))
                return NotFound(missing);
            if (components.Contains(read.Form.Root))
                return Refused("CannotDeleteForm");

            // By the elements, not the containers: what an element holds goes with it.
            var elements = components.Select(read.ElementOf).ToHashSet();
            foreach (var element in elements.Where(element => !element.Ancestors().Any(elements.Contains)))
                editor.Remove(element);
            return Done(editor, []);
        });

    /// <summary>
    /// Sets a property of controls, or gives it back its default.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls; none for the form.</param>
    /// <param name="property">The property's name, without regard to case.</param>
    /// <param name="value">The value, as <see cref="DesignProperty.Value"/> has it; <see langword="null"/> for the class's default.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>
    /// The replacements; a problem, and none, where one of the controls does not have the property or the property cannot have the value.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/>, <paramref name="controls"/>, <paramref name="property"/> or <paramref name="culture"/> is
    /// <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// A control's <c>Name</c> is refused: a rename changes the code too, so it is the language server's. A panel without a name takes one that no other
    /// control of the form has. Whether code can use the name is the caller's to check.
    /// </remarks>
    public static DesignEdit Set(string document, IReadOnlyList<DesignControl> controls, string property, string? value, CultureInfo culture) =>
        Set(document, controls, property, value, null, culture);

    /// <summary>
    /// Sets a property of controls, a font as a font, or gives it back its default.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls; none for the form.</param>
    /// <param name="property">The property's name, without regard to case.</param>
    /// <param name="value">The value, as <see cref="DesignProperty.Value"/> has it. A font's is not read where <paramref name="font"/> is given.</param>
    /// <param name="font">The whole font, its size in points, where the property is a font. It is not read for any other property.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>
    /// The replacements; a problem, and none, where one of the controls does not have the property or the property cannot have the value.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/>, <paramref name="controls"/>, <paramref name="property"/> or <paramref name="culture"/> is
    /// <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// <para>
    /// With neither a value nor a font, the property is given back its class's default. That is the one way to set the items of a list here:
    /// <see cref="SetItems"/> is given them.
    /// </para>
    /// <para>
    /// A picture of a document in the format 2026.1 is set to the path of its file from the project's folder, written with <c>/</c> between its parts. An
    /// empty path removes the picture. Whether the project has such a file is the caller's to check.
    /// </para>
    /// <para>
    /// A document that has the control's font changes only in the attributes that differ, and a size that is drawn as the one written stays as
    /// written. A <paramref name="font"/> with a <see cref="FormFont.Charset"/> of 0 keeps the character set the control has.
    /// </para>
    /// </remarks>
    public static DesignEdit Set(string document, IReadOnlyList<DesignControl> controls, string property, string? value, FormFont? font,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(property);
        return Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var components, out var missing))
                return NotFound(missing);
            if (property.Equals("Name", StringComparison.OrdinalIgnoreCase))
            {
                if (components is not [{ IsUnnamed: true } panel])
                    return Refused("Rename");
                if (string.IsNullOrWhiteSpace(value))
                    return Done(editor, controls);
                if (NamesIn(read).Contains(value))
                    return Refused("NameTaken", value);
                editor.WriteName(read.ElementOf(panel), value);
                return Done(editor, [new(value, null)]);
            }
            if (property.Equals("Index", StringComparison.OrdinalIgnoreCase))
                return Refused("ReadOnly", "Index");
            foreach (var selected in components)
            {
                var component = SourceOf(selected, property);
                if (component.Class.Property(property) is not { } definition || !IsListed(definition, component.Format))
                    return Refused("NoProperty", selected.IsUnnamed ? LabelOf(selected) : selected, property);
                var kind = EditorOf(definition, component.Format);
                if (kind == DesignEditor.None)
                    return Refused("ReadOnly", definition.Name);
                if (definition == P.Font && font is { } whole)
                {
                    // The reader's own rules: what it would not read back is refused.
                    if (string.IsNullOrEmpty(whole.Name) || FontOf(FontText(whole, "")) is null)
                        return Refused("FontParts");
                    editor.WriteFont(component, whole.Charset == 0 ? whole with { Charset = component.Get(P.Font).Charset } : whole);
                }
                else if (value is null || kind == DesignEditor.Picture && value.Length == 0)
                    editor.Write(component, (definition, null));
                else if (kind == DesignEditor.Picture)
                {
                    // Without a point, the reader would take it for the picture itself.
                    if (!FormXamlValues.IsPicturePath(value, component.Format) || !IsXml(value))
                        return Refused("PicturePath");
                    editor.Write(component, (definition, value.Replace('\\', '/')));
                }
                else if (definition == P.Items)
                    return Refused("ItemsNotAsText");
                else if (definition == P.Font)
                {
                    if (FontOf(value) is not { } written)
                        return Refused("Font");
                    editor.WriteFont(component, written);
                }
                else
                {
                    if (definition.RefusalOf(value) is { } refusal)
                        return Refused(refusal);

                    // As a document writes it: True for true, and an enumeration's name for its number.
                    FormXamlValues.TryParse(definition.ValueType, value, out var parsed);
                    if (IsLineEnd(definition) && parsed is double end)
                        parsed = read.InText(component.Class, component.Container, end);
                    editor.Write(component, (definition, FormXamlValues.Format(definition.ValueType, parsed)));
                }
            }

            return Done(editor, controls);
        });
    }

    internal static DesignEdit Edit(string document, CultureInfo culture, Func<DesignDocument, DesignTextEditor, DesignEdit> action) =>
        DesignTexts.In(culture, () =>
        {
            if (DesignDocument.ReadToEdit(document, out var problem) is not { } read)
                return Refused(problem ?? "");
            var edit = action(read, new DesignTextEditor(read));
            return read.Text == document || edit.Edits.Count == 0 ? edit : edit with { Edits = [Change(document, read.Applied(edit.Edits))] };
        });

    // The one edit that makes a text of another: what is between what they both start and end with.
    private static DesignTextEdit Change(string text, string changed)
    {
        var start = text.AsSpan().CommonPrefixLength(changed.AsSpan());
        var end = 0;
        while (end < Math.Min(text.Length, changed.Length) - start && text[^(end + 1)] == changed[^(end + 1)])
            end++;
        return new(start, text.Length - start - end, changed[start..^end]);
    }

    internal static DesignEdit Done(DesignTextEditor editor, IEnumerable<DesignControl> select) => new(editor.Edits, [.. select], null);

    internal static DesignEdit Refused(string problem) => new([], [], DesignTexts.Get(problem));

    internal static DesignEdit Refused(string key, params object[] arguments) => new([], [], DesignTexts.Format(key, arguments));

    internal static DesignEdit NotFound(DesignControl missing) => missing.Panel is null ? Refused("NoControl", TextOf(missing)) : new([], [], DesignTexts.Get("NoPanel"));

    // What a list of the controls shows for a panel without a name: its class, and the first controls in it.
    internal static string LabelOf(ComponentInstance panel)
    {
        var held = panel.IsOwnArea ? panel.Container!.Arranged : panel.Arranged;
        var names = string.Join(", ", held.Take(2).Select(control => control.IsUnnamed ? control.Class.ClassName : control.ToString()));
        return $"({panel.Class.ClassName}{(held.Count == 0 ? "" : ": ")}{names}{(held.Count > 2 ? ", …" : "")})";
    }

    private static string TextOf(DesignControl control) =>
        (control.Index is { } index ? $"{control.Name}({index})" : control.Name) + (control.Page is { } page ? $".Pages({page})" : "");

    // Two decimals at most, four for a Line's end, whose unit can be larger than a pixel; never -0.
    internal static string Number(PropertyDefinition property, double value) =>
        FormXamlValues.Format(Math.Round(value, IsLineEnd(property) ? 4 : 2) + 0.0)!;

    private static bool IsLineEnd(PropertyDefinition property) => property == P.X1 || property == P.Y1 || property == P.X2 || property == P.Y2;

    // The properties that place a component, with their new values; none for a menu item or a page. The rectangle is in pixels, and so are all of
    // them but a Line's ends, which are in the scale of its container.
    internal static (PropertyDefinition<double> Property, double Value)[] PlaceOf(ComponentInstance component, ComponentInstance? container,
        double left, double top, double width, double height)
    {
        width = Math.Max(width, 0);
        height = Math.Max(height, 0);
        if (component.Class.Kind == ComponentKind.Root)
            return [(P.Width, width), (P.Height, height)];
        if (component.Class == C.Line)
        {
            var scale = DrawingScale.Of(container);
            var (from, to) = (scale.ToTwips(component.Get(P.X1), component.Get(P.Y1)), scale.ToTwips(component.Get(P.X2), component.Get(P.Y2)));
            var (x1, x2) = from.X <= to.X ? (left, left + width) : (left + width, left);
            var (y1, y2) = from.Y <= to.Y ? (top, top + height) : (top + height, top);
            from = scale.FromTwips(Units.ToTwips(x1), Units.ToTwips(y1));
            to = scale.FromTwips(Units.ToTwips(x2), Units.ToTwips(y2));
            return [(P.X1, from.X), (P.Y1, from.Y), (P.X2, to.X), (P.Y2, to.Y)];
        }

        if (!component.Class.Has(P.Left))
            return [];
        return component.Class.Has(P.Width)
            ? [(P.Left, left), (P.Top, top), (P.Width, width), (P.Height, height)]
            : [(P.Left, left), (P.Top, top)];
    }

    // The nth free name of a class: its name and a number, which no component has, the ones kept as text included.
    private static string FreeName(DesignDocument read, ComponentClass componentClass, int nth)
    {
        var used = NamesIn(read);
        for (var number = 1; ; number++)
        {
            var name = componentClass.ClassName + number.ToString(CultureInfo.InvariantCulture);
            if (!used.Contains(name) && --nth == 0)
                return name;
        }
    }

    // The names that a form's components have, the ones kept as text included.
    private static HashSet<string> NamesIn(DesignDocument read) => read.Form.Components.Concat(read.Components.Where(c => c.IsUnnamed))
        .SelectMany(c => c.UnmodelledContents.Select(u => u.Name).Append(c.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    // A new component's attributes, its name first, and its name as its caption where the caption is what it shows.
    private static string Attributes(ComponentInstance component, char quote)
    {
        var attributes = new List<(string Name, string Value)>();
        if (!component.IsUnnamed)
            attributes.Add(("Name", component.Name));
        if (component.Class.Has(P.Caption) && component.Class != C.StatusBar && component.Class != C.CommonDialog)
            attributes.Add(("Caption", component.Name));
        PropertyDefinition[] places = component.Class == C.Line ? [P.X1, P.Y1, P.X2, P.Y2]
            : [P.Dock, P.GridRow, P.GridColumn, P.Left, P.Top, P.Width, P.Height, P.Padding, P.Spacing, P.TabIndex];
        foreach (var property in places.Where(component.IsSet))
            attributes.Add((property.Name, property is PropertyDefinition<double> number ? Number(property, component.Get(number)) : FormXamlValues.Format(property.ValueType, component.GetBoxed(property))!));
        return string.Concat(attributes.Select(a => $" {a.Name}={quote}{DesignTextEditor.Escaped(a.Value, quote)}{quote}"));
    }

    // The font of a Font element's text; null where the reader would not take it.
    private static FormFont? FontOf(string text)
    {
        try
        {
            var element = FormXaml.Load(text).Root!;
            return element.Name.LocalName == "Font" && !element.HasElements ? FormXamlReader.ReadFont(element) : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
