using System.Collections;
using System.Collections.Immutable;

namespace RDCore.Forms.Model;

/// <summary>
/// The items a component holds as data, whatever their class: a list's items, a TabStrip's tabs, a StatusBar's items, an ImageList's pictures,
/// or those of a TreeView under one of its items or under none. A host serves them to a program through this, with the members that
/// <see cref="Class"/> describes.
/// </summary>
public abstract class ItemCollection
{
    private protected ItemCollection(ComponentInstance component) => Component = component;

    /// <summary>
    /// The component whose items these are.
    /// </summary>
    public ComponentInstance Component { get; }

    /// <summary>
    /// What a program calls these and their items, and the members an item has.
    /// </summary>
    public abstract ItemClass Class { get; }

    /// <summary>
    /// What makes the collection itself, compared by reference: every <see cref="ItemCollection"/> of the same items has the same one, whatever
    /// changed in between. A program's <c>Items Is Items</c> compares it.
    /// </summary>
    public virtual object Identity => Component;

    /// <summary>
    /// How many items there are.
    /// </summary>
    public abstract int Count { get; }

    /// <summary>
    /// The item at an index, from 0.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <returns>The item.</returns>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index.</exception>
    public ComponentItem this[int index] => ItemAt(index);

    /// <summary>
    /// The item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index.</exception>
    public ComponentItem this[string name] => ItemNamed(name);

    /// <summary>
    /// Adds an item, as a program's <c>Add</c> does.
    /// </summary>
    /// <param name="arguments">
    /// The arguments, one for each parameter of the class's <see cref="ItemClass.Add"/> in order, each converted to its type by the program
    /// the form runs for; <see langword="null"/> for one the program leaves out, wherever it is, and nothing for those left out at the end.
    /// </param>
    /// <returns>The item added.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">
    /// No item can be added at the index: 381, Invalid property array index. Another item has the name, compared
    /// without regard to case: 5, Invalid procedure call or argument. An argument is of another type: 13, Type mismatch, or 94 for <c>Null</c>.
    /// There are too many: 450, Wrong number of arguments. A picture is refused, or a picture of <see cref="ListImages"/> is given none: 481,
    /// Invalid picture. The items are a list's (<see cref="ListItems"/>): 438, Object doesn't support this property or method. Nothing changes.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// An argument is to be converted to its parameter's type, and no <c>RDFormsFormWindow</c> was made for the component's form.
    /// </exception>
    public abstract ComponentItem Add(IReadOnlyList<FormValue?> arguments);

    /// <summary>
    /// Removes the item at an index, with all those under it, as a program's <c>Remove</c> does.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <exception cref="FormErrorException">
    /// No item has the index: 381, Invalid property array index. The items are a list's (<see cref="ListItems"/>):
    /// 438, Object doesn't support this property or method.
    /// </exception>
    public abstract void Remove(int index);

    /// <summary>
    /// Removes the item of a name, compared without regard to case, as <see cref="Remove(int)"/> removes one at an index.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">No item has the name: 381. Otherwise as <see cref="Remove(int)"/>.</exception>
    public void Remove(string name) => Remove(IndexOf(this[name]));

    /// <summary>
    /// Removes every item, with all those under them, as a program's <c>Clear</c> does.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// The items are a list's (<see cref="ListItems"/>): 438, Object doesn't support this property or method. They are those under an item that
    /// was removed: 381, Invalid property array index.
    /// </exception>
    public abstract void Clear();

    /// <summary>
    /// An item of these and all those under it, however deep: what removing it takes out. To know what <see cref="Clear"/> takes out, ask for each.
    /// </summary>
    /// <param name="item">The item, as it is or as it was before it was changed or moved.</param>
    /// <returns>
    /// The items as they are now, which a later change leaves as they are: the item first, then those under it in their order, each before the ones
    /// under it. None where the item is not one of these: it was removed, it is under one of them, or it is another collection's.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public IReadOnlyList<ComponentItem> WithThoseUnder(ComponentItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return IndexOf(item) is >= 0 and var index ? Everything(this[index]) : [];
    }

    // An item of these, then those under it, in the order of WithThoseUnder. Only a class whose items can be under one another has more than the item.
    private protected virtual IReadOnlyList<ComponentItem> Everything(ComponentItem item) => [item];

    // The index of an item, by its identity, or -1 when it is none of these.
    internal abstract int IndexOf(ComponentItem item);

    // Puts an item in the place of the one at an index, and gives it as it was put there.
    internal abstract ComponentItem Replace(int index, ComponentItem item);

    private protected abstract ComponentItem ItemAt(int index);

    private protected abstract ComponentItem ItemNamed(string name);

    // The collection an item of the component is in, or null when the component has it no more. A TreeView has one for each item others are under.
    private protected virtual ItemCollection? HolderOf(ComponentItem item) => IndexOf(item) < 0 ? null : this;

    // The collection of a component that an item is in, or where the item was removed, the component's own, which does not have it.
    internal static ItemCollection Holding(ComponentInstance component, ComponentItem item)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(item);
        var own = ItemClass.ItemsOf(component) ?? throw new ArgumentException($"{component.Name} has no items.", nameof(component));
        return own.HolderOf(item) ?? own;
    }

    // A property's value as a copy of its component takes it: a component's items are new ones, with the same values.
    internal static object? ForCopy(object? value)
    {
        return value switch
        {
            IReadOnlyList<ListItem> items => Copied(items),
            IReadOnlyList<StatusBarItem> items => Copied(items),
            IReadOnlyList<TreeItem> items => TreeItem.Copied(items),
            IReadOnlyList<ListImage> items => Copied(items),
            IReadOnlyList<Tab> items => Copied(items),
            _ => value,
        };
    }

    private protected static T[] Copied<T>(IReadOnlyList<T> items) where T : ComponentItem =>
        [.. items.Select(item => (T)((ComponentItem)item with { Identity = new ItemIdentity() }))];
}

/// <summary>
/// The items a component holds as data, in their order, as a program reaches them: by index from 0, or by name without regard to case. They
/// are one of the component's properties, which every change sets anew, so that its view and its <c>PropertyChanged</c> follow.
/// </summary>
/// <typeparam name="T">The class of an item.</typeparam>
public abstract class ItemCollection<T> : ItemCollection, IReadOnlyList<T> where T : ComponentItem
{
    private readonly PropertyDefinition<IReadOnlyList<T>> property;

    // The items of one property of a component.
    private protected ItemCollection(ComponentInstance component, PropertyDefinition<IReadOnlyList<T>> property)
        : base(component)
    {
        this.property = property;
    }

    /// <inheritdoc/>
    public sealed override ItemClass Class => ItemClass.Named(typeof(T).Name);

    // The items as they are now.
    private protected virtual IReadOnlyList<T> All => Component.Get(property);

    // Makes others the items: with one added, with one in the place of the one it replaces, without the one removed, or none.
    private protected virtual void Store(IReadOnlyList<T> items, T? added, T? removed) => Component.Set(property, items);

    // The items, as what gives them again with one changed: a tree's share all but the change with the ones before, and an array is copied.
    private protected IImmutableList<T> Kept => All as IImmutableList<T> ?? ImmutableArray.CreateRange(All);

    /// <inheritdoc/>
    public sealed override int Count => All.Count;

    /// <summary>
    /// The item at an index, from 0.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <returns>The item.</returns>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index.</exception>
    public new T this[int index]
    {
        get
        {
            var item = index >= 0 && index < Count ? All[index] : throw new FormErrorException(NoItem);
            ((ItemIdentity)item.Identity).LastIndex = index;
            return item;
        }
    }

    /// <summary>
    /// The item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index.</exception>
    public new T this[string name] => this[IndexOf(name)];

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
        var (identity, items) = ((ItemIdentity)item.Identity, All);
        return identity.LastIndex < items.Count && ReferenceEquals(items[identity.LastIndex].Identity, identity) ? identity.LastIndex
            : IndexWhere(other => ReferenceEquals(other.Identity, identity));
    }

    /// <summary>
    /// Puts an item in the place of the one at an index: how a program's change to one of an item's members reaches the component.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <param name="item">The item to put there.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">
    /// No item has the index: 381, Invalid property array index. Another item has the new one's name, compared
    /// without regard to case: 5, Invalid procedure call or argument. An item's class refuses other values with errors of its own. Nothing changes.
    /// </exception>
    public void Replace(int index, T item) => Put(index, item);

    private T Put(int index, T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var current = this[index];
        RefuseNameOfAnother(item, current);
        item = Checked(item, current);
        Store(Kept.SetItem(index, item), item, current);
        return item;
    }

    /// <inheritdoc/>
    public override void Remove(int index)
    {
        var removed = this[index];
        Store(Kept.RemoveAt(index), null, removed);
    }

    /// <inheritdoc/>
    public override void Clear() => Store([], null, null);

    internal sealed override int IndexOf(ComponentItem item) => item is T own ? IndexOf(own) : -1;

    internal sealed override ComponentItem Replace(int index, ComponentItem item) => Put(index, (T)item);

    private protected sealed override ComponentItem ItemAt(int index) => this[index];

    private protected sealed override ComponentItem ItemNamed(string name) => this[name];

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => All.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // An item as it takes the place of the current one: its values checked, after its name is.
    private protected virtual T Checked(T item, T current) => item;

    // The error of an index or a name no item has.
    private protected virtual FormError NoItem => FormError.InvalidPropertyArrayIndex;

    // Whether an item can have the name of another.
    private protected virtual bool TakesNameOfAnother => false;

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

    // The arguments of the class's Add, one for each of its parameters.
    private protected FormValue?[] Given(IReadOnlyList<FormValue?> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return MethodArguments.Given(Class.Add!, arguments);
    }

    // Adds an item at an index, or last. An index past the end is the error of an item there is none of, and a name taken is 5.
    private protected T Insert(T item, int? index)
    {
        var items = Kept;
        var at = index ?? items.Count;
        if (at < 0 || at > items.Count)
            throw new FormErrorException(FormError.InvalidPropertyArrayIndex);
        RefuseNameOfAnother(item, null);
        Store(items.Insert(at, item), item, null);
        return item;
    }

    // The item that has a name, among all those that can't have the same one.
    private protected virtual T? Named(string name) => IndexOf(name) is >= 0 and var index ? All[index] : null;

    private void RefuseNameOfAnother(T item, T? current)
    {
        if (!TakesNameOfAnother && Named(item.Name) is { } named && !ReferenceEquals(named, current))
            throw new FormErrorException(FormError.InvalidProcedureCall);
    }
}
