using System.Globalization;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using FormState = RDCore.Forms.Model.WindowState;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// The layout of a form in the format 2026.1: Anchor, Margin and Dock. A place is written as left,top widthxheight, in pixels.
[TestClass]
public sealed class FormLayoutTests
{
    private static FormDefinition Read(string body, string attributes = "Width=\"480\" Height=\"320\"", string root = "Form")
    {
        var read = FormXaml.Read($"<{root} xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" {attributes}>{body}</{root}>");
        Assert.IsEmpty(read.Diagnostics);
        return read.Form!;
    }

    private static FormDefinition Laid(string body, string attributes = "Width=\"480\" Height=\"320\"", string root = "Form")
    {
        var form = Read(body, attributes, root);
        FormLayout.Of(form);
        return form;
    }

    private static void Resize(FormDefinition form, double width, double height) => form.Root.Set(P.Width, width).Set(P.Height, height);

    private static string PlaceOf(ComponentInstance control) =>
        string.Create(CultureInfo.InvariantCulture, $"{control.Get(P.Left)},{control.Get(P.Top)} {control.Get(P.Width)}x{control.Get(P.Height)}");

    private static string PlaceOf(FormDefinition form, string name) => PlaceOf(form.Find(name)!);

    private const string NotesAndOK = """
        <TextBox Name="txtNotes" Left="8" Top="8" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 8, 60" />
        <CommandButton Name="cmdOK" Width="96" Height="32" Anchor="Right, Bottom" Margin="0, 0, 20, 20" />
        """;

    [TestMethod]
    public void AnchoredControls_FollowTheForm_AndComeBackWithIt()
    {
        var form = Laid(NotesAndOK);
        var places = new List<string>();
        foreach (var (width, height) in new[] { (480, 320), (600, 400), (320, 200), (480, 320) })
        {
            Resize(form, width, height);
            places.Add($"{PlaceOf(form, "txtNotes")} | {PlaceOf(form, "cmdOK")}");
        }

        CollectionAssert.AreEqual(new[]
        {
            "8,8 464x252 | 364,268 96x32",
            "8,8 584x332 | 484,348 96x32",
            "8,8 304x132 | 204,148 96x32",
            "8,8 464x252 | 364,268 96x32",
        }, places);
    }

    [TestMethod]
    [DataRow("Anchor=\"Right\" Margin=\"0, 0, 20, 0\"", "364 96, 484 96, -36 96, 364 96", DisplayName = "right")]
    [DataRow("Anchor=\"Left, Right\" Margin=\"8\"", "8 464, 8 584, 8 64, 8 464", DisplayName = "both sides, by the margin")]
    [DataRow("Anchor=\"None\" Left=\"100\"", "100 96, 160 96, -100 96, 100 96", DisplayName = "neither side")]
    [DataRow("Anchor=\"Right\" Left=\"100\" Margin=\"8, 0, 20, 0\"", "100 96, 220 96, -300 96, 100 96", DisplayName = "right, and a Left that wins over the margin")]
    [DataRow("Anchor=\"Left, Right\" Left=\"8\" Width=\"300\" Margin=\"0, 0, 8, 0\"", "8 300, 8 420, 8 0, 8 300", DisplayName = "both sides, and a Width that wins")]
    [DataRow("Left=\"8\" Margin=\"20, 0, 0, 0\"", "8 96, 8 96, 8 96, 8 96", DisplayName = "left, and a Left that wins")]
    [DataRow("Margin=\"20, 0, 0, 0\"", "20 96, 20 96, 20 96, 20 96", DisplayName = "left, by the margin")]
    [DataRow("Anchor=\"Right\" Left=\"100.4\"", "100.4 96, 220 96, -300 96, 100 96", DisplayName = "a fraction of a pixel, until it moves")]
    public void AControl_IsWhereItsAnchorItsMarginAndItsPlaceSay_AtEachWidth(string attributes, string expected)
    {
        var form = Laid($"<CommandButton Name=\"cmd\" {attributes} />");
        var command = form.Find("cmd")!;
        var places = new List<string>();
        foreach (var width in new double[] { 480, 600, 80, 480 })
        {
            form.Root.Set(P.Width, width);
            places.Add(string.Create(CultureInfo.InvariantCulture, $"{command.Get(P.Left)} {command.Get(P.Width)}"));
        }

        Assert.AreEqual(expected, string.Join(", ", places));
    }

    [TestMethod]
    public void AnAnchorSetByCode_MovesNothing_AndMeasuresWhatTheMarginReads()
    {
        var form = Laid("<CommandButton Name=\"cmd\" Left=\"364\" Top=\"268\" />");
        var command = form.Find("cmd")!;

        command.Set(P.Anchor, AnchorSides.Right | AnchorSides.Bottom);

        Assert.AreEqual(("364,268 96x32", "0, 0, 20, 20"), (PlaceOf(command), command.Get(P.Margin).ToString()));
        Resize(form, 600, 400);
        Assert.AreEqual(("484,348 96x32", "0, 0, 20, 20"), (PlaceOf(command), command.Get(P.Margin).ToString()));
    }

    // What code, or a control that sizes itself, does to a control 96 wide at 100 on a form 480 wide, and where it is once the form is 580 wide.
    [TestMethod]
    [DataRow("Right", "Width", 120, "76 120", "176 120")]
    [DataRow("Left, Right", "Width", 120, "100 120", "100 220")]
    [DataRow("None", "Width", 120, "88 120", "138 120")]
    [DataRow("Left", "Width", 120, "100 120", "100 120")]
    [DataRow("Right", "Left", 50, "50 96", "150 96")]
    [DataRow("Left, Right", "Left", 50, "50 96", "50 196")]
    [DataRow("None", "Left", 50, "50 96", "100 96")]
    public void APlaceOrASizeSetByCode_IsKept_AndTheControlIsHeldFromThere(string anchor, string property, double value, string then, string wider)
    {
        var form = Laid($"<CommandButton Name=\"cmd\" Left=\"100\" Width=\"96\" Anchor=\"{anchor}\" />");
        var command = form.Find("cmd")!;
        string Across() => string.Create(CultureInfo.InvariantCulture, $"{command.Get(P.Left)} {command.Get(P.Width)}");

        command.Set((PropertyDefinition<double>)command.Class.Property(property)!, value);

        Assert.AreEqual(then, Across());
        form.Root.Set(P.Width, 580d);
        Assert.AreEqual(wider, Across());
    }

    [TestMethod]
    public void AMarginSetByCode_MovesTheControlToIt_ButNotFromALeftThatWasSet()
    {
        var form = Laid("""
            <CommandButton Name="cmdFar" Left="100" Top="8" Anchor="Top, Right" />
            <CommandButton Name="cmdPlaced" Left="100" Top="8" />
            <CommandButton Name="cmdFree" />
            """);

        foreach (var name in new[] { "cmdFar", "cmdPlaced", "cmdFree" })
            form.Find(name)!.Set(P.Margin, new ControlMargin(12, 12, 12, 12));

        Assert.AreEqual("372,8 96x32 | 100,8 96x32 | 12,12 96x32",
            string.Join(" | ", PlaceOf(form, "cmdFar"), PlaceOf(form, "cmdPlaced"), PlaceOf(form, "cmdFree")));
    }

    private static readonly ControlMargin Two = new(2, 2, 2, 2);
    private const AnchorSides AllSides = AnchorSides.Left | AnchorSides.Top | AnchorSides.Right | AnchorSides.Bottom;

    // A margin moves the near side too, unless the document or code says where the control is: an Anchor set by code says nothing of that.
    [TestMethod]
    public void AMarginSetAfterAnAnchor_MovesEverySide_ButALeftAndATopThatWereGiven()
    {
        var form = Laid("""
            <CommandButton Name="cmdFree" />
            <CommandButton Name="cmdWritten" Left="100" Top="8" />
            <CommandButton Name="cmdSet" />
            """);
        form.Find("cmdSet")!.Set(P.Left, 50d);

        foreach (var name in new[] { "cmdFree", "cmdWritten", "cmdSet" })
            form.Find(name)!.Set(P.Anchor, AllSides).Set(P.Margin, Two);

        string Places() => string.Join(" | ", PlaceOf(form, "cmdFree"), PlaceOf(form, "cmdWritten"), PlaceOf(form, "cmdSet"));
        Assert.AreEqual("2,2 476x316 | 100,8 378x310 | 50,2 428x316", Places());
        Resize(form, 500, 330);
        Assert.AreEqual("2,2 496x326 | 100,8 398x320 | 50,2 448x326", Places());
    }

    // Code that sets cmd.Margin.Right sets the four distances that the margin reads, with another right one.
    [TestMethod]
    public void OneSideOfAMarginSetAfterAnAnchor_LeavesTheOthersWhereTheyAre()
    {
        var form = Laid(NotesAndOK);
        var command = form.Find("cmdOK")!;

        command.Set(P.Anchor, AllSides);
        Assert.AreEqual(("364,268 96x32", "364, 268, 20, 20"), (PlaceOf(command), command.Get(P.Margin).ToString()));
        command.Set(P.Margin, command.Get(P.Margin) with { Right = 40 });
        Assert.AreEqual("364,268 76x32", PlaceOf(command));
        command.Set(P.Margin, command.Get(P.Margin) with { Left = 300 });
        Assert.AreEqual("300,268 140x32", PlaceOf(command));
    }

    [TestMethod]
    public void AnAnchorSetByCode_KeepsTheDistancesFromTheRoom_AsANeighbourIsDocked()
    {
        var form = Laid("<PictureBox Name=\"picTools\" Height=\"40\" Dock=\"Top\" Visible=\"False\" /><CommandButton Name=\"cmd\" />");

        form.Find("cmd")!.Set(P.Anchor, AnchorSides.Left | AnchorSides.Top | AnchorSides.Right);
        form.Find("picTools")!.Set(P.Visible, true);

        Assert.AreEqual("0,40 96x32", PlaceOf(form, "cmd"));
    }

    // Undocking a control and giving it another container leave it where it is, and give it no Left of its own.
    [TestMethod]
    public void AMarginSetAfterADockOrAContainer_MovesAControlThatWasGivenNoLeft()
    {
        var form = Laid("""
            <PictureBox Name="picTools" Height="40" Dock="Right" Width="60" />
            <StackPanel Name="stk" Width="200"><CommandButton Name="cmdFirst" /><CommandButton Name="cmd" /></StackPanel>
            <CommandButton Name="cmdWritten" Left="30" Top="50" />
            <PictureBox Name="pic" Left="300" Top="60" />
            """);

        form.Find("picTools")!.Set(P.Dock, DockSide.None);
        form.SetContainer(form.Find("cmd")!, form.Root);
        form.SetContainer(form.Find("cmdWritten")!, form.Find("pic"));
        string Places() => string.Join(" | ", new[] { "picTools", "cmd", "cmdWritten" }.Select(name =>
            string.Create(CultureInfo.InvariantCulture, $"{form.Find(name)!.Get(P.Left)},{form.Find(name)!.Get(P.Top)}")));
        Assert.AreEqual("420,0 | 0,32 | 30,50", Places());

        foreach (var name in new[] { "picTools", "cmd", "cmdWritten" })
            form.Find(name)!.Set(P.Margin, Two);
        Assert.AreEqual("2,2 | 2,2 | 30,50", Places());
    }

    private const string Bars = """
        <PictureBox Name="picTools" Height="40" Dock="Top" />
        <StatusBar Name="bar" />
        """;

    [TestMethod]
    public void DockedNeighbours_TakeTheirRoom_AndLeaveALeftAndATopAlone()
    {
        var form = Laid(Bars + NotesAndOK + "<PictureBox Name=\"picBelow\" Top=\"48\" />");

        Assert.AreEqual("0,0 480x40 | 0,296 480x24 | 8,8 464x228 | 364,244 96x32 | 48", string.Join(" | ", PlaceOf(form, "picTools"), PlaceOf(form, "bar"),
            PlaceOf(form, "txtNotes"), PlaceOf(form, "cmdOK"), form.Find("picBelow")!.Get(P.Top)));
        // A hidden one takes no room, and has its place again as it is shown, whatever the form's size became.
        form.Find("bar")!.Set(P.Visible, false);
        Assert.AreEqual("8,8 464x252", PlaceOf(form, "txtNotes"));
        Resize(form, 600, 400);
        form.Find("bar")!.Set(P.Visible, true);
        Assert.AreEqual("0,376 600x24 | 8,8 584x308", $"{PlaceOf(form, "bar")} | {PlaceOf(form, "txtNotes")}");
        // Its thickness is its own.
        form.Find("bar")!.Set(P.Height, 34d);
        Assert.AreEqual("0,366 600x34 | 8,8 584x298", $"{PlaceOf(form, "bar")} | {PlaceOf(form, "txtNotes")}");
    }

    [TestMethod]
    public void TheFirstDockedControl_IsTheOutermost_AndAControlHeldToNoSide_IsInTheMiddleOfTheRoom()
    {
        var form = Laid("""
            <PictureBox Name="picSide" Width="100" Dock="Left" />
            <PictureBox Name="picTop" Height="40" Dock="Top" />
            <PictureBox Name="picInner" Width="30" Dock="Left" />
            <CommandButton Name="cmd" Anchor="Top" />
            """);

        Assert.AreEqual("0,0 100x320 | 100,0 380x40 | 100,40 30x280 | 257,40 96x32",
            string.Join(" | ", new[] { "picSide", "picTop", "picInner", "cmd" }.Select(name => PlaceOf(form, name))));
        form = Laid("<PictureBox Name=\"picSide\" Width=\"100\" Dock=\"Left\" /><CommandButton Name=\"cmd\" Anchor=\"None\" />");
        Assert.AreEqual(242d, form.Find("cmd")!.Get(P.Left));
    }

    [TestMethod]
    public void ADockedControl_RefusesThePlaceItsEdgeGivesIt_AndStaysThereAsItIsUndocked()
    {
        var form = Laid(Bars + "<CommandButton Name=\"cmd\" Left=\"8\" Top=\"8\" Width=\"60\" Height=\"32\" Anchor=\"Bottom, Right\" />");
        var command = form.Find("cmd")!;

        command.Set(P.Dock, DockSide.Right);

        Assert.AreEqual("420,40 60x256", PlaceOf(command));
        foreach (var refused in new[] { P.Top, P.Height })
            Assert.AreEqual(387, Assert.ThrowsExactly<FormErrorException>(() => RunTime.Assign(command, refused, 1d, onAVisualBasic6Form: false)).Error.Number);
        RunTime.Assign(command, P.Left, 1d, onAVisualBasic6Form: false);
        Assert.AreEqual(420d, command.Get(P.Left));

        command.Set(P.Dock, DockSide.None);
        Assert.AreEqual("420,40 60x256", PlaceOf(command));
        Resize(form, 500, 330);
        Assert.AreEqual("440,50 60x256", PlaceOf(command));
    }

    // Docked by its document: its own Left, Top and Margin do not place it as code undocks it.
    [TestMethod]
    [DataRow("Height=\"40\" Dock=\"Top\"", "0,0 480x40", "0,0 480x30")]
    [DataRow("Height=\"40\" Dock=\"Top\" Visible=\"False\"", "0,0 96x40", "0,0 480x30")]
    [DataRow("Width=\"100\" Dock=\"Left\" Anchor=\"Top, Right\" Margin=\"0, 0, 20, 0\"", "0,0 100x320", "0,0 480x30")]
    public void AControlItsDocumentDocks_StaysThereAsItIsUndocked(string attributes, string expected, string neighbour)
    {
        var form = Laid($"<PictureBox Name=\"picTools\" {attributes} /><PictureBox Name=\"picAddress\" Height=\"30\" Dock=\"Top\" />");

        form.Find("picTools")!.Set(P.Dock, DockSide.None);

        Assert.AreEqual($"{expected} | {neighbour}", $"{PlaceOf(form, "picTools")} | {PlaceOf(form, "picAddress")}");
    }

    [TestMethod]
    public void ALeftSetByCode_WhereTheMarginHadPutTheControl_IsKeptBesideANewNeighbour()
    {
        var form = Laid("<CommandButton Name=\"cmdSet\" /><CommandButton Name=\"cmdFree\" /><PictureBox Name=\"picSide\" Width=\"100\" Dock=\"Left\" Visible=\"False\" />");

        form.Find("cmdSet")!.Set(P.Left, 0d);
        form.Find("picSide")!.Set(P.Visible, true);

        Assert.AreEqual("0 | 100", $"{form.Find("cmdSet")!.Get(P.Left)} | {form.Find("cmdFree")!.Get(P.Left)}");
    }

    [TestMethod]
    public void ASize_StopsAt0_AndOddSizes_LeaveNoDrift()
    {
        var form = Laid(NotesAndOK + "<CommandButton Name=\"cmdMiddle\" Left=\"100\" Top=\"50\" Anchor=\"None\" />");
        string Places() => string.Join(" | ", new[] { "txtNotes", "cmdOK", "cmdMiddle" }.Select(name => PlaceOf(form, name)));
        var before = Places();

        Resize(form, 10, 10);
        Assert.AreEqual("8,8 0x0", PlaceOf(form, "txtNotes"));
        for (var i = 0; i < 1000; i++)
            Resize(form, 1 + i * 37 % 911 + i % 3 / 3d, 1 + i * 53 % 701 + i % 7 / 7d);
        Resize(form, 480, 320);

        Assert.AreEqual(before, Places());
    }

    // A handler that a layout calls, as a PictureBox's Resize: it moves a control, adds one and removes one, and reads final places in between.
    [TestMethod]
    public void AHandlerThatChangesTheFormWhileItIsLaidOut_ReadsAndLeavesFinalPlaces()
    {
        var form = Laid("""
            <PictureBox Name="picFirst" Left="0" Top="0" Height="10" Anchor="Left, Top, Right" />
            <CommandButton Name="cmdOK" Width="96" Anchor="Top, Right" Margin="0, 0, 20, 0" />
            <CommandButton Name="cmdLast" Width="96" Anchor="Top, Right" Margin="0, 0, 20, 0" />
            """);
        var old = form.AddControl("RDForms.CommandButton", "cmdOld");
        var read = new List<string>();
        form.Find("picFirst")!.PropertyChanged += (_, e) =>
        {
            if (e.Property != P.Width)
                return;
            read.Add(PlaceOf(form, "picFirst"));
            if (form.Find("bar") is not null)
                return;
            form.Find("cmdOK")!.Set(P.Width, 50d);
            read.Add(PlaceOf(form, "cmdOK"));
            form.RemoveControl(old);
            var bar = form.AddControl("RDForms.StatusBar", "bar");
            bar.Set(P.Dock, DockSide.Right).Set(P.Visible, true);
            read.Add(PlaceOf(form, "cmdOK"));
        };

        form.Root.Set(P.Width, 580d);

        // The bar is 80 wide: the box is laid out again beside it.
        CollectionAssert.AreEqual(new[] { "0,0 580x10", "510,0 50x32", "0,0 500x10", "430,0 50x32" }, read);
        Assert.AreEqual("0,0 500x10 | 430,0 50x32 | 384,0 96x32 | 500,0 80x320",
            string.Join(" | ", new[] { "picFirst", "cmdOK", "cmdLast", "bar" }.Select(name => PlaceOf(form, name))));
    }

    [TestMethod]
    public void AHandlersError_LeavesTheRestToTheNextChange()
    {
        var form = Laid("<PictureBox Name=\"pic\" Left=\"0\" Anchor=\"Left, Right\" /><CommandButton Name=\"cmd\" Anchor=\"Right\" />");
        var isFailing = true;
        form.Find("pic")!.PropertyChanged += (_, _) =>
        {
            if (isFailing)
                throw new InvalidOperationException();
        };

        Assert.ThrowsExactly<InvalidOperationException>(() => form.Root.Set(P.Width, 580d));
        isFailing = false;
        form.Root.Set(P.Height, 321d);

        Assert.AreEqual(484d, form.Find("cmd")!.Get(P.Left));
    }

    // What the drawing says is inside a Frame: 2 pixels of edge, and a caption that is as high as it has letters.
    private static LayoutArea? InsideOf(ComponentInstance container) => container.Class == ComponentClasses.Frame
        ? new LayoutArea(2, container.Get(P.Caption).Length, container.Get(P.Width) - 4, container.Get(P.Height) - 2 - container.Get(P.Caption).Length)
        : null;

    [TestMethod]
    public void AContainersInside_IsAskedOnceItIsSized_AndAgainAsItsEdgesChange()
    {
        var form = Read("""
            <Frame Name="fra" Left="8" Top="8" Caption="0123456789" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 8, 8">
              <PictureBox Name="pic" Left="10" Top="20" Anchor="Left, Top, Right" Margin="0, 0, 10, 0">
                <CommandButton Name="cmd" Anchor="Right, Bottom" />
              </PictureBox>
              <Label Name="lbl" />
              <Label Name="lblPlaced" Left="0" Top="0" />
            </Frame>
            """);
        FormLayout.Of(form, InsideOf);

        // The Frame is 464 wide, its inside 2 to 462; the box's inside is 2 pixels of border on each side less.
        Assert.AreEqual("8,8 464x304 | 10,20 442x96 | 342,60 96x32 | 2,10 96x24 | 0,0 96x24",
            string.Join(" | ", new[] { "fra", "pic", "cmd", "lbl", "lblPlaced" }.Select(name => PlaceOf(form, name))));
        form.Root.Set(P.Width, 580d);
        Assert.AreEqual("10,20 542x96 | 442,60 96x32", $"{PlaceOf(form, "pic")} | {PlaceOf(form, "cmd")}");
        form.Find("fra")!.Set(P.Caption, "01234");
        Assert.AreEqual("2,5 96x24", PlaceOf(form, "lbl"));
        form.Find("pic")!.Set(P.BorderStyle, BorderStyle.None);
        Assert.AreEqual("446,64 96x32", PlaceOf(form, "cmd"));
    }

    [TestMethod]
    public void APageAndTheAreaAFormScrolls_AreLaidOutAsAForm()
    {
        var form = Laid("""
            <MultiPage Name="mlt" Left="0" Top="0" Width="240" Height="160" Anchor="Left, Top, Right">
              <Page Name="pag"><CommandButton Name="cmd" Anchor="Right, Bottom" /></Page>
            </MultiPage>
            """);
        Assert.AreEqual("144,128 96x32", PlaceOf(form, "cmd"));
        form.Root.Set(P.Width, 600d);
        Assert.AreEqual("264,128 96x32", PlaceOf(form, "cmd"));

        form.Root.Set(P.ScrollWidth, 1000d);
        Assert.AreEqual("664,128 96x32", PlaceOf(form, "cmd"));
    }

    [TestMethod]
    public void AControlMovedToAnotherContainer_KeepsItsPlaceAndSize_AndIsHeldThere()
    {
        var form = Laid("""
            <PictureBox Name="picTools" Height="40" Dock="Top" />
            <CommandButton Name="cmd" Left="30" Top="50" Anchor="Right, Bottom" />
            <PictureBox Name="pic" Left="0" Top="60" Width="200" Height="200" BorderStyle="None" />
            """);
        var (command, box) = (form.Find("cmd")!, form.Find("pic")!);

        form.SetContainer(command, box);
        Assert.AreEqual("30,50 96x32", PlaceOf(command));
        box.Set(P.Width, 220d).Set(P.Height, 210d);
        Assert.AreEqual("50,60 96x32", PlaceOf(command));

        // A docked one leaves its room, and takes some of its new container's.
        form.SetContainer(form.Find("picTools")!, box);
        Assert.AreEqual("0,0 220x40", PlaceOf(form, "picTools"));
    }

    [TestMethod]
    public void AControlThatCodeLoads_IsHeldAsTheOneItIsCopiedFrom()
    {
        var form = Laid("<CommandButton Name=\"cmd\" Index=\"0\" Anchor=\"Right\" Margin=\"0, 0, 20, 0\" />");
        form.Root.Set(P.Width, 500d);

        form.ArrayOf("cmd")!.Load(1);
        form.Root.Set(P.Width, 600d);

        Assert.AreEqual(484d, form.Find("cmd", 1)!.Get(P.Left));
    }

    [TestMethod]
    public void AMinimisedForm_IsNotLaidOut()
    {
        var form = Laid(NotesAndOK);
        FormLayout.Of(form)!.Together(() =>
        {
            form.Root.Set(P.WindowState, FormState.Minimized);
            Resize(form, 0, 0);
        });
        Assert.AreEqual("8,8 464x252", PlaceOf(form, "txtNotes"));

        // What code does meanwhile is measured on the form as it was.
        form.Find("cmdOK")!.Set(P.Width, 120d);
        FormLayout.Of(form)!.Together(() =>
        {
            form.Root.Set(P.WindowState, FormState.Normal);
            Resize(form, 600, 400);
        });

        Assert.AreEqual("8,8 584x332 | 460,348 120x32", $"{PlaceOf(form, "txtNotes")} | {PlaceOf(form, "cmdOK")}");
    }

    [TestMethod]
    public void ABoxOfAnMDIForm_IsDockedToTheTop_AndStaysDocked()
    {
        var form = Laid("<PictureBox Name=\"pic\" Height=\"40\" />", root: "MDIForm");
        var box = form.Find("pic")!;
        Assert.AreEqual((DockSide.Top, "0,0 480x40"), (box.Get(P.Dock), PlaceOf(box)));

        box.Set(P.Dock, DockSide.None);
        Assert.AreEqual(DockSide.Top, box.Get(P.Dock));
        box.Set(P.Dock, DockSide.Bottom);
        Assert.AreEqual("0,280 480x40", PlaceOf(box));
    }

    [TestMethod]
    [DataRow("Anchor", "left , BOTTOM", "Left, Bottom")]
    [DataRow("Anchor", "None", "None")]
    [DataRow("Margin", "8", "8")]
    [DataRow("Margin", "8,8,8,8", "8")]
    [DataRow("Margin", " 1, 2.5, -3 ,4", "1, 2.5, -3, 4")]
    [DataRow("Dock", "right", "Right")]
    [DataRow("Anchor", "Middle", null)]
    [DataRow("Anchor", "Left,", null)]
    [DataRow("Margin", "8, 8", null)]
    [DataRow("Margin", "8, 8, 8, NaN", null)]
    public void ADocumentsText_IsReadAndWritten_OrRefusedWithAReason(string property, string text, string? written)
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\"><Label Name=\"lbl\" {property}=\"{text}\" /></Form>");
        var label = read.Form!.Find("lbl")!;
        var definition = label.Class.Property(property)!;

        Assert.AreEqual(written is null ? 1 : 0, read.Diagnostics.Count);
        Assert.AreEqual(written is null, definition.RefusalOf(text) is { Length: > 0 });
        if (written is not null)
            StringAssert.Contains(FormXaml.Write(read.Form!), $" {property}=\"{written}\"");
        else
            Assert.IsFalse(label.IsSet(definition));
    }

    // What lays a form out is in its format: the new names in a former document, and Align in one of 2026.1, are kept as names that mean nothing there.
    [TestMethod]
    [DataRow("2026.1", "Align")]
    [DataRow("former", "Anchor")]
    [DataRow("former", "Margin")]
    [DataRow("former", "Dock")]
    public void ADocument_TakesTheNamesOfItsFormat(string format, string property)
    {
        var root = format == "former" ? $"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\"" : $"<Form xmlns=\"{FormXaml.Namespace2026_1}\"";
        var read = FormXaml.Read($"{root} Name=\"F\"><PictureBox Name=\"pic\" {property}=\"None\" /></Form>");

        var box = read.Form!.Find("pic")!;
        Assert.AreEqual((1, property), (read.Diagnostics.Count, box.UnmodelledProperties.Single().Name));
        Assert.IsFalse(box.IsSet(box.Class.Property(property)!));
    }

    // Code names an edge the same on a form of any format. On a former one, and on one of VB6's, AlignLayout docks: the last box is the outermost.
    [TestMethod]
    [DataRow(FormFormat.Former)]
    [DataRow(FormFormat.VB6)]
    public void OnAFormOfAnotherFormat_DockIsAlign_AndNothingElseIsHeld(FormFormat format)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "F").Set(P.Width, 480d).Set(P.Height, 320d);
        root.Format = format;
        foreach (var name in new[] { "picOne", "picTwo" })
        {
            var box = new ComponentInstance(ComponentClasses.PictureBox, name).Set(P.Height, 40d).Set(P.Align, Align.Top);
            box.SetContainer(root);
        }
        var command = new ComponentInstance(ComponentClasses.CommandButton, "cmd").Set(P.Left, 8d).Set(P.Width, 96d);
        command.SetContainer(root);
        var form = new FormDefinition(root);
        Assert.IsNull(FormLayout.Of(form));
        AlignLayout.Of(form);

        Assert.AreEqual("0,40 480x40 | 0,0 480x40", $"{PlaceOf(form, "picOne")} | {PlaceOf(form, "picTwo")}");
        RunTime.Assign(form.Find("picOne")!, P.Dock, DockSide.Bottom, onAVisualBasic6Form: false);
        Assert.AreEqual((Align.Bottom, DockSide.Bottom, "0,280 480x40"), (form.Find("picOne")!.Get(P.Align), form.Find("picOne")!.Get(P.Dock), PlaceOf(form, "picOne")));
        foreach (var (property, value) in new (PropertyDefinition, object)[]
                 {
                     (P.Dock, DockSide.Top), (P.Anchor, AnchorSides.Right), (P.Margin, new ControlMargin(1, 1, 1, 1)),
                 })
        {
            var refused = Assert.ThrowsExactly<FormErrorException>(() => RunTime.Assign(command, property, value, onAVisualBasic6Form: false));
            Assert.AreEqual(380, refused.Error.Number, property.Name);
        }
        form.Root.Set(P.Width, 600d);
        Assert.AreEqual((8d, 96d), (command.Get(P.Left), command.Get(P.Width)));
    }

    // A UserControl's own members win: a placed one has no layout property of their names, and a document's value is the UserControl's.
    [TestMethod]
    public void AUserControlsOwnMargin_IsNotTheOneThatPlacesIt()
    {
        var gauge = new FormDefinition(new ComponentInstance(ComponentClasses.UserControl, "Gauge"));
        var placed = UserControlClasses.Of(gauge, "Project1", members: ["margin", "Value"]);
        Assert.AreEqual((false, true, true), (placed.Has(P.Margin), placed.Has(P.Anchor), placed.Has(P.Dock)));

        var form = Read("<PictureBox Name=\"pic\" Height=\"40\" Dock=\"Top\" />");
        var control = new ComponentInstance(placed, "Gauge1").Set(P.Width, 50d).Set(P.Height, 50d).Set(P.Anchor, AnchorSides.Right);
        control.SetContainer(form.Root);
        FormLayout.Of(form);
        Assert.AreEqual("430,155 50x50", PlaceOf(control));

        // So is the Margin of a VB6 form's control, which its property bag gives the UserControl.
        var file = string.Join("\r\n", "VERSION 5.00", "Begin VB.Form Form1", "   ClientWidth = 3000", "   ClientHeight = 3000", "   Begin VB.CommandButton Command1",
            "      Margin = 5", "   End", "End", "Attribute VB_Name = \"Form1\"");
        var command = VB6FormReader.Read(file).Form!.Find("Command1")!;
        Assert.AreEqual(("Margin", false), (command.UnmodelledProperties.Single().Name, command.IsSet(P.Margin)));
    }
}
