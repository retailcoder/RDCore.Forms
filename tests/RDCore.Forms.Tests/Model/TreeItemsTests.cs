using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// A TreeView's items as a program reaches them, without a view: TreeItem, TreeItems and the TreeView's Items property.
[TestClass]
public sealed class TreeItemsTests
{
    private static ComponentInstance Tree(params TreeItem[] items) => new ComponentInstance(ComponentClasses.TreeView, "Tree1").Set(P.TreeItems, items);

    private static TreeItem Item(string name, params TreeItem[] items) => new(name) { Name = name, Items = [.. items] };

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    // The names of a tree's items, each followed by those under it in brackets.
    private static string Names(ComponentInstance tree) => Names(TreeItems.Of(tree));

    private static string Names(IEnumerable<TreeItem> items) =>
        string.Join(" ", items.Select(item => item.Items.Count == 0 ? item.Name : $"{item.Name}({Names(item.Items)})"));

    // How many items a change made again: the ones of a tree that are none of those it had.
    private static int MadeAgain(IReadOnlyList<TreeItem> before, IReadOnlyList<TreeItem> after)
    {
        var had = TreeItem.Everything(before).Select(each => (object)each.Item).ToHashSet(ReferenceEqualityComparer.Instance);
        return TreeItem.Everything(after).Count(each => !had.Contains(each.Item));
    }

    // Each item under the one before it, deeper than calls can go.
    private static TreeItem Chain(string last)
    {
        var item = new TreeItem(last);
        for (var depth = 0; depth < 50_000; depth++)
            item = new TreeItem("") { Items = [item] };
        return item;
    }

    [TestMethod]
    public void Of_IsATreeViews_AndNoOtherComponents()
    {
        var tree = Tree();

        Assert.AreSame(tree, TreeItems.Of(tree).Component);
        Assert.ThrowsExactly<ArgumentException>(() => TreeItems.Of(new ComponentInstance(ComponentClasses.ListBox, "List1")));
    }

    [TestMethod]
    public void Add_PutsAnItemLastOrAtItsIndex_AtTheTopOrUnderAnother_ShowingItsNameWhereNoTextIsGiven()
    {
        var tree = Tree();
        var top = TreeItems.Of(tree);

        var oak = top.Add("oak", "Oak");
        top.Add("elm", index: 0);
        var red = TreeItems.Of(tree, oak).Add("red");
        TreeItems.Of(tree, oak).Add("white", "White oak", 0);
        TreeItems.Of(tree, red).Add();

        Assert.AreEqual("elm oak(white red())", Names(tree));
        Assert.AreEqual("red", red.Text);
        Assert.AreEqual("White oak", TreeItems.Of(tree, oak)["WHITE"].Text);
        Assert.AreEqual(1, TreeItems.Of(tree, oak).IndexOf(red));
        Assert.AreEqual(-1, top.IndexOf(red), "it is under another item");
    }

    [TestMethod]
    public void FindItem_LooksInTheWholeTree_AndItemsAmongTheirOwn()
    {
        var tree = Tree(Item("a", Item("b", Item("c"))));

        Assert.AreEqual("c", TreeItems.Of(tree).FindItem("C").Name);
        Assert.AreEqual(381, CodeOf(() => _ = TreeItems.Of(tree)["c"]));
        Assert.AreEqual(381, CodeOf(() => TreeItems.Of(tree).Remove("c")));
        Assert.AreEqual(381, CodeOf(() => TreeItems.Of(tree).FindItem("d")));
        Assert.AreEqual(381, CodeOf(() => TreeItems.Of(tree).FindItem("")));
        Assert.AreEqual("a(b(c))", Names(tree));
    }

    [TestMethod]
    public void ANameAnItemOfTheTreeHas_Is5_WhereverThatIs_AndAnItemKeepsItsOwn()
    {
        var tree = Tree(Item("a", Item("b")), Item("c"));
        var (top, under) = (TreeItems.Of(tree), TreeItems.Of(tree, TreeItems.Of(tree)[0]));

        Assert.AreEqual(5, CodeOf(() => top.Add("B")));
        Assert.AreEqual(5, CodeOf(() => under.Add("C")));
        Assert.AreEqual(5, CodeOf(() => under.Replace(0, under[0] with { Name = "A" })));
        Assert.AreEqual("a(b) c", Names(tree));
        under.Replace(0, under[0] with { Name = "B" });
        Assert.AreEqual("a(B) c", Names(tree));
    }

    [TestMethod]
    public void AnItemsOldName_IsFree_OnceItIsRenamed_OrRemovedWithTheItemItIsUnder()
    {
        var tree = Tree(Item("a", Item("b", Item("c"))), Item("d"));
        var top = TreeItems.Of(tree);

        top.Replace(1, top[1] with { Name = "e" });
        Assert.AreEqual(381, CodeOf(() => top.FindItem("d")));
        Assert.AreEqual(5, CodeOf(() => top.Add("e")));
        top.Add("d");
        top.Remove("a");
        top.Add("c");

        Assert.AreEqual("e d c", Names(tree));
        Assert.AreSame(top[2], top.FindItem("c"));
    }

    [TestMethod]
    public void Replace_KeepsTheItemsUnderAnItem_AndItIsStillTheSameItem()
    {
        var tree = Tree(Item("a", Item("b")));
        var top = TreeItems.Of(tree);
        var held = top[0];

        top.Replace(0, new TreeItem("Ash") { Name = "ash", Tag = "t", Expanded = true, Value = FormValue.FromLong(7) });

        Assert.AreEqual("ash(b)", Names(tree));
        Assert.AreEqual(0, top.IndexOf(held));
        Assert.AreEqual(("Ash", "t", true, FormValue.FromLong(7)), (top[0].Text, top[0].Tag, top[0].Expanded, top[0].Value));
        Assert.AreEqual(13, CodeOf(() => top.Replace(0, top[0] with { Value = FormValue.Nothing })));
    }

    [TestMethod]
    public void AHeldItem_IsFollowed_AsTheItemItIsUnderChangesAndMoves()
    {
        var tree = Tree(Item("a", Item("b", Item("c"))));
        var (top, a, b) = (TreeItems.Of(tree), TreeItems.Of(tree)[0], TreeItems.Of(tree)[0].Items[0]);

        top.Replace(0, a with { Text = "Ash" });
        top.Add("first", index: 0);

        Assert.AreEqual("Ash", top.ParentOf(b)!.Text);
        Assert.IsNull(top.ParentOf(a));
        Assert.AreEqual(0, TreeItems.Of(tree, a).IndexOf(b));
        Assert.AreEqual(@"Ash\b", top.FullPathOf(b));
        tree.Set(P.PathSeparator, " > ");
        Assert.AreEqual("Ash > b > c", top.FullPathOf(top.FindItem("c")));
        TreeItems.Of(tree, b).Add("d");
        Assert.AreEqual("first a(b(c d))", Names(tree));
    }

    // Its Items has none, and refuses one, as a removed item of a list refuses a change.
    [TestMethod]
    [DataRow(false, DisplayName = "removed")]
    [DataRow(true, DisplayName = "cleared")]
    public void AHeldItem_IsNoneOfTheTrees_OnceTheItemItIsUnderIsRemoved(bool cleared)
    {
        var tree = Tree(Item("a", Item("b", Item("c"))));
        var top = TreeItems.Of(tree);
        var (a, b) = (top[0], top[0].Items[0]);

        if (cleared)
            top.Clear();
        else
            top.Remove(0);

        Assert.AreEqual("", Names(tree));
        Assert.AreEqual(-1, TreeItems.Of(tree, a).IndexOf(b));
        Assert.AreEqual(0, TreeItems.Of(tree, b).Count);
        Assert.IsNull(top.ParentOf(b));
        Assert.AreEqual("b", top.FullPathOf(b));
        Assert.AreEqual(381, CodeOf(() => TreeItems.Of(tree, b).Add("d")));
        Assert.AreEqual(381, CodeOf(() => TreeItems.Of(tree, b).Clear()));
        top.Add("c");
        Assert.AreEqual("c", Names(tree));
    }

    [TestMethod]
    public void Clear_OfAnItemsOwn_LeavesTheOthers()
    {
        var tree = Tree(Item("a", Item("b", Item("c"))), Item("d"));

        TreeItems.Of(tree, TreeItems.Of(tree)[0]).Clear();
        TreeItems.Of(tree).Add("c");

        Assert.AreEqual("a d c", Names(tree));
    }

    // A designer, a form's file or a .NET host sets the property itself.
    [TestMethod]
    public void ItemsSetByTheProperty_AreTheOnesFound_AndNoneOfThoseBefore()
    {
        var tree = Tree(Item("a", Item("b")));
        var top = TreeItems.Of(tree);
        var held = top.FindItem("b");

        tree.Set(P.TreeItems, new[] { Item("c", Item("d")) });
        Assert.AreEqual("d", top.FindItem("d").Name);
        Assert.AreEqual(381, CodeOf(() => top.FindItem("b")));
        Assert.IsNull(top.ParentOf(held));

        tree.Reset(P.TreeItems);
        Assert.AreEqual(381, CodeOf(() => top.FindItem("d")));
    }

    [TestMethod]
    public void AHandlerOfTheChange_FindsTheItemAdded()
    {
        var tree = Tree(Item("a"));
        var found = "";
        tree.PropertyChanged += (_, _) => found += TreeItems.Of(tree).FindItem("b").Name;

        TreeItems.Of(tree, TreeItems.Of(tree)[0]).Add("b");

        Assert.AreEqual("b", found);
    }

    // What an Add costs does not grow with the items there are: it makes again the items above the one added and no other, keeps the index, and
    // copies no list. Copying the list for each of 10,000 items under one would allocate 400 MB.
    [TestMethod]
    [DataRow(1, DisplayName = "10,000 under one item")]
    [DataRow(100, DisplayName = "10,000 under 100 items")]
    public void TenThousandAdds_MakeAgainOnlyTheItemAbove_AndCopyNoList(int parents)
    {
        const int added = 10_000;
        var tree = Tree([.. Enumerable.Range(0, parents).Select(i => Item($"p{i}"))]);
        var under = TreeItems.Of(tree).ToArray();
        var names = Enumerable.Range(0, added).Select(i => $"n{i}").ToArray();
        var index = TreeItemIndex.Of(tree);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < added; i++)
            TreeItems.Of(tree, under[i % parents]).Add(names[i]);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var items = tree.Get(P.TreeItems);
        TreeItems.Of(tree, under[0]).Add("last");

        Assert.AreEqual(added + parents, TreeItem.Everything(items).Count());
        Assert.AreEqual(2, MadeAgain(items, tree.Get(P.TreeItems)), "the item added, and the one it is under");
        Assert.AreSame(index, TreeItemIndex.Of(tree));
        Assert.IsLessThan(40_000_000L, allocated);
    }

    [TestMethod]
    public void AChainOfItemsOfAnyDepth_IsCopied_Compared_AndSearched()
    {
        var tree = Tree(Chain("last"));
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        tree.SetContainer(root);

        var copy = new FormDefinition(root).Copy().Find("Tree1")!.Get(P.TreeItems)[0];

        Assert.IsTrue(tree.Get(P.TreeItems)[0].Equals(copy));
        Assert.IsFalse(copy.Equals(Chain("another")));
        Assert.IsTrue(P.TreeItems.Accepts(new[] { copy }));
        Assert.IsNull(TreeItems.Of(tree).ParentOf(tree.Get(P.TreeItems)[0]));
    }

    [TestMethod]
    public void TwoItems_AreEqual_WhereTheirValuesAre_AndTheItemsUnderThem()
    {
        TreeItem first = Item("a", Item("b"), Item("c")), second = Item("a", Item("b"), Item("c"));

        Assert.AreEqual(first, second);
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        foreach (var other in new[] { first with { Text = "x" }, first with { Name = "x" }, first with { Tag = "x" }, first with { Expanded = true },
            first with { Value = FormValue.FromLong(1) }, first with { Items = [] }, Item("a", Item("b"), Item("x")), Item("a", Item("b", Item("c"))) })
            Assert.AreNotEqual(first, other);
    }

    [TestMethod]
    public void ACopiedTreesItems_AreItsOwn_InTheSameOrder()
    {
        var tree = Tree(Item("a", Item("b", Item("c"), Item("d")), Item("e")), Item("f"));
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        tree.SetContainer(root);

        var copy = new FormDefinition(root).Copy().Find("Tree1")!;

        Assert.AreEqual("a(b(c d) e) f", Names(copy));
        foreach (var (item, _, _, _) in TreeItem.Everything(tree.Get(P.TreeItems)))
            Assert.IsNull(TreeItemIndex.Of(copy).Find(item.Identity), item.Name);
    }

    [TestMethod]
    public void TheProperty_TakesNoTwoItemsOfOneNameInTheTree_AndNoMissingItem()
    {
        Assert.IsFalse(P.TreeItems.Accepts(new[] { Item("a", Item("b")), Item("B") }));
        Assert.IsFalse(P.TreeItems.Accepts(new[] { new TreeItem("a") { Items = [null!] } }));
        Assert.IsTrue(P.TreeItems.Accepts(new[] { Item("a", Item(""), Item("")), Item("") }));
    }
}
