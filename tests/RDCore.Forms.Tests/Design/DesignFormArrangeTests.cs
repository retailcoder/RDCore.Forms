using System.Globalization;
using Avalonia;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Xaml;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class DesignFormArrangeTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private const string Document = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Width="700" Height="600">
          <CommandButton Name="a" Left="10" Top="10" Width="40" Height="20" />
          <CommandButton Name="b" Left="100" Top="50" Width="61" Height="30" />
          <CommandButton Name="c" Left="300" Top="90" Width="50" Height="20" />
          <CommandButton Name="far" Top="200" Width="80" Height="20" Anchor="Top, Right" Margin="0,0,20,0" />
          <TextBox Name="wide" Left="10" Top="240" Height="24" Anchor="Left, Top, Right" Margin="0,0,40,0" />
          <StatusBar Name="bar" Height="20" />
          <StackPanel Name="stack" Left="10" Top="300" Width="200" Height="150">
            <CommandButton Name="s1" Width="60" Height="20" />
            <CommandButton Name="s2" Width="80" Height="20" Anchor="Left, Right" />
          </StackPanel>
          <GridPanel Name="grid" Left="300" Top="300" Width="200" Height="100" ColumnWidths="100, *" RowHeights="50, *">
            <Label Name="g1" Left="4" Top="4" Width="30" Height="16" />
            <Label Name="g2" GridRow="1" Left="20" Top="6" Width="30" Height="16" />
            <Label Name="g3" GridColumn="1" Left="30" Top="9" Width="30" Height="16" />
          </GridPanel>
        </Form>
        """;

    private static DesignControl[] Named(string names) => [.. names.Split(' ').Select(name => new DesignControl(name, null))];

    private static string Applied(string text, DesignEdit edit)
    {
        foreach (var change in edit.Edits.Reverse())
            text = text.Remove(change.Offset, change.Length).Insert(change.Offset, change.Text);
        return text;
    }

    // Where the controls are once an edit is made, or why it is refused.
    private static (string? Problem, string Text, Dictionary<string, Rect> Was, Dictionary<string, Rect> Now) Made(Func<DesignForm, DesignEdit> ask) => UI.Run(() =>
    {
        using var design = new DesignForm();
        design.Read(Document);
        var was = Places(design);
        var edit = ask(design);
        var text = Applied(Document, edit);
        design.Read(text);
        return (edit.Problem, text, was, Places(design));

        static Dictionary<string, Rect> Places(DesignForm form) => form.Places.Where(place => !string.IsNullOrEmpty(place.Name)).ToDictionary(place => place.Name!, place => place.Bounds);
    });

    [TestMethod]
    [DataRow(DesignArrangement.Lefts, "a b c", "a:300,10,40,20 b:300,50,61,30")]
    [DataRow(DesignArrangement.Rights, "a far c", "a:310,10,40,20 far:270,200,80,20")]
    [DataRow(DesignArrangement.Centers, "b a", "b:-1,50,61,30")]
    [DataRow(DesignArrangement.Tops, "a bar s1 c", "a:10,90,40,20", DisplayName = "a docked control and one in a panel stay")]
    [DataRow(DesignArrangement.Middles, "b a", "b:100,5,61,30")]
    [DataRow(DesignArrangement.Bottoms, "a b", "a:10,60,40,20")]
    [DataRow(DesignArrangement.Widths, "a far s1 b", "a:10,10,61,20 far:619,200,61,20 s1:10,300,61,20")]
    [DataRow(DesignArrangement.Heights, "bar a c b", "a:10,10,40,30 c:300,90,50,30 bar:0,570,700,30")]
    [DataRow(DesignArrangement.Sizes, "a c b", "a:10,10,61,30 c:300,90,61,30")]
    [DataRow(DesignArrangement.SpaceAcross, "c a b", "b:144,50,61,30", DisplayName = "the gaps are 94.5: a half goes down")]
    [DataRow(DesignArrangement.Lefts, "g2 g3 g1", "g2:304,356,30,16", DisplayName = "another column stays")]
    [DataRow(DesignArrangement.Tops, "g2 g3 g1", "g3:430,304,30,16", DisplayName = "another row stays")]
    [DataRow(DesignArrangement.Rights, "s1 s2", "s1:150,300,60,20 s2:130,320,80,20", DisplayName = "across a stack")]
    public void Arrange_MovesOrSizes_TheOnesThatCanFollow(DesignArrangement arrangement, string controls, string expected)
    {
        var (problem, _, was, now) = Made(design =>
        {
            var edit = design.Arrange(Document, Named(controls), arrangement, English);
            CollectionAssert.AreEqual(Named(controls), edit.Select.ToArray());
            return edit;
        });
        Assert.IsNull(problem);
        var changed = now.Where(place => place.Value != was[place.Key] && place.Key != "stack").ToDictionary();
        CollectionAssert.AreEquivalent(expected.Split(' '), changed.Select(place =>
            string.Create(CultureInfo.InvariantCulture, $"{place.Key}:{place.Value.X - was["a"].X + 10},{place.Value.Y - was["a"].Y + 10},{place.Value.Width},{place.Value.Height}")).ToArray());
    }

    [TestMethod]
    [DataRow(DesignArrangement.Lefts, "a")]
    [DataRow(DesignArrangement.Lefts, "a g1")]
    [DataRow(DesignArrangement.Lefts, "a bar")]
    [DataRow(DesignArrangement.Tops, "s1 s2")]
    [DataRow(DesignArrangement.SpaceDown, "s1 s2")]
    [DataRow(DesignArrangement.SpaceAcross, "a b")]
    [DataRow(DesignArrangement.SpaceDown, "g1 g2 g3")]
    [DataRow(DesignArrangement.Heights, "stack none")]
    [DataRow(DesignArrangement.None, "a b")]
    public void Arrange_WhereNoneCanFollow_IsRefused(DesignArrangement arrangement, string controls)
    {
        var (problem, text, _, _) = Made(design => design.Arrange(Document, Named(controls), arrangement, English));
        Assert.IsNotNull(problem);
        Assert.AreEqual(Document, text);
    }

    [TestMethod]
    [DataRow("a", "Right", "Top=\"10\" Width=\"40\" Height=\"20\" Anchor=\"Right\"")]
    [DataRow("a", "Left, Top, Right", "Margin=\"0, 0, 650, 0\"")]
    [DataRow("a", "None", "Left=\"10\" Top=\"10\" Width=\"40\"")]
    [DataRow("far", "Left, Top", "Left=\"600\"")]
    [DataRow("wide", "Left, Top", "Width=\"650\"")]
    [DataRow("wide", "Top, Right", "Width=\"650\"")]
    [DataRow("far", null, "Left=\"600\"")]
    [DataRow("g2", "Bottom, Right", "Margin")]
    public void SetAnchor_MovesNothing(string control, string? sides, string written)
    {
        var (problem, text, was, now) = Made(design => design.SetAnchor(Document, Named(control), sides, English));
        Assert.IsNull(problem);
        Assert.AreNotEqual(Document, text);
        Assert.Contains(written, text);
        CollectionAssert.AreEquivalent(was.ToArray(), now.ToArray());
    }

    // An Auto column is as wide as its controls ask for, and the button past the edge has no distance from it.
    [TestMethod]
    [DataRow("small", "Left, Top, Right")]
    [DataRow("small", "Top, Right")]
    [DataRow("large", "Left, Top, Right")]
    [DataRow("large", "Top, Right")]
    [DataRow("over", "Left, Top, Right")]
    [DataRow("over", "Top, Right")]
    public void SetAnchor_InAnAutoColumnAndPastTheEdge_MovesNothing(string control, string sides)
    {
        var text = $"""
            <Form xmlns="{FormXaml.Namespace2026_1}" Name="F" Width="400" Height="300">
              <GridPanel Anchor="Left, Top, Right, Bottom" ColumnWidths="Auto, *">
                <CommandButton Name="small" Left="5" Width="60" />
                <CommandButton Name="large" Left="20" Top="40" Width="150" />
                <CommandButton Name="beside" GridColumn="1" />
                <CommandButton Name="over" GridColumn="1" Left="200" Top="40" Width="90" />
              </GridPanel>
            </Form>
            """;

        var (was, now, after) = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(text);
            var before = design.Places.Select(place => (place.Name, place.Bounds)).ToArray();
            var changed = Applied(text, design.SetAnchor(text, Named(control), sides, English));
            design.Read(changed);
            return (before, design.Places.Select(place => (place.Name, place.Bounds)).ToArray(), changed);
        });

        Assert.Contains($"Anchor=\"{sides}\"", after);
        Assert.DoesNotContain("-", after);
        CollectionAssert.AreEqual(was, now);
    }

    [TestMethod]
    public void SetAnchor_ThenAnotherSizeOfTheForm_KeepsTheDistance()
    {
        var left = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Document);
            design.Read(Applied(Document, design.SetAnchor(Document, Named("a"), "Top, Right", English)).Replace("Width=\"700\"", "Width=\"800\"", StringComparison.Ordinal));
            return design.Places.Single(place => place.Name == "a").Bounds.X;
        });
        Assert.AreEqual(110, left);
    }

    [TestMethod]
    public void TheTabsOfAMultiPage_AreInThePicture_ThoseOfAHiddenOneNowhere()
    {
        var text = $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"400\" Height=\"300\"><MultiPage Name=\"m\" Left=\"20\" Top=\"10\"><Page Name=\"p1\" Caption=\"One\"><TabStrip Name=\"strip\" /></Page>"
            + "<Page Name=\"p2\" Caption=\"Two\"><MultiPage Name=\"inner\"><Page Name=\"p3\" /></MultiPage></Page></MultiPage></Form>";
        var places = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(text);
            return design.Places.Where(place => place.Name is not null).ToDictionary(place => place.Name!);
        });
        var (outer, tabs) = (places["m"], places["m"].Tabs);
        Assert.HasCount(2, tabs);
        Assert.IsTrue(tabs.All(tab => tab.Width > 0 && tab.Height > 0 && outer.Bounds.Contains(tab)));
        Assert.IsGreaterThanOrEqualTo(tabs[0].Right, tabs[1].X);
        CollectionAssert.AreEqual(new[] { default(Rect) }, places["inner"].Tabs.ToArray());
        Assert.IsEmpty(places["strip"].Tabs);
    }
}
