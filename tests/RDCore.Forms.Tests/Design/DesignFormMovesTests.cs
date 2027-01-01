using System.Globalization;
using Avalonia;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class DesignFormMovesTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    // Each way that a container places a control, and each way that a control is held: a stack (panel 0), a wrap of two lines, cells, a dock (panel 1), a form with
    // cells of its own in a Frame, and a stack in a stack in a Frame (panels 2 and 3).
    private const string Document = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Width="700" Height="600">
          <CommandButton Name="cmdFree" Left="16" Top="152" Width="96" Height="32" />
          <TextBox Name="txtWide" Left="16" Top="560" Height="24" Anchor="Left, Top, Right" Margin="0,0,40,0" />
          <CheckBox Name="chkRight" Top="500" Width="96" Height="24" Anchor="Top, Right" Margin="0,0,12,0" />
          <StackPanel Left="176" Top="16" Width="136" Height="184" Padding="8" Spacing="8">
            <CommandButton Name="cmdOK" Width="96" Height="32" />
            <CommandButton Name="cmdCancel" Height="32" Anchor="Left, Right" />
            <ListBox Name="lstHelp" Width="96" Height="40" Margin="4,0,0,2" />
          </StackPanel>
          <WrapPanel Name="wrap" Left="328" Top="16" Width="296" Height="120" Padding="8" Spacing="8">
            <CommandButton Name="cmdRed" Width="72" Height="24" />
            <CommandButton Name="cmdOrange" Width="96" Height="24" />
            <CommandButton Name="cmdBlue" Width="72" Height="30" />
            <CommandButton Name="cmdGreen" Width="80" Height="24" />
            <CommandButton Name="cmdYellow" Width="104" Height="24" />
          </WrapPanel>
          <GridPanel Name="grid" Left="16" Top="240" Width="296" Height="176" Padding="8" RowHeights="*, *" ColumnWidths="96, *">
            <Label Name="lblName" Left="8" Top="8" Width="72" Height="16" />
            <TextBox Name="txtName" GridColumn="1" Left="8" Top="8" Width="120" Height="24" />
            <Label Name="lblCity" GridRow="1" Left="8" Top="8" Width="72" Height="16" />
          </GridPanel>
          <DockPanel Left="328" Top="152" Width="296" Height="264">
            <Label Name="lblTitle" Dock="Top" Width="120" Height="32" />
            <ListBox Name="lstPlaces" Dock="Left" Width="88" Height="96" IntegralHeight="False" />
            <CommandButton Name="cmdMiddle" Left="120" Top="64" Width="96" Height="32" />
          </DockPanel>
          <Frame Name="fraNested" Caption="Nested" Left="16" Top="430" Width="660" Height="60">
            <StackPanel Orientation="Horizontal" Left="4" Top="4" Width="584" Height="50" Spacing="8">
              <StackPanel Width="240" Height="46" Spacing="2">
                <CommandButton Name="cmdInner" Width="96" Height="20" />
              </StackPanel>
              <CommandButton Name="cmdOuter" Width="96" Height="32" />
            </StackPanel>
          </Frame>
          <StatusBar Name="bar" Height="20" />
        </Form>
        """;

    private static readonly string[] Dragged =
        ["cmdFree", "txtWide", "chkRight", "cmdOK", "cmdCancel", "lstHelp", "cmdBlue", "txtName", "lblTitle", "lstPlaces", "cmdMiddle", "cmdInner", "wrap", "fraNested", "#0", "#3"];

    private static readonly string?[] Containers = [null, "wrap", "grid", "fraNested", "#0", "#1", "#2", "#3"];

    private static DesignControl? Of(string? name) =>
        name is null ? null : name[0] == '#' ? DesignControl.OfPanel(int.Parse(name[1..], CultureInfo.InvariantCulture)) : new(name, null);

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        foreach (var change in edit.Edits.Reverse())
            text = text.Remove(change.Offset, change.Length).Insert(change.Offset, change.Text);
        return text;
    }

    private static T With<T>(string document, Func<DesignForm, T> ask) => UI.Run(() =>
    {
        using var design = new DesignForm();
        design.Read(document);
        return ask(design);
    });

    // A panel without a name is found again by what it holds, as its number can be another one after an edit.
    private static string KeyOf(DesignPlace place) => place.Name is null ? "" : place.Name.Length > 0 ? place.Name : place.Label!;

    // The picture draws the same box: DesignFormPanelTests.
    [TestMethod]
    [DataRow("", 184)]
    [DataRow("<StatusBar Name='bar' Height='24' />", 160, DisplayName = "above a StatusBar")]
    public void AnEmptyLastRow_TakesTheMouse_WhereItIsDrawn(string bar, double top)
    {
        var document = $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"300\" Height=\"200\"><GridPanel Anchor=\"Left, Top, Right, Bottom\" RowHeights=\"*, Auto\" />{bar}</Form>";
        var (form, slots) = With(document, design => (design.Places[0], design.Drop(document, null, null, [], "TextBox", English).Slots));
        var expected = new Rect(form.Bounds.X, form.Bounds.Y + top, 300, 16);

        // What is below the last row is its own too.
        Assert.AreEqual((expected, expected.WithHeight(200 - top)), (form.Cells[1], slots.Single(slot => slot.Number == 1).Zone));
        // It lies over the end of the row before it, and the first slot that has the mouse is meant.
        Assert.AreEqual(1, slots.First(slot => slot.Zone.Contains(expected.Center)).Number);
    }

    private static bool IsNear(Rect one, Rect other) => Math.Abs(one.X - other.X) < 0.01 && Math.Abs(one.Y - other.Y) < 0.01
        && Math.Abs(one.Width - other.Width) < 0.01 && Math.Abs(one.Height - other.Height) < 0.01;

    [TestMethod]
    public void EverySlot_ShowsWhatItsEditGives()
    {
        var wrong = new List<string>();
        var seen = new HashSet<(string?, bool)>();
        UI.Run(() =>
        {
            using var design = new DesignForm();
            using var after = new DesignForm();
            foreach (var name in Dragged)
            {
                foreach (var into in Containers)
                {
                    design.Read(Document);
                    IReadOnlyList<DesignControl> controls = [Of(name)!];
                    var drop = design.Drop(Document, Of(into), null, controls, null, English);
                    var client = design.Places.Single(p => p.Control == Of(into)).Client ?? design.Places[0].Bounds;
                    foreach (var slot in drop.Slots)
                    {
                        // The rows that a list shows of a height it has not had yet are known once it is drawn.
                        if (name == "lstHelp" && into == "#1" && slot.Number is (2 or 3))
                            continue;
                        // Somewhere that no control is now.
                        var at = slot.Zone.Position + new Point(3, 2);
                        var edit = design.Move(Document, controls, Of(into), null, slot.Number, at.X, at.Y, English);
                        var text = Applied(Document, edit);
                        after.Read(text);
                        var lands = after.Places.Single(p => p.Control == edit.Select[0]);
                        var expected = slot.IsFree ? new Rect(at, slot.Place[0].Bounds.Size) : slot.Place[0].Bounds;
                        if (!IsNear(expected, lands.Bounds))
                            wrong.Add($"{name} to {into ?? "form"} {slot.Number}: {expected} and not {lands.Bounds}");
                        if (KeyOf(lands) != KeyOf(design.Places.Single(p => p.Control == controls[0])))
                            wrong.Add($"{name} to {into ?? "form"} {slot.Number}: selects {lands}");
                        if (!client.Inflate(0.01).Contains(slot.Zone))
                            wrong.Add($"{name} to {into ?? "form"} {slot.Number}: {slot.Zone} is not in {client}");
                        if (!slot.IsFree)
                        {
                            foreach (var other in design.Places.Where(p => p.Parent == Of(into) && p.Control is not null && p.Control != controls[0]))
                            {
                                var goes = slot.Moves.FirstOrDefault(m => m.Control == other.Control)?.Bounds ?? other.Bounds;
                                var key = KeyOf(other);
                                // A panel whose first controls change has another label.
                                if (key.Length > 0 && key[0] != '(' && after.Places.Single(p => KeyOf(p) == key).Bounds is var now && !IsNear(goes, now))
                                    wrong.Add($"{name} to {into ?? "form"} {slot.Number}: {key} at {goes} and not {now}");
                            }
                        }
                        seen.Add((into, slot.IsFree));
                    }
                }
            }
        });

        Assert.AreEqual("", string.Join(Environment.NewLine, wrong));
        // Every container has a slot, and the ones that place their controls one that is not free.
        Assert.IsTrue(Containers.All(into => seen.Any(s => s.Item1 == into)));
        Assert.IsTrue(new[] { "wrap", "#0", "#1", "#2", "#3" }.All(into => seen.Contains((into, false))));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("wrap")]
    [DataRow("grid")]
    [DataRow("fraNested")]
    [DataRow("#0")]
    [DataRow("#1")]
    public void TheZones_CoverTheContainer(string? into)
    {
        var (slots, place) = With(Document, design => (design.Drop(Document, Of(into), null, [], "TextBox", English).Slots, design.Places.Single(p => p.Control == Of(into))));
        var client = place.Client ?? place.Bounds;

        for (var x = client.X + 0.5; x < client.Right; x += 4)
        {
            for (var y = client.Y + 0.5; y < client.Bottom; y += 4)
                Assert.IsTrue(slots.Any(slot => slot.Zone.Contains(new Point(x, y))), $"{x}, {y}");
        }
    }

    [TestMethod]
    public void AToolDraggedIn_IsAChildInTheSlot()
    {
        var wrong = new List<string>();
        UI.Run(() =>
        {
            using var design = new DesignForm();
            using var after = new DesignForm();
            foreach (var into in Containers)
            {
                foreach (var tool in new[] { "TextBox", "StackPanel", "MultiPage" })
                {
                    design.Read(Document);
                    foreach (var slot in design.Drop(Document, Of(into), null, [], tool, English).Slots)
                    {
                        var at = slot.Zone.Position + new Point(3, 2);
                        var edit = design.Add(Document, tool, Of(into), null, slot.Number, at.X, at.Y, null, null, English);
                        after.Read(Applied(Document, edit));
                        var lands = after.Places.Single(p => p.Control == edit.Select[0]);
                        if (lands.ClassName != tool || !IsNear(slot.IsFree ? new(at, lands.Bounds.Size) : slot.Place[0].Bounds, lands.Bounds))
                            wrong.Add($"{tool} to {into ?? "form"} {slot.Number}: {lands.ClassName} {lands.Bounds}");
                    }
                }
            }
        });

        Assert.AreEqual("", string.Join(Environment.NewLine, wrong));
    }

    // Drawn as a rectangle, or added with no mouse: no slot is asked for.
    [TestMethod]
    [DataRow(null, null, "bar", 340d, 170d, 61d, 33d, DisplayName = "on the form, over a panel")]
    [DataRow("fraNested", "fraNested", null, 340d, 450d, 61d, 33d, DisplayName = "in a Frame")]
    [DataRow("grid", "grid", "lblCity", 130d, 340d, 61d, 33d, DisplayName = "in the cell it is over")]
    [DataRow("#1", "#1", "cmdMiddle", 430d, 300d, 61d, 33d, DisplayName = "in a dock, undocked")]
    [DataRow("#0", "#0", "lstHelp", 184d, 144d, 61d, 33d, DisplayName = "last in a stack")]
    public void AToolWithNoSlot_IsWhereItIsDrawn_OnTop(string? into, string? parent, string? after, double left, double top, double width, double height)
    {
        var (place, before) = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Document);
            var edit = design.Add(Document, "TextBox", Of(into), null, null, left, top, width, height, English);
            design.Read(Applied(Document, edit));
            var at = design.Places.Select(p => p.Control).ToList().IndexOf(edit.Select[0]);
            return (design.Places[at], design.Places.Take(at).Last(p => p.Parent == design.Places[at].Parent && p.Name is not null));
        });

        Assert.AreEqual((new Rect(left, top, width, height), Of(parent)), (place.Bounds, place.Parent));
        Assert.AreEqual(into == "grid" ? 3 : (int?)null, place.Cell);
        if (after is not null)
            Assert.AreEqual(after, before.Name);
    }

    private static string Form(string inner) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"f\" Width=\"400\" Height=\"300\">\n{inner}\n</Form>\n";

    private const string Two = """
          <!-- above -->
          <TextBox
              TabIndex="3" Name="a"
              Left="8" Top="200" Width="50"
              Height="20">
            <TextBox.Text>one
          two</TextBox.Text>
          </TextBox>   <!-- beside -->
          <StackPanel Height="90" Width="100">
            <Label Name="b" Height="20" /> <!-- b's -->
            <Label Name="c" Height="20" />
          </StackPanel>
        """;

    // The text around a control is the user's: only its lines move, with the comment beside them, and only what places it changes.
    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void AMove_KeepsTheTextOfTheControl(string newLine)
    {
        const string into = """
              <!-- above -->
              <StackPanel Height="90" Width="100">
                <Label Name="b" Height="20" /> <!-- b's -->
                <TextBox
                    TabIndex="3" Name="a" Width="50"
                    Height="20">
                  <TextBox.Text>one
              two</TextBox.Text>
                </TextBox>   <!-- beside -->
                <Label Name="c" Height="20" />
              </StackPanel>
            """;
        var text = Form(Lf(Two)).Replace("\n", newLine);

        var moved = Applied(text, With(text, design => design.Move(text, [new("A", null)], Of("#0"), null, 1, 0, 0, English)));

        Assert.AreEqual(Form(Lf(into)).Replace("\n", newLine), moved);
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    // Out of a stack: its place, and no size that the stack gave it.
    [DataRow("<StackPanel><Label Name='a' Height='20' Anchor='Left, Right' /></StackPanel>", "a", null, 0,
        "<StackPanel></StackPanel><Label Name='a' Height='20' Anchor='Left, Right' Left='30' Top='40' Margin='0, 0, 274, 0' />", DisplayName = "out of a stack, held to both sides")]
    [DataRow("<StackPanel><Label Name='a' Height='20' Width='30' /></StackPanel>", "a", null, 0,
        "<StackPanel></StackPanel><Label Name='a' Height='20' Width='30' Left='30' Top='40' />", DisplayName = "out of a stack")]
    // Into a panel that is one tag, or has no attributes: one more line each.
    [DataRow("<Label Name='a' Left='1' Top='2' /><StackPanel/>", "a", "#0", 0, "<StackPanel>\n  <Label Name='a' />\n</StackPanel>", DisplayName = "into a single tag")]
    // Within a container, what is above what stays.
    [DataRow("<Label Name='a' Left='1' Top='2' /><Label Name='b' />", "a", null, 0, "<Label Name='a' Left='30' Top='40' /><Label Name='b' />", DisplayName = "on the form")]
    [DataRow("<Label Name='a' /><DockPanel Width='100' Height='80'><Label Name='b' Dock='Top' /><Label Name='c' /></DockPanel>", "a", "#0", 0,
        "<DockPanel Width='100' Height='80'><Label Name='b' Dock='Top' /><Label Name='a' Dock='Top' /><Label Name='c' /></DockPanel>", DisplayName = "after those of its edge")]
    [DataRow("<Label Name='a' Dock='Bottom' /><GridPanel Width='100' Height='80' RowHeights='*, *'><Label Name='b' /></GridPanel>", "a", "#0", 1,
        "<GridPanel Width='100' Height='80' RowHeights='*, *'><Label Name='b' /><Label Name='a' GridRow='1' Left='30' Top='0' /></GridPanel>", DisplayName = "into a cell")]
    // A margin says where a control is in a free place, and how far it is from the others in a stack.
    [DataRow("<Label Name='a' Height='20' Anchor='Left, Right' Left='10' Margin='0, 0, 50, 0' /><StackPanel Width='100' Height='80'><Label Name='b' /></StackPanel>", "a", "#0", 0,
        "<StackPanel Width='100' Height='80'><Label Name='a' Height='20' Anchor='Left, Right' /><Label Name='b' /></StackPanel>", DisplayName = "into a stack, held to both sides")]
    [DataRow("<Label Name='a' Height='20' Anchor='Left, Right' Left='10' Margin='0, 0, 50, 0' /><StackPanel Orientation='Horizontal' Width='100' Height='80'><Label Name='b' /></StackPanel>", "a", "#0", 0,
        "<StackPanel Orientation='Horizontal' Width='100' Height='80'><Label Name='a' Height='20' Anchor='Left, Right' Width='340' /><Label Name='b' /></StackPanel>",
        DisplayName = "into a stack that gives it no width")]
    [DataRow("<Label Name='a' Left='1' />", "a", null, 0, "<Label Name='a' Left='30' />", 0, DisplayName = "along one side only")]
    // An Auto cell is as wide as the margin asks too: one that a user gave the control stays, and one that said where it was does not.
    [DataRow("<Label Name='a' Height='20' Anchor='Left, Right' Left='10' Margin='0, 0, 50, 0' /><GridPanel Width='200' Height='80' ColumnWidths='Auto, *'><Label Name='b' /></GridPanel>", "a", "#0", 0,
        "<GridPanel Width='200' Height='80' ColumnWidths='Auto, *'><Label Name='b' /><Label Name='a' Height='20' Anchor='Left, Right' Left='30' Width='340' Top='40' /></GridPanel>", DisplayName = "into an Auto cell, from the form")]
    [DataRow("<StackPanel><Label Name='a' Height='20' Anchor='Left, Right' Margin='0, 0, 6, 0' /></StackPanel><GridPanel Width='200' Height='80' ColumnWidths='Auto, *'><Label Name='b' /></GridPanel>", "a", "#1", 0,
        "<StackPanel></StackPanel><GridPanel Width='200' Height='80' ColumnWidths='Auto, *'><Label Name='b' /><Label Name='a' Height='20' Anchor='Left, Right' Margin='0, 0, 6, 0' Left='30' Width='96' Top='40' /></GridPanel>", DisplayName = "into an Auto cell, from a stack")]
    [DataRow("<GridPanel Width='200' Height='80' ColumnWidths='Auto, *'><Label Name='a' Height='20' Anchor='Left, Right' Left='10' Margin='0, 0, 6, 0' /></GridPanel>", "a", "#0", 0,
        "<GridPanel Width='200' Height='80' ColumnWidths='Auto, *'><Label Name='a' Height='20' Anchor='Left, Right' Left='30' Margin='0, 0, 6, 0' Width='96' Top='40' /></GridPanel>", DisplayName = "within an Auto cell")]
    public void AMove_WritesWhatPlacesTheControl(string inner, string name, string? into, int slot, string moved, double top = 40)
    {
        string Line(string line) => $"<Form xmlns='{FormXaml.Namespace2026_1}' Name='f' Width='400' Height='300'>{line}</Form>";
        var text = Line(inner);

        var result = Applied(text, With(text, design => design.Move(text, [Of(name)!], Of(into), null, slot, 30, top, English)));

        Assert.AreEqual(Line(moved), result);
    }

    [TestMethod]
    [DataRow("b", DockSide.Top, "bacd")]
    [DataRow("b", DockSide.Left, "abcd")]
    [DataRow("a", DockSide.Top, "abcd")]
    [DataRow("a", DockSide.Bottom, "bacd")]
    [DataRow("c", DockSide.Top, "acbd")]
    [DataRow("a,c", DockSide.Bottom, "bacd")]
    public void AnArrowKey_MovesAlongAStack(string names, DockSide side, string order)
    {
        var text = Form("<StackPanel Width='100' Height='200'>" + string.Concat("abcd".Select(n => $"<Label Name='{n}' Height='20' />")) + "</StackPanel>");

        Assert.AreEqual(order, Order(text, names, side));
    }

    // Two lines of two: a b, c d.
    [TestMethod]
    [DataRow("a", DockSide.Right, "bacd")]
    [DataRow("a", DockSide.Bottom, "bacd")]
    [DataRow("b", DockSide.Bottom, "acbd")]
    [DataRow("d", DockSide.Top, "adbc")]
    [DataRow("a", DockSide.Top, "abcd")]
    public void AnArrowKey_MovesToTheNextLineOfAWrap(string names, DockSide side, string order)
    {
        var text = Form("<WrapPanel Width='100' Height='200'>" + string.Concat("abcd".Select(n => $"<Label Name='{n}' Width='40' Height='20' />")) + "</WrapPanel>");

        Assert.AreEqual(order, Order(text, names, side));
    }

    private static string Order(string text, string names, DockSide side) => string.Concat(FormXaml.Read(
        Applied(text, With(text, design => design.Step(text, [.. names.Split(',').Select(n => Of(n)!)], side, English)))).Form!.Root.Descendants().Select(c => c.Name));

    [TestMethod]
    public void AnArrowKey_DocksADockedControl_AndLeavesAFreeOne()
    {
        var (docked, free) = With(Document, design => (design.Step(Document, [new("lstPlaces", null)], DockSide.Right, English),
            design.Step(Document, [new("cmdFree", null)], DockSide.Right, English)));

        Assert.AreEqual(Document.Replace("Dock=\"Left\"", "Dock=\"Right\""), Applied(Document, docked));
        Assert.IsEmpty(free.Edits);
        Assert.IsNull(free.Problem);
    }

    // The numbers are those of the text after the edit, for what is moved and for what is added.
    [TestMethod]
    public void APanel_HasItsNewNumberOnceItMoved()
    {
        var text = Form("<StackPanel Width='90'></StackPanel><WrapPanel Top='100'></WrapPanel><Frame Name='fra' Left='100'><GridPanel /></Frame>");

        var (labels, moved, added) = With(text, design => (design.Places.Where(p => p.Control?.Panel is not null).Select(p => (p.Control!.Panel, p.Label)).ToArray(),
            design.Move(text, [Of("#0")!], new("FRA", null), null, 0, 110, 50, English), design.Add(text, "DockPanel", null, null, 0, 9, 9, null, null, English)));

        CollectionAssert.AreEqual(new (int?, string?)[] { (0, "(StackPanel)"), (1, "(WrapPanel)"), (2, "(GridPanel)") }, labels);
        Assert.AreEqual(Of("#2"), moved.Select.Single());
        Assert.AreEqual(Of("#3"), added.Select.Single());
        StringAssert.Contains(Applied(text, added), "<DockPanel Left=\"9\" Top=\"9\" Width=\"288\" Height=\"192\" Padding=\"8\" />");
    }

    [TestMethod]
    public void WhatCannotGoThere_IsRefused()
    {
        var problems = With(Document, design => new[]
        {
            design.Move(Document, [Of("#2")!], Of("#3"), null, 0, 0, 0, English),
            design.Move(Document, [Of("cmdOK")!], Of("#0"), null, 9, 0, 0, English),
            design.Move(Document, [Of("cmdOK")!], Of("#0"), null, null, 0, 0, English),
            design.Move(Document, [Of("cmdOK")!], Of("cmdFree"), null, 0, 0, 0, English),
            design.Move(Document, [Of("#9")!], null, null, 0, 0, 0, English),
            design.Move(Document, [], null, null, 0, 0, 0, English),
            design.Add(Document, "Line", Of("#0"), null, 0, 0, 0, null, null, English),
            design.Add(Document, "Timer", Of("wrap"), null, 0, 0, 0, null, null, English),
        });

        foreach (var (at, edit) in problems.Index())
        {
            Assert.IsNotNull(edit.Problem, $"{at}");
            Assert.IsEmpty(edit.Edits);
        }
    }

    // A number of a slot, or of a panel, and a place in the picture are good for the text that the picture shows alone.
    [TestMethod]
    public void AnotherTextThanTheOneShown_IsRefused_AndTheSameOneIsNotReadAgain()
    {
        var other = Document.Replace("cmdOK", "cmdYes");

        var (rebuilds, isSame, problems, later) = UI.Run(() =>
        {
            using var design = new DesignForm();
            var read = design.Read(Document);
            design.Drop(Document, null, null, [new("cmdOK", null)], null, English);
            var same = ReferenceEquals(read, design.Read(Document));
            IReadOnlyList<DesignControl> controls = [new("cmdFree", null)];
            string?[] refused =
            [
                design.Drop(other, null, null, controls, null, English).Problem,
                design.Move(other, controls, null, null, 0, 1, 1, English).Problem,
                design.Step(other, controls, DockSide.Top, English).Problem,
                design.Add(other, "Label", null, null, 0, 1, 1, null, null, English).Problem,
                design.Place(other, [new(controls[0], 1, 1, 10, 10)], English).Problem,
            ];
            var made = design.Rebuilds;
            design.Read(other);
            return (made, same, refused, design.Drop(Document, null, null, controls, null, English).Problem);
        });

        Assert.AreEqual(1, rebuilds);
        Assert.IsTrue(isSame);
        Assert.IsTrue(problems.All(problem => problem is not null));
        Assert.IsNotNull(later);
    }

    [TestMethod]
    public void APlacedControl_IsGivenItsSizeAlone_AndAFreeOneItsPlace()
    {
        var edited = With(Document, design =>
        {
            DesignMove By(string name, double across, double down, double wider, double higher)
            {
                var bounds = design.Places.Single(p => p.Control == Of(name)).Bounds;
                return new(Of(name), bounds.X + across, bounds.Y + down, bounds.Width + wider, bounds.Height + higher);
            }

            return Applied(Document, design.Place(Document, [By("cmdCancel", 0, 0, 0, 8), By("lstPlaces", 5, 5, 12, 0), By("cmdMiddle", 4, -4, 0, 0),
                By("lblCity", 1, 2, 0, 0), By("#3", 0, 0, 0, -6)], English));
        });

        Assert.AreEqual(Document
            .Replace("\"cmdCancel\" Height=\"32\"", "\"cmdCancel\" Height=\"40\"")
            .Replace("Dock=\"Left\" Width=\"88\"", "Dock=\"Left\" Width=\"100\"")
            .Replace("Left=\"120\" Top=\"64\"", "Left=\"124\" Top=\"60\"")
            .Replace("GridRow=\"1\" Left=\"8\" Top=\"8\"", "GridRow=\"1\" Left=\"9\" Top=\"10\"")
            .Replace("Height=\"46\"", "Height=\"40\""), edited);
    }

    // A list takes whole rows of the height it is given, which is not what the document says.
    [TestMethod]
    public void AMovedControl_KeepsTheSizeThatItsDocumentWrites()
    {
        var text = Form("""
            <ListBox Name="lst" Left="8" Top="8" Width="90" Height="96" />
            <TextBox Name="wide" Left="8" Top="150" Height="24" Anchor="Left, Top, Right" Margin="0, 0, 40, 0" />
            """);

        var (shown, moved, sized) = With(text, design =>
        {
            Rect At(string name) => design.Places.Single(p => p.Name == name).Bounds;
            DesignMove By(string name, double wider) => At(name) is var at ? new(Of(name), at.X + 4, at.Y + 5, at.Width + wider, at.Height) : default!;
            return (At("lst").Height, Applied(text, design.Place(text, [By("lst", 0), By("wide", 0)], English)),
                Applied(text, design.Place(text, [By("lst", 10)], English)));
        });

        Assert.AreNotEqual(96, shown);
        Assert.AreEqual(text.Replace("Left=\"8\" Top=\"8\"", "Left=\"12\" Top=\"13\"")
            .Replace("Left=\"8\" Top=\"150\"", "Left=\"12\" Top=\"155\"").Replace("Margin=\"0, 0, 40, 0\"", "Margin=\"0, 0, 40, 0\" Width=\"352\""), moved);
        Assert.AreEqual(text.Replace("Left=\"8\" Top=\"8\" Width=\"90\"", "Left=\"12\" Top=\"13\" Width=\"100\""), sized);
    }

    // The size that a control takes is not the one of its document, and its place is measured from another side than the left or the top one with it.
    [TestMethod]
    [DataRow("<Label Name='c' Caption='Some text' AutoSize='True' Top='20' Anchor='Top, Right' Margin='0, 0, 200, 0' />", null, DisplayName = "a label held to the right")]
    [DataRow("<Label Name='c' Caption='Some text' AutoSize='True' Left='120' Top='20' Anchor='Top, Right' />", null, DisplayName = "the same, with a Left")]
    [DataRow("<Label Name='c' Caption='Some text' AutoSize='True' Left='120' Top='20' Anchor='Top' />", null, DisplayName = "a label held to neither side")]
    [DataRow("<Label Name='c' Caption='Some text' AutoSize='True' Left='120' Top='150' Anchor='Left, Bottom' />", null, DisplayName = "a label held to the bottom")]
    [DataRow("<ListBox Name='c' Left='8' Width='90' Height='96' Anchor='Left, Bottom' Margin='0, 0, 0, 60' />", null, DisplayName = "a list held to the bottom")]
    [DataRow("<ListBox Name='c' Left='8' Top='90' Width='90' Height='96' Anchor='Left, Bottom' />", null, DisplayName = "the same, with a Top")]
    [DataRow("<GridPanel Name='grid' Width='300' Height='200' ColumnWidths='Auto, *'><Label Name='w' Top='90' Width='200' /><Label Name='c' Caption='Some text' AutoSize='True' Top='20' Anchor='Top, Right' Margin='0, 0, 30, 0' /></GridPanel>",
        "grid", DisplayName = "a label held to the right of an Auto column")]
    public void AControlWithASizeThatFits_GoesWhereItIsAsked(string inner, string? into)
    {
        var text = Form(inner);

        var (size, asked, placed, moved) = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(text);
            Rect At() => design.Places.Single(p => p.Name == "c").Bounds;
            var to = At().Translate(new Vector(2, 1));
            var (byKey, byDrag) = (Applied(text, design.Place(text, [new(Of("c"), to.X, to.Y, to.Width, to.Height)], English)),
                Applied(text, design.Move(text, [Of("c")!], Of(into), null, 0, to.X, to.Y, English)));
            design.Read(byKey);
            var keyed = At();
            design.Read(byDrag);
            var written = FormXaml.Read(text).Form!.Find("c")!;
            return ((written.Get(Properties.Width), written.Get(Properties.Height)), to, keyed, At());
        });

        Assert.AreNotEqual(size, (asked.Width, asked.Height));
        Assert.AreEqual(asked, placed);
        Assert.AreEqual(asked, moved);
    }

    private const string Held = """
        <TextBox Name="wide" Left="10" Top="10" Height="24" Anchor="Left, Top, Right" Margin="0, 0, 190, 0" />
        <StackPanel Left="10" Top="40" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 230, 200"><Label Name="inner" Height="20" /></StackPanel>
        <CommandButton Name="right" Top="110" Width="60" Height="24" Anchor="Top, Right" Margin="0, 0, 120, 0" />
        <StackPanel Left="300" Top="10" Width="90" Height="60"><Label Name="stacked" Height="20" Anchor="Left, Right" Margin="0, 0, 6, 0" /></StackPanel>
        """;

    // What is let go in a cell has the size it was dragged in and the place in the cell it was let go at, in the designer and in the program, and again once it
    // is moved a little. No margin is written that is less than nothing.
    [TestMethod]
    [DataRow("Auto, *", "", DisplayName = "an empty Auto column before a share")]
    [DataRow("*, Auto", "", DisplayName = "an empty Auto column after a share")]
    [DataRow("60, Auto, 30", "", DisplayName = "an Auto column between fixed ones")]
    [DataRow("Auto, *", "<Label Name='x' Width='230' Height='16' /><Label Name='y' GridRow='1' Width='40' Height='90' />", DisplayName = "an Auto column with controls larger than it")]
    [DataRow("Auto, *", "<Label Name='x' Left='2' Width='30' Height='8' />", DisplayName = "an Auto column with a smaller control")]
    public void WhatIsDroppedInACell_HasTheSizeItWasDraggedIn(string columns, string others)
    {
        var grid = $"<GridPanel Name=\"grid\" Left=\"10\" Top=\"150\" Width=\"300\" Height=\"140\" Padding=\"4\" ColumnWidths=\"{columns}\" RowHeights=\"Auto, *\">{others}</GridPanel>";
        var wrong = new List<string>();
        foreach (var around in new[] { grid, $"<DockPanel Left=\"2\" Top=\"3\" Width=\"380\" Height=\"295\">{grid}</DockPanel>" })
        {
            var text = Form(Held + around);
            foreach (var dragged in new[] { "wide", "#0", "right", "stacked" })
            {
                UI.Run(() =>
                {
                    using var design = new DesignForm();
                    design.Read(text);
                    foreach (var slot in design.Drop(text, Of("grid"), null, [Of(dragged)!], null, English).Slots)
                    {
                        design.Read(text);
                        var size = slot.Place[0].Bounds.Size;
                        var at = new Point(7, 3);
                        var edit = design.Move(text, [Of(dragged)!], Of("grid"), null, slot.Number, slot.Origin!.Value.X + at.X, slot.Origin.Value.Y + at.Y, English);
                        var dropped = Applied(text, edit);
                        Check("dropped", dropped, edit.Select[0], at);

                        design.Read(dropped);
                        var bounds = design.Places.Single(p => p.Control == edit.Select[0]).Bounds;
                        edit = design.Move(dropped, edit.Select, Of("grid"), null, slot.Number, bounds.X + 5, bounds.Y, English);
                        Check("moved", Applied(dropped, edit), edit.Select[0], at + new Point(5, 0));

                        void Check(string step, string after, DesignControl control, Point expected)
                        {
                            design.Read(after);
                            var shown = design.Places.Single(p => p.Control == control).Bounds.Size;
                            var program = FormXaml.Read(after).Form!;
                            FormLayout.Of(program);
                            var run = dragged == "#0" ? program.Find("inner")!.Holder! : program.Find(dragged)!;
                            var place = (run.Get(Properties.Left), run.Get(Properties.Top), run.Get(Properties.Width), run.Get(Properties.Height));
                            if (shown != size || place != (expected.X, expected.Y, size.Width, size.Height) || after.Contains("-", StringComparison.Ordinal))
                                wrong.Add($"{dragged} {step} in {slot.Number}: {shown} and {place}, not {expected} {size}: {after[after.IndexOf("<GridPanel", StringComparison.Ordinal)..]}");
                        }
                    }
                });
            }
        }

        Assert.AreEqual("", string.Join(Environment.NewLine, wrong));
    }

    // Past the far edge of the form, where no distance from it says where the control is.
    [TestMethod]
    [DataRow("wide", 200d, "Width=\"200\"")]
    [DataRow("right", 200d, "Left=\"350\"")]
    public void WhatHangsOverTheEdge_HasNoMarginLessThanNothing(string dragged, double width, string written)
    {
        var text = Form(Held);

        var (after, bounds) = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(text);
            var origin = design.Places[0].Bounds.Position;
            var moved = Applied(text, design.Move(text, [Of(dragged)!], null, null, 0, origin.X + 350, origin.Y + 110, English));
            design.Read(moved);
            return (moved, design.Places.Single(p => p.Name == dragged).Bounds.Translate(-(Vector)origin));
        });

        Assert.AreEqual(new Rect(350, 110, dragged == "right" ? 60 : width, 24), bounds);
        Assert.Contains(written, after);
        Assert.DoesNotContain("-", after);
    }

    // A container takes what it holds along: what is dragged with it stays where it is in it.
    [TestMethod]
    [DataRow("fra,lbl", "fra", DisplayName = "a Frame and its control")]
    [DataRow("lbl,fra", "fra", DisplayName = "its control first")]
    [DataRow("fra,inner,cmd", "fra", DisplayName = "a Frame in a Frame")]
    [DataRow("cmd,inner,fra", "fra", DisplayName = "the innermost first")]
    [DataRow("fra,cmd", "fra", DisplayName = "the Frame between them not dragged")]
    [DataRow("#1,txt", "#1", DisplayName = "a panel without a name, and the control in its cell")]
    [DataRow("txt,#1", "#1", DisplayName = "the control in its cell first")]
    [DataRow("#0,held,chk", "#0", DisplayName = "a stack, a Frame it places, and the control in that")]
    [DataRow("chk,held,#0", "#0", DisplayName = "the same, the innermost first")]
    public void WhatIsDraggedWithItsContainer_StaysWhereItIsInIt(string names, string outermost)
    {
        const string text = $"""
            <Form xmlns="{FormXaml.Namespace2026_1}" Name="f" Width="600" Height="500">
              <Frame Name="fra" Left="10" Top="20" Width="200" Height="160">
                <Label Name="lbl" Left="5" Top="6" Width="40" Height="17" />
                <Frame Name="inner" Left="20" Top="30" Width="120" Height="90"><CommandButton Name="cmd" Left="7" Top="8" Width="50" Height="24" /></Frame>
              </Frame>
              <StackPanel Left="300" Top="20" Width="150" Height="160">
                <Frame Name="held" Height="90"><CheckBox Name="chk" Left="9" Top="10" Width="60" Height="17" /></Frame>
              </StackPanel>
              <GridPanel Left="10" Top="250" Width="200" Height="100" ColumnWidths="80, *"><TextBox Name="txt" GridColumn="1" Left="3" Top="4" Width="60" Height="22" /></GridPanel>
            </Form>
            """;
        IReadOnlyList<DesignControl> dragged = [.. names.Split(',').Select(name => Of(name)!)];

        var (placed, moved, alone) = With(text, design =>
        {
            DesignMove By(DesignControl control)
            {
                var at = design.Places.Single(p => p.Control == control).Bounds;
                return new(control, at.X + 30, at.Y + 5, at.Width, at.Height);
            }

            var all = design.Places.Where(p => p.Control is not null && dragged.Contains(p.Control)).Select(p => p.Bounds).ToList();
            return (Applied(text, design.Place(text, [.. dragged.Select(By)], English)),
                Applied(text, design.Move(text, dragged, null, null, 0, all.Min(b => b.X) + 30, all.Min(b => b.Y) + 5, English)),
                Applied(text, design.Place(text, [By(Of(outermost)!)], English)));
        });

        Assert.AreNotEqual(text, alone);
        Assert.AreEqual(alone, placed);
        Assert.AreEqual(alone, moved);
    }

    [TestMethod]
    public void AContainerThatItsStackPlaces_TakesNothingAlong()
    {
        var text = Form("""<StackPanel Left="8" Top="8" Width="200" Height="200"><Frame Name="fra" Width="120" Height="90"><Label Name="lbl" Left="5" Top="6" Width="40" Height="17" /></Frame></StackPanel>""");

        var edited = With(text, design => Applied(text, design.Place(text, [.. new[] { "fra", "lbl" }.Select(name =>
        {
            var at = design.Places.Single(p => p.Name == name).Bounds;
            return new DesignMove(Of(name), at.X + 30, at.Y + 5, at.Width, at.Height);
        })], English)));

        Assert.AreEqual(text.Replace("Left=\"5\" Top=\"6\"", "Left=\"35\" Top=\"11\""), edited);
    }

    // The Frame below goes up as the control above it leaves, and the stack in it goes with it.
    [TestMethod]
    public void ASlot_CountsThatItsContainerMoves()
    {
        var text = Form("""
            <StackPanel Left="8" Top="8" Width="200" Height="280">
              <Label Name="above" Height="40" />
              <Frame Name="fra" Height="150"><StackPanel Left="4" Top="4" Width="100" Height="100"><Label Name="in" Height="20" /></StackPanel></Frame>
            </StackPanel>
            """);

        var (before, previewed, landed) = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(text);
            Rect Above() => design.Places.Single(p => p.Name == "above").Bounds;
            var was = design.Places.Single(p => p.Name == "in").Bounds;
            var slot = design.Drop(text, Of("#1"), null, [Of("above")!], null, English).Slots[^1];
            design.Read(Applied(text, design.Move(text, [Of("above")!], Of("#1"), null, slot.Number, 0, 0, English)));
            return (was, slot.Place[0].Bounds, Above());
        });

        Assert.AreEqual(landed, previewed);
        Assert.IsTrue(landed.Y < before.Bottom);
    }

    [TestMethod]
    [DataRow("Line")]
    [DataRow("Timer")]
    public void WhatHasNoEdge_GoesAnywhereInADock(string tool)
    {
        var (slots, client) = With(Document, design => (design.Drop(Document, Of("#1"), null, [], tool, English).Slots, design.Places.Single(p => p.Control == Of("#1")).Client));

        Assert.HasCount(1, slots);
        Assert.AreEqual((true, client!.Value), (slots[0].IsFree, slots[0].Zone));
    }

    [TestMethod]
    public void AControl_GoesWhereItIsAsked_ThoughItsContainerGoesElsewhere()
    {
        var text = Form("""<Frame Name="fra" Left="10" Top="20" Width="200" Height="160"><Label Name="lbl" Left="5" Top="6" Width="40" Height="17" /></Frame>""");

        var edited = With(text, design =>
        {
            Rect At(string name) => design.Places.Single(p => p.Name == name).Bounds;
            return Applied(text, design.Place(text, [new(Of("lbl"), At("lbl").X + 1, At("lbl").Y, 40, 17), new(Of("fra"), At("fra").X - 4, At("fra").Y + 2, 200, 160)], English));
        });

        Assert.AreEqual(text.Replace("Left=\"10\" Top=\"20\"", "Left=\"6\" Top=\"22\"").Replace("Left=\"5\" Top=\"6\"", "Left=\"10\" Top=\"4\""), edited);
    }

    [TestMethod]
    public void APlace_SaysWhatItsContainerMakesOfIt()
    {
        var places = With(Document, design => design.Places);

        DesignPlace Named(string name) => places.Single(p => p.Control == Of(name));
        Assert.AreEqual("(StackPanel: cmdOK, cmdCancel, …)", Named("#0").Label);
        Assert.AreEqual("(StackPanel: StackPanel, cmdOuter)", Named("#2").Label);
        Assert.AreEqual((Of("#0"), true, DockSide.None), (Named("cmdOK").Parent, Named("cmdOK").IsPlaced, Named("cmdOK").Dock));
        Assert.AreEqual((Of("#1"), true, DockSide.Left), (Named("lstPlaces").Parent, Named("lstPlaces").IsPlaced, Named("lstPlaces").Dock));
        Assert.AreEqual((Of("#3"), Of("#2"), Of("fraNested")), (Named("cmdInner").Parent, Named("#3").Parent, Named("#2").Parent));
        Assert.AreEqual((4, 2, false), (Named("grid").Cells.Count, Named("lblCity").Cell, Named("lblCity").IsPlaced));
        Assert.IsTrue(Named("#0").IsPanel && Named("#0").PlacesControls && Named("grid").IsPanel && !Named("grid").PlacesControls && !Named("fraNested").IsPanel);
        var order = places.Select(p => p.Control).ToList();
        Assert.IsTrue(order.IndexOf(Of("#2")) < order.IndexOf(Of("#3")) && order.IndexOf(Of("#3")) < order.IndexOf(Of("cmdInner")));
    }

    [TestMethod]
    public void AnOwnAreaOfAPage_IsMarked_AndStaysThere()
    {
        var text = Form("""
            <MultiPage Name="mlt" Left="8" Top="8" Width="300" Height="200">
              <Page Name="pag" Caption="One"><GridPanel Anchor="Left, Top, Right, Bottom" RowHeights="*, *"><StackPanel Left="4" Top="4" Width="80" Height="60" /><GridPanel Name="grd" /></GridPanel></Page>
            </MultiPage>
            """);

        var (places, moved, resized) = With(text, design => (design.Places, design.Move(text, [Of("#0")!], null, null, null, 20, 20, English),
            design.Place(text, [new(Of("#0"), 20, 20, 100, 100)], English)));

        Assert.AreEqual(Of("#0"), places.Single(p => p.IsOwnArea).Control);
        Assert.IsTrue(places.Any(p => p.Control == Of("#1")));
        Assert.IsNotNull(moved.Problem);
        Assert.AreEqual(moved.Problem, resized.Problem);
    }

    [TestMethod]
    public void APanelWithoutAName_TakesOne()
    {
        string Named(string name) => Applied(Document, FormDesign.Set(Document, [Of("#1")!], "name", name, English));

        Assert.AreEqual(Document.Replace("<DockPanel Left", "<DockPanel Name=\"dock\" Left"), Named("dock"));
        Assert.IsNotNull(FormDesign.Set(Document, [Of("#1")!], "Name", "CMDOK", English).Problem);
        Assert.IsNotNull(FormDesign.Set(Document, [new("wrap", null)], "Name", "other", English).Problem);
    }
}
