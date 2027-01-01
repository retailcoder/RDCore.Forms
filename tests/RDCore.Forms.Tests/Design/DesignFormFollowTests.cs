using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Design;

// A design form that follows its text shows what a new one shows of the same text: the same pixels, and the same places.
[TestClass]
public sealed class DesignFormFollowTests
{
    private const int PropertiesOfARow = 4;

    private static string Form(string inner, string attributes = "Width=\"300\" Height=\"200\"") =>
        $"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"frm\" {attributes}>{inner}</Form>";

    private static string TextOf(string className)
    {
        const string held = """<Label Name="in" Caption="Held" Left="4" Top="4" Width="40" Height="17" /><Line Name="ln" X1="4" Y1="30" X2="50" Y2="40" /><OptionButton Name="o" Caption="Opt" Value="True" Left="4" Top="44" Width="60" Height="17" />""";
        if (className == "Form")
            return Form(held);
        if (className == "Page")
            return Form($"""<MultiPage Name="mp" Left="8" Top="8" Width="160" Height="120"><Page Name="x" Caption="One">{held}</Page><Page Name="p2" Caption="Two" /></MultiPage>""");
        var type = ComponentClasses.All.Single(c => c.ClassName == className);
        var place = type.Has(P.X1) ? "X1=\"20\" Y1=\"20\" X2=\"120\" Y2=\"60\"" : type.Has(P.Left) ? "Left=\"20\" Top=\"20\"" : "";
        if (type.Has(P.Width))
            place += " Width=\"120\" Height=\"90\"";
        if (type.Has(P.Caption))
            place += " Caption=\"One two\"";
        var inside = className == "MultiPage" ? $"""<Page Name="p1" Caption="One">{held}</Page><Page Name="p2" Caption="Two" />""" : type.IsContainer ? held : "";
        return Form($"""<{className} Name="x" {place}>{inside}</{className}><Label Name="under" Caption="Under" BackColor="#80C0FF" Left="100" Top="30" Width="90" Height="60" />""");
    }

    private static ComponentInstance Tried(FormDefinition form, string className) => className == "Form" ? form.Root : form.Find("x", null)!;

    private static PropertyDefinition[] PropertiesOf(string className) =>
        [.. Tried(FormXaml.Read(TextOf(className)).Form!, className).Class.Properties.Where(p => !p.RunTimeOnly)];

    // Every property of every class a designer adds, and of the form; for those that take a value on the control shown, and for a Label, which
    // fits itself, from the other value of each of its yes and no properties too.
    public static IEnumerable<object[]> Rows() =>
        from name in FormDesign.Classes(System.Globalization.CultureInfo.InvariantCulture).Select(c => c.ClassName)
            .Where(name => !name.EndsWith("Panel", StringComparison.Ordinal)).Append("Form")
        from flipped in name is "Form" or "Frame" or "PictureBox" or "MultiPage" or "Page" or "Label" ? new[] { false, true } : [false]
        from part in Enumerable.Range(0, (PropertiesOf(name).Length + PropertiesOfARow - 1) / PropertiesOfARow)
        select new object[] { name, flipped, part };

    [TestMethod]
    [TestCategory("Slow")]
    [DynamicData(nameof(Rows))]
    public void AProperty_ChangedAndTakenBack_ShowsWhatANewFormShows(string className, bool flipped, int part)
    {
        var form = FormXaml.Read(TextOf(className)).Form!;
        if (flipped)
            foreach (var property in PropertiesOf(className).OfType<PropertyDefinition<bool>>())
                Tried(form, className).TryRead(property, !Tried(form, className).Get(property));
        var before = FormXaml.Write(form);
        var wrong = new List<string>();
        Headless.Headless.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(before);
            var first = Shown(live);
            foreach (var property in PropertiesOf(className).Skip(part * PropertiesOfARow).Take(PropertiesOfARow))
            {
                var tried = 0;
                foreach (var value in ValuesFor(property, Tried(form, className).GetBoxed(property)))
                {
                    var changed = form.Copy();
                    Tried(changed, className).TryRead(property, value);
                    var after = FormXaml.Write(changed);
                    if (after == before)
                        continue;
                    tried++;
                    var made = live.Rebuilds;
                    live.Read(after);
                    using var fresh = new DesignForm();
                    fresh.Read(after);
                    if (Difference(Shown(fresh), Shown(live)) is { } forth)
                        wrong.Add($"{property.Name} = {value}: {forth}");
                    if (live.Rebuilds > made)
                        Console.WriteLine($"@@ made again: {className}.{property.Name}");
                    live.Read(before);
                    if (Difference(first, Shown(live)) is { } back)
                        wrong.Add($"{property.Name} = {value}, taken back: {back}");
                }
                if (tried == 0)
                    Console.WriteLine($"@@ not tried: {className}.{property.Name}");
            }
        });

        Assert.IsEmpty(wrong, string.Join(Environment.NewLine, wrong));
    }

    private static readonly byte[] Picture = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAoAAAAKCAYAAACNMs+9AAAAFUlEQVR42mP8z8Dwn4EIwDiqkL4KAcT9BAFcy0PTAAAAAElFTkSuQmCC");

    private static IEnumerable<object?> ValuesFor(PropertyDefinition property, object? value) => value switch
    {
        bool b => [!b],
        double d => [d + 9, d / 2],
        short n => [(short)(n + 1), (short)(n + 3)],
        int n => [n + 1, n + 3],
        string s => [s + " Qy", ""],
        FormColor => [FormXamlValues.TryParse(typeof(FormColor), "#FF8000", out var color) ? color! : value],
        FormFont font => [font with { Size = 14 }],
        Enum e => Enum.GetValues(e.GetType()).Cast<object>().Where(other => !other.Equals(e)).Take(3),
        IReadOnlyList<ListItem> => [new ListItem[] { new("one") { Icon = Picture }, new("two") }],
        IReadOnlyList<TreeItem> => [new TreeItem[] { new("one") { Expanded = true, Items = [new("in")] }, new("two") }],
        IReadOnlyList<Tab> => [new Tab[] { new("a", "First"), new("b", "Second") }],
        IReadOnlyList<StatusBarItem> => [new StatusBarItem[] { new() { Icon = Picture } }],
        IReadOnlyList<ListImage> => [new ListImage[] { new(Picture) }],
        IReadOnlyList<Column> => [new Column[] { new("A"), new("B") }],
        null when property.ValueType == typeof(byte[]) => [Picture],
        null when property.ValueType == typeof(bool?) => [true, false],
        _ => [],
    };

    private static (IReadOnlyList<DesignPlace> Places, DesignPicture Picture) Shown(DesignForm form) => (form.Places, form.Draw()!);

    private static string? Difference((IReadOnlyList<DesignPlace> Places, DesignPicture Picture) expected,
        (IReadOnlyList<DesignPlace> Places, DesignPicture Picture) actual)
    {
        var (one, other) = (string.Join("; ", expected.Places.Select(Text)), string.Join("; ", actual.Places.Select(Text)));
        return one != other ? $"places {one} but {other}"
            : (expected.Picture.Width, expected.Picture.Height) != (actual.Picture.Width, actual.Picture.Height)
              || !expected.Picture.Pixels.AsSpan().SequenceEqual(actual.Picture.Pixels) ? "another picture"
            : null;

        static string Text(DesignPlace place) => $"{place with { Pages = [] }} {string.Join(",", place.Pages)}";
    }

    private const string Options = """<OptionButton Name="a" Caption="A" Value="True" Left="8" Top="8" Width="60" Height="17" /><OptionButton Name="b" Caption="B" Value="False" Left="8" Top="30" Width="60" Height="17" /><Label Name="l" Caption="text" Left="8" Top="60" Width="60" Height="17" />""";
    private const string Overlapping = """<Label Name="l" Caption="text" BackColor="#FF0000" Left="8" Top="8" Width="60" Height="17" /><Label Name="m" Caption="over" BackColor="#00FF00" Left="20" Top="12" Width="60" Height="17" /><Label Name="n" Caption="last" BackColor="#0000FF" Left="30" Top="16" Width="60" Height="17" />""";
    private const string Docked = """<PictureBox Name="p" Align="Top" Left="0" Top="0" Width="50" Height="20" /><PictureBox Name="q" Align="Top" Left="0" Top="0" Width="50" Height="30" /><Label Name="l" Caption="text" Left="8" Top="60" Width="60" Height="17" />""";

    private const string Boxed = """<Frame Name="f" Left="8" Top="8" Width="120" Height="80"><PictureBox Name="p" Align="Top" Left="4" Top="4" Width="50" Height="20" /></Frame><Label Name="l" Caption="text" Left="8" Top="100" Width="60" Height="17" />""";

    // What one property on a form of one control doesn't show: what the controls of a form are to one another.
    [TestMethod]
    [DataRow(Overlapping, "\"over\"", "\"changed\"", false, DisplayName = "a control between two others stays there")]
    [DataRow(Options, "\"text\"", "\"changed\"", false, DisplayName = "a control beside option buttons")]
    [DataRow(Options, "\"False\"", "\"True\"", false, DisplayName = "a second option button of a group chosen")]
    [DataRow(Options, "Value=\"True\"", "Value=\"False\"", false, DisplayName = "the chosen option button")]
    [DataRow(Docked, "\"text\"", "\"changed\"", false, DisplayName = "a control under docked boxes")]
    [DataRow(Docked, "Height=\"20\"", "Height=\"40\"", true, DisplayName = "a docked box")]
    [DataRow(Docked, "Width=\"300\"", "Width=\"260\"", true, DisplayName = "the form around docked boxes")]
    [DataRow(Boxed, "\"text\"", "\"changed\"", true, DisplayName = "a control beside a box aligned in a frame, which is written over")]
    [DataRow(Overlapping, "Name=\"m\"", "Name=\"other\"", true, DisplayName = "a new name")]
    [DataRow(Overlapping, "<Label Name=\"m\"", "<TextBox Name=\"m\"", true, DisplayName = "another class")]
    [DataRow(Overlapping, "<Label Name=\"n\"", "<Label Name=\"new\" Left=\"0\" Top=\"0\" Width=\"9\" Height=\"9\" /><Label Name=\"n\"", true, DisplayName = "a new control")]
    public void AChange_ShowsWhatANewFormShows(string inner, string from, string to, bool isMadeAgain)
    {
        var before = Form(inner);
        var after = before.Replace(from, to);
        Assert.AreNotEqual(before, after);

        var (difference, rebuilds) = Headless.Headless.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(before);
            live.Draw();
            live.Read(after);
            using var fresh = new DesignForm();
            fresh.Read(after);
            return (Difference(Shown(fresh), Shown(live)), live.Rebuilds);
        });

        Assert.IsNull(difference);
        Assert.AreEqual(isMadeAgain ? 2 : 1, rebuilds);
    }

    // What the layout places: a control held to other sides than the left and the top, or docked, and one whose Left is its margin's.
    [TestMethod]
    [DataRow("Width=\"300\"", "Width=\"360\"", DisplayName = "the form's width")]
    [DataRow("Margin=\"0, 0, 20, 20\"", "Margin=\"0, 0, 40, 20\"", DisplayName = "a margin")]
    [DataRow(" Anchor=\"Right, Bottom\"", "", DisplayName = "an anchor taken away")]
    [DataRow("Name=\"free\"", "Name=\"free\" Left=\"30\"", DisplayName = "a Left where there was none")]
    [DataRow("Name=\"plain\" Left=\"8\"", "Name=\"plain\" Left=\"40\"", DisplayName = "a control held to the left and the top")]
    [DataRow("Height=\"24\"", "Height=\"50\"", DisplayName = "a docked neighbour")]
    [DataRow("Caption=\"in\"", "Caption=\"in\" Anchor=\"Right\"", DisplayName = "a control in a frame")]
    public void AChangeOfAFormThatIsLaidOut_ShowsWhatANewFormShows(string from, string to)
    {
        var before = $"""
            <Form xmlns="{FormXaml.Namespace2026_1}" Name="frm" Width="300" Height="200">
              <PictureBox Name="top" Height="24" Dock="Top" />
              <CommandButton Name="held" Caption="held" Width="60" Anchor="Right, Bottom" Margin="0, 0, 20, 20" />
              <Label Name="free" Caption="free" />
              <Label Name="plain" Left="8" Top="50" Caption="plain" />
              <Frame Name="fra" Left="8" Top="80" Width="100" Height="80"><Label Name="in" Left="4" Top="20" Width="40" Caption="in" /></Frame>
            </Form>
            """;
        var after = before.Replace(from, to);
        Assert.AreNotEqual(before, after);

        var difference = Headless.Headless.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(before);
            live.Draw();
            live.Read(after);
            using var fresh = new DesignForm();
            fresh.Read(after);
            return Difference(Shown(fresh), Shown(live));
        });

        Assert.IsNull(difference);
    }

    [TestMethod]
    public void TwoChosenOptionButtonsOfAGroup_OfWhichTheTextClearsOne()
    {
        var both = Form(Options.Replace("False", "True"));
        var after = Form(Options);

        var difference = Headless.Headless.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(both);
            live.Read(after);
            using var fresh = new DesignForm();
            fresh.Read(after);
            return Difference(Shown(fresh), Shown(live));
        });

        Assert.IsNull(difference);
    }

    [TestMethod]
    public void ATextThatReadsAsTheSameForm_KeepsTheFormAndItsPicture()
    {
        var form = FormXaml.Read(Form(Options + """<ListBox Name="x" Left="100" Top="8" Width="80" Height="60" /><ImageList Name="i" /><Image Name="g" Left="100" Top="80" Width="30" Height="30" />""")).Form!;
        form.Find("x", null)!.TryRead(P.Items, new ListItem[] { new("one") { Icon = Picture } });
        form.Find("i", null)!.TryRead(P.ListImages, new ListImage[] { new(Picture) });
        form.Find("g", null)!.TryRead(P.Picture, Picture);
        var text = FormXaml.Write(form);

        var (rebuilds, isSame, isOtherScale) = Headless.Headless.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(text);
            var picture = live.Draw();
            live.Read(text.Replace("<OptionButton", "  <OptionButton"));
            return (live.Rebuilds, ReferenceEquals(picture, live.Draw()), live.Draw(2)!.Scale == 2);
        });

        Assert.AreEqual((1, true, true), (rebuilds, isSame, isOtherScale));
    }

    [TestMethod]
    public void AChosenPage_StaysAsAControlOnItChanges_AndIsDrawnAtOnce()
    {
        var before = Form("""<MultiPage Name="mp" Left="8" Top="8" Width="160" Height="120"><Page Name="a" Caption="One" /><Page Name="b" Caption="Two"><Label Name="l" Caption="text" Left="4" Top="4" Width="60" Height="17" /></Page></MultiPage>""");
        var after = before.Replace("text", "changed");

        var (difference, isDrawn, rebuilds) = Headless.Headless.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(before);
            var first = live.Draw();
            live.ShowPage("mp", null, 1);
            var isDrawn = !ReferenceEquals(first, live.Draw());
            live.Read(after);
            using var fresh = new DesignForm();
            fresh.Read(after);
            fresh.ShowPage("mp", null, 1);
            return (Difference(Shown(fresh), Shown(live)), isDrawn, live.Rebuilds);
        });

        Assert.IsNull(difference);
        Assert.AreEqual((true, 1), (isDrawn, rebuilds));
    }
}
