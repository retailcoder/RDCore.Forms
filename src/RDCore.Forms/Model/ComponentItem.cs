namespace RDCore.Forms.Model;

/// <summary>
/// One of the items a component holds as data, such as a list's items or a TabStrip's tabs, which a program reaches through an
/// <see cref="ItemCollection{T}"/>. Two are equal where they are of one class and every value of theirs is the same, whatever their
/// <see cref="Identity"/>.
/// </summary>
public abstract record ComponentItem
{
    private protected ComponentItem(string name = "") => Name = name;

    /// <summary>
    /// The text a program finds the item by. No two items of a component have the same name, compared without regard to case, but any
    /// number of them can have none, "". A <see cref="Tab"/> always has one, and "" is a name like another.
    /// </summary>
    public string Name { get; init; }

    /// <summary>
    /// What a program keeps on the item for its own use.
    /// </summary>
    public string Tag { get; init; } = "";

    /// <summary>
    /// What makes the item itself among its component's, compared by reference: a copy made by a <see langword="with"/> expression has the
    /// same one, so an item that is changed, or moved, is still the same item.
    /// </summary>
    public object Identity { get; internal init; } = new ItemIdentity();

    /// <summary>
    /// Whether another item is of the same class, with the same name and the same tag. The classes of items compare their own values too.
    /// </summary>
    /// <param name="other">The other item.</param>
    /// <returns><see langword="true"/> when they are the same.</returns>
    public virtual bool Equals(ComponentItem? other) =>
        other is not null && EqualityContract == other.EqualityContract && Name == other.Name && Tag == other.Tag;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(EqualityContract, Name, Tag);
}

// An item's Identity. It remembers where the item was last among those it is with, so that finding it again looks there first.
internal sealed class ItemIdentity
{
    public int LastIndex { get; set; }
}
