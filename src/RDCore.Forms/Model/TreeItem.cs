using System.Collections.Immutable;

namespace RDCore.Forms.Model;

/// <summary>
/// One item of a TreeView, with the items under it, which a program reaches through <see cref="TreeItems"/>. Two are equal where every value
/// of theirs is the same, and so are the items under them.
/// </summary>
/// <param name="Text">What the tree shows.</param>
public sealed record TreeItem(string Text) : TextItem(Text)
{
    /// <summary>
    /// Whether the items under it are shown.
    /// </summary>
    public bool Expanded { get; init; }

    /// <summary>
    /// The items under it, in their order.
    /// </summary>
    public ImmutableList<TreeItem> Items { get; init; } = [];

    /// <inheritdoc/>
    public bool Equals(TreeItem? other) =>
        other is not null && HasTheValuesOf(other)
        && (ReferenceEquals(Items, other.Items) || Everything(Items).Zip(Everything(other.Items)).All(pair => pair.First.Item.HasTheValuesOf(pair.Second.Item)));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Expanded, Items.Count);

    // Whether an item has another's values, and as many items under it. Where every item of two trees does, in order, the trees are the same.
    private bool HasTheValuesOf(TreeItem other) => base.Equals(other) && Expanded == other.Expanded && Items.Count == other.Items.Count;

    // The items of a list and all those under them, or those the tree shows alone, each before the ones under it: with the item it is under, or
    // null, its index there, and how many items it is under.
    internal static IEnumerable<(TreeItem Item, TreeItem? Parent, int Index, int Depth)> Everything(IReadOnlyList<TreeItem> items, bool shownOnly = false)
    {
        // Its own stack: a program can nest items deeper than calls can.
        var pending = new Stack<(TreeItem Item, TreeItem? Parent, int Index, int Depth)>();
        void Push(IReadOnlyList<TreeItem> under, TreeItem? parent, int depth)
        {
            for (var index = under.Count - 1; index >= 0; index--)
                pending.Push((under[index], parent, index, depth));
        }

        Push(items, null, 0);
        while (pending.TryPop(out var next))
        {
            yield return next;
            if (next.Item is { } item && (item.Expanded || !shownOnly))
                Push(item.Items, item, next.Depth + 1);
        }
    }

    // The items as a copy of their component has them: new ones, with the same values.
    internal static ImmutableList<TreeItem> Copied(IReadOnlyList<TreeItem> items)
    {
        // From the last item to the first, so that an item's own are copied before it, its first one last.
        var copies = new Stack<TreeItem>();
        ImmutableList<TreeItem> Take(int count) => [.. Enumerable.Range(0, count).Select(_ => copies.Pop())];
        foreach (var (item, _, _, _) in Everything(items).Reverse())
            copies.Push(item with { Identity = new ItemIdentity(), Items = Take(item.Items.Count) });
        return Take(items.Count);
    }
}
