using System.Collections;
using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using RDCore.SDK.Runtime.Libraries;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// The description of the items a component holds, and what a host does with it alone: every class of items is served by the same calls.
[TestClass]
public sealed class ItemClassTests
{
    // A component of each class of items, with two of them: "a" and "b".
    private static readonly Dictionary<string, Func<ComponentInstance>> Components = new()
    {
        ["ListItem"] = () => new ComponentInstance(ComponentClasses.ListBox, "List1") { LetCoercion = TestLetCoercion.Instance }.Set(P.Items, new ListItem[] { new("a") { Name = "a" }, new("b") { Name = "b" } }),
        ["StatusBarItem"] = () => new ComponentInstance(ComponentClasses.StatusBar, "Status1") { LetCoercion = TestLetCoercion.Instance }
            .Set(P.StatusBarItems, new StatusBarItem[] { new() { Name = "a" }, new() { Name = "b" } }),
        ["TreeItem"] = () => new ComponentInstance(ComponentClasses.TreeView, "Tree1") { LetCoercion = TestLetCoercion.Instance }.Set(P.TreeItems, new TreeItem[] { new("a") { Name = "a" }, new("b") { Name = "b" } }),
        ["ListImage"] = () => new ComponentInstance(ComponentClasses.ImageList, "Images1") { LetCoercion = TestLetCoercion.Instance }
            .Set(P.ListImages, new ListImage[] { new(TestPictures.Gif1x1) { Name = "a" }, new(TestPictures.Gif1x1) { Name = "b" } }),
        ["Tab"] = () => new ComponentInstance(ComponentClasses.TabStrip, "Tabs1") { LetCoercion = TestLetCoercion.Instance }.Set(P.Tabs, new Tab[] { new("a", "a"), new("b", "b") }),
    };

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    private static ItemCollection ItemsOf(ComponentInstance component) => ItemClass.ItemsOf(component)!;

    // A value of a member's type that no item of these tests has.
    private static FormValue Another(string typeName, FormValue current) => typeName switch
    {
        "String" => FormValue.FromString("other"),
        "Boolean" => FormValue.FromBoolean(!current.AsBoolean()),
        "Double" => FormValue.FromDouble(12.5),
        "Integer" => FormValue.FromInteger(2),
        "Long" => FormValue.FromLong(0),
        "Variant" => FormValue.FromDouble(7.5),
        "Picture" => FormValue.FromObject(TestPictures.Bitmap2x2),
        _ => FormValue.Nothing,
    };

    [TestMethod]
    public void EveryClassOfItems_IsAComponentsOfTheseTests() =>
        CollectionAssert.AreEquivalent(Components.Keys, ItemClass.All.Select(each => each.Name).ToArray());

    // Each member read from an item, and each the RDForms library lets a program write, assigned and read back from the component.
    [TestMethod]
    [DataRow("ListItem")]
    [DataRow("StatusBarItem")]
    [DataRow("TreeItem")]
    [DataRow("ListImage")]
    [DataRow("Tab")]
    public void AMember_IsReadAsItsType_AndAssignedWhereTheLibrarySaysSo_AndOnThatItemAlone(string className)
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet(RDFormsLibraries.RDForms, out var library));
        var described = library.Classes.Single(declared => declared.Name == className).Members;
        var itemClass = ItemClass.Of(ItemsOf(Components[className]())[0]);
        Assert.AreEqual(className, itemClass.Name);
        CollectionAssert.AreEquivalent(described.Select(member => member.Name).Distinct().ToArray(), itemClass.Members.Select(member => member.Name).ToArray());

        foreach (var member in itemClass.Members.Where(member => member.Value is not null))
        {
            var component = Components[className]();
            var held = ItemsOf(component)["B"];
            var other = ItemsOf(component)[0];
            var typeName = member.Value!.TypeName;
            var before = member.Read(component, held);
            var kind = typeName switch
            {
                "Variant" => FormValueKind.String,
                "Picture" or "TreeItem" or "TreeItems" => FormValueKind.Object,
                _ => Enum.Parse<FormValueKind>(typeName),
            };
            Assert.AreEqual(kind, before.Kind, member.Name);

            var value = Another(typeName, before);
            if (described.Any(declared => declared.Name == member.Name && declared.Kind == MemberKind.PropertyLet))
            {
                var changed = member.Assign(component, held, value);
                Assert.AreEqual(value, member.Read(component, held), member.Name);
                // A tab's Index moves it before the other.
                var place = member.Name == "Index" ? 0 : 1;
                Assert.AreSame(changed, ItemsOf(component)[place], member.Name);
                Assert.AreSame(other, ItemsOf(component)[1 - place], member.Name);
            }
            else
                Assert.AreEqual(383, CodeOf(() => member.Assign(component, held, value)), member.Name);
        }
    }

    [TestMethod]
    [DataRow("ListItem")]
    [DataRow("StatusBarItem")]
    [DataRow("TreeItem")]
    [DataRow("ListImage")]
    [DataRow("Tab")]
    public void AnItemThatWasRemoved_KeepsItsValues_HasNoIndex_AndTakesNone(string className)
    {
        var component = Components[className]();
        var held = ItemsOf(component)[1];
        var itemClass = ItemClass.Of(held);
        Assert.AreEqual(FormValue.FromLong(1), itemClass.Member("index")!.Read(component, held));
        // A list's items are removed by the list, and any other by its items.
        if (component.Class.Has(P.Items))
            component.Set(P.Items, [component.Get(P.Items)[0]]);
        else
            ItemsOf(component).Remove("B");

        Assert.AreEqual(FormValue.FromLong(-1), itemClass.Member("Index")!.Read(component, held));
        Assert.AreEqual(FormValue.FromString("b"), itemClass.Member("Name")!.Read(component, held));
        Assert.AreEqual(381, CodeOf(() => itemClass.Member("Tag")!.Assign(component, held, FormValue.FromString("x"))));
        Assert.IsNull(itemClass.Member("Key"));
    }

    [TestMethod]
    [DataRow("StatusBarItem", "Caption")]
    [DataRow("TreeItem", "Text")]
    [DataRow("ListImage", "Picture")]
    [DataRow("Tab", "Caption")]
    public void AnItem_IsAddedWithWhatItShows_AndRemoved_ByTheCallsOfEveryClass(string className, string shownBy)
    {
        var component = Components[className]();
        var items = ItemsOf(component);
        var parameters = items.Class.Add!.Parameters;
        var shown = Another(parameters[1].TypeName, default);

        var added = items.Add([FormValue.FromString("c"), shown, FormValue.FromDouble(0.4)]);
        items.Remove(1);

        Assert.AreEqual($"Name String, {shownBy} {items.Class.Member(shownBy)!.Value!.TypeName}, Index Long",
            string.Join(", ", parameters.Select(each => $"{each.Name} {each.TypeName}")));
        Assert.IsTrue(parameters.All(each => each.IsOptional));
        Assert.AreEqual(shown, items.Class.Member(shownBy)!.Read(component, added));
        Assert.AreEqual("c b", string.Join(" ", Enumerable.Range(0, items.Count).Select(index => items[index].Name)));
        Assert.AreEqual(13, CodeOf(() => items.Add([null, FormValue.FromObject(new object())])));
        Assert.AreEqual(5, CodeOf(() => items.Add([FormValue.FromString("B"), shown])));
        Assert.AreEqual(450, CodeOf(() => items.Add([null, shown, null, null])));
        // One left out before one given.
        Assert.AreSame(items.Add([null, shown, FormValue.FromLong(1)]), items[1]);
        items.Clear();
        Assert.AreEqual(0, items.Count);
    }

    [TestMethod]
    public void AListsItems_AreNotAddedOrRemovedThere_438()
    {
        var items = ItemsOf(Components["ListItem"]());

        Assert.IsNull(items.Class.Add);
        Assert.AreEqual("438 438 438 438", string.Join(" ", CodeOf(() => items.Add([FormValue.FromString("c")])), CodeOf(() => items.Remove(0)),
            CodeOf(() => items.Remove("a")), CodeOf(items.Clear)));
        Assert.AreEqual(2, items.Count);
    }

    // An item under another is reached, read and changed as one of the TreeView's own, by the same calls.
    [TestMethod]
    public void AnItemUnderAnother_IsOfItsParentsItems_WhichAreTheSameCollectionAfterAChange()
    {
        var tree = Components["TreeItem"]();
        var above = ItemsOf(tree)[0];
        var itemClass = ItemClass.Of(above);
        ItemCollection Under() => (ItemCollection)itemClass.Member("Items")!.Read(tree, above).AsObject()!;
        FormValue Read(string member, ComponentItem item) => itemClass.Member(member)!.Read(tree, item);

        var identity = Under().Identity;
        var first = Under().Add([FormValue.FromString("c")]);
        var second = Under().Add([FormValue.FromString("d")]);
        itemClass.Member("Text")!.Assign(tree, second, FormValue.FromString("changed"));

        Assert.AreSame(identity, Under().Identity);
        Assert.AreNotSame(identity, ItemsOf(tree).Identity);
        Assert.AreSame(tree, ItemsOf(tree).Identity);
        Assert.AreEqual("0 1", $"{Read("Index", first).AsLong()} {Read("Index", second).AsLong()}");
        Assert.AreEqual(@"a\changed", Read("FullPath", second).AsString());
        Assert.AreSame(above.Identity, ((ComponentItem)Read("Parent", second).AsObject()!).Identity);
        Assert.AreEqual(FormValue.Nothing, Read("Parent", above));
        Assert.AreEqual(438, CodeOf(() => Read("EnsureVisible", above)));
        Assert.AreEqual(438, CodeOf(() => itemClass.Member("EnsureVisible")!.Assign(tree, above, FormValue.Empty)));
    }

    [TestMethod]
    public void ANumber_IsRoundedAndChecked_AndAValueOfAnotherTypeRefused_AndNothingChanges()
    {
        var bar = Components["StatusBarItem"]();
        var item = ItemsOf(bar)[0];
        int Refused(string member, FormValue value) => CodeOf(() => ItemClass.Of(item).Member(member)!.Assign(bar, item, value));

        Assert.AreEqual("94 13 6 380 380 94 481 5", string.Join(" ", Refused("Caption", FormValue.Null), Refused("Width", FormValue.FromString("wide")),
            Refused("Alignment", FormValue.FromLong(40000)), Refused("Alignment", FormValue.FromLong(3)), Refused("Width", FormValue.FromLong(-1)),
            Refused("Enabled", FormValue.Null), Refused("Icon", FormValue.FromObject(TestPictures.Hex("89504E47"))), Refused("Name", FormValue.FromString("B"))));
        Assert.AreSame(item, ItemsOf(bar)[0]);
        ItemClass.Of(item).Member("Alignment")!.Assign(bar, item, FormValue.FromDouble(1.6));
        ItemClass.Of(item).Member("Spring")!.Assign(bar, item, FormValue.FromBoolean(true));
        var assigned = bar.Get(P.StatusBarItems)[0];
        Assert.AreEqual((TextAlignment.Center, true, false), (assigned.Alignment, assigned.Spring, assigned.AutoSize));
    }

    [TestMethod]
    [DataRow("StatusBarItem")]
    [DataRow("TreeItem")]
    [DataRow("ListImage")]
    [DataRow("Tab")]
    public void AnAssignment_GivesItsItem_WhereAHandlerAddsOneBeforeIt(string className)
    {
        var component = Components[className]();
        var held = ItemsOf(component)[0];
        var added = false;
        component.PropertyChanged += (_, _) =>
        {
            if (added)
                return;
            added = true;
            FormValue? shown = className == "ListImage" ? FormValue.FromObject(TestPictures.Gif1x1) : null;
            ItemsOf(component).Add([FormValue.FromString("new"), shown, FormValue.FromLong(0)]);
        };

        var assigned = ItemClass.Of(held).Member("Tag")!.Assign(component, held, FormValue.FromString("x"));

        // first, since going through the items gives each its place again.
        Assert.AreEqual(FormValue.FromLong(1), ItemClass.Of(held).Member("Index")!.Read(component, held));
        Assert.AreEqual("new a b", string.Join(" ", Enumerable.Range(0, ItemsOf(component).Count).Select(index => ItemsOf(component)[index].Name)));
        Assert.AreSame(held.Identity, assigned.Identity);
        Assert.AreEqual("x", assigned.Tag);
    }

    // The names of the tabs, the selected index, then the properties that changed.
    [TestMethod]
    [DataRow(0, 2, "b c a", 0, "Tabs SelectedIndex")]
    [DataRow(2, 0, "c a b", 2, "Tabs SelectedIndex")]
    [DataRow(1, 2, "a c b", 2, "Tabs SelectedIndex")]
    [DataRow(0, 0, "a b c", 1, "")]
    public void ATabsIndex_MovesIt_AndTheSelectedTabStaysSelected(int from, int to, string names, int selectedIndex, string changed)
    {
        var strip = new ComponentInstance(ComponentClasses.TabStrip, "Tabs1")
            .Set(P.Tabs, new Tab[] { new("a", "a"), new("b", "b"), new("c", "c") }).Set(P.SelectedIndex, 1);
        var tab = ItemsOf(strip)[from];
        var index = ItemClass.Of(tab).Member("Index")!;
        var raised = new List<string>();
        strip.PropertyChanged += (_, e) => raised.Add(e.Property.Name);

        var moved = index.Assign(strip, tab, FormValue.FromLong(to));

        Assert.AreSame(tab, moved);
        Assert.AreEqual(names, string.Join(" ", strip.Get(P.Tabs).Select(each => each.Name)));
        Assert.AreEqual(selectedIndex, strip.Get(P.SelectedIndex));
        Assert.AreEqual(changed, string.Join(" ", raised));
        foreach (var outside in new[] { -1, 3 })
            Assert.AreEqual(380, CodeOf(() => index.Assign(strip, tab, FormValue.FromLong(outside))));
        index.Assign(strip, tab, FormValue.FromLong(from));
        Assert.AreEqual("a b c 1", $"{string.Join(" ", strip.Get(P.Tabs).Select(each => each.Name))} {strip.Get(P.SelectedIndex)}");
    }

    // What a removal takes out, asked for before it: the item as it is now, then those under it, each before its own.
    [TestMethod]
    public void AnItemWithThoseUnderIt_IsWhatItsRemovalTakesOut()
    {
        static TreeItem Item(string name, params TreeItem[] under) => new(name) { Name = name, Items = [.. under] };
        static string Names(IEnumerable<ComponentItem> items) => string.Join(" ", items.Select(item => item.Name));
        var tree = new ComponentInstance(ComponentClasses.TreeView, "Tree1").Set(P.TreeItems, new[] { Item("a", Item("b", Item("c")), Item("d")), Item("e") });
        var items = ItemsOf(tree);
        var held = items[0];
        var under = ((TreeItem)held).Items[0];
        ItemClass.Of(held).Member("Tag")!.Assign(tree, held, FormValue.FromString("now"));

        var taken = items.WithThoseUnder(held);
        var all = Enumerable.Range(0, items.Count).SelectMany(index => items.WithThoseUnder(items[index])).ToArray();

        Assert.AreEqual("a b c d", Names(taken));
        Assert.AreEqual("now", taken[0].Tag);
        Assert.AreEqual("a b c d e", Names(all));
        Assert.IsEmpty(items.WithThoseUnder(under));
        Assert.AreEqual("b c", Names(TreeItems.Of(tree, (TreeItem)held).WithThoseUnder(under)));
        items.Remove(0);
        Assert.AreEqual("a b c d", Names(taken));
        Assert.IsEmpty(items.WithThoseUnder(held));
        Assert.IsTrue(taken.All(item => ItemClass.Of(item).Member("Index")!.Read(tree, item) == FormValue.FromLong(-1)));
    }

    [TestMethod]
    [DataRow("ListItem")]
    [DataRow("StatusBarItem")]
    [DataRow("ListImage")]
    [DataRow("Tab")]
    public void AnItemOfAFlatList_IsAlone_AndOneOfAnotherCollectionIsNone(string className)
    {
        var items = ItemsOf(Components[className]());

        Assert.AreSame(items[1], items.WithThoseUnder(items[1]).Single());
        Assert.IsEmpty(items.WithThoseUnder(ItemsOf(Components[className]())[1]));
        Assert.IsEmpty(items.WithThoseUnder(ItemsOf(Components["TreeItem"]())[1]));
    }

    // The tabs a TabStrip has by default, and those a copy of it has, are its own.
    [TestMethod]
    public void TwoTabStrips_HaveNoTabOfTheSameIdentity()
    {
        var first = Tabs.Of(new ComponentInstance(ComponentClasses.TabStrip, "Tabs1"));
        var second = Tabs.Of(new ComponentInstance(ComponentClasses.TabStrip, "Tabs2"));
        var held = first[0];
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var strip = Components["Tab"]();
        strip.SetContainer(root);
        var copy = new FormDefinition(root).Copy().Find("Tabs1")!;

        Assert.AreNotSame(held.Identity, second[0].Identity);
        Assert.AreSame(held.Identity, first[0].Identity);
        Assert.IsFalse(first.Component.IsSet(P.Tabs), "reading the default tabs sets them, and the form's file would have them");
        first.Add();
        Assert.AreSame(held.Identity, first[0].Identity);
        Assert.AreEqual(strip.Get(P.Tabs)[0], copy.Get(P.Tabs)[0]);
        Assert.AreNotSame(strip.Get(P.Tabs)[0].Identity, copy.Get(P.Tabs)[0].Identity);
    }

    // A For Each that reads a member of each item looks at a few items for each, not at all those before it.
    [TestMethod]
    public void EachItemOfAList_IsFoundWhereItWasReached()
    {
        var items = new CountedItems(100);
        var list = new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Items, items);
        items.Reads = 0;

        for (var index = 0; index < 100; index++)
        {
            var item = ItemsOf(list)[index];
            Assert.AreEqual(FormValue.FromLong(index), ItemClass.Of(item).Member("Index")!.Read(list, item));
        }

        Assert.IsLessThan(1_000, items.Reads);
    }

    private sealed class CountedItems(int count) : IReadOnlyList<ListItem>
    {
        private readonly ListItem[] items = [.. Enumerable.Range(0, count).Select(index => new ListItem($"{index}"))];

        public int Reads { get; set; }

        public int Count => items.Length;

        public ListItem this[int index]
        {
            get
            {
                Reads++;
                return items[index];
            }
        }

        public IEnumerator<ListItem> GetEnumerator() => items.AsEnumerable().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [TestMethod]
    public void AComponentWithNoItems_IsAnArgumentError()
    {
        var item = new ListItem("a");
        Assert.ThrowsExactly<ArgumentException>(() => ItemClass.Of(item).Member("Tag")!.Read(new ComponentInstance(ComponentClasses.Label, "Label1"), item));
    }
}
