using System.Globalization;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Design;

// The items of a list as its document writes them.
//  - `At`: the element the reader takes them from, or null where there is none.
//  - `Written`: an element for each item, in order.
//  - `Values`: what each item has in each of FormDesign.ItemColumns, null for what it is not given.
internal sealed record WrittenItems(XElement? At, IReadOnlyList<XElement> Written, IReadOnlyList<string?[]> Values);

// An item to write: the number of the one it was, or null for a new one, and its values in the order of FormDesign.ItemColumns.
internal sealed record ItemToWrite(int? From, string?[] Values);

internal sealed partial class DesignTextEditor
{
    // The part of the text that is an item's: its whole lines, with a comment beside it, or the element alone where it shares its line.
    private readonly record struct ItemBlock(int Start, int End, bool IsLines);

    // Writes a list's items. An item that stays keeps its place in the text and changes only in the values that differ; one that moves takes
    // its text along, with the comments just above it.
    public void WriteItems(ComponentInstance component, WrittenItems was, IReadOnlyList<ItemToWrite> items)
    {
        if (items.Count == was.Written.Count
            && items.Index().All(row => row.Item.From == row.Index && row.Item.Values.SequenceEqual(was.Values[row.Index])))
            return;

        if (was.At is not { } list)
        {
            AddList(component, items);
            return;
        }

        var whole = SpanOf(list);
        var spans = was.Written.Select(SpanOf).ToArray();
        var blocks = spans.Select(BlockOf).ToArray();
        if (items.Count == 0 && !HoldsMore(whole, blocks))
        {
            foreach (var place in document.Written(component, Properties.Items))
                Remove(place);
            return;
        }

        // An older version's names, and its numbers beside the texts, are written as today's: a number says something of the items that have none.
        var isList = list.Name.LocalName.EndsWith(".List", StringComparison.Ordinal);
        var isFormer = isList || document.Form.Format == FormFormat.Former && was.Written.Any(item => item.Attribute("ItemData") is not null);
        if (isList)
            Rename(list, "List", "Items");

        var kept = items.Where(item => item.From is not null).ToDictionary(item => item.From!.Value, item => item.Values);
        var stays = Staying(items);
        foreach (var from in stays)
            EditItem(from);

        var moved = new Dictionary<int, string>();
        for (var index = 0; index < blocks.Length; index++)
        {
            if (stays.Contains(index))
                continue;
            var block = blocks[index];
            if (kept.ContainsKey(index))
            {
                block = block with { Start = WithCommentsAbove(block, whole) };
                moved[index] = TextWith(block, () => EditItem(index));
            }

            block = WithSpace(block, whole);
            edits.Add(new(block.Start, block.End - block.Start, ""));
        }

        InsertItems();
        return;

        void EditItem(int from) => Write(was.Written[from], was.Values[from], kept[from], isList, isFormer);

        // Each run of items that are new or moved goes after the item before it that stays, or before the first that does.
        void InsertItems()
        {
            var first = items.FirstOrDefault(item => item.From is { } from && stays.Contains(from))?.From;
            int? before = null;
            for (var index = 0; index < items.Count; index++)
            {
                if (items[index].From is { } from && stays.Contains(from))
                {
                    before = from;
                    continue;
                }

                var run = items.Skip(index).TakeWhile(item => item.From is not { } other || !stays.Contains(other)).ToArray();
                index += run.Length - 1;
                if (blocks.Length == 0)
                    Fill(list, run);
                else if (before is { } after)
                    Put(after, blocks[after].End, run, isAfter: true);
                else if (first is { } next)
                    Put(next, WithCommentsAbove(blocks[next], whole), run, isAfter: false);
                else
                    // None stays: the new ones go where the first was.
                    Put(0, WithSpace(blocks[0], whole).Start, run, isAfter: false);
            }
        }

        void Put(int beside, int at, ItemToWrite[] run, bool isAfter)
        {
            var isLines = blocks[beside].IsLines;
            var separator = isLines ? "" : Separator(spans);
            var indent = IndentAt(spans[beside].Start);
            var texts = run.Select(item =>
            {
                var text = item.From is { } from ? moved[from] : NewItem(component, was, item);
                if (!isLines)
                    return isAfter ? separator + text.Trim() : text.Trim() + separator;
                return item.From is { } own && blocks[own].IsLines ? text : indent + text + NewLine;
            });
            edits.Add(new(at, 0, string.Concat(texts)));
        }

        // The first items of an element that has none.
        void Fill(XElement empty, ItemToWrite[] run)
        {
            var texts = run.Select(item => NewItem(component, was, item)).ToArray();
            var span = SpanOf(empty);
            if (span.IsSingleTag && !IsFirstOnItsLine(empty))
            {
                var end = EndOfAttributes(span);
                edits.Add(new(end, span.TagEnd - end, $">{string.Concat(texts)}</{TagName(empty)}>"));
            }
            else
                Insert(empty, empty.Elements().LastOrDefault(), indent => string.Join(indent is null ? "" : NewLine + indent, texts));
        }
    }

    // The element of the items goes where FormXamlWriter writes it, after the font.
    private void AddList(ComponentInstance component, IReadOnlyList<ItemToWrite> items)
    {
        var owner = document.ElementOf(component);
        var font = owner.Elements().LastOrDefault(e => e.Name.LocalName == $"{owner.Name.LocalName}.Font");
        Insert(owner, font, indent => Element($"{TagName(owner)}.Items", "",
            [.. items.Select(item => (Func<string?, string>)(_ => NewItem(component, null, item)))], indent));
    }

    private string NewItem(ComponentInstance component, WrittenItems? was, ItemToWrite item)
    {
        var name = TagName(document.ElementOf(component));
        var quote = was?.Written.FirstOrDefault(written => written.HasAttributes) is { } neighbour
            ? text[EndOfAttributes(SpanOf(neighbour)) - 1]
            : QuoteOf(component);
        var values = FormDesign.ItemColumns.Zip(item.Values).Where(value => value.Second is not null)
            .Select(value => $" {value.First}={quote}{Escaped(InText(value.Second!), quote)}{quote}");
        return $"<{name[..(name.IndexOf(':') + 1)]}ListItem{string.Concat(values)} />";
    }

    private string InText(string value) => FormXamlValues.Escaped(value, document.Form.Format);

    // Writes the values of an item that differ from those it has. An item of an older version gets all of them under today's names.
    private void Write(XElement item, string?[] was, string?[] values, bool isInList, bool isFormer)
    {
        var added = new List<(string, string)>();
        foreach (var (column, before, value) in FormDesign.ItemColumns.Zip(was, values))
        {
            var attribute = item.Attribute(column);
            var data = isFormer && column == "Value" ? item.Attribute("ItemData") : null;
            // What is not a number is read as none, and is kept.
            if (data is not null && !int.TryParse(data.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                data = null;
            // An Item has a text and a number alone: what else it says was never read.
            if (value == before && data is null && !(isInList && column != "Text") && !(isFormer && column == "Value" && attribute is null))
                continue;

            if (data is not null && (value is null || attribute is not null))
                Remove(data);
            else if (data is not null)
            {
                edits.Add(new(FormXamlText.OffsetOf(lines, data), "ItemData".Length, "Value"));
                attribute = data;
            }

            if (value is null)
            {
                if (attribute is not null)
                    Remove(attribute);
            }
            else if (attribute is null)
                added.Add((column, InText(value)));
            else if (attribute.Value != value)
                Replace(attribute, InText(value));
        }

        if (isInList)
        {
            Rename(item, "Item", "ListItem");
            if (item.Attribute("Icon") is { } icon)
                Remove(icon);
            if (item.Attribute("ItemIcon") is { } former)
                edits.Add(new(FormXamlText.OffsetOf(lines, former), "ItemIcon".Length, "Icon"));
        }

        if (item.HasAttributes)
            AddAttributes(item, added);
        else if (added.Count > 0)
            edits.Add(new(EndOfAttributes(SpanOf(item)), 0, string.Concat(added.Select(a => $" {a.Item1}=\"{Escaped(a.Item2, '"')}\""))));
    }

    // Replaces the end of an element's name, in both of its tags.
    private void Rename(XElement element, string end, string by)
    {
        var span = SpanOf(element);
        var length = TagName(element).Length;
        edits.Add(new(span.Start + 1 + length - end.Length, end.Length, by));
        if (!span.IsSingleTag)
            edits.Add(new(span.ContentEnd + 2 + length - end.Length, end.Length, by));
    }

    // The items that keep their place: the longest run of them that is in the document's order.
    private static HashSet<int> Staying(IReadOnlyList<ItemToWrite> items)
    {
        // For each length, the run that ends with the lowest number, and for each number, the one before it in its run.
        var ends = new List<int>();
        var before = new Dictionary<int, int?>();
        foreach (var from in items.Select(item => item.From).OfType<int>())
        {
            var place = ~ends.BinarySearch(from);
            before[from] = place == 0 ? null : ends[place - 1];
            if (place == ends.Count)
                ends.Add(from);
            else
                ends[place] = from;
        }

        var staying = new HashSet<int>();
        for (int? item = ends.Count == 0 ? null : ends[^1]; item is { } from; item = before[from])
            staying.Add(from);
        return staying;
    }

    private ItemBlock BlockOf(ElementSpan span)
    {
        var line = StartOfLine(span.Start);
        var end = PastComment(span.End);
        return IsSpace(line, span.Start) && end == EndOfLine(span.End) ? new(line, PastLineEnd(end), true) : new(span.Start, span.End, false);
    }

    private int PastLineEnd(int end) => end + (At(end, "\r\n") ? 2 : end < text.Length ? 1 : 0);

    // Where the comments that are alone on the lines just above an item's start.
    private int WithCommentsAbove(ItemBlock block, ElementSpan list)
    {
        var start = block.Start;
        while (block.IsLines && start > list.TagEnd)
        {
            var end = At(start - 2, "\r\n") ? start - 2 : start - 1;
            var above = text.AsSpan(0, end).TrimEnd(" \t");
            var open = above.EndsWith("-->") ? above.LastIndexOf("<!--") : -1;
            if (open < list.TagEnd || !IsSpace(StartOfLine(open), open))
                break;
            start = StartOfLine(open);
        }

        return start;
    }

    // An item that shares its line goes with the space before it, or after it where it is the first on the line.
    private ItemBlock WithSpace(ItemBlock block, ElementSpan list)
    {
        if (block.IsLines)
            return block;
        var (start, end) = (block.Start, block.End);
        if (IsSpace(StartOfLine(start), start))
        {
            while (end < list.ContentEnd && text[end] is ' ' or '\t')
                end++;
        }
        else
        {
            while (start > list.TagEnd && text[start - 1] is ' ' or '\t')
                start--;
        }

        return new(start, end, false);
    }

    // What is between two items of one line: nothing, or space.
    private string Separator(ElementSpan[] spans)
    {
        for (var index = 1; index < spans.Length; index++)
        {
            var between = text[spans[index - 1].End..spans[index].Start];
            if (between.Trim(' ', '\t').Length == 0)
                return between;
        }

        return "";
    }

    // Whether an element has more than its items: a comment, or an element that is not one.
    private bool HoldsMore(ElementSpan list, ItemBlock[] blocks)
    {
        var at = list.TagEnd;
        foreach (var block in blocks)
        {
            if (block.Start > at && !text.AsSpan(at, block.Start - at).IsWhiteSpace())
                return true;
            at = block.End;
        }

        return at < list.ContentEnd && !text.AsSpan(at, list.ContentEnd - at).IsWhiteSpace();
    }

    // A part of the text with the replacements an action makes in it, which are then not the document's.
    private string TextWith(ItemBlock block, Action action)
    {
        var count = edits.Count;
        action();
        var own = edits[count..].OrderByDescending(edit => edit.Offset).ThenByDescending(edit => edit.Length).ToArray();
        edits.RemoveRange(count, edits.Count - count);
        var part = text[block.Start..block.End];
        foreach (var edit in own)
        {
            var at = edit.Offset - block.Start;
            part = part[..at] + edit.Text + part[(at + edit.Length)..];
        }

        return part;
    }
}
