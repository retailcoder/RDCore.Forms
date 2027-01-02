using System.Globalization;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// Panels without a name, which arrange their controls and which code does not see, and the own area of a form or a Frame.
[TestClass]
public sealed class UnnamedPanelTests
{
    private const string OwnArea = "<GridPanel Anchor=\"Left, Top, Right, Bottom\"{0}>{1}</GridPanel>";

    private static string Area(string body, string attributes = "") => string.Format(CultureInfo.InvariantCulture, OwnArea, attributes, body);

    private static FormDefinition Laid(string body)
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"480\" Height=\"320\">{body}</Form>");
        Assert.IsEmpty(read.Diagnostics);
        FormLayout.Of(read.Form!);
        return read.Form!;
    }

    private static string PlaceOf(ComponentInstance control) =>
        string.Create(CultureInfo.InvariantCulture, $"{control.Get(P.Left)},{control.Get(P.Top)}");

    private static string DrawnAt(ComponentInstance control)
    {
        var (x, y) = FormLayout.OriginOf(control);
        return string.Create(CultureInfo.InvariantCulture, $"{x + control.Get(P.Left)},{y + control.Get(P.Top)}");
    }

    private const string TwoButtons = "<CommandButton Name=\"cmdA\" Width=\"96\" Height=\"32\" /><CommandButton Name=\"cmdB\" Width=\"96\" Height=\"32\" />";

    private static string Stack(string name = "") =>
        $"<StackPanel {name} Left=\"200\" Top=\"40\" Width=\"200\" Height=\"160\" Padding=\"8\" Spacing=\"8\">{TwoButtons}</StackPanel>";

    [TestMethod]
    public void WithoutAName_APanelPlacesItsControls_WhichAreItsHolders()
    {
        var form = Laid(Area(Stack()));
        var (a, b) = (form.Find("cmdA")!, form.Find("cmdB")!);

        Assert.AreEqual(("0,40", "208,88"), (PlaceOf(b), DrawnAt(b)));
        Assert.AreSame(form.Root, a.Container);
        CollectionAssert.AreEqual(new[] { a, b }, form.Controls.ToArray());
        CollectionAssert.AreEqual(new[] { a, b }, form.Root.Contents.ToArray());

        var refused = Assert.ThrowsExactly<FormErrorException>(() => RunTime.Assign(b, P.Left, 0d, onAVisualBasic6Form: false)).Error;
        Assert.AreEqual(387, refused.Number);
        StringAssert.Contains(refused.Description, "StackPanel");

        form.SetContainer(a, form.Root);
        Assert.AreEqual(("0,0", "208,48", "0,40"), (PlaceOf(a), DrawnAt(a), PlaceOf(b)));
        // On top, and last of the form's Controls.
        CollectionAssert.AreEqual(new[] { b, a }, form.Controls.ToArray());
    }

    [TestMethod]
    public void AName_MakesAPanelAControl_AndMovesNothing()
    {
        var form = Laid(Area(Stack("Name=\"stk\"")));
        var (stack, b) = (form.Find("stk")!, form.Find("cmdB")!);

        Assert.AreEqual(("0,40", "8,48"), (PlaceOf(b), DrawnAt(b)));
        Assert.AreEqual("200,40", DrawnAt(stack));
        Assert.AreSame(stack, b.Container);
        Assert.HasCount(3, form.Controls);
    }

    [TestMethod]
    public void AnUnnamedStackInACell_IsDrawnOnTheGrid_AndCodeTakesAControlOutOfIt()
    {
        var form = Laid("""
            <GridPanel Name="grdA" Width="480" Height="200" Padding="8" ColumnWidths="104, *" RowHeights="32, *">
              <StackPanel GridRow="1" GridColumn="1"><TextBox Name="txtA" Width="96" Height="24" /><TextBox Name="txtB" Width="96" Height="24" /></StackPanel>
            </GridPanel>
            """);
        var (a, b, grid) = (form.Find("txtA")!, form.Find("txtB")!, form.Find("grdA")!);

        Assert.AreEqual(("0,0", "0,24", "112,40", "112,64"), (PlaceOf(a), PlaceOf(b), DrawnAt(a), DrawnAt(b)));
        Assert.AreSame(grid, a.Container);
        Assert.HasCount(3, form.Controls);

        form.SetContainer(a, form.Root);
        Assert.AreEqual(("0,0", "0,0", "0,0", "112,40"), (PlaceOf(a), DrawnAt(a), PlaceOf(b), DrawnAt(b)));
        form.SetContainer(a, grid);
        // Beside the stack, in the grid's first cell.
        Assert.AreEqual(("8,8", "112,40"), (DrawnAt(a), DrawnAt(b)));
    }

    [TestMethod]
    public void AnElementLoaded_GoesInThePanelOfTheOneItCopies()
    {
        var form = Laid("""
            <Frame Name="Frame1">
              <StackPanel Left="8" Top="24" Width="120" Height="200">
                <CommandButton Name="cmd" Index="0" Width="96" Height="32" /><CommandButton Name="cmd" Index="1" Width="96" Height="32" /><Label Name="lbl" />
              </StackPanel>
            </Frame>
            """);

        foreach (var index in new[] { 2, 3 })
            form.ArrayOf("cmd")!.Load(index).Set(P.Visible, true);

        Assert.AreEqual("0,0 0,32 0,64 0,96", string.Join(" ", form.ArrayOf("cmd")!.OrderBy(element => element.Index).Select(PlaceOf)));
        Assert.IsTrue(form.ArrayOf("cmd")!.All(element => ReferenceEquals(element.Container, form.Find("Frame1"))));
        Assert.AreEqual(("0,128", "8,152"), (PlaceOf(form.Find("lbl")!), DrawnAt(form.Find("lbl")!)));

        form.ArrayOf("cmd")!.Unload(2);
        Assert.AreEqual("0,64", PlaceOf(form.ArrayOf("cmd")!.Single(element => element.Index == 3)));
    }

    // Left and Top stay as they are where only the corner they count from moves, and what draws the control is told.
    [TestMethod]
    public void APanelThatMoves_TellsWhatItHolds()
    {
        var form = Laid("""
            <GridPanel Anchor="Top, Right" Width="100" Height="100" Padding="2"><StackPanel Left="10" Top="10"><Label Name="lbl" /></StackPanel></GridPanel>
            """);
        var label = form.Find("lbl")!;
        Assert.AreEqual("392,12", DrawnAt(label));
        var told = new List<string>();
        label.PropertyChanged += (_, e) => told.Add($"{e.Property.Name} {e.Before} {e.After} {DrawnAt(label)}");

        form.Root.Set(P.Width, 500d);

        CollectionAssert.AreEqual(new[] { "Left 0 0 412,12" }, told);
        Assert.IsFalse(label.IsSet(P.Left));
    }

    [TestMethod]
    public void WhatAPanelWithoutANameCannotHave_HasNoEffect()
    {
        var form = Laid("""
            <StackPanel Visible="False" Enabled="False" BackColor="#FF0000"><Label Name="a" /><Label Name="b" /></StackPanel>
            <StackPanel Dock="Top" Height="20" Visible="False" />
            <Label Name="c" />
            """);

        Assert.AreEqual("0,24", PlaceOf(form.Find("b")!));
        Assert.AreEqual("0,20", PlaceOf(form.Find("c")!));
        Assert.AreEqual(form.Root.Get(P.BackColor), form.Find("a")!.Get(P.BackColor));
    }

    [TestMethod]
    public void AnOwnArea_GivesAFormItsRowsAndItsPadding_AndHoldsWhatIsBesideIt()
    {
        var form = Laid("<Label Name=\"before\" />" + Area("<Label Name=\"inside\" GridColumn=\"1\" />", " Padding=\"10\" ColumnWidths=\"100, *\"")
            + "<Label Name=\"after\" GridColumn=\"1\" />");

        Assert.AreEqual("10,10 110,10 110,10", string.Join(" ", new[] { "before", "inside", "after" }.Select(name => DrawnAt(form.Find(name)!))));
        CollectionAssert.AreEqual(new[] { "before", "inside", "after" }, form.Controls.Select(control => control.Name).ToArray());
        Assert.AreEqual("10,10", DrawnAt(form.AddControl("RDForms.Label", "lblNew")));
        Assert.HasCount(2, FormLayout.CellsOf(form.Root));
    }

    [TestMethod]
    [DataRow("", "", DisplayName = "no own area")]
    [DataRow("Anchor=\"Left, Top, Right, Bottom\"", "", DisplayName = "an empty one")]
    public void WithoutRowsColumnsOrPadding_AFramesControls_CountFromItsCorner(string attributes, string rest)
    {
        var label = "<Label Name=\"lbl\" /><Label Name=\"lblPlaced\" Left=\"3\" Top=\"4\" />";
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\"><Frame Name=\"fra\">"
            + (attributes.Length == 0 ? label : $"<GridPanel {attributes}{rest}>{label}</GridPanel>") + "</Frame></Form>");
        FormLayout.Of(read.Form!, container => container.Class == ComponentClasses.Frame ? new LayoutArea(2, 15, 100, 100) : null);

        Assert.AreEqual(("2,15", "3,4"), (DrawnAt(read.Form!.Find("lbl")!), DrawnAt(read.Form.Find("lblPlaced")!)));
        Assert.AreEqual("2,15", PlaceOf(read.Form.Find("lbl")!));
    }

    [TestMethod]
    public void AFramesPadding_IsInsideItsEdge()
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\"><Frame Name=\"fra\">" + Area("<Label Name=\"lbl\" />", " Padding=\"8\"")
            + "</Frame></Form>");
        FormLayout.Of(read.Form!, container => container.Class == ComponentClasses.Frame ? new LayoutArea(2, 15, 100, 100) : null);

        Assert.AreEqual(("0,0", "10,23"), (PlaceOf(read.Form!.Find("lbl")!), DrawnAt(read.Form.Find("lbl")!)));
    }

    [TestMethod]
    public void ACopy_HasPanelsOfItsOwn()
    {
        var form = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\">{Area(Stack(), " Padding=\"10\"")}</Form>").Form!;
        var copy = form.Copy();
        Assert.AreEqual(FormXaml.Write(form), FormXaml.Write(copy));

        FormLayout.Of(copy);

        Assert.AreEqual("218,98", DrawnAt(copy.Find("cmdB")!));
        Assert.AreEqual("0,0", DrawnAt(form.Find("cmdB")!));
    }

    [TestMethod]
    public void ThePanelsOfAPageTakenOut_GoWithIt()
    {
        var form = Laid("""
            <MultiPage Name="mlt"><Page Name="a"><StackPanel><Label Name="lbl" /></StackPanel></Page><Page Name="b" /></MultiPage>
            """);

        form.RemovePage(form.Find("a")!);

        Assert.IsNull(form.Find("lbl"));
        Assert.AreEqual("mlt", string.Join(" ", form.Controls.Select(control => control.Name)));
    }
}
