using System.Collections.Immutable;

namespace RDCore.Forms.Model;

/// <summary>
/// The items of a TreeView that are under no other, or those under one of its items, in their order, as a program reaches them: the
/// <c>Items</c> of the TreeView, or of the item.
/// </summary>
/// <remarks>
/// <para>
/// A name is unique in the whole tree. The name of an item under another one finds it by <see cref="FindItem"/>, and not in these.
/// </para>
/// <para>
/// <c>Replace</c> keeps the items under the one it replaces. A <see cref="TextItem.Value"/> that is an object, <c>Nothing</c> included, or an
/// array is error 13, Type mismatch. The items under an item that was removed are none, and adding one is error 381, Invalid property array
/// index.
/// </para>
/// </remarks>
public sealed class TreeItems : ItemCollection<TreeItem>
{
    private readonly TreeItem? parent;

    private TreeItems(ComponentInstance component, TreeItem? parent)
        : base(component, Properties.TreeItems, FormError.InvalidPropertyArrayIndex) => this.parent = parent;

    /// <summary>
    /// The items of a TreeView, or those under one of its items.
    /// </summary>
    /// <param name="component">The TreeView.</param>
    /// <param name="parent">The item they are under, as it is or as it was before it was changed, or <see langword="null"/> for the TreeView's own.</param>
    /// <returns>Its items, which are always the component's current ones.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> is not a TreeView.</exception>
    public static TreeItems Of(ComponentInstance component, TreeItem? parent = null)
    {
        ArgumentNullException.ThrowIfNull(component);
        return component.Class.Has(Properties.TreeItems) ? new(component, parent) : throw new ArgumentException($"{component.Name} is not a TreeView.", nameof(component));
    }

    /// <inheritdoc/>
    public override int IndexOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Named(name) is { } named ? IndexOf(named) : -1;
    }

    /// <inheritdoc/>
    public override int IndexOf(TreeItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Index.Find(item.Identity) is { } node && ReferenceEquals(node.Parent?.Item.Identity, parent?.Identity) ? Index.IndexOf(node) : -1;
    }

    /// <summary>
    /// Adds an item with none under it.
    /// </summary>
    /// <param name="name">The item's name, or <see langword="null"/> for none.</param>
    /// <param name="text">The text it shows, or <see langword="null"/> for its name.</param>
    /// <param name="index">The index it takes, or <see langword="null"/> to add it last.</param>
    /// <returns>The item added.</returns>
    /// <exception cref="FormErrorException">
    /// The index is outside the items: 381, Invalid property array index. An item of the tree has the name: 5, Invalid procedure call or argument.
    /// </exception>
    public TreeItem Add(string? name = null, string? text = null, int? index = null) =>
        Insert(new TreeItem(text ?? name ?? "") { Name = name ?? "" }, index);

    /// <summary>
    /// Removes the item at an index, with all those under it.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index.</exception>
    public void Remove(int index) => RemoveAt(index);

    /// <summary>
    /// Removes the item of a name, compared without regard to case, with all those under it.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">None of these items has the name: 381, Invalid property array index.</exception>
    public void Remove(string name) => RemoveAt(IndexOf(name));

    /// <summary>
    /// Removes every item, with all those under them.
    /// </summary>
    public void Clear()
    {
        foreach (var item in All)
            Index.Remove(item);
        Store(ImmutableList<TreeItem>.Empty, null, null);
    }

    /// <summary>
    /// The item of a name, compared without regard to case, wherever it is in the tree: the TreeView's <c>FindItem</c>.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index.</exception>
    public TreeItem FindItem(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Named(name) ?? throw new FormErrorException(FormError.InvalidPropertyArrayIndex);
    }

    /// <summary>
    /// The item one of the tree's is under: its <c>Parent</c>.
    /// </summary>
    /// <param name="item">The item, as it is or as it was before it was changed.</param>
    /// <returns>The item it is under, or <see langword="null"/> for one under no other, or that the tree does not have.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public TreeItem? ParentOf(TreeItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Index.Find(item.Identity)?.Parent?.Item;
    }

    /// <summary>
    /// The texts of the items above one, from the top, then its own, with the TreeView's <c>PathSeparator</c> between them: its <c>FullPath</c>.
    /// </summary>
    /// <param name="item">The item, as it is or as it was before it was changed.</param>
    /// <returns>Its path, or its text where the tree does not have it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public string FullPathOf(TreeItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var texts = new Stack<string>();
        for (var node = Index.Find(item.Identity); node is not null; node = node.Parent)
            texts.Push(node.Item.Text);
        return texts.Count == 0 ? item.Text : string.Join(Component.Get(Properties.PathSeparator), texts);
    }

    private TreeItemIndex Index => TreeItemIndex.Of(Component);

    private protected override IReadOnlyList<TreeItem> All => parent is null ? Index.Top : Index.Find(parent.Identity)?.Item.Items ?? [];

    private protected override TreeItem? Named(string name) => Index.Named(name)?.Item;

    private protected override void Store(IReadOnlyList<TreeItem> items, TreeItem? added, TreeItem? removed)
    {
        var above = parent is null ? null : Index.Find(parent.Identity) ?? throw new FormErrorException(FormError.InvalidPropertyArrayIndex);
        Index.Change(Component, above, items.ToImmutableList(), added, removed);
    }

    private protected override TreeItem Checked(TreeItem item, TreeItem current)
    {
        item.RequireValue();
        return item with { Identity = current.Identity, Items = current.Items };
    }
}
