using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Design;

// Where an element is in a text: its '<', the end of its start tag, its end tag's '<', and its end. The last three are one for an
// element that is a single tag.
internal readonly record struct ElementSpan(int Start, int TagEnd, int ContentEnd, int End)
{
    public bool IsSingleTag => TagEnd == End;
}

// Collects the replacements that change a document's text. All offsets are the text's as it was read.
internal sealed class DesignTextEditor(DesignDocument document)
{
    private readonly string text = document.Text;
    private readonly int[] lines = document.Lines;
    private readonly List<DesignTextEdit> edits = [];

    // At one offset, an insertion comes before a removal, as the Language Server Protocol asks.
    public IReadOnlyList<DesignTextEdit> Edits => [.. edits.OrderBy(edit => edit.Offset).ThenBy(edit => edit.Length)];

    public ElementSpan SpanOf(XElement element)
    {
        var start = FormXamlText.OffsetOf(lines, element) - 1;
        var tagEnd = EndOfTag(start);
        if (text[tagEnd - 2] == '/')
            return new(start, tagEnd, tagEnd, tagEnd);

        var index = tagEnd;
        for (var depth = 1; ;)
        {
            index = text.IndexOf('<', index);
            if (At(index, "<!--"))
                index = Past("-->", index + 4);
            else if (At(index, "<![CDATA["))
                index = Past("]]>", index + 9);
            else if (At(index, "<?"))
                index = Past("?>", index + 2);
            else
            {
                var end = EndOfTag(index);
                if (text[index + 1] == '/' && --depth == 0)
                    return new(start, tagEnd, index, end);
                if (text[index + 1] != '/' && text[end - 2] != '/')
                    depth++;
                index = end;
            }
        }
    }

    private bool At(int index, string markup) => string.CompareOrdinal(text, index, markup, 0, markup.Length) == 0;

    private int Past(string markup, int index) => text.IndexOf(markup, index, StringComparison.Ordinal) + markup.Length;

    // Past the '>' of the tag that starts at an offset; a value between quotes can hold one.
    private int EndOfTag(int index)
    {
        for (var quote = '\0'; ; index++)
        {
            var c = text[index];
            if (quote != '\0')
                quote = c == quote ? '\0' : quote;
            else if (c is '"' or '\'')
                quote = c;
            else if (c == '>')
                return index + 1;
        }
    }

    // Writes values of a component's properties, or removes those given as null. A value the document has is replaced where it is, under
    // the name it is written with; any other goes after the start tag's last attribute, spaced and quoted as that one is.
    public void Write(ComponentInstance component, params (PropertyDefinition Property, string? Value)[] values)
    {
        var added = new List<(string, string)>();
        foreach (var (property, given) in values)
        {
            var value = given is null ? null : FormXamlValues.Escaped(given, document.Form.Format);
            var places = document.Written(component, property);
            var kept = value is null ? null : places.FirstOrDefault(p => p is XAttribute)
                ?? places.FirstOrDefault(p => p is XElement e && !SpanOf(e).IsSingleTag);
            foreach (var place in places.Where(place => place != kept))
                Remove(place);
            if (kept is XAttribute attribute)
            {
                if (attribute.Value != value)
                    Replace(attribute, value!);
            }
            else if (kept is XElement element)
            {
                var span = SpanOf(element);
                if (element.Value != value)
                    edits.Add(new(span.TagEnd, span.ContentEnd - span.TagEnd, EscapedContent(value!)));
            }
            else if (value is not null)
                added.Add((property.Name, value));
        }

        AddAttributes(document.ElementOf(component), added);
    }

    private void Replace(XAttribute attribute, string value)
    {
        var range = FormXamlText.ValueRange(text, lines, attribute)!.Value;
        edits.Add(new(range.Offset, range.Length, Escaped(value, text[range.Offset - 1])));
    }

    // Adds attributes after an element's last one, which it has, spaced and quoted as that one is.
    private void AddAttributes(XElement owner, IReadOnlyList<(string Name, string Value)> added)
    {
        if (added.Count == 0)
            return;
        var end = EndOfAttributes(SpanOf(owner));
        var quote = text[end - 1];
        var name = FormXamlText.OffsetOf(lines, owner.Attributes().Last());
        var space = text[StartOfSpace(name)..name];
        edits.Add(new(end, 0, string.Concat(added.Select(a => $"{space}{a.Name}={quote}{Escaped(a.Value, quote)}{quote}"))));
    }

    // Writes a component's font. The Font element it has changes only in the attributes that say something else; a component with none gets
    // one where FormXamlWriter writes it, with the prefix of the document's elements.
    public void WriteFont(ComponentInstance component, FormFont font)
    {
        var owner = document.ElementOf(component);
        var name = TagName(owner);
        var prefix = name[..(name.IndexOf(':') + 1)];
        var places = document.Written(component, Properties.Font).OfType<XElement>().ToArray();
        var kept = places.FirstOrDefault(place => place.Elements().Count() == 1);
        foreach (var place in places.Where(place => place != kept))
            Remove(place);
        var inParts = document.Form.Format == FormFormat.V2026_1;
        if (inParts)
        {
            // Only what the font changes is written: any other part the document leaves out is still the container's, or the default.
            var written = kept is null ? null : FormXamlReader.ReadFont(kept.Elements().Single(), inParts: true);
            font = font with { Inherited = (written?.Inherited ?? FormFontParts.All) & SameParts(font, component.Get(Properties.Font)) };
            if (kept is null && font.Inherited == FormFontParts.All)
                return;
        }

        if (kept is null)
        {
            // A root's control libraries come before its font.
            var libraries = owner.Elements().LastOrDefault(e => e.Name.LocalName == $"{owner.Name.LocalName}.ControlLibraries");
            Insert(owner, libraries, indent => Element($"{name}.Font", "", [_ => FormDesign.FontText(font, prefix, !inParts)], indent));
            return;
        }

        var held = kept.Elements().Single();
        if (held.Name != kept.Name.Namespace + "Font" || !held.HasAttributes)
        {
            var span = SpanOf(held);
            edits.Add(new(span.Start, span.End - span.Start, FormDesign.FontText(font, prefix, !inParts)));
            return;
        }

        // What the element says now, the attributes it leaves out included; null where it isn't a font.
        Dictionary<string, string?>? says = null;
        if (FormXamlReader.ReadFont(held, inParts) is { } now)
        {
            // The model holds a font at the size it is drawn at: an 8 that is drawn at 8.25 stays an 8.
            if ((font with { Size = now.Size }).AtDrawnSize() == font.AtDrawnSize())
                font = font with { Size = now.Size };
            says = FormXamlValues.FontAttributes(now, !inParts).ToDictionary(a => a.Name, a => a.Value);
        }

        var added = new List<(string, string)>();
        foreach (var (_, attributeName, value) in FormXamlValues.FontAttributes(font, !inParts))
        {
            var attribute = held.Attribute(attributeName);
            if (value == (says is null ? attribute?.Value : says[attributeName]))
                continue;
            if (attribute is null)
                added.Add((attributeName, value!));
            else if (value is null)
                Remove(attribute);
            else
                Replace(attribute, value);
        }

        AddAttributes(held, added);
    }

    // The parts that two fonts have the same, the size as the first one's name draws it.
    private static FormFontParts SameParts(FormFont font, FormFont other)
    {
        var size = (other with { Name = font.Name, IsNamed = font.IsNamed }).AtDrawnSize().Size;
        return FormXamlValues.FontAttributes(font.AtDrawnSize(), omitDefaults: false)
            .Zip(FormXamlValues.FontAttributes(other with { Size = size }, omitDefaults: false))
            .Where(pair => pair.First.Value == pair.Second.Value)
            .Aggregate(FormFontParts.None, (parts, pair) => parts | pair.First.Part);
    }

    // Removes an attribute with the space before it, or an element.
    private void Remove(XObject place)
    {
        if (place is XElement element)
        {
            Remove(element);
            return;
        }

        var range = FormXamlText.ValueRange(text, lines, (XAttribute)place)!.Value;
        var start = StartOfSpace(FormXamlText.OffsetOf(lines, (XAttribute)place));
        edits.Add(new(start, range.Offset + range.Length + 1 - start, ""));
    }

    // Removes an element, and its lines where nothing else is on them.
    public void Remove(XElement element)
    {
        var span = SpanOf(element);
        var (start, end) = (span.Start, span.End);
        var line = StartOfLine(start);
        var lineEnd = EndOfLine(end);
        if (IsSpace(line, start) && IsSpace(end, lineEnd))
            (start, end) = (line, lineEnd + (At(lineEnd, "\r\n") ? 2 : lineEnd < text.Length ? 1 : 0));
        edits.Add(new(start, end - start, ""));
    }

    // Adds a component's element: a page after the others, and anything else before the container's first component, as the first is the
    // one on top.
    public void Add(ComponentInstance container, bool last, Func<string?, string, string> child)
    {
        var owner = document.ElementOf(container);
        var name = TagName(owner);
        var before = last ? owner.Elements() : owner.Elements().TakeWhile(e => e.Name.LocalName.Contains('.'));
        Insert(owner, before.LastOrDefault(), indent => child(indent, name[..(name.IndexOf(':') + 1)]));
    }

    // Inserts a child in an element, after one of its children or before all of them. The child is made from its lines' indentation, or
    // from null where the element writes its children in one line.
    private void Insert(XElement owner, XElement? after, Func<string?, string> child)
    {
        var span = SpanOf(owner);
        var outer = IndentAt(span.Start);
        var inner = owner.Elements().Where(IsFirstOnItsLine).Select(e => IndentAt(SpanOf(e).Start)).FirstOrDefault() ?? outer + IndentUnit();
        if (span.IsSingleTag)
        {
            var end = EndOfAttributes(span);
            edits.Add(new(end, span.TagEnd - end, $">{NewLine}{inner}{child(inner)}{NewLine}{outer}</{TagName(owner)}>"));
            return;
        }

        var at = after is null ? span.TagEnd : SpanOf(after).End;
        if (text.AsSpan(span.TagEnd, span.ContentEnd - span.TagEnd).IndexOfAny('\r', '\n') >= 0)
            edits.Add(new(PastComment(at), 0, $"{NewLine}{inner}{child(inner)}"));
        else if (owner.HasElements)
            edits.Add(new(at, 0, child(null)));
        else
            edits.Add(new(at, 0, $"{NewLine}{inner}{child(inner)}{NewLine}{outer}"));
    }

    // The text of an element with children, each on its line, or all in one where the indentation is null.
    public string Element(string name, string attributes, IReadOnlyList<Func<string?, string>> children, string? indent)
    {
        var inner = indent is null ? null : indent + IndentUnit();
        var text = new StringBuilder($"<{name}{attributes}>");
        foreach (var child in children)
            text.Append(inner is null ? "" : NewLine + inner).Append(child(inner));
        return text.Append(indent is null ? "" : NewLine + indent).Append($"</{name}>").ToString();
    }

    // The quote of an element's last attribute, which a new element beside or in it takes.
    public char QuoteOf(ComponentInstance component) => text[EndOfAttributes(SpanOf(document.ElementOf(component))) - 1];

    // The end of the line, where the rest of it is space or a comment, which stays with what it follows.
    private int PastComment(int index)
    {
        var end = EndOfLine(index);
        var rest = text[index..end].Trim(' ', '\t');
        return rest.Length == 0 || rest.StartsWith("<!--", StringComparison.Ordinal) && rest.IndexOf("-->", StringComparison.Ordinal) == rest.Length - 3
            ? end
            : index;
    }

    // Past the last attribute's closing quote. A component always has its Name.
    private int EndOfAttributes(ElementSpan span) =>
        StartOfSpace(span.TagEnd - (text[span.TagEnd - 2] == '/' ? 2 : 1));

    private string TagName(XElement element)
    {
        var start = FormXamlText.OffsetOf(lines, element);
        return text.Substring(start, text.AsSpan(start).IndexOfAny(" \t\r\n/>"));
    }

    private string? newLine;

    // The document's own line end, its first.
    private string NewLine => newLine ??= lines.Length == 1 ? "\n" : text[lines[1] - 1] == '\r' ? "\r" : lines[1] > 1 && text[lines[1] - 2] == '\r' ? "\r\n" : "\n";

    private string? indentUnit;

    // What the document's first indented element has more than its parent; two spaces where none is.
    private string IndentUnit() => indentUnit ??= document.ElementOf(document.Form.Root).Descendants().Where(IsFirstOnItsLine)
        .Select(e => (Inner: IndentAt(SpanOfStart(e)), Outer: IndentAt(SpanOfStart(e.Parent!))))
        .Where(e => e.Inner.Length > e.Outer.Length && e.Inner.StartsWith(e.Outer, StringComparison.Ordinal))
        .Select(e => e.Inner[e.Outer.Length..]).FirstOrDefault() ?? "  ";

    private int SpanOfStart(XElement element) => FormXamlText.OffsetOf(lines, element) - 1;

    private bool IsFirstOnItsLine(XElement element) => IsSpace(StartOfLine(SpanOfStart(element)), SpanOfStart(element));

    // The space at the start of the line an offset is on.
    private string IndentAt(int offset)
    {
        var start = StartOfLine(offset);
        var end = start;
        while (end < offset && text[end] is ' ' or '\t')
            end++;
        return text[start..end];
    }

    private int StartOfLine(int offset)
    {
        var line = Array.BinarySearch(lines, offset);
        return lines[line >= 0 ? line : ~line - 1];
    }

    // The offset of the line end that follows an offset, or the text's end.
    private int EndOfLine(int offset)
    {
        var end = text.AsSpan(offset).IndexOfAny('\r', '\n');
        return end < 0 ? text.Length : offset + end;
    }

    private bool IsSpace(int start, int end) => text.AsSpan(start, end - start).Trim(" \t").IsEmpty;

    private int StartOfSpace(int end)
    {
        while (text[end - 1] is ' ' or '\t' or '\r' or '\n')
            end--;
        return end;
    }

    // A value between quotes, its control characters as references, so that a reader keeps its line ends.
    public static string Escaped(string value, char quote)
    {
        var escaped = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            _ = c switch
            {
                '&' => escaped.Append("&amp;"),
                '<' => escaped.Append("&lt;"),
                '"' when quote == '"' => escaped.Append("&quot;"),
                '\'' when quote == '\'' => escaped.Append("&apos;"),
                < ' ' => escaped.Append(CultureInfo.InvariantCulture, $"&#x{(int)c:X};"),
                _ => escaped.Append(c),
            };
        }

        return escaped.ToString();
    }

    // A value as an element's content, its lines the document's.
    private string EscapedContent(string value) => string.Join(NewLine, value.Split('\n').Select(line => Escaped(line, '\0').Replace(">", "&gt;")));
}
