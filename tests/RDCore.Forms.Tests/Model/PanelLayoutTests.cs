using System.Globalization;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// The four panels of the format 2026.1. A place is written as left,top widthxheight, in pixels, as code reads it: from the corner of the cell, or of the
// panel's area, that the control is in. Drawn is where that is on the container's canvas.
[TestClass]
public sealed class PanelLayoutTests
{
    private const string AllSides = "Anchor=\"Left, Top, Right, Bottom\"";

    private static FormDefinition Laid(string body, double width = 480, double height = 320)
    {
        var read = FormXaml.Read(string.Create(CultureInfo.InvariantCulture,
            $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"{width}\" Height=\"{height}\">{body}</Form>"));
        Assert.IsEmpty(read.Diagnostics);
        FormLayout.Of(read.Form!);
        return read.Form!;
    }

    private static string PlaceOf(ComponentInstance control) =>
        string.Create(CultureInfo.InvariantCulture, $"{control.Get(P.Left)},{control.Get(P.Top)} {control.Get(P.Width)}x{control.Get(P.Height)}");

    private static string Places(FormDefinition form, params string[] names) => string.Join(" | ", names.Select(name => PlaceOf(form.Find(name)!)));

    private static (double, double) Drawn(ComponentInstance control)
    {
        var (x, y) = FormLayout.OriginOf(control);
        return (x + control.Get(P.Left), y + control.Get(P.Top));
    }

    private static int ErrorOf(ComponentInstance control, PropertyDefinition property, object value)
    {
        try
        {
            RunTime.Assign(control, property, value, onAVisualBasic6Form: false);
            return 0;
        }
        catch (FormErrorException e)
        {
            return e.Error.Number;
        }
    }

    private const string Fields = """
        <GridPanel Name="grdFields" Anchor="Left, Top, Right" Height="80" ColumnWidths="Auto, *" RowHeights="Auto, Auto" Padding="8">
          <Label Name="lblName" Caption="Name" GridRow="0" GridColumn="0" Margin="0, 0, 8, 8" />
          <TextBox Name="txtName" GridRow="0" GridColumn="1" Anchor="Left, Top, Right" Margin="0, 0, 0, 8" />
          <Label Name="lblCity" Caption="City" GridRow="1" GridColumn="0" />
          <TextBox Name="txtCity" GridRow="1" GridColumn="1" Anchor="Left, Top, Right" />
        </GridPanel>
        """;

    [TestMethod]
    public void AGrid_HasAutoCellsAsLargeAsTheirControlsAsk_AndSharesTheRest()
    {
        var form = Laid(Fields);
        Assert.AreEqual("0,0 96x24 | 0,0 360x24 | 0,0 96x24 | 0,0 360x24", Places(form, "lblName", "txtName", "lblCity", "txtCity"));
        CollectionAssert.AreEqual(new LayoutArea[] { new(8, 8, 104, 32), new(112, 8, 360, 32), new(8, 40, 104, 24), new(112, 40, 360, 24) },
            FormLayout.CellsOf(form.Find("grdFields")!).ToArray());
        Assert.AreEqual((112d, 40d), Drawn(form.Find("txtCity")!));

        form.Root.Set(P.Width, 320d);
        Assert.AreEqual("0,0 96x24 | 0,0 200x24 | 0,0 96x24 | 0,0 200x24", Places(form, "lblName", "txtName", "lblCity", "txtCity"));
    }

    [TestMethod]
    public void AnAutoColumn_AsksForWrittenPlacesMarginsAndSizes_AndNotForWhatIsMeasured()
    {
        var form = Laid($"""
            <GridPanel {AllSides} ColumnWidths="Auto, *">
              <TextBox Name="txtNotes" Left="8" Top="8" {AllSides} Margin="0, 0, 8, 60" />
              <CommandButton Name="cmdOK" Width="96" Height="32" Anchor="Right, Bottom" Margin="0, 0, 20, 20" />
            </GridPanel>
            """);
        Assert.AreEqual("8,8 100x252 | 0,268 96x32", Places(form, "txtNotes", "cmdOK"));

        // Nothing grows by itself as the form is laid out again.
        form.Root.Set(P.Width, 600d).Set(P.Width, 480d);
        Assert.AreEqual("8,8 100x252 | 0,268 96x32", Places(form, "txtNotes", "cmdOK"));

        // 8, the size of its own, and 8.
        form.Find("cmdOK")!.Set(P.Visible, false);
        Assert.AreEqual(112d, FormLayout.CellsOf(form.Root)[0].Width);
        form.Find("txtNotes")!.Set(P.Left, 20d);
        Assert.AreEqual(124d, FormLayout.CellsOf(form.Root)[0].Width);
    }

    [TestMethod]
    [DataRow("*, *, *", "0 33, 33 33, 66 34", DisplayName = "the last share takes the odd pixels")]
    [DataRow("2*, *", "0 66, 66 34")]
    [DataRow("*, 30", "0 70, 70 30")]
    [DataRow("80, 40, *", "0 80, 80 40, 120 0", DisplayName = "no share is less than nothing")]
    [DataRow("auto, 0.5*", "0 0, 0 100", DisplayName = "an Auto one with nothing in it")]
    [DataRow("", "0 100")]
    public void Columns_AreSharedOut(string widths, string expected)
    {
        var form = Laid($"<GridPanel Name=\"grd\" Width=\"100\" Height=\"50\" ColumnWidths=\"{widths}\" RowHeights=\"*\" />");

        Assert.AreEqual(expected, string.Join(", ", FormLayout.CellsOf(form.Find("grd")!).Select(cell => $"{cell.X} {cell.Width}")));
    }

    [TestMethod]
    public void ARowOrAColumnPastTheLast_IsTheLast_AndCodeMovesAControlToAnotherCell()
    {
        var form = Laid("""
            <GridPanel Name="grd" Width="200" Height="100" ColumnWidths="80, *" RowHeights="40, *">
              <CommandButton Name="cmd" Width="40" GridRow="7" GridColumn="9" Anchor="Right, Top" Margin="0, 0, 10, 0" />
            </GridPanel>
            """);
        var command = form.Find("cmd")!;
        Assert.AreEqual(("70,0 40x32", (150d, 40d)), (PlaceOf(command), Drawn(command)));

        command.Set(P.GridColumn, (short)0);
        command.Set(P.GridRow, (short)0);
        Assert.AreEqual(("30,0 40x32", (30d, 0d)), (PlaceOf(command), Drawn(command)));
    }

    // The cells run under the docked box, and what is in one is held to the part of it that the docked controls leave.
    [TestMethod]
    public void ADockedControl_IsInNoCell()
    {
        var form = Laid("""
            <GridPanel Name="grd" Width="200" Height="100" ColumnWidths="*, *" RowHeights="*" Padding="10">
              <Label Name="lblPlaced" Left="5" Top="5" />
              <CommandButton Name="cmd" GridColumn="1" Width="40" Anchor="Right, Bottom" />
              <StatusBar Name="sta" Height="20" GridRow="1" GridColumn="1" />
              <PictureBox Name="pic" Dock="Top" Height="30" />
              <Label Name="lbl" Margin="0, 4, 0, 0" />
            </GridPanel>
            """);

        Assert.AreEqual("5,5 96x24 | 50,28 40x32 | 0,60 180x20 | 0,0 180x30 | 0,34 96x24", Places(form, "lblPlaced", "cmd", "sta", "pic", "lbl"));
        Assert.AreEqual((10d, 70d), Drawn(form.Find("sta")!));
        Assert.AreEqual(new LayoutArea(10, 10, 90, 60), FormLayout.CellsOf(form.Find("grd")!)[0]);
    }

    private static string Rows(FormDefinition form) =>
        string.Join(", ", FormLayout.CellsOf(form.Root).Select(cell => string.Create(CultureInfo.InvariantCulture, $"{cell.Y} {cell.Height}")));

    [TestMethod]
    public void TheRowsOfAForm_EndWhereItsStatusBarStarts()
    {
        var form = Laid($"<GridPanel {AllSides} RowHeights=\"30, *, Auto\"><CommandButton Name=\"cmd\" GridRow=\"2\" /></GridPanel><StatusBar Name=\"sta\" Height=\"20\" />");
        var bar = form.Find("sta")!;
        Assert.AreEqual("0 30, 30 238, 268 32", Rows(form));
        Assert.AreEqual((0d, 268d), Drawn(form.Find("cmd")!));

        bar.Set(P.Visible, false);
        Assert.AreEqual("0 30, 30 258, 288 32", Rows(form));
        bar.Set(P.Visible, true).Set(P.Height, 50d);
        Assert.AreEqual("0 30, 30 208, 238 32", Rows(form));
        bar.Set(P.Dock, DockSide.Top);
        Assert.AreEqual("0 30, 30 258, 288 32", Rows(form));
        bar.Set(P.Dock, DockSide.Bottom);

        // Smaller than what the rows ask for, than the bar, and back.
        form.Root.Set(P.Height, 100d);
        Assert.AreEqual("0 30, 30 0, 30 32", Rows(form));
        form.Root.Set(P.Height, 40d);
        Assert.AreEqual("0 30, 30 0, 30 32", Rows(form));
        form.Root.Set(P.Height, 320d);
        Assert.AreEqual("0 30, 30 208, 238 32", Rows(form));
    }

    // A box docked before the bar is under it, and one docked after it lies over the rows.
    [TestMethod]
    [DataRow("<PictureBox Name='p' Dock='Bottom' Height='40' /><StatusBar Name='s' Height='20' />", 260d)]
    [DataRow("<StatusBar Name='s' Height='20' /><PictureBox Name='p' Dock='Bottom' Height='40' />", 300d)]
    [DataRow("<PictureBox Name='p' Dock='Bottom' Height='40' />", 320d)]
    [DataRow("<StatusBar Name='s' Height='20' /><StatusBar Name='t' Height='24' />", 276d)]
    public void TheRows_EndAtTheBar_WhateverElseIsDocked(string docked, double end)
    {
        var form = Laid($"<GridPanel {AllSides} RowHeights=\"*\" />{docked}");

        Assert.AreEqual(end, FormLayout.CellsOf(form.Root)[0].Height);
    }

    // As the port writes a VB6 form: its area has no rows, and what the bar lies over stays there.
    [TestMethod]
    public void AFormWithNoRows_KeepsItsControlsUnderItsStatusBar()
    {
        var form = Laid($"<GridPanel {AllSides}><CommandButton Name=\"cmd\" Left=\"8\" Top=\"295\" /><CommandButton Name=\"low\" Anchor=\"Left, Bottom\" /><StatusBar Name=\"sta\" Height=\"20\" /></GridPanel>");
        Assert.AreEqual("8,295 96x32 | 0,268 96x32 | 0,300 480x20", Places(form, "cmd", "low", "sta"));

        form.Find("sta")!.Set(P.Visible, false);
        Assert.AreEqual("8,295 96x32 | 0,288 96x32", Places(form, "cmd", "low"));
    }

    private const string Stack = """
        <StackPanel Name="stk" Width="200" Height="160" Padding="8" Spacing="8">
          <CommandButton Name="a" Width="96" Height="32" />
          <CommandButton Name="b" Width="96" Height="32" />
          <CommandButton Name="c" Width="96" Height="32" />
        </StackPanel>
        """;

    [TestMethod]
    public void AStack_PlacesItsControlsInTheirOrder_AndAHiddenOneTakesNoRoom()
    {
        var form = Laid(Stack);
        Assert.AreEqual("0,0 96x32 | 0,40 96x32 | 0,80 96x32", Places(form, "a", "b", "c"));
        Assert.AreEqual((8d, 48d), Drawn(form.Find("b")!));

        form.Find("b")!.Set(P.Visible, false);
        Assert.AreEqual("0,0 96x32 | 0,40 96x32", Places(form, "a", "c"));
        form.Find("b")!.Set(P.Visible, true);
        form.Find("a")!.Set(P.Height, 50d);
        form.Find("stk")!.Set(P.Spacing, 0d);
        Assert.AreEqual("0,0 96x50 | 0,50 96x32 | 0,82 96x32", Places(form, "a", "b", "c"));
    }

    [TestMethod]
    public void InADesigner_AHiddenControlTakesItsRoom()
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\">{Stack}</Form>");
        read.Form!.Find("b")!.Set(P.Visible, false);
        FormLayout.Of(read.Form, showsHidden: true);

        Assert.AreEqual("0,40 96x32 | 0,80 96x32", Places(read.Form, "b", "c"));
    }

    [TestMethod]
    public void AStacksAnchor_IsReadAcrossItAlone_AndLeftAndTopAreItsOwn()
    {
        var form = Laid(Stack);
        var button = form.Find("b")!;

        button.Set(P.Anchor, AnchorSides.Left | AnchorSides.Right);
        Assert.AreEqual("0,40 184x32", PlaceOf(button));
        button.Set(P.Anchor, AnchorSides.None);
        Assert.AreEqual("44,40 96x32", PlaceOf(button));
        button.Set(P.Anchor, AnchorSides.Right | AnchorSides.Bottom);
        Assert.AreEqual("88,40 96x32", PlaceOf(button));
        button.Set(P.Anchor, AnchorSides.Left | AnchorSides.Top);
        Assert.AreEqual("0,40 96x32", PlaceOf(button));

        Assert.AreEqual((387, 387), (ErrorOf(button, P.Left, 5d), ErrorOf(button, P.Top, 5d)));
        button.Set(P.Left, 5d).Set(P.Top, 5d);
        Assert.AreEqual((0, 0), (ErrorOf(button, P.Width, 100d), ErrorOf(button, P.Height, 30d)));
        Assert.AreEqual("0,40 100x30 | 0,78 96x32", Places(form, "b", "c"));
        Assert.AreEqual("'Left' property can't be set on this control",
            InEnglish(() => AlignLayout.Refusal(button, P.Left)!.Value.Description));
    }

    private static string InEnglish(Func<string> text)
    {
        var culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            return text();
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [TestMethod]
    public void AStretchedControl_FollowsItsStack_ByItsMarginOrByTheWidthItWasGiven()
    {
        var form = Laid("""
            <StackPanel Name="stk" Width="200" Height="100">
              <TextBox Name="a" Width="50" Anchor="Left, Right" Margin="10, 1, 20, 2" />
              <TextBox Name="b" Anchor="Left, Right" />
            </StackPanel>
            """);
        Assert.AreEqual("10,1 170x24 | 0,27 200x24", Places(form, "a", "b"));
        Assert.AreEqual((50d, 24d), FormLayout.OwnSizeOf(form.Find("a")!));

        form.Find("stk")!.Set(P.Width, 260d);
        Assert.AreEqual("10,1 230x24 | 0,27 260x24", Places(form, "a", "b"));
        form.Find("a")!.Set(P.Margin, new ControlMargin(0, 0, 60, 0));
        form.Find("b")!.Set(P.Width, 160d);
        Assert.AreEqual("0,0 200x24 | 0,24 160x24", Places(form, "a", "b"));
        // On top, and held as it was.
        form.SetContainer(form.Find("b")!, form.Find("stk"));
        form.Find("stk")!.Set(P.Width, 300d);
        Assert.AreEqual("0,0 240x24 | 0,24 200x24", Places(form, "a", "b"));
    }

    [TestMethod]
    public void AHorizontalStack_ReadsTheOtherSides()
    {
        var form = Laid("""
            <StackPanel Name="stk" Orientation="Horizontal" Width="400" Height="100" Spacing="4">
              <CommandButton Name="a" Width="50" />
              <CommandButton Name="b" Width="50" Anchor="Bottom" Margin="6, 0, 0, 10" />
              <CommandButton Name="c" Width="50" Anchor="Top, Bottom" />
              <CommandButton Name="d" Width="50" Anchor="None" />
            </StackPanel>
            """);

        Assert.AreEqual("0,0 50x32 | 60,58 50x32 | 114,0 50x100 | 168,34 50x32", Places(form, "a", "b", "c", "d"));
    }

    [TestMethod]
    public void AWrapPanel_StartsALineWhereOneIsFull_AsHighAsItsHighestControl()
    {
        var form = Laid("""
            <WrapPanel Name="wrp" Width="216" Height="200" Padding="8" Spacing="8">
              <CommandButton Name="a" Width="96" />
              <ListBox Name="b" Width="96" Height="48" />
              <CommandButton Name="c" Width="96" Anchor="Bottom" />
              <CommandButton Name="d" Width="96" Height="60" />
              <CommandButton Name="e" Width="300" Anchor="Top, Bottom" />
            </WrapPanel>
            """);
        Assert.AreEqual("0,0 96x32 | 104,0 96x48 | 0,84 96x32 | 104,56 96x60 | 0,124 300x32", Places(form, "a", "b", "c", "d", "e"));

        form.Find("wrp")!.Set(P.Width, 400d);
        Assert.AreEqual("0,0 96x32 | 104,0 96x48 | 208,16 96x32 | 0,56 96x60 | 0,124 300x32", Places(form, "a", "b", "c", "d", "e"));

        form.Find("wrp")!.Set(P.PanelOrientation, PanelOrientation.Vertical);
        // 184 high: 32 + 8 + 48 + 8 + 32 = 128, and 60 more is past it.
        Assert.AreEqual("0,0 96x32 | 0,40 96x48 | 0,96 96x32 | 104,0 96x60 | 104,68 300x32", Places(form, "a", "b", "c", "d", "e"));
    }

    [TestMethod]
    public void ADockPanel_DocksItsControls_AndPlacesTheOthersAsAForm()
    {
        var form = Laid("""
            <DockPanel Name="dck" Width="200" Height="100" Padding="5">
              <PictureBox Name="top" Dock="Top" Height="20" />
              <PictureBox Name="left" Dock="Left" Width="30" />
              <TextBox Name="rest" Anchor="Left, Top, Right, Bottom" />
              <Label Name="lbl" Left="1" Top="2" />
            </DockPanel>
            """);

        Assert.AreEqual("0,0 190x20 | 0,20 30x70 | 30,20 160x70 | 1,2 96x24", Places(form, "top", "left", "rest", "lbl"));
    }

    // Dock isn't read in a StackPanel, and its text stays.
    [TestMethod]
    public void WhatAPanelDoesNotRead_IsKept()
    {
        var form = Laid("<StackPanel Name=\"stk\"><PictureBox Name=\"pic\" Dock=\"Bottom\" /><StatusBar Name=\"sta\" /></StackPanel>");
        var box = form.Find("pic")!;

        Assert.AreEqual("0,0 96x96 | 0,96 240x24", Places(form, "pic", "sta"));
        Assert.AreEqual(DockSide.Bottom, box.Get(P.Dock));
        form.SetContainer(box, form.Root);
        Assert.AreEqual("0,224 480x96", PlaceOf(box));
    }

    [TestMethod]
    public void AGridInAPage_FollowsThePage()
    {
        var form = Laid($"""
            <MultiPage Name="mlt" Left="0" Top="0" Width="236" Height="160" {AllSides} Margin="0, 0, 244, 160">
              <Page Name="pag"><GridPanel Name="grd" {AllSides}><CommandButton Name="cmd" Anchor="Right, Top" Margin="0, 0, 8, 0" /></GridPanel></Page>
            </MultiPage>
            """);
        Assert.AreEqual(132d, form.Find("cmd")!.Get(P.Left));

        form.Root.Set(P.Width, 600d);
        Assert.AreEqual(252d, form.Find("cmd")!.Get(P.Left));
    }

    [TestMethod]
    public void NestedPanels_AreLaidOutFromTheOutside()
    {
        var form = Laid($"""
            <DockPanel Name="dck" {AllSides}>
              <StackPanel Name="bar" Dock="Top" Height="40" Orientation="Horizontal" Padding="4"><CommandButton Name="cmd" /></StackPanel>
              <GridPanel Name="grd" {AllSides} ColumnWidths="*, *">
                <StackPanel Name="stk" GridColumn="1" {AllSides}><TextBox Name="txt" Anchor="Left, Right" /></StackPanel>
              </GridPanel>
            </DockPanel>
            """);
        Assert.AreEqual("0,0 480x40 | 0,0 96x32 | 0,40 480x280 | 0,0 240x280 | 0,0 240x24", Places(form, "bar", "cmd", "grd", "stk", "txt"));

        form.Root.Set(P.Width, 600d);
        Assert.AreEqual("0,0 300x24", PlaceOf(form.Find("txt")!));
        form.Find("bar")!.Set(P.Visible, false);
        Assert.AreEqual("0,0 600x320", PlaceOf(form.Find("grd")!));
    }

    [TestMethod]
    public void AnAutoRow_FollowsAPanelInIt()
    {
        var form = Laid("""
            <GridPanel Name="grd" Width="200" Height="200" RowHeights="Auto, *">
              <StackPanel Name="stk" Height="50" Anchor="Left, Top, Right" />
              <CommandButton Name="cmd" GridRow="1" />
            </GridPanel>
            """);

        form.Find("stk")!.Set(P.Height, 70d);

        Assert.AreEqual((0d, 70d), Drawn(form.Find("cmd")!));
    }

    [TestMethod]
    [DataRow("StackPanel", "0,40 80x32")]
    [DataRow("WrapPanel", "104,0 80x32")]
    [DataRow("DockPanel", "0,0 80x32")]
    [DataRow("GridPanel", "0,0 80x32")]
    public void AControlAddedToAPanel_IsTheLastInIt_OnceItIsShown(string panel, string expected)
    {
        var form = Laid($"<{panel} Name=\"pnl\" Spacing=\"8\"><CommandButton Name=\"cmd\" /></{panel}>".Replace(panel is "DockPanel" or "GridPanel" ? " Spacing=\"8\"" : "|", ""));

        var added = ContainerControls.Of(form, form.Find("pnl")!).Add("RDForms.Label", "lblNew");
        RunTime.Assign(added, P.Visible, true, onAVisualBasic6Form: false);

        Assert.AreEqual(expected, PlaceOf(added));
        Assert.AreSame(form.Find("pnl"), added.Container);
        CollectionAssert.AreEqual(new[] { "cmd", "lblNew" }, ContainerControls.Of(form, form.Find("pnl")!).Select(control => control.Name).ToArray());
        form.RemoveControl(form.AddControl("RDForms.Label", "lblOther", form.Find("pnl")));
        Assert.AreEqual(expected, PlaceOf(added));
    }

    [TestMethod]
    public void AControlMovedToAPanel_IsLastInIt_AndBackOnTheForm_IsHeldFromWhereItIs()
    {
        var form = Laid(Stack + "<CommandButton Name=\"d\" Left=\"300\" Top=\"200\" Anchor=\"Right, Bottom\" />");
        var button = form.Find("d")!;

        form.SetContainer(button, form.Find("stk"));
        Assert.AreEqual("88,120 96x32", PlaceOf(button));
        form.SetContainer(form.Find("a")!, form.Find("stk"));
        Assert.AreEqual("0,0 96x32", PlaceOf(form.Find("a")!));
        Assert.AreSame(form.Find("a"), form.Find("stk")!.Contents[^1]);

        form.SetContainer(button, form.Root);
        Assert.AreEqual("88,120 96x32", PlaceOf(button));
        form.Root.Set(P.Width, 500d).Set(P.Height, 330d);
        Assert.AreEqual("108,130 96x32", PlaceOf(button));
    }

    // The room that the docked neighbours leave starts at 30, 20.
    [TestMethod]
    public void AMarginSetAfterAnAnchor_MovesEverySideOfAControlThatCodeAdded()
    {
        var form = Laid("""
            <DockPanel Name="pnl" Width="200" Height="100">
              <PictureBox Name="picSide" Width="30" Dock="Left" />
              <PictureBox Name="picTop" Height="20" Dock="Top" />
            </DockPanel>
            """);

        var added = ContainerControls.Of(form, form.Find("pnl")!).Add("RDForms.CommandButton", "cmd");
        added.Set(P.Anchor, AnchorSides.Left | AnchorSides.Top | AnchorSides.Right | AnchorSides.Bottom).Set(P.Margin, new ControlMargin(2, 2, 2, 2));

        Assert.AreEqual(("32,22 166x76", "2"), (PlaceOf(added), added.Get(P.Margin).ToString()));
    }

    // Code takes a control out of a stack that never showed it.
    [TestMethod]
    public void AHiddenControlTakenOutOfAStack_KeepsItsPlace()
    {
        var form = Laid("<StackPanel Name=\"stk\"><CommandButton Name=\"cmd\" Visible=\"False\" Anchor=\"Right, Bottom\" /></StackPanel>");
        var button = form.Find("cmd")!;

        form.SetContainer(button, form.Root);

        Assert.AreEqual("0,0 96x32", PlaceOf(button));
    }

    [TestMethod]
    public void AnElementLoaded_GoesAfterTheLastOfItsArray_InAStack()
    {
        var form = Laid("""
            <StackPanel Name="stk" Height="200">
              <CommandButton Name="cmd" Index="0" />
              <CommandButton Name="cmd" Index="1" />
              <Label Name="lbl" />
            </StackPanel>
            """);

        foreach (var index in new[] { 2, 3 })
            form.ArrayOf("cmd")!.Load(index).Set(P.Visible, true);

        CollectionAssert.AreEqual(new[] { 0d, 32, 64, 96 }, form.ArrayOf("cmd")!.OrderBy(element => element.Index).Select(element => element.Get(P.Top)).ToArray());
        Assert.AreEqual(128d, form.Find("lbl")!.Get(P.Top));
    }

    [TestMethod]
    public void AHandlerThatChangesThePanelMeanwhile_LeavesItLaidOut()
    {
        var form = Laid(Stack);
        var (a, b, stack) = (form.Find("a")!, form.Find("b")!, form.Find("stk")!);
        a.Set(P.Anchor, AnchorSides.Left | AnchorSides.Right);
        // As a PictureBox's Resize does.
        a.PropertyChanged += (_, e) =>
        {
            if (e.Property == P.Width)
                b.Set(P.Height, a.Get(P.Width) / 2);
            if (e.Property == P.Width && stack.Get(P.Width) == 300)
                stack.Set(P.Width, 320d);
        };

        stack.Set(P.Width, 300d);

        Assert.AreEqual("0,0 304x32 | 0,40 96x152 | 0,200 96x32", Places(form, "a", "b", "c"));
    }

    [TestMethod]
    public void ALine_GoesInNoStack()
    {
        var form = Laid("<StackPanel Name=\"stk\" /><GridPanel Name=\"grd\" Padding=\"8\"><Line Name=\"lin\" X2=\"10\" /></GridPanel>");

        var refused = Assert.ThrowsExactly<FormErrorException>(() => form.AddControl("RDForms.Line", "linNew", form.Find("stk")));
        Assert.AreEqual(FormError.NotAValidControlContainer("StackPanel"), refused.Error);
        Assert.AreEqual(425, Assert.ThrowsExactly<FormErrorException>(() => form.SetContainer(form.Find("lin")!, form.Find("stk"))).Error.Number);
        Assert.AreEqual((8d, 8d), FormLayout.OriginOf(form.Find("lin")!));
    }

    [TestMethod]
    public void APanel_IsOfTheFormat2026_1Alone()
    {
        var form = new FormDefinition(new ComponentInstance(ComponentClasses.Form, "Form1"));

        Assert.ThrowsExactly<FormErrorException>(() => form.AddControl("RDForms.StackPanel", "stk"));
        Assert.IsFalse(form.AddControl("RDForms.Label", "lbl").TrySet(P.GridRow, (short)1));
    }

    [TestMethod]
    [DataRow("RowHeights", "Auto, 2*, 32.5", true)]
    [DataRow("RowHeights", "", true)]
    [DataRow("RowHeights", "-1", false)]
    [DataRow("RowHeights", "0*", false)]
    [DataRow("RowHeights", "32,", false)]
    [DataRow("ColumnWidths", "Wide", false)]
    public void RowsAndColumns_AreTheTextsThatMeanSomething(string property, string text, bool isTaken)
    {
        var grid = new ComponentInstance(ComponentClasses.GridPanel, "grd");

        Assert.AreEqual(isTaken, grid.TrySet(grid.Class.Property(property)!, text));
        Assert.AreEqual(isTaken, grid.Class.Property(property)!.RefusalOf(text) is null);
    }

    // The UserControl's own members win over the layout's.
    [TestMethod]
    public void AUserControlsOwnRow_IsNotTheLayouts()
    {
        var control = new FormDefinition(new ComponentInstance(ComponentClasses.UserControl, "UserControl1"));
        var placed = UserControlClasses.Of(control, "Project1", members: ["gridrow", "Dock"]);

        Assert.IsNull(placed.Property("GridRow"));
        Assert.IsNotNull(placed.Property("GridColumn"));
        var form = Laid("<GridPanel Name=\"grd\" RowHeights=\"40, *\" ColumnWidths=\"50, *\" />");
        var added = form.AddControl(placed, "ctl", form.Find("grd"));
        added.Set(P.GridColumn, (short)1);
        Assert.AreEqual((50d, 0d), FormLayout.OriginOf(added));
    }
}
