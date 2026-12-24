using RDCore.Forms.Model;
using static RDCore.Forms.Tests.Model.TestPictures;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// A StatusBar's items as a program reaches them, without a view: StatusBarItem, StatusBarItems and the StatusBar's Items property.
[TestClass]
public sealed class StatusBarItemsTests
{
    private static ComponentInstance Bar(params StatusBarItem[] items) => new ComponentInstance(ComponentClasses.StatusBar, "Status1").Set(P.StatusBarItems, items);

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    private static string Names(StatusBarItems items) => string.Join(" ", items.Select(item => item.Name));

    [TestMethod]
    public void Of_IsAStatusBars_AndNoOtherComponents()
    {
        var bar = Bar();

        Assert.AreSame(bar, StatusBarItems.Of(bar).Component);
        Assert.ThrowsExactly<ArgumentException>(() => StatusBarItems.Of(new ComponentInstance(ComponentClasses.ListBox, "List1")));
    }

    [TestMethod]
    public void Add_GivesTheItemAdded_LastOrAtItsIndex_CaptionedWithItsNameWhereNoneIsGiven()
    {
        var bar = Bar();
        var items = StatusBarItems.Of(bar);

        items.Add("message", "Ready");
        items.Add("row");
        var first = items.Add("mode", "", 0);
        var unnamed = items.Add();

        Assert.AreEqual("mode message row ", Names(items));
        Assert.AreSame(first, items["MODE"]);
        CollectionAssert.AreEqual(new[] { "", "Ready", "row", "" }, bar.Get(P.StatusBarItems).Select(item => item.Caption).ToArray());
        Assert.AreEqual(3, items.IndexOf(unnamed));
    }

    [TestMethod]
    public void AnItemThereIsNoneOf_Is381_AndNothingChanges()
    {
        var items = StatusBarItems.Of(Bar(new() { Name = "a" }, new()));

        foreach (var index in new[] { -1, 2 })
        {
            Assert.AreEqual(381, CodeOf(() => _ = items[index]), $"{index}");
            Assert.AreEqual(381, CodeOf(() => items.Remove(index)), $"{index}");
            Assert.AreEqual(381, CodeOf(() => items.Replace(index, new StatusBarItem())), $"{index}");
        }

        Assert.AreEqual(381, CodeOf(() => items.Add("b", "b", -1)));
        Assert.AreEqual(381, CodeOf(() => items.Add("b", "b", 3)));
        Assert.AreEqual(381, CodeOf(() => items.Remove("b")));
        Assert.AreEqual(381, CodeOf(() => _ = items[""]), "an item with no name is not found by an empty one");
        Assert.AreEqual("a ", Names(items));
    }

    [TestMethod]
    public void ANameAnotherItemHas_Is5_AddedOrGiven()
    {
        var items = StatusBarItems.Of(Bar(new() { Name = "a" }, new() { Name = "b" }));

        Assert.AreEqual(5, CodeOf(() => items.Add("A")));
        Assert.AreEqual(5, CodeOf(() => items.Replace(1, items[1] with { Name = "A" })));
        Assert.AreEqual("a b", Names(items));
    }

    [TestMethod]
    public void Remove_TakesAnItemOutByItsIndexOrItsName_AndClearEveryOne()
    {
        var items = StatusBarItems.Of(Bar(new() { Name = "a" }, new() { Name = "b" }, new() { Name = "c" }));

        items.Remove("B");
        Assert.AreEqual("a c", Names(items));
        items.Remove(0);
        Assert.AreEqual("c", Names(items));
        items.Clear();
        Assert.AreEqual(0, items.Count);
    }

    [TestMethod]
    public void AWidthOrAnAlignmentThatIsNone_Is380_AndAnIconThatIsRefused481()
    {
        var bar = Bar(new StatusBarItem { Name = "a", Icon = Gif1x1 });
        var items = StatusBarItems.Of(bar);

        foreach (var refused in new[] { items[0] with { Width = -1 }, items[0] with { Width = double.PositiveInfinity }, items[0] with { Alignment = (TextAlignment)9 } })
        {
            Assert.AreEqual(380, CodeOf(() => items.Replace(0, refused)), $"{refused}");
            Assert.IsFalse(P.StatusBarItems.Accepts(new[] { refused }), $"{refused}");
        }

        Assert.AreEqual(481, CodeOf(() => items.Replace(0, items[0] with { Icon = Hex("89504E47") })));
        Assert.AreSame(Gif1x1, items[0].Icon);
        items.Replace(0, items[0] with { Icon = [], Width = 0 });
        Assert.IsNull(items[0].Icon);
        Assert.AreEqual(0d, items[0].Width);
    }

    [TestMethod]
    public void AnItem_IsTheSameItem_AfterItChangesAndMoves_AndNoOtherItemIsIt()
    {
        var items = StatusBarItems.Of(Bar(new(), new()));
        var held = items[1];

        items.Replace(1, held with { Caption = "Saved" });
        items.Add(index: 0);

        Assert.AreEqual(2, items.IndexOf(held));
        items.Remove(2);
        Assert.AreEqual(-1, items.IndexOf(held));
    }

    [TestMethod]
    public void TwoItems_AreEqual_WhereEveryMemberIsTheSame()
    {
        StatusBarItem first = new() { Icon = [1, 2] }, second = new() { Icon = [1, 2] };

        Assert.AreEqual(first, second);
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        foreach (var other in new[] { first with { Name = "n" }, first with { Caption = "c" }, first with { ToolTipText = "t" }, first with { Tag = "t" },
            first with { Enabled = false }, first with { Visible = false }, first with { Width = 5 }, first with { AutoSize = true }, first with { Spring = true },
            first with { Alignment = TextAlignment.Center }, first with { Icon = [1, 3] }, first with { Icon = null } })
            Assert.AreNotEqual(first, other);
    }

    [TestMethod]
    public void ACopiedStatusBarsItems_AreItsOwn()
    {
        var bar = Bar(new StatusBarItem { Name = "a", Caption = "Ready", Spring = true });
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        bar.SetContainer(root);

        var copy = new FormDefinition(root).Copy().Find("Status1")!;

        CollectionAssert.AreEqual(bar.Get(P.StatusBarItems).ToArray(), copy.Get(P.StatusBarItems).ToArray());
        Assert.AreEqual(-1, StatusBarItems.Of(copy).IndexOf(bar.Get(P.StatusBarItems)[0]));
    }

    // The place a PictureBox takes with its Align set to the bottom.
    [TestMethod]
    public void AStatusBarWithNoAlignSet_IsDockedToTheBottomOfItsForm()
    {
        (double, double, double, double) PlaceOf(ComponentInstance box)
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            box.Set(P.Height, 24d).SetContainer(root);
            AlignLayout.Of(new FormDefinition(root));
            return (box.Get(P.Left), box.Get(P.Top), box.Get(P.Width), box.Get(P.Height));
        }

        var expected = PlaceOf(new ComponentInstance(ComponentClasses.PictureBox, "Picture1").Set(P.Align, Align.Bottom));

        Assert.IsGreaterThan(0d, expected.Item3);
        Assert.AreEqual(expected, PlaceOf(new ComponentInstance(ComponentClasses.StatusBar, "Status1")));
    }
}
