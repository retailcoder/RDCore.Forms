using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// The search for a character typed in a list.
internal static class ListSearch
{
    // A character typed in a ListBox: the next item after the selected one whose text starts with it, without regard to
    // case, from the top again past the last. None where no item does, and none where only the selected one does.
    public static int? NextStartingWith(System.Collections.IList items, int selected, char character)
    {
        var wanted = char.ToUpperInvariant(character);
        for (var step = 1; step <= items.Count; step++)
        {
            var index = (selected + step) % items.Count;
            if (items[index]?.ToString() is { Length: > 0 } text && char.ToUpperInvariant(text[0]) == wanted)
                return index == selected ? null : index;
        }
        return null;
    }

    // The items whose text starts with a character, without regard to case, in the list's order.
    public static List<int> StartingWith(System.Collections.IList items, char character)
    {
        var wanted = char.ToUpperInvariant(character);
        return [.. Enumerable.Range(0, items.Count)
            .Where(index => items[index]?.ToString() is { Length: > 0 } text && char.ToUpperInvariant(text[0]) == wanted)];
    }
}

// The items the characters typed in a list select, by its MatchEntry: a ListBox's, and a Dropdown List's.
internal sealed class TypedWord
{
    private string word = "";

    public void Forget() => word = "";

    // The item a character selects, or none. The word it grows selects its best match. Where no item matches the grown word, the character
    // starts a new one, which selects the next item it matches after the selected one, as a first letter does; where none matches the
    // character either, the word is forgotten.
    public int? Next(System.Collections.IList items, int selected, char character, MatchEntry match)
    {
        if (match != MatchEntry.Complete)
        {
            word = "";
            return match == MatchEntry.FirstLetter ? ListSearch.NextStartingWith(items, selected, character) : null;
        }
        if (word.Length > 0 && ItemCompletion.Matches(items, word + character) is { Count: > 0 } grown)
        {
            word += character;
            return grown[0] == selected ? null : grown[0];
        }
        var matches = ItemCompletion.Matches(items, character.ToString());
        word = matches.Count == 0 ? "" : character.ToString();
        return matches.Count == 0 || matches[(matches.IndexOf(selected) + 1) % matches.Count] is var next && next == selected ? null : next;
    }
}

// The icons of a list's items, or of a StatusBar's, decoded once for each picture, and shown before the text of their items.
internal sealed class ItemIcons
{
    private Bitmap?[] pictures = [];
    private Dictionary<byte[], Bitmap?> decoded = new(ReferenceEqualityComparer.Instance);
    private ComponentInstance? list;
    private IReadOnlyList<Column> columns = [];
    private IReadOnlyList<ListItem> rows = [];

    // Whether any item's icon is drawn. Then every item's text starts after an icon's square, so that the text lines up.
    public bool Any { get; private set; }

    public Bitmap? At(int index) => index >= 0 && index < pictures.Length ? pictures[index] : null;

    // Takes the icon of each of the component's items. A picture the decoder refuses is not drawn.
    public void Take(IReadOnlyList<byte[]?> icons)
    {
        var kept = new Dictionary<byte[], Bitmap?>(ReferenceEqualityComparer.Instance);
        pictures = new Bitmap?[icons.Count];
        for (var i = 0; i < icons.Count; i++)
        {
            if (icons[i] is not { } bytes)
                continue;
            if (!kept.TryGetValue(bytes, out var picture))
            {
                if (!decoded.Remove(bytes, out picture))
                    picture = RDFormsPicture.Decode(bytes, out _);
                kept[bytes] = picture;
            }
            pictures[i] = picture;
        }
        foreach (var stale in decoded.Values)
            stale?.Dispose();
        decoded = kept;
        Any = pictures.Any(picture => picture is not null);
    }

    // The columns a list shows, and its items, whose cells they are; no columns for a list that shows its items' texts.
    public void TakeRows(ComponentInstance list, IReadOnlyList<ListItem> items) => (this.list, columns, rows) = (list, list.Get(Properties.Columns), items);

    // An item's container shows its text alone, or its icon then its text where any item has an icon; in a list with columns, its cells.
    public void Show(Control container, object? item, int index)
    {
        if (container is ContentControl row && list is not null && columns.Count > 0 && index < rows.Count)
        {
            var texts = columns.Select((_, at) => rows[index].CellAt(at) is { } cell ? MethodArguments.TextOf(list, cell) : "").ToArray();
            var first = Any ? columns.TakeWhile(column => column.Width <= 0).Count() : -1;
            var cells = new DataGridColumns();
            cells.Show(columns, columns.Select((column, at) =>
            {
                if (at == first)
                    return (Control)new ItemView(texts[at], At(index));
                var text = DataGridColumns.Text(texts[at], column.Alignment);
                // The row is a line of text high, and its container's padding is before the first cell.
                text.Margin = new Thickness(0, 0, Math.Min(4, column.Width), 0);
                return text;
            }));
            row.Content = cells;
            // A hidden cell is not read out.
            AutomationProperties.SetName(row, string.Join(", ", texts.Where((_, at) => columns[at].Width > 0)));
            return;
        }
        container.ClearValue(AutomationProperties.NameProperty);
        if (container is ContentControl content)
            content.Content = Any ? new ItemView(item as string ?? "", At(index)) : item;
    }

    public void ShowAll(ItemsControl list)
    {
        foreach (var container in list.GetRealizedContainers())
        {
            var index = list.IndexFromContainer(container);
            if (index >= 0 && index < list.ItemCount)
                Show(container, list.Items[index], index);
        }
    }
}

// An item's icon, in a square as tall as its text and scaled to fit it, then its text.
internal sealed class ItemView : Control
{
    private const double Gap = 2;
    private readonly TextBlock text;
    private readonly Bitmap? icon;

    public ItemView(string text, Bitmap? icon)
    {
        this.text = new TextBlock { Text = text };
        this.icon = icon;
        LogicalChildren.Add(this.text);
        VisualChildren.Add(this.text);
    }

    private double Side => text.DesiredSize.Height;

    protected override Size MeasureOverride(Size availableSize)
    {
        text.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        return new Size(Side + Gap + text.DesiredSize.Width, Side);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        text.Arrange(new Rect(Side + Gap, 0, Math.Max(0, finalSize.Width - Side - Gap), finalSize.Height));
        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        if (icon is null || Side <= 0)
            return;
        var pixels = icon.PixelSize;
        var scale = Math.Min(Side / pixels.Width, Side / pixels.Height);
        var (width, height) = (pixels.Width * scale, pixels.Height * scale);
        context.DrawImage(icon, new Rect(icon.Size), new Rect((Side - width) / 2, (Bounds.Height - height) / 2, width, height));
    }
}
