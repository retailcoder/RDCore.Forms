using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    // The columns of a list's items, each named as the attribute that writes it.
    internal static readonly string[] ItemColumns = ["Text", "Value", "Name", "Tag"];

    /// <summary>
    /// Sets the items of ListBoxes and ComboBoxes, all at once: an item goes where its row is, one with no row is removed, and a row with no
    /// <see cref="DesignItem.From"/> is a new item.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls. Those of several have the same rows.</param>
    /// <param name="property">The property's name, without regard to case: <c>Items</c>.</param>
    /// <param name="items">All the items in their new order, none to remove them all.</param>
    /// <param name="culture">The culture of the sentence that refuses the action.</param>
    /// <returns>
    /// The replacements; a problem, and none, where one of the controls has no such property, the controls' items differ, an item's number is not one of
    /// the list's or is there twice, a value has a character that XML does not allow, or two items have the same name, compared without regard to case.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Only what changed is written. An item keeps what no column shows, such as its icon. One that moves takes the comment beside it and those on the
    /// lines just above it, and one that is removed takes the comment beside it only.
    /// </para>
    /// <para>
    /// A list that an older version of RDForms wrote, with a <c>List</c> element or an <c>ItemData</c>, gets the names of <see cref="Xaml.FormXaml.Write"/>
    /// with its first change.
    /// </para>
    /// </remarks>
    public static DesignEdit SetItems(string document, IReadOnlyList<DesignControl> controls, string property, IReadOnlyList<DesignItem> items,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(items);
        return Edit(document, culture, (read, editor) =>
        {
            if (!read.TryFind(controls, out var components, out var missing))
                return NotFound(missing);
            foreach (var component in components)
            {
                if (component.Class.Property(property) is not { } definition || !IsListed(definition, component.Format))
                    return Refused("NoProperty", component, property);
                if (definition != P.Items)
                    return Refused("NotItems", component);
            }

            var written = components.Select(component => ItemsOf(read, component)).ToArray();
            if (!written.All(list => AreAlike(list, written[0])))
                return Refused("ItemsDiffer");
            if (ToWrite(items, written[0].Values, out var rows) is { } refusal)
                return refusal;
            foreach (var (component, was) in components.Zip(written))
                editor.WriteItems(component, was, rows);
            if (editor.Edits.Count > 0 && SameNames(rows) is var (first, second))
                return Refused("ItemNames", first + 1, second + 1, rows[second].Values[2]!);
            return Done(editor, controls);
        });
    }

    // The items of a list with every value they are to have; or why they are refused.
    private static DesignEdit? ToWrite(IReadOnlyList<DesignItem> items, IReadOnlyList<string?[]> was, out IReadOnlyList<ItemToWrite> rows)
    {
        var all = new List<ItemToWrite>();
        rows = all;
        var used = new HashSet<int>();
        foreach (var item in items)
        {
            if (item.From is { } from)
            {
                if (from < 0 || from >= was.Count)
                    return Refused("ItemMissing", (long)from + 1);
                if (!used.Add(from))
                    return Refused("ItemTwice", from + 1);
            }

            string?[] values = item.From is { } own ? [.. was[own]] : ["", null, null, null];
            foreach (var (name, value) in item.Values)
            {
                var column = Array.IndexOf(ItemColumns, name);
                if (column < 0)
                    return Refused("ItemColumn", name);
                // An item always has a text.
                var given = column == 0 ? value ?? "" : value;
                if (given == values[column])
                    continue;
                if (given is not null && !IsXml(given))
                    return Refused("ItemCharacter", name, all.Count + 1);
                values[column] = given;
            }

            all.Add(new(item.From, values));
        }

        return null;
    }

    private static bool IsXml(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (index + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[index + 1], text[index]))
                index++;
            else if (!XmlConvert.IsXmlChar(text[index]))
                return false;
        }

        return true;
    }

    // The first two items that have one name.
    private static (int, int)? SameNames(IReadOnlyList<ItemToWrite> rows)
    {
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (index, row) in rows.Index())
        {
            if (row.Values[2] is { Length: > 0 } name && !names.TryAdd(name, index))
                return (names[name], index);
        }

        return null;
    }

    private static DesignProperty DescribeItems(DesignDocument document, IReadOnlyList<ComponentInstance> components)
    {
        var lists = components.Select(component => ItemsOf(document, component)).ToArray();
        var isAlike = lists.All(list => AreAlike(list, lists[0]));
        var rows = lists[0].Values;
        return new(P.Items.Name, P.Items.Category.Title(), P.Items.Description, isAlike ? "" : null, !components.Any(c => c.IsSet(P.Items)),
            DesignEditor.Items, [], IsReadOnly: !isAlike, Display: isAlike ? CountText(rows.Count) : null)
        {
            Items = !isAlike ? null : new(
                [.. ItemColumns.Select((name, index) => new DesignProperty(name, P.Items.Category.Title(), DesignTexts.Get($"Item{name}"),
                    index == 0 ? "" : null, true, DesignEditor.Text, [], IsReadOnly: false))],
                [.. rows.Select((values, index) => new DesignItem(index, ItemColumns.Zip(values).ToDictionary(value => value.First, value => value.Second)))],
                components.Any(c => c.Get(P.Sorted)) ? DesignTexts.Get("ItemsSorted") : null),
        };
    }

    private static string CountText(int count) => count switch
    {
        0 => DesignTexts.Get("ItemCountNone"),
        1 => DesignTexts.Get("ItemCountOne"),
        _ => DesignTexts.Format("ItemCount", count),
    };

    // Alike in what the columns show: each list keeps its own icons.
    private static bool AreAlike(WrittenItems list, WrittenItems other) =>
        list.Values.Count == other.Values.Count && list.Values.Zip(other.Values).All(rows => rows.First.SequenceEqual(rows.Second));

    // The items of a list from the element the reader took them from: the last one named Items, or the first an older version named List.
    private static WrittenItems ItemsOf(DesignDocument document, ComponentInstance component)
    {
        var places = document.Written(component, P.Items).OfType<XElement>().ToArray();
        var at = places.LastOrDefault(place => place.Name.LocalName.EndsWith(".Items", StringComparison.Ordinal)) ?? places.FirstOrDefault();
        if (at is null)
            return new(null, [], []);
        var isList = at.Name.LocalName.EndsWith(".List", StringComparison.Ordinal);
        XElement[] written = [.. at.Elements(at.Name.Namespace + (isList ? "Item" : "ListItem"))];
        return new(at, written, [.. written.Zip(component.Get(P.Items), (element, item) => new[]
        {
            item.Text,
            item.HasOwnValue ? FormXamlValues.FormatItemValue(item.Value) : null,
            isList ? null : (string?)element.Attribute("Name"),
            isList ? null : (string?)element.Attribute("Tag"),
        })]);
    }
}
