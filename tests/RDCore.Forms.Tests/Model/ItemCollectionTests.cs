using RDCore.Forms.Model;

namespace RDCore.Forms.Tests.Model;

// What the collections of a component's items share, where a list's and a StatusBar's own tests do not show it.
[TestClass]
public sealed class ItemCollectionTests
{
    [TestMethod]
    public void AnItem_IsTheSameItem_AfterItIsRenamedAndAnotherAddedBeforeIt_AndAnEmptyNameFindsNone()
    {
        var items = StatusBarItems.Of(new ComponentInstance(ComponentClasses.StatusBar, "StatusBar1"));
        items.Add("a");
        items.Add("b");
        var held = items[1];

        items.Replace(1, held with { Name = "" });
        items.Add("First", index: 0);

        Assert.AreEqual(2, items.IndexOf(held));
        Assert.AreEqual(-1, items.IndexOf(""));
        items.Remove(2);
        Assert.AreEqual(-1, items.IndexOf(held));
    }

    // Where a change is wrong in several ways, one error comes first: no item, then no index, then the name, then the values in the item's order.
    [TestMethod]
    public void AChangeWrongInSeveralWays_RaisesTheErrorOfTheFirst()
    {
        var list = ListItems.Of(new ComponentInstance(ComponentClasses.ListBox, "List1")
            .Set(Properties.Items, new ListItem[] { new("a") { Name = "a" }, new("b") { Name = "b" } }));
        var bar = StatusBarItems.Of(new ComponentInstance(ComponentClasses.StatusBar, "StatusBar1"));
        bar.Add("a");
        bar.Add("b");
        var notAPicture = Convert.FromHexString("89504E47");
        var item = new ListItem("") { Name = "a", Value = FormValue.Nothing, Icon = notAPicture };
        var barItem = new StatusBarItem { Name = "a", Width = -1, Icon = notAPicture };

        Assert.ThrowsExactly<ArgumentNullException>(() => list.Replace(9, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => bar.Replace(9, null!));
        Assert.AreEqual("381 5 13 481", string.Join(" ", CodeOf(() => list.Replace(9, item)), CodeOf(() => list.Replace(1, item)),
            CodeOf(() => list.Replace(1, item with { Name = "" })), CodeOf(() => list.Replace(1, item with { Name = "", Value = FormValue.Empty }))));
        Assert.AreEqual("381 5 380 481", string.Join(" ", CodeOf(() => bar.Replace(9, barItem)), CodeOf(() => bar.Replace(1, barItem)),
            CodeOf(() => bar.Replace(1, barItem with { Name = "" })), CodeOf(() => bar.Replace(1, barItem with { Name = "", Width = 0 }))));
        Assert.AreEqual(381, CodeOf(() => bar.Add("a", index: 9)));
        Assert.AreEqual(5, CodeOf(() => bar.Add("a", index: 0)));
        Assert.AreEqual("a b", string.Join(" ", bar.Select(each => each.Name)));
    }

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;
}
