using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

[TestClass]
public sealed class PagesTests
{
    private static FormDefinition Form() => new(new ComponentInstance(ComponentClasses.Form, "Form1"));

    // A MultiPage a program added, with the two pages it comes with.
    private static (FormDefinition Form, ComponentInstance MultiPage, Pages Pages) MultiPage()
    {
        var form = Form();
        var multiPage = form.AddControl(ComponentClasses.MultiPage, "MultiPage1");
        return (form, multiPage, Pages.Of(form, multiPage));
    }

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    [TestMethod]
    [DataRow("RDForms.MultiPage")]
    [DataRow("RDForms.Page")]
    public void TheCatalog_HasTheClass(string typeName) => Assert.IsNotNull(ComponentClasses.ByTypeName(typeName));

    [TestMethod]
    public void AMultiPage_DefaultsToItsFirstPage_ShownAsTabsAlongTheTop_InOneRow()
    {
        var type = ComponentClasses.MultiPage;

        Assert.AreEqual(0, type.DefaultOf(P.SelectedIndex));
        Assert.AreEqual(TabStyle.Tabs, type.DefaultOf(P.TabStyle));
        Assert.AreEqual(TabOrientation.Top, type.DefaultOf(P.TabOrientation));
        Assert.IsFalse(type.DefaultOf(P.MultiRow));
        Assert.AreEqual(0d, type.DefaultOf(P.TabFixedWidth));
        Assert.AreEqual(0d, type.DefaultOf(P.TabFixedHeight));
        Assert.AreEqual("SelectedIndex", type.DefaultMember);
        Assert.AreSame(P.SelectedIndex, type.Property("SelectedIndex"));
        Assert.AreSame(P.TabStyle, type.Property("TabStyle"));
    }

    [TestMethod]
    public void TheEvents_NameThePageTheyAreAboutFirst()
    {
        var type = ComponentClasses.MultiPage;
        foreach (var name in new[] { "DblClick", "MouseDown", "MouseMove", "MouseUp" })
            Assert.AreEqual(new EventParameter("Index", "Long"), type.Event(name)!.Parameters[0], name);

        Assert.AreEqual(0, type.Event("Changed")!.Parameters.Count);
        Assert.AreEqual(new EventParameter("Cancel", "Boolean"), type.Event("DblClick")!.Parameters[1]);
        Assert.AreEqual(2, type.Event("AddControl")!.Parameters.Count);
        Assert.AreEqual(0, ComponentClasses.Page.Events.Count);
    }

    [TestMethod]
    public void AValue_BelowMinusOne_IsRefused()
    {
        Assert.IsTrue(P.SelectedIndex.Accepts(-1));
        Assert.IsFalse(P.SelectedIndex.Accepts(-2));
        Assert.IsFalse(P.TabFixedWidth.Accepts(-1d));
        Assert.IsFalse(P.TabStyle.Accepts((TabStyle)3));
    }

    // As measured in MS-VBA: a program sets a MultiPage's Value to -1 or to one of its pages; any other value is 380, and the selection stays. With every
    // page removed, only -1 is left.
    [TestMethod]
    public void AProgramsValue_IsMinusOneOrAPage_AndAnyOtherIs380_TheSelectionStaying()
    {
        var (_, multiPage, pages) = MultiPage();
        var codes = new List<int>();
        var values = new List<int>();
        foreach (var value in new[] { 1, 0, 2, -1, 5, 1 })
        {
            codes.Add(Code(() => RunTime.Assign(multiPage, P.SelectedIndex, value, onAVisualBasic6Form: false)));
            values.Add(multiPage.Get(P.SelectedIndex));
        }

        CollectionAssert.AreEqual(new[] { 0, 0, 380, 0, 380, 0 }, codes);
        CollectionAssert.AreEqual(new[] { 1, 0, 0, -1, -1, 1 }, values);
        Assert.IsFalse(multiPage.TrySet(P.SelectedIndex, 2));

        pages.Clear();
        Assert.AreEqual(380, Code(() => RunTime.Assign(multiPage, P.SelectedIndex, 0, onAVisualBasic6Form: false)));
        Assert.AreEqual(0, Code(() => RunTime.Assign(multiPage, P.SelectedIndex, -1, onAVisualBasic6Form: false)));
    }

    // The error an action raises, or 0 where it raises none.
    private static int Code(Action action)
    {
        try
        {
            action();
            return 0;
        }
        catch (FormErrorException e)
        {
            return e.Error.Number;
        }
    }

    // Placement

    [TestMethod]
    public void APage_GoesInAMultiPageOnly_AndAMultiPage_HoldsPagesOnly()
    {
        var form = new ComponentInstance(ComponentClasses.Form, "Form1");
        var frame = new ComponentInstance(ComponentClasses.Frame, "Frame1");
        var multiPage = new ComponentInstance(ComponentClasses.MultiPage, "MultiPage1");
        var page = new ComponentInstance(ComponentClasses.Page, "Page1");

        Assert.ThrowsExactly<InvalidOperationException>(() => page.SetContainer(form));
        Assert.ThrowsExactly<InvalidOperationException>(() => page.SetContainer(frame));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ComponentInstance(ComponentClasses.TextBox, "Text1").SetContainer(multiPage));
        page.SetContainer(multiPage);
        new ComponentInstance(ComponentClasses.TextBox, "Text1").SetContainer(page);
        Assert.IsTrue(ComponentClasses.CanHold(ComponentClasses.Page, ComponentClasses.Frame));
        Assert.IsFalse(ComponentClasses.CanHold(ComponentClasses.CommandButton, ComponentClasses.Page));
    }

    [TestMethod]
    public void AddingAControlToAMultiPage_OrAPageToAForm_Raises721()
    {
        var (form, multiPage, _) = MultiPage();

        Assert.AreEqual(721, CodeOf(() => form.AddControl(ComponentClasses.TextBox, "Text1", multiPage)));
        Assert.AreEqual(721, CodeOf(() => form.AddControl(ComponentClasses.Page, "Page9")));
    }

    // Pages

    [TestMethod]
    public void AMultiPageAProgramAdds_HasTwoShownPages_Page1AndPage2_TheFirstSelected()
    {
        var (_, multiPage, pages) = MultiPage();

        CollectionAssert.AreEqual(new[] { "Page1", "Page2" }, pages.Select(p => p.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Page1", "Page2" }, pages.Select(p => p.Get(P.Caption)).ToArray());
        Assert.IsTrue(pages.All(p => p.Get(P.Visible)));
        Assert.AreSame(pages[0], pages.SelectedItem);
        Assert.AreEqual(0, multiPage.Get(P.SelectedIndex));
    }

    // As measured in MS-VBA: a page's name is one among its MultiPage's pages.
    [TestMethod]
    public void EachMultiPage_NamesItsPagesOnItsOwn()
    {
        var (form, _, pages) = MultiPage();
        var others = Pages.Of(form, form.AddControl(ComponentClasses.MultiPage, "MultiPage2"));
        var text = form.AddControl(ComponentClasses.TextBox, "Page1");

        Assert.AreEqual("Page1 Page2", string.Join(" ", others));
        Assert.AreEqual("Page3", pages.Add().Name);
        Assert.AreEqual("MultiPage1", others.Add("MultiPage1").Name);
        Assert.AreEqual(727, CodeOf(() => others.Add("PAGE1")));
        Assert.AreNotSame(pages["Page1"], others["Page1"]);
        Assert.AreSame(text, form.Find("page1"));
        Assert.AreSame(pages["Page2"], form.Find("page2"));
        Assert.AreEqual(727, CodeOf(() => form.AddControl(ComponentClasses.Label, "page1")));
    }

    // As measured in MS-VBA: a form's Controls, its Count and a For Each over it leave the pages out, and have the controls on them.
    [TestMethod]
    public void TheControlsOfAForm_HaveNoPage_AndHaveTheControlsOnThePages()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var frame = new ComponentInstance(ComponentClasses.Frame, "Frame1");
        frame.SetContainer(root);
        var placed = new ComponentInstance(ComponentClasses.MultiPage, "MultiPage1");
        placed.SetContainer(frame);
        var page = new ComponentInstance(ComponentClasses.Page, "Page1");
        page.SetContainer(placed);
        new ComponentInstance(ComponentClasses.TextBox, "Text1").SetContainer(page);
        var form = new FormDefinition(root);
        var added = form.AddControl(ComponentClasses.MultiPage, "MultiPage2");
        Pages.Of(form, placed).Add("Late");
        form.AddControl(ComponentClasses.Label, "Label1", added.Contents[1]);

        Assert.AreEqual("Frame1 MultiPage1 Text1 MultiPage2 Label1", string.Join(" ", form.Controls.Select(c => c.Name)));
        Assert.AreEqual("MultiPage1 Text1", string.Join(" ", ContainerControls.Of(form, frame).Select(c => c.Name)));
        Assert.AreEqual(2, ContainerControls.Of(form, frame).Count);
        Assert.AreEqual("Label1", string.Join(" ", ContainerControls.Of(form, added.Contents[1]).Select(c => c.Name)));
    }

    [TestMethod]
    public void APage_IsFoundByIndex_AndByName_WithoutRegardToCase()
    {
        var (_, _, pages) = MultiPage();

        Assert.AreEqual(2, pages.Count);
        Assert.AreSame(pages[1], pages["PAGE2"]);
        Assert.AreEqual(1, pages.IndexOf(pages[1]));
        Assert.AreEqual(5, CodeOf(() => _ = pages[2]));
        Assert.AreEqual(730, CodeOf(() => _ = pages["Page9"]));
    }

    [TestMethod]
    public void Add_NamesTheNextFreePage_CaptionsItWithItsName_AndPlacesItLast_OrAtItsIndex()
    {
        var (_, _, pages) = MultiPage();

        var last = pages.Add();
        var first = pages.Add("Intro", "&Introduction", 0);

        CollectionAssert.AreEqual(new[] { "Intro", "Page1", "Page2", "Page3" }, pages.Select(p => p.Name).ToArray());
        Assert.AreEqual("Page3", last.Get(P.Caption));
        Assert.AreEqual("&Introduction", first.Get(P.Caption));
        Assert.AreEqual(5, CodeOf(() => pages.Add(index: 9)));
        Assert.AreEqual(727, CodeOf(() => pages.Add("intro")));
    }

    [TestMethod]
    public void TheSelectedPage_StaysSelected_AsPagesAreAddedBeforeIt_AndRemovedBeforeIt()
    {
        var (_, multiPage, pages) = MultiPage();
        multiPage.Set(P.SelectedIndex, 1);
        var selected = pages.SelectedItem;

        pages.Add(index: 0);
        Assert.AreSame(selected, pages.SelectedItem);
        Assert.AreEqual(2, multiPage.Get(P.SelectedIndex));
        pages.Remove(0);
        Assert.AreSame(selected, pages.SelectedItem);
        Assert.AreEqual(1, multiPage.Get(P.SelectedIndex));
    }

    [TestMethod]
    public void RemovingTheSelectedPage_SelectsTheOneThatTakesItsPlace_OrTheLast_AndClearing_SelectsNone()
    {
        var (_, multiPage, pages) = MultiPage();
        pages.Add();
        multiPage.Set(P.SelectedIndex, 1);

        pages.Remove("Page2");
        Assert.AreEqual("Page3", pages.SelectedItem!.Name);
        pages.Remove(1);
        Assert.AreEqual("Page1", pages.SelectedItem!.Name);
        pages.Clear();
        Assert.AreEqual(0, pages.Count);
        Assert.IsNull(pages.SelectedItem);
        Assert.AreEqual(-1, multiPage.Get(P.SelectedIndex));
        pages.Add();
        Assert.AreEqual(0, multiPage.Get(P.SelectedIndex));
    }

    // Four pages, A to D, with D selected unless the row says otherwise.
    [TestMethod]
    [DataRow("A", 2, "B C A D", 3, 3)]
    [DataRow("D", 0, "D A B C", 3, 0)]
    [DataRow("A", 3, "B C D A", 2, 1)]
    [DataRow("C", 1, "A C B D", 1, 2)]
    [DataRow("B", 1, "A B C D", 1, 1)]
    public void Move_PutsThePageAtTheIndex_TheOthersKeepTheirOrder_AndTheSelectedPageStaysSelected(
        string page, int index, string expected, int selected, int selectedAfter)
    {
        var (_, multiPage, pages) = MultiPage();
        pages.Clear();
        foreach (var name in new[] { "A", "B", "C", "D" })
            pages.Add(name);
        multiPage.Set(P.SelectedIndex, selected);

        pages.Move(pages[page], index);

        Assert.AreEqual(expected, string.Join(" ", pages.Select(p => p.Name)));
        Assert.AreEqual(selectedAfter, multiPage.Get(P.SelectedIndex));
    }

    [TestMethod]
    public void Move_OutsideThePages_Raises380_AndMovesNothing()
    {
        var (form, _, pages) = MultiPage();
        var other = Pages.Of(form, form.AddControl(ComponentClasses.MultiPage, "MultiPage2"));

        Assert.AreEqual(380, CodeOf(() => pages.Move(pages[0], -1)));
        Assert.AreEqual(380, CodeOf(() => pages.Move(pages[0], 2)));
        Assert.ThrowsExactly<ArgumentException>(() => pages.Move(other[0], 1));
        Assert.AreEqual("Page1 Page2", string.Join(" ", pages.Select(p => p.Name)));
    }

    [TestMethod]
    public void Remove_TakesAPagePlacedAtDesignTime_WithTheControlsOnIt_AndRaisesControlRemoved()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var multiPage = new ComponentInstance(ComponentClasses.MultiPage, "MultiPage1");
        multiPage.SetContainer(root);
        var page = new ComponentInstance(ComponentClasses.Page, "Page1");
        page.SetContainer(multiPage);
        new ComponentInstance(ComponentClasses.TextBox, "Text1").SetContainer(page);
        var form = new FormDefinition(root);
        var removed = new List<string>();
        form.ControlRemoved += (_, e) => removed.Add(e.Control.Name);

        Pages.Of(form, multiPage).Remove(0);

        Assert.AreEqual(0, multiPage.Contents.Count);
        Assert.IsFalse(root.Descendants().Any(c => c.Name == "Text1"));
        CollectionAssert.AreEqual(new[] { "Page1" }, removed);
    }

    [TestMethod]
    public void PagesOfAnotherClass_OrOfAnotherForm_AreRefused()
    {
        var (form, _, _) = MultiPage();

        Assert.ThrowsExactly<ArgumentException>(() => Pages.Of(form, form.AddControl(ComponentClasses.Frame, "Frame1")));
        Assert.ThrowsExactly<ArgumentException>(() => Pages.Of(Form(), new ComponentInstance(ComponentClasses.MultiPage, "MultiPage9")));
    }

    [TestMethod]
    public void AProgramsContainer_PutsAPageInAMultiPageOnly_AndAControlInAPageButNotInAMultiPage()
    {
        var (form, multiPage, pages) = MultiPage();
        var other = form.AddControl(ComponentClasses.MultiPage, "MultiPage2");
        var frame = form.AddControl(ComponentClasses.Frame, "Frame1");
        var text = form.AddControl(ComponentClasses.TextBox, "Text1");
        var (page1, page2) = (pages[0], pages[1]);

        Assert.AreEqual(425, CodeOf(() => form.SetContainer(page1, frame)));
        Assert.AreEqual(425, CodeOf(() => form.SetContainer(page1, form.Root)));
        Assert.AreEqual(425, CodeOf(() => form.SetContainer(text, multiPage)));
        Assert.AreSame(multiPage, page1.Container);
        Assert.AreSame(form.Root, text.Container);

        form.SetContainer(text, page2);
        form.SetContainer(page1, other);

        Assert.AreSame(page2, text.Container);
        Assert.AreSame(other, page1.Container);
        CollectionAssert.AreEqual(new[] { page2 }, multiPage.Contents.ToArray());
    }
}
