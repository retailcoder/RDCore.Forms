using System.Collections;

namespace RDCore.Forms.Model;

/// <summary>
/// The items of a ListBox or ComboBox, in their order, as a program reaches them: its <c>Items</c>. They are the component's
/// <see cref="Properties.Items"/>, which every change here sets anew, so that its view and its <c>PropertyChanged</c> follow.
/// </summary>
/// <remarks>
/// Items are added and removed by the list's own <c>AddItem</c>, <c>RemoveItem</c> and <c>Clear</c> (<see cref="Methods"/>).
/// </remarks>
public sealed class ListItems : IReadOnlyList<ListItem>
{
    private ListItems(ComponentInstance component) => Component = component;

    /// <summary>
    /// The items of a ListBox or ComboBox.
    /// </summary>
    /// <param name="component">The ListBox or ComboBox.</param>
    /// <returns>Its items.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> is neither a ListBox nor a ComboBox.</exception>
    public static ListItems Of(ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (!component.Class.Has(Properties.Items))
            throw new ArgumentException($"{component.Name} is neither a ListBox nor a ComboBox.", nameof(component));
        return new ListItems(component);
    }

    /// <summary>
    /// The ListBox or ComboBox whose items these are.
    /// </summary>
    public ComponentInstance Component { get; }

    private IReadOnlyList<ListItem> All => Component.Get(Properties.Items);

    /// <summary>
    /// How many items the list has.
    /// </summary>
    public int Count => All.Count;

    /// <summary>
    /// The item at an index, from 0.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <returns>The item.</returns>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index.</exception>
    public ListItem this[int index] => index >= 0 && index < Count ? All[index] : throw new FormErrorException(FormError.InvalidPropertyArrayIndex);

    /// <summary>
    /// The item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name. An empty one names no item.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index.</exception>
    public ListItem this[string name] => this[IndexOf(name)];

    /// <summary>
    /// The index of an item, as it is or as it was before it was changed or moved: the one that has its <see cref="ListItem.Identity"/>.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Its index, or -1 when the list does not have it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public int IndexOf(ListItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var items = All;
        for (var index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index].Identity, item.Identity))
                return index;
        }

        return -1;
    }

    /// <summary>
    /// Puts an item in the place of the one at an index: how a program's change to an item's <c>Name</c>, <c>Tag</c> or <c>Icon</c> reaches
    /// the list. An item whose <see cref="ListItem.Icon"/> has no bytes is put there with none.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <param name="item">The item to put there.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">
    /// No item has the index: 381, Invalid property array index. Another item has the new one's name, compared without regard to case: 5,
    /// Invalid procedure call or argument. <see cref="FormPictures.Inspect"/> refuses its icon, and the item there has another: 481,
    /// Invalid picture. Nothing changes.
    /// </exception>
    public void Replace(int index, ListItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var current = this[index];
        var named = IndexOf(item.Name);
        if (named >= 0 && named != index)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        if (item.Icon is { Length: 0 })
            item = item with { Icon = null };
        // An icon of the form's file that is refused stays the item's as its tag or its name changes.
        if (item.Icon is { } icon && !ReferenceEquals(icon, current.Icon) && FormPictures.Inspect(icon, out _) is { } refused)
            throw new FormErrorException(refused);
        var items = All.ToArray();
        items[index] = item;
        Component.Set(Properties.Items, items);
    }

    /// <inheritdoc/>
    public IEnumerator<ListItem> GetEnumerator() => All.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private int IndexOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var items = All;
        for (var index = 0; name.Length > 0 && index < items.Count; index++)
        {
            if (string.Equals(items[index].Name, name, StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return -1;
    }
}
