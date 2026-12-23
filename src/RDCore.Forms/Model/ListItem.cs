namespace RDCore.Forms.Model;

/// <summary>
/// One item of a ListBox or ComboBox: an item of its <see cref="Properties.Items"/>. Two are equal where their texts, names, tags and data
/// are the same and their icons have the same bytes, whatever their <see cref="Identity"/>.
/// </summary>
/// <param name="Text">What the list shows.</param>
public sealed record ListItem(string Text)
{
    /// <summary>
    /// The text a program finds the item by; none where it is empty. No two items of a list have the same name, compared without regard
    /// to case.
    /// </summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// What a program keeps on the item for its own use.
    /// </summary>
    public string Tag { get; init; } = "";

    /// <summary>
    /// The Long value attached to the item, which a program reads as the list's <c>ItemData(Index)</c>.
    /// </summary>
    public int ItemData { get; init; }

    /// <summary>
    /// The picture shown before the item's text, as the bytes of its file, or <see langword="null"/> for none. An RD-VBA addition: VB6's
    /// ListBox and ComboBox show no pictures.
    /// </summary>
    public byte[]? Icon { get; init; }

    /// <summary>
    /// What makes the item itself, compared by reference: a copy made by a <see langword="with"/> expression has the same one, so an item
    /// that is changed, or moved in its list, is still the same item. The items of two components never share one.
    /// </summary>
    public object Identity { get; private init; } = new();

    /// <inheritdoc/>
    public bool Equals(ListItem? other) =>
        other is not null && Text == other.Text && Name == other.Name && Tag == other.Tag && ItemData == other.ItemData
        && (Icon is null ? other.Icon is null : other.Icon is not null && Icon.AsSpan().SequenceEqual(other.Icon));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Text, Name, Tag, ItemData, Icon?.Length);

    // A property's value as a copy of its component takes it: the items of a list are new ones, with the same values.
    internal static object? ForCopy(object? value) =>
        value is IReadOnlyList<ListItem> items ? items.Select(item => item with { Identity = new object() }).ToArray() : value;
}
