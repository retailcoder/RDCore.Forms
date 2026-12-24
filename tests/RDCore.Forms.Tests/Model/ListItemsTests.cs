using RDCore.Forms.Model;
using static RDCore.Forms.Tests.Model.TestPictures;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// A list's items as a program reaches them, without a view: ListItem, ListItems and the Items property.
[TestClass]
public sealed class ListItemsTests
{
    private static ComponentInstance List(params ListItem[] items) => new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Items, items);

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    [TestMethod]
    public void Of_IsAListBoxsOrAComboBoxs_AndNoOtherComponents()
    {
        var combo = new ComponentInstance(ComponentClasses.ComboBox, "Combo1").SetItems(["a", "b"]);

        Assert.AreSame(combo, ListItems.Of(combo).Component);
        CollectionAssert.AreEqual(new[] { "a", "b" }, ListItems.Of(combo).Select(item => item.Text).ToArray());
        Assert.ThrowsExactly<ArgumentException>(() => ListItems.Of(new ComponentInstance(ComponentClasses.FileListBox, "File1")));
    }

    [TestMethod]
    public void AnIndexOutsideTheItems_Is381_ReadOrReplaced()
    {
        var items = ListItems.Of(List(new("a"), new("b")));

        Assert.AreEqual("b", items[1].Text);
        foreach (var index in new[] { -1, 2 })
        {
            Assert.AreEqual(381, CodeOf(() => _ = items[index]), $"{index}");
            Assert.AreEqual(381, CodeOf(() => items.Replace(index, new ListItem("c"))), $"{index}");
        }
    }

    [TestMethod]
    public void AName_FindsItsItem_WithoutRegardToCase_AndANameNoItemHasIs381()
    {
        var items = ListItems.Of(List(new("a"), new("b") { Name = "Oak" }));

        Assert.AreEqual("b", items["OAK"].Text);
        Assert.AreEqual(381, CodeOf(() => _ = items["pine"]));
        Assert.AreEqual(381, CodeOf(() => _ = items[""]), "an item with no name is not found by an empty one");
    }

    [TestMethod]
    public void ANameAnotherItemHas_Is5_AndNoNameIsAnyNumberOfItems()
    {
        var items = ListItems.Of(List(new("a") { Name = "oak" }, new("b") { Name = "pine" }));

        Assert.AreEqual(5, CodeOf(() => items.Replace(1, items[1] with { Name = "OAK" })));
        Assert.AreEqual("pine", items[1].Name);
        items.Replace(0, items[0] with { Name = "OAK" });
        Assert.AreEqual("OAK", items[0].Name, "its own name in another case");
        items.Replace(0, items[0] with { Name = "" });
        items.Replace(1, items[1] with { Name = "" });
        Assert.AreEqual(("", ""), (items[0].Name, items[1].Name));
    }

    [TestMethod]
    public void TheProperty_TakesNoTwoItemsOfOneName_AndNoMissingItem()
    {
        Assert.IsFalse(P.Items.Accepts(new ListItem[] { new("a") { Name = "oak" }, new("b") { Name = "OAK" } }));
        Assert.IsFalse(P.Items.Accepts(new ListItem[] { null! }));
        Assert.IsTrue(P.Items.Accepts(new ListItem[] { new("a"), new("a"), new("b") { Name = "oak" } }));
    }

    [TestMethod]
    public void AnItem_IsTheSameItem_AfterItIsReplacedWithAnotherTag_AndAsOthersComeAndGo()
    {
        var list = List(new("a"), new("b"));
        var items = ListItems.Of(list);
        var held = items[1];

        items.Replace(1, held with { Tag = "t", Name = "n" });
        Assert.AreSame(held.Identity, items[1].Identity);
        Assert.AreEqual(1, items.IndexOf(held));

        list.Set(P.Items, [new("zero"), .. items]);
        Assert.AreEqual(2, items.IndexOf(held));

        list.Set(P.Items, [.. items.Where(item => item.Text == "zero")]);
        Assert.AreEqual(-1, items.IndexOf(held));
    }

    [TestMethod]
    public void TwoItemsOfOneText_AreEqual_AndNotTheSameItem()
    {
        ListItem first = new("a") { Icon = [1, 2] }, second = new("a") { Icon = [1, 2] };

        Assert.AreEqual(first, second);
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        Assert.AreEqual(1, ListItems.Of(List(first, second)).IndexOf(second));
        foreach (var other in new[] { first with { Text = "b" }, first with { Name = "n" }, first with { Tag = "t" },
            first with { Value = FormValue.FromLong(1) }, first with { Icon = [1, 3] }, first with { Icon = null } })
            Assert.AreNotEqual(first, other);
    }

    [TestMethod]
    public void AnItemsValue_IsItsText_UntilItIsGivenOne_WhichItsTextDoesNotChange()
    {
        var items = ListItems.Of(List(new ListItem("Oak")));

        Assert.AreEqual(FormValue.FromString("Oak"), items[0].Value);
        Assert.AreEqual(FormValue.FromString("Pine"), (items[0] with { Text = "Pine" }).Value);
        foreach (var value in new[] { FormValue.FromLong(12), FormValue.FromDate(new DateTime(2026, 12, 23)), FormValue.FromString("oak"),
            FormValue.FromDecimal(1.50m), FormValue.Null, FormValue.Empty })
        {
            items.Replace(0, items[0] with { Value = value });
            Assert.AreEqual(value, items[0].Value);
            Assert.AreEqual(value.Kind, items[0].Value.Kind);
            Assert.AreEqual(value, (items[0] with { Text = "Pine" }).Value);
            Assert.AreEqual("Oak", items[0].Text);
        }
    }

    [TestMethod]
    public void AnItemsValue_IsNoObjectAndNoArray()
    {
        var items = ListItems.Of(List(new ListItem("Oak") { Value = FormValue.FromLong(12) }));

        foreach (var value in new[] { FormValue.FromObject(new object()), FormValue.FromObject(null),
            FormValue.FromArray(new FormArray(FormValueKind.Empty, 0, [FormValue.FromLong(1)])) })
        {
            Assert.AreEqual(13, CodeOf(() => items.Replace(0, items[0] with { Value = value })), $"{value.Kind}");
            Assert.AreEqual(FormValue.FromLong(12), items[0].Value);
        }
    }

    [TestMethod]
    public void AnIconThatIsRefused_Is481_AndNoBytesAreNoIcon()
    {
        var items = ListItems.Of(List(new ListItem("a") { Icon = Gif1x1 }));

        Assert.AreEqual(481, CodeOf(() => items.Replace(0, items[0] with { Icon = Hex("89504E47") })));
        Assert.AreSame(Gif1x1, items[0].Icon);
        items.Replace(0, items[0] with { Icon = [] });
        Assert.IsNull(items[0].Icon);
    }

    // A form's file can hold an icon that is refused: it stays, and does not keep a program from the item's other values.
    [TestMethod]
    public void AnItemWhoseOwnIconIsRefused_TakesAnotherTag()
    {
        var refused = Hex("89504E47");
        var items = ListItems.Of(List(new ListItem("a") { Icon = refused }));

        items.Replace(0, items[0] with { Tag = "t" });

        Assert.AreEqual("t", items[0].Tag);
        Assert.AreSame(refused, items[0].Icon);
    }

    // The items of a form's copy, and of an element that a control array loads, are equal to the ones copied, and are not the same items.
    [TestMethod]
    public void ACopiedListsItems_AreItsOwn()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var list = new ComponentInstance(ComponentClasses.ListBox, "List1", 0).Set(P.Items, [new("a") { Name = "n", Tag = "t", Value = FormValue.FromLong(7), Icon = Gif1x1 }]);
        list.SetContainer(root);
        var form = new FormDefinition(root);

        form.ArrayOf("List1")!.Load(1);

        foreach (var copy in new[] { form.Find("List1", 1)!, form.Copy().Find("List1", 0)! })
        {
            CollectionAssert.AreEqual(list.Get(P.Items).ToArray(), copy.Get(P.Items).ToArray());
            Assert.AreEqual(-1, ListItems.Of(copy).IndexOf(list.Get(P.Items)[0]));
        }
    }
}
