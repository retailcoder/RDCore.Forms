using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace RDCore.Forms.Model;

// Where each item of a TreeView is, by its identity and by its name, so that adding, finding or changing one searches no other and copies
// only the items above it. It is made again when the TreeView's items are set in another way than through it.
internal sealed class TreeItemIndex
{
    private static readonly ConditionalWeakTable<ComponentInstance, TreeItemIndex> indexes = [];
    private readonly Dictionary<object, Node> nodes = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, Node> names = new(StringComparer.OrdinalIgnoreCase);

    private TreeItemIndex(ImmutableList<TreeItem> top)
    {
        Top = top;
        Add(top, null);
    }

    // The items under no other.
    public ImmutableList<TreeItem> Top { get; private set; }

    public static TreeItemIndex Of(ComponentInstance component)
    {
        var top = component.Get(Properties.TreeItems).ToImmutableList();
        if (!indexes.TryGetValue(component, out var index) || !ReferenceEquals(index.Top, top))
            indexes.AddOrUpdate(component, index = new TreeItemIndex(top));
        return index;
    }

    // The item of an identity, or null once it is removed.
    public Node? Find(object identity) => nodes.GetValueOrDefault(identity);

    public Node? Named(string name) => names.GetValueOrDefault(name);

    // An item's index among those beside it. Where it was last is looked at first.
    public int IndexOf(Node node)
    {
        var beside = Under(node.Parent);
        if (node.LastIndex >= beside.Count || !ReferenceEquals(beside[node.LastIndex], node.Item))
            node.LastIndex = beside.FindIndex(item => ReferenceEquals(item, node.Item));
        return node.LastIndex;
    }

    // Puts items under an item, or at the top, in place of those there: one of them added, or in the place of one it replaces, or one removed.
    // The items above are made again, and share all the others. The index is right before the component's PropertyChanged is raised.
    public void Change(ComponentInstance component, Node? parent, ImmutableList<TreeItem> items, TreeItem? added, TreeItem? removed)
    {
        if (added is not null && removed is not null)
        {
            var changed = nodes[removed.Identity];
            changed.Item = added;
            names.Remove(removed.Name);
            Name(changed);
        }
        else if (added is not null)
        {
            Add([added], parent);
            nodes[added.Identity].LastIndex = items.Count - 1;
        }
        else if (removed is not null)
            Remove(removed);

        for (; parent is not null; parent = parent.Parent)
        {
            var (index, beside) = (IndexOf(parent), Under(parent.Parent));
            parent.Item = parent.Item with { Items = items };
            items = beside.SetItem(index, parent.Item);
        }

        Top = items;
        component.Set(Properties.TreeItems, items);
    }

    // Forgets an item and all those under it.
    public void Remove(TreeItem removed)
    {
        foreach (var (item, _, _, _) in TreeItem.Everything([removed]))
        {
            nodes.Remove(item.Identity);
            names.Remove(item.Name);
        }
    }

    private void Add(IReadOnlyList<TreeItem> items, Node? parent)
    {
        foreach (var (item, above, index, _) in TreeItem.Everything(items))
            Name(nodes[item.Identity] = new Node(item, above is null ? parent : nodes[above.Identity]) { LastIndex = index });
    }

    private void Name(Node node)
    {
        if (node.Item.Name.Length > 0)
            names[node.Item.Name] = node;
    }

    private ImmutableList<TreeItem> Under(Node? parent) => parent is null ? Top : parent.Item.Items;

    // An item as it is now, and the one it is under.
    internal sealed class Node(TreeItem item, Node? parent)
    {
        public TreeItem Item { get; set; } = item;

        public Node? Parent { get; } = parent;

        public int LastIndex { get; set; }
    }
}
