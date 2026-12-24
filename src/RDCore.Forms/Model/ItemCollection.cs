using System.Collections;
using System.Collections.Immutable;

namespace RDCore.Forms.Model;

/// <summary>
/// The items a component holds as data, in their order, as a program reaches them: by index from 0, or by name without regard to case. They
/// are one of the component's properties, which every change sets anew, so that its view and its <c>PropertyChanged</c> follow.
/// </summary>
/// <typeparam name="T">The class of an item.</typeparam>
public abstract class ItemCollection<T> : IReadOnlyList<T> where T : ComponentItem
{
    private readonly PropertyDefinition<IReadOnlyList<T>> property;
    private readonly FormError notFound;

    // The items of one property of a component. notFound is the error of an index or a name no item has.
    private protected ItemCollection(ComponentInstance component, PropertyDefinition<IReadOnlyList<T>> property, FormError notFound)
    {
        Component = component;
        this.property = property;
        this.notFound = notFound;
    }

    /// <summary>
    /// The component whose items these are.
    /// </summary>
    public ComponentInstance Component { get; }

    // The items as they are now.
    private protected virtual IReadOnlyList<T> All => Component.Get(property);

    // Makes others the items: with one added, with one in the place of the one it replaces, or without the one removed.
    private protected virtual void Store(IReadOnlyList<T> items, T? added, T? removed) => Component.Set(property, items);

    // The items, as what gives them again with one changed: a tree's share all but the change with the ones before, and an array is copied.
    private IImmutableList<T> Kept => All as IImmutableList<T> ?? ImmutableArray.CreateRange(All);

    /// <summary>
    /// How many items there are.
    /// </summary>
    public int Count => All.Count;

    /// <summary>
    /// The item at an index, from 0.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <returns>The item.</returns>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index, or 5 for <see cref="Tabs"/>.</exception>
    public T this[int index] => index >= 0 && index < Count ? All[index] : throw new FormErrorException(notFound);

    /// <summary>
    /// The item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index, or 5 for <see cref="Tabs"/>.</exception>
    public T this[string name] => this[IndexOf(name)];

    /// <summary>
    /// The index of the item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <returns>Its index, or -1 when no item has the name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public virtual int IndexOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return IsName(name) ? IndexWhere(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)) : -1;
    }

    /// <summary>
    /// The index of an item, as it is or as it was before it was changed or moved: the one that has its <see cref="ComponentItem.Identity"/>.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Its index, or -1 when it is none of these.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public virtual int IndexOf(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return IndexWhere(other => ReferenceEquals(other.Identity, item.Identity));
    }

    /// <summary>
    /// Puts an item in the place of the one at an index: how a program's change to one of an item's members reaches the component.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <param name="item">The item to put there.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">
    /// No item has the index: 381, Invalid property array index, or 5 for <see cref="Tabs"/>. Another item has the new one's name, compared
    /// without regard to case: 5, Invalid procedure call or argument. An item's class refuses other values with errors of its own. Nothing changes.
    /// </exception>
    public void Replace(int index, T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var current = this[index];
        RefuseNameOfAnother(item, current);
        item = Checked(item, current);
        Store(Kept.SetItem(index, item), item, current);
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => All.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // An item as it takes the place of the current one: its values checked, after its name is.
    private protected virtual T Checked(T item, T current) => item;

    // Whether a name finds an item: an empty one is no name.
    private protected virtual bool IsName(string name) => name.Length > 0;

    private int IndexWhere(Func<T, bool> matches)
    {
        var items = All;
        for (var index = 0; index < items.Count; index++)
        {
            if (matches(items[index]))
                return index;
        }

        return -1;
    }

    // Adds an item at an index, or last. An index past the end is the error of an item there is none of, and a name taken is 5.
    private protected T Insert(T item, int? index)
    {
        var items = Kept;
        var at = index ?? items.Count;
        if (at < 0 || at > items.Count)
            throw new FormErrorException(notFound);
        RefuseNameOfAnother(item, null);
        Store(items.Insert(at, item), item, null);
        return item;
    }

    private protected void RemoveAt(int index)
    {
        var removed = this[index];
        Store(Kept.RemoveAt(index), null, removed);
    }

    // The item that has a name, among all those that can't have the same one.
    private protected virtual T? Named(string name) => IndexOf(name) is >= 0 and var index ? All[index] : null;

    private void RefuseNameOfAnother(T item, T? current)
    {
        if (Named(item.Name) is { } named && !ReferenceEquals(named, current))
            throw new FormErrorException(FormError.InvalidProcedureCall);
    }
}
