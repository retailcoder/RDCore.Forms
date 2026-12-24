namespace RDCore.Forms.Model;

/// <summary>
/// One item of a ListBox or ComboBox: an item of its <see cref="Properties.Items"/>. Two are equal where their texts, names, tags and the
/// values they were given are the same and their icons have the same bytes.
/// </summary>
/// <param name="Text">What the list shows.</param>
public sealed record ListItem(string Text) : TextItem(Text)
{
    /// <summary>
    /// The picture shown before the item's text, as the bytes of its file, or <see langword="null"/> for none. An RD-VBA addition: VB6's
    /// ListBox and ComboBox show no pictures.
    /// </summary>
    public byte[]? Icon { get; init; }

    /// <inheritdoc/>
    public bool Equals(ListItem? other) =>
        other is not null && base.Equals(other)
        && (Icon is null ? other.Icon is null : other.Icon is not null && Icon.AsSpan().SequenceEqual(other.Icon));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Icon?.Length);

    // The items of a legacy file with its ItemData, the Long of each item's place, or 0 past the data's end. Data that is 0 for every item
    // says nothing, and gives none a value; other data gives one to every item that has none, 0 included.
    internal static ListItem[] WithItemData(IReadOnlyList<ListItem> items, IReadOnlyList<int> data)
    {
        int DataOf(int index) => index < data.Count ? data[index] : 0;
        return Enumerable.Range(0, items.Count).All(index => DataOf(index) == 0)
            ? [.. items]
            : [.. items.Select((item, index) => item.HasOwnValue ? item : item with { Value = FormValue.FromLong(DataOf(index)) })];
    }

    // A property's value as a copy of its component takes it: the items of a list, a StatusBar, a tree or an ImageList are new ones, with the
    // same values.
    internal static object? ForCopy(object? value) => value switch
    {
        IReadOnlyList<ListItem> items => items.Select(item => item with { Identity = new object() }).ToArray(),
        IReadOnlyList<StatusBarItem> items => items.Select(item => item with { Identity = new object() }).ToArray(),
        IReadOnlyList<TreeItem> items => TreeItem.Copied(items),
        IReadOnlyList<ListImage> items => items.Select(item => item with { Identity = new object() }).ToArray(),
        _ => value,
    };
}
