using System.Globalization;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Design;
using RDCore.Forms.Drawing;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class FormDesignEditsTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private const string Document = $"""
        <!-- a header with a > and a "quote" -->
        <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="Form1" Width="400" Height="300">
          <!-- who <Label> it's for -->
          <Label Name="Label1" Caption="a > b" Left="8" Top="8" Width="96" Height="24" TabIndex="0" /> <!-- beside -->
          <Label
              Name="Label2"
              Text="unknown"
              Caption="Two" />
          <OptionButton Name="Option1" Index="0" Left="8" Top="40" Width="96" Height="24" TabIndex="1" />

          <OptionButton Name="Option1" Index="1" Left="8" Top="70" Width="96" Height="24" TabIndex="2" />
          <ListBox Name="List1" MultiSelect="Simple" />
          <Frame Name="Frame1" Left="120" Top="8" Width="100" Height="100" TabIndex="3" />
          <Line Name="Line1" X1="50" Y1="10" X2="20" Y2="30" />
          <MultiPage Name="Multi1" Left="8" Top="120" Width="300" Height="150" TabIndex="4">
            <MultiPage.Font>
              <Font Name="Arial" Size="9" />
            </MultiPage.Font>
            <Page Name="First" Caption="One">
              <TextBox Name="Text1" Left="4" Top="4" Width="90" Height="20" TabIndex="5" />
            </Page>
            <!-- the second -->
            <Page Name="Second" Caption="Two"></Page>
          </MultiPage>
        </Form>
        """;

    private static readonly DesignControl Label1 = new("Label1", null), Label2 = new("Label2", null), Frame1 = new("Frame1", null),
        Multi1 = new("Multi1", null), Text1 = new("Text1", null), Line1 = new("Line1", null), Option1 = new("Option1", 1);

    // A Line's ends are in the scale of what holds it, and version 1 has them in twips in a Frame too: the designer's rectangle is in pixels.
    [TestMethod]
    [DataRow("1", "", "240", "3600", "3000", "480", "3840", "3240", DisplayName = "version 1, on the form")]
    [DataRow("2", "ScaleMode='Twip'", "240", "3600", "3000", "480", "3840", "3240", DisplayName = "version 2, a form in twips")]
    [DataRow("2", "", "16", "240", "200", "32", "256", "216", DisplayName = "version 2, pixels")]
    [DataRow("2", "ScaleMode='Inch'", "1", "2", "2", "1.1667", "2.1667", "2.1667", DisplayName = "version 2, inches")]
    public void ALine_IsMovedInTheUnitItsContainerHas(string version, string scale, string x1, string y, string x2, string movedX1, string movedY, string movedX2)
    {
        var line = $"<Line Name='L' X1='{x1}' Y1='{y}' X2='{x2}' Y2='{y}' />";
        var text = $"<Form xmlns='{FormXaml.Namespace}' FormatVersion='{version}' Name='f' Width='400' Height='300' {scale}>{line}</Form>";
        var from = DrawingScale.Of(FormXaml.Read(text).Form!.Root);
        var (left, top) = from.ToTwips(double.Parse(x1, CultureInfo.InvariantCulture), double.Parse(y, CultureInfo.InvariantCulture));
        var (right, _) = from.ToTwips(double.Parse(x2, CultureInfo.InvariantCulture), 0);

        var edit = FormDesign.Place(text, [new(new("L", null), left / 15 + 16, top / 15 + 16, (right - left) / 15, 0)], English);

        Assert.AreEqual(text.Replace(line, $"<Line Name='L' X1='{movedX1}' Y1='{movedY}' X2='{movedX2}' Y2='{movedY}' />"), Applied(text, edit));
    }

    [TestMethod]
    public void ALineInAFrameOfVersion1_IsWrittenInTwips()
    {
        const string text = $"<Form xmlns='{FormXaml.Namespace}' FormatVersion='1' Name='f'><Frame Name='F'><Line Name='L' X1='150' Y1='150' X2='300' Y2='150' /></Frame></Form>";
        var line = new DesignControl("L", null);

        StringAssert.Contains(Applied(text, FormDesign.Place(text, [new(line, 20, 10, 10, 0)], English)), "X1='300' Y1='150' X2='450' Y2='150'");
        StringAssert.Contains(Applied(text, FormDesign.Set(text, [line], "X1", "4", English)), "X1='60'");
        StringAssert.Contains(Applied(text, FormDesign.Add(text, "Line", new("F", null), null, 2, 4, 10, 20, English)), "X1='30' Y1='60' X2='180' Y2='360'");
    }


    // An action on the text, and the same one on the form.
    private sealed record Row(string Name, Func<string, DesignEdit> Act, Action<FormDefinition> Mean);

    private static Row Set(string name, DesignControl? control, string property, string? value, Action<ComponentInstance> mean) =>
        new(name, text => FormDesign.Set(text, control is null ? [] : [control], property, value, English),
            form => mean(control is null ? form.Root : form.Find(control.Name, control.Index)!));

    private static Row Add(string name, string className, DesignControl? container, int? page, Func<FormDefinition, ComponentInstance> holder,
        Func<ComponentInstance> added) =>
        new(name, text => FormDesign.Add(text, className, container, page, 10, 20, null, null, English),
            form => added().SetContainer(holder(form), 0));

    private static ComponentInstance Placed(ComponentClass componentClass, string name, double width, double height) =>
        new ComponentInstance(componentClass, name).Set(P.Left, 10).Set(P.Top, 20).Set(P.Width, width).Set(P.Height, height).Set(P.TabIndex, (short)6);

    private static readonly Row[] Rows =
    [
        Set("replace", Label1, "Caption", "x \"y\" & 'z' <w>", c => c.Set(P.Caption, "x \"y\" & 'z' <w>")),
        Set("lines", Label1, "caption", "one\r\ntwo", c => c.Set(P.Caption, "one\r\ntwo")),
        Set("add an attribute", Label2, "Left", "12.5", c => c.Set(P.Left, 12.5)),
        Set("remove", Label1, "TabIndex", null, c => c.Reset(P.TabIndex)),
        Set("of an array", Option1, "Enabled", "false", c => c.Set(P.Enabled, false)),
        Set("of the form", null, "Caption", "Orders", c => c.Set(P.Caption, "Orders")),
        Set("under a former name", new("List1", null), "SelectionMode", "Single", c => c.Set(P.SelectionMode, SelectionMode.Single)),
        Set("a former name removed", new("List1", null), "SelectionMode", null, c => c.Reset(P.SelectionMode)),
        Set("a font", Multi1, "Font", "<Font Name=\"Tahoma\" Size=\"12\" Italic=\"True\" />", c => c.Set(P.Font, new FormFont("Tahoma", 12, Italic: true))),
        Set("a first font", Label2, "Font", "<Font Name='Tahoma' Size='12'/>", c => c.Set(P.Font, new FormFont("Tahoma", 12))),
        Set("no font", Multi1, "Font", null, c => c.Reset(P.Font)),
        new("place", text => FormDesign.Place(text, [new(Label1, 9, 8, 96, 30.126), new(Label2, 1, 2, 3, -4), new(Text1, 5, 4, 90, 20)], English), form =>
        {
            form.Find("Label1")!.Set(P.Left, 9).Set(P.Height, 30.13);
            form.Find("Label2")!.Set(P.Left, 1).Set(P.Top, 2).Set(P.Width, 3);
            form.Find("Text1")!.Set(P.Left, 5);
        }),
        new("size the form", text => FormDesign.Place(text, [new(null, 5, 5, 500, 300)], English), form => form.Root.Set(P.Width, 500)),
        new("place a line", text => FormDesign.Place(text, [new(Line1, 30, 10, 40, 20)], English),
            form => form.Find("Line1")!.Set(P.X1, 70).Set(P.X2, 30)),
        new("delete", text => FormDesign.Delete(text, [Label1, Option1], English), form =>
        {
            form.Find("Label1")!.SetContainer(null);
            form.Find("Option1", 1)!.SetContainer(null);
        }),
        new("delete a container and what it holds", text => FormDesign.Delete(text, [Text1, Multi1], English),
            form => form.Find("Multi1")!.SetContainer(null)),
        Add("add to the form", "TextBox", null, null, form => form.Root, () => Placed(ComponentClasses.TextBox, "TextBox1", 96, 24)),
        Add("add to an empty container", "CommandButton", Frame1, null, form => form.Find("Frame1")!,
            () => Placed(ComponentClasses.CommandButton, "CommandButton1", 96, 32).Set(P.Caption, "CommandButton1")),
        Add("add to the shown page", "TextBox", Multi1, null, form => form.Find("First")!, () => Placed(ComponentClasses.TextBox, "TextBox1", 96, 24)),
        Add("add to a page with an end tag", "TextBox", Multi1, 1, form => form.Find("Second")!,
            () => Placed(ComponentClasses.TextBox, "TextBox1", 96, 24)),
        Add("add a line", "Line", null, null, form => form.Root, () => new ComponentInstance(ComponentClasses.Line, "Line2")
            .Set(P.X1, 10).Set(P.Y1, 20).Set(P.X2, 106).Set(P.Y2, 20)),
        new("add a page", text => FormDesign.Add(text, "Page", Multi1, null, 0, 0, null, null, English),
            form => new ComponentInstance(ComponentClasses.Page, "Page1").Set(P.Caption, "Page1").SetContainer(form.Find("Multi1"))),
        Add("add a multipage", "MultiPage", Frame1, null, form => form.Find("Frame1")!, () =>
        {
            var added = Placed(ComponentClasses.MultiPage, "MultiPage1", 240, 160);
            new ComponentInstance(ComponentClasses.Page, "Page1").Set(P.Caption, "Page1").SetContainer(added);
            new ComponentInstance(ComponentClasses.Page, "Page2").Set(P.Caption, "Page2").SetContainer(added);
            return added;
        }),
    ];

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        Assert.IsNotEmpty(edit.Edits);
        var last = text.Length;
        foreach (var part in edit.Edits.Reverse())
        {
            Assert.IsLessThanOrEqualTo(last, part.Offset + part.Length, "two replacements overlap");
            text = text[..part.Offset] + part.Text + text[(part.Offset + part.Length)..];
            last = part.Offset;
        }

        return text;
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n");

    // The text's comments, in order: an action leaves each as it is.
    private static string[] Comments(string text) =>
        [.. System.Text.RegularExpressions.Regex.Matches(text, "<!--.*?-->", System.Text.RegularExpressions.RegexOptions.Singleline).Select(m => m.Value)];

    [TestMethod]
    [DataRow("\n", '"')]
    [DataRow("\r\n", '"')]
    [DataRow("\n", '\'')]
    [DataRow("\r\n", '\'')]
    public void AnAction_MakesTheTextOfTheFormItMeans(string newLine, char quote)
    {
        // The comments keep their quotes: an apostrophe in one is not a value's.
        var source = Lf(Document).Replace("=\"", $"={quote}").Replace("\" ", $"{quote} ").Replace("\">", $"{quote}>").Replace("\"\n", $"{quote}\n")
            .Replace("\n", newLine);
        Assert.IsEmpty(FormXaml.Read(source).Diagnostics.Where(d => d.Kind != FormXamlDiagnosticKind.UnknownProperty).ToArray());

        foreach (var row in Rows)
        {
            var meant = FormXaml.Read(source).Form!;
            row.Mean(meant);

            var text = Applied(source, row.Act(source));

            Assert.AreEqual(FormXaml.Write(meant), FormXaml.Write(FormXaml.Read(text).Form!), row.Name);
            if (!row.Name.StartsWith("delete a container", StringComparison.Ordinal))
                CollectionAssert.AreEqual(Comments(source), Comments(text), row.Name);
            Assert.AreEqual(newLine == "\n" ? 0 : text.Count(c => c == '\n'), text.Count(c => c == '\r'), row.Name);
        }
    }

    [TestMethod]
    public void TheTextAroundAnAction_StaysAsItWas()
    {
        var source = Lf(Document);

        // An attribute goes below the last, as that one is written.
        Expect(FormDesign.Set(source, [Label2], "Left", "3", English), "      Caption=\"Two\" />", "      Caption=\"Two\"\n      Left=\"3\" />");
        Expect(FormDesign.Set(source, [Label1], "Caption", "New", English), "Caption=\"a > b\"", "Caption=\"New\"");
        Expect(FormDesign.Set(source, [Label1], "Caption", null, English), " Caption=\"a > b\"", "");
        Expect(FormDesign.Delete(source, [Label2], English), "  <Label\n      Name=\"Label2\"\n      Text=\"unknown\"\n      Caption=\"Two\" />\n", "");
        Expect(FormDesign.Delete(source, [Label1], English),
            "<Label Name=\"Label1\" Caption=\"a > b\" Left=\"8\" Top=\"8\" Width=\"96\" Height=\"24\" TabIndex=\"0\" />", "");

        // The first control is the one on top, so a new one goes before the others, and an empty container opens.
        Expect(FormDesign.Add(source, "Timer", null, null, 1, 2, null, null, English), "Height=\"300\">\n",
            "Height=\"300\">\n  <Timer Name=\"Timer1\" Left=\"1\" Top=\"2\" />\n");
        Expect(FormDesign.Add(source, "Timer", Frame1, null, 1, 2, null, null, English), "TabIndex=\"3\" />\n",
            "TabIndex=\"3\">\n    <Timer Name=\"Timer1\" Left=\"1\" Top=\"2\" />\n  </Frame>\n");

        void Expect(DesignEdit edit, string before, string after)
        {
            Assert.AreEqual(2, source.Split(before).Length, before);
            Assert.AreEqual(source.Replace(before, after), Applied(source, edit));
        }
    }

    // The Font element's text before, the font set, and its text after.
    [TestMethod]
    [DataRow("<Font Name='Arial' Size='9' />", "Arial", 9d, 700, false, "<Font Name='Arial' Size='9' Weight='700' />", DisplayName = "bold")]
    [DataRow("<Font Size='9'  Name='Arial' Weight='700'/>", "Tahoma", 9d, 400, true, "<Font Size='9'  Name='Tahoma' Italic='True'/>", DisplayName = "name, no weight, italic")]
    [DataRow("<Font Name='Arial' Size='9.0' Italic='false' Weight='400' />", "Arial", 9d, 400, false, null, DisplayName = "the same, written otherwise")]
    [DataRow("<Font Name='MS Sans Serif' Size='8' />", "MS Sans Serif", 8.25, 700, false, "<Font Name='MS Sans Serif' Size='8' Weight='700' />", DisplayName = "8 is drawn at 8.25")]
    [DataRow("<Font Name='MS Sans Serif' Size='8' />", "MS Sans Serif", 12d, 400, false, "<Font Name='MS Sans Serif' Size='12' />", DisplayName = "size")]
    [DataRow("<Font Name='Symbol' Size='9' Charset='2' />", "Symbol", 9d, 400, true, "<Font Name='Symbol' Size='9' Charset='2' Italic='True' />", DisplayName = "the character set stays")]
    [DataRow("<Font Name='Symbol' Size='9' Charset='2' />", "Arial", 9d, 400, false, "<Font Name='Arial' Size='9' Charset='2' />", DisplayName = "the character set stays, whatever the name")]
    [DataRow("<Font Name='Arial' Size='x' Weight='400' />", "Arial", 9d, 400, false, "<Font Name='Arial' Size='9' />", DisplayName = "not a font")]
    [DataRow("<Font />", "Arial", 9d, 400, false, "<Font Name=\"Arial\" Size=\"9\" />", DisplayName = "no attributes")]
    [DataRow("<Fount Name='Arial' Size='9' />", "Arial", 9d, 400, false, "<Font Name=\"Arial\" Size=\"9\" />", DisplayName = "another element")]
    public void AFontSet_ChangesOnlyTheAttributesThatDiffer(string before, string name, double size, int weight, bool italic, string? after)
    {
        var source = $"<Form xmlns='{FormXaml.Namespace}' FormatVersion='2' Name='F'>\r\n\t<Label Name='L'>\r\n\t\t<Label.Font>\r\n\t\t\t<!-- ours -->{before}\r\n\t\t</Label.Font>\r\n\t</Label>\r\n</Form>";
        var font = new FormFont(name, size, weight, italic);

        var edit = FormDesign.Set(source, [new("L", null)], "font", null, font, English);

        if (after is null)
        {
            Assert.IsNull(edit.Problem);
            Assert.IsEmpty(edit.Edits);
            return;
        }

        var text = Applied(source, edit);
        Assert.AreEqual(source.Replace(before, after), text);
        var read = FormXaml.Read(text).Form!.Find("L")!.Get(P.Font);
        Assert.AreEqual(font.AtDrawnSize(), read with { Charset = 0 });
    }

    [TestMethod]
    public void AFirstFont_GoesWhereTheWriterPutsIt()
    {
        var form = FormXaml.Read($"<Form xmlns='{FormXaml.Namespace}' FormatVersion='2' Name='F' />").Form!;
        form.ControlLibraries.Add(new(Guid.Empty, "2.0", "A.OCX"));
        new ComponentInstance(ComponentClasses.ListBox, "L").Set(P.Items, [new ListItem("one")]).SetContainer(form.Root);
        var source = FormXaml.Write(form);
        var font = new FormFont("Arial", 9, FormFont.BoldWeight, Underline: true);
        form.Root.Set(P.Font, font);
        form.Find("L")!.Set(P.Font, font);

        var ofForm = Applied(source, FormDesign.Set(source, [], "Font", null, font, English));

        Assert.AreEqual(FormXaml.Write(form), Applied(ofForm, FormDesign.Set(ofForm, [new("L", null)], "Font", null, font, English)));
    }

    [TestMethod]
    public void OneFont_IsSetOnSeveralControls_AndTakenBack()
    {
        var source = Lf(Document);
        var font = new FormFont("Tahoma", 12);

        var text = Applied(source, FormDesign.Set(source, [Label2, Multi1, Frame1], "Font", null, font, English));

        foreach (var name in new[] { "Label2", "Multi1", "Frame1" })
            Assert.AreEqual(font, FormXaml.Read(text).Form!.Find(name)!.Get(P.Font), name);
        var back = FormXaml.Read(Applied(text, FormDesign.Set(text, [Label2, Multi1, Frame1], "Font", null, null, English))).Form!;
        Assert.IsFalse(back.Components.Any(c => c.Class.Has(P.Font) && c.IsSet(P.Font)));
        Assert.HasCount(back.Components.Count(), FormXaml.Read(source).Form!.Components);
    }

    [TestMethod]
    [DataRow("en-CA")]
    [DataRow("fr-CA")]
    public void AFontThatADocumentCannotHold_IsRefused(string culture)
    {
        FormFont[] fonts = [default, new("", 9), new("Arial", 0), new("Arial", double.NaN), new("Arial", double.PositiveInfinity), new("Arial", 9, 1001)];
        foreach (var font in fonts)
        {
            var edit = FormDesign.Set(Document, [Label1], "Font", null, font, CultureInfo.GetCultureInfo(culture));
            Assert.IsEmpty(edit.Edits, font.ToString());
            StringAssert.StartsWith(edit.Problem, culture == "fr-CA" ? "Une police " : "A font ", font.ToString());
        }
    }

    // The contract's rule: the font is read where the property is one.
    [TestMethod]
    public void AFont_IsNotReadForAnotherProperty() =>
        Assert.AreEqual("New", FormXaml.Read(Applied(Document, FormDesign.Set(Document, [Label1], "Caption", "New", new FormFont("Arial", 9), English)))
            .Form!.Find("Label1")!.Get(P.Caption));

    [TestMethod]
    [DataRow("<Form xmlns=\"{0}\" FormatVersion=\"2\" Name=\"F\" />",
        "<Form xmlns=\"{0}\" FormatVersion=\"2\" Name=\"F\">\n  <Timer Name=\"Timer1\" Left=\"1\" Top=\"2\" />\n</Form>")]
    [DataRow("<Form xmlns=\"{0}\" FormatVersion=\"2\" Name=\"F\"><Label Name=\"A\"/></Form>",
        "<Form xmlns=\"{0}\" FormatVersion=\"2\" Name=\"F\"><Timer Name=\"Timer1\" Left=\"1\" Top=\"2\" /><Label Name=\"A\"/></Form>")]
    [DataRow("<r:Form xmlns:r=\"{0}\" FormatVersion=\"2\" Name=\"F\">\n\t<r:Label Name=\"timer1\"/>\n</r:Form>",
        "<r:Form xmlns:r=\"{0}\" FormatVersion=\"2\" Name=\"F\">\n\t<r:Timer Name=\"Timer2\" Left=\"1\" Top=\"2\" />\n\t<r:Label Name=\"timer1\"/>\n</r:Form>")]
    public void ANewControl_IsWrittenAsItsSiblingsAre(string before, string after)
    {
        before = before.Replace("{0}", FormXaml.Namespace);

        var edit = FormDesign.Add(before, "Timer", null, null, 1, 2, null, null, English);

        Assert.AreEqual(after.Replace("{0}", FormXaml.Namespace), Applied(before, edit));
        Assert.IsTrue(after.Contains($"\"{edit.Select.Single().Name}\"", StringComparison.Ordinal));
    }

    [TestMethod]
    public void APropertyWrittenAsAnElement_KeepsItsElement()
    {
        var source = $"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"F\">\n  <Form.Caption>a\nb</Form.Caption>\n</Form>";

        var text = Applied(source, FormDesign.Set(source, [], "Caption", "c\n<d>", English));

        Assert.AreEqual(source.Replace("a\nb", "c\n&lt;d&gt;"), text);
        Assert.AreEqual("c\n<d>", FormXaml.Read(text).Form!.Root.Get(P.Caption));
    }

    [TestMethod]
    public void WhatStaysTheSame_IsNotWritten()
    {
        Assert.IsEmpty(FormDesign.Place(Document, [new(Label1, 8, 8.001, 96, 24)], English).Edits);
        Assert.IsEmpty(FormDesign.Set(Document, [Label1], "Caption", "a > b", English).Edits);
        Assert.IsEmpty(FormDesign.Set(Document, [Label2], "Left", null, English).Edits);
    }

    [TestMethod]
    public void ARefusal_ChangesNothing_AndSaysWhy()
    {
        (string Name, DesignEdit Edit)[] refused =
        [
            ("a name", FormDesign.Set(Document, [Label1], "Name", "Other", English)),
            ("an index", FormDesign.Set(Document, [Option1], "Index", "4", English)),
            ("a bad number", FormDesign.Set(Document, [Label1], "Left", "wide", English)),
            ("a bad choice", FormDesign.Set(Document, [Label1], "Alignment", "Sideways", English)),
            ("a bad font", FormDesign.Set(Document, [Label1], "Font", "<Font Name=\"Arial\" />", English)),
            ("not a font", FormDesign.Set(Document, [Label1], "Font", "Arial", English)),
            ("a list", FormDesign.Set(Document, [new("List1", null)], "Items", "a", English)),
            ("no such property", FormDesign.Set(Document, [Label1, Line1], "Caption", "x", English)),
            ("no such control", FormDesign.Set(Document, [new("Option1", null)], "Caption", "x", English)),
            ("a page's place", FormDesign.Place(Document, [new(Label1, 0, 0, 1, 1), new(DesignControl.OfPage(Multi1, 0), 0, 0, 1, 1)], English)),
            ("a place that is no number", FormDesign.Place(Document, [new(Label1, double.NaN, 0, 1, 1)], English)),
            ("the form", FormDesign.Delete(Document, [new("Form1", null)], English)),
            ("no such class", FormDesign.Add(Document, "Gauge", null, null, 0, 0, null, null, English)),
            ("no container", FormDesign.Add(Document, "Label", Label1, null, 0, 0, null, null, English)),
            ("a page on a form", FormDesign.Add(Document, "Page", null, null, 0, 0, null, null, English)),
            ("no such page", FormDesign.Add(Document, "Label", Multi1, 2, 0, 0, null, null, English)),
            ("no form", FormDesign.Set("<Form", [], "Caption", "x", English)),
        ];

        foreach (var (name, edit) in refused)
        {
            Assert.IsFalse(string.IsNullOrEmpty(edit.Problem), name);
            StringAssert.EndsWith(edit.Problem, ".", name);
            Assert.IsFalse(edit.Problem!.Contains('{'), name);
            Assert.IsEmpty(edit.Edits, name);
        }
    }

    // Deleting everything selected deletes no form, as no control is the form to a selection.
    [TestMethod]
    public void DeletingTheForm_IsRefused_WhereNothingIsSelected() =>
        Assert.IsNotNull(FormDesign.Delete(Document, [], English).Problem);

    [TestMethod]
    [DataRow("Form1")]
    [DataRow("Échéancier")]
    public void AnEmptyForm_IsReadBack_AndTakesAFirstControl(string name)
    {
        var text = FormDesign.EmptyForm(name);

        var read = FormXaml.Read(text);
        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual(FormFormat.V2026_1, read.Form!.Format);
        var root = read.Form.Root;
        Assert.AreEqual((ComponentClasses.Form, name, name, 480d, 320d), (root.Class, root.Name, root.Get(P.Caption), root.Get(P.Width), root.Get(P.Height)));
        Assert.AreEqual(StartUpPosition.WindowsDefault, root.Get(P.StartUpPosition));
        Assert.IsEmpty(root.Contents);
        Assert.IsNotNull(FormXaml.Read(Applied(text, FormDesign.Add(text, "Label", null, null, 8, 8, null, null, English))).Form!.Find("Label1"));
    }

    [TestMethod]
    public void EachElement_IsFromItsStartTagToItsEndTag()
    {
        var elements = FormDesign.Elements(Document);

        CollectionAssert.AreEqual(
            new[] { null, "Label1", "Label2", "Option1", "Option1", "List1", "Frame1", "Line1", "Multi1", "Multi1", "Text1", "Multi1" },
            elements.Select(e => e.Control?.Name).ToArray());
        CollectionAssert.AreEqual(new int?[] { 0, 1 }, elements.Where(e => e.Control?.Name == "Option1").Select(e => e.Control!.Index).ToArray());
        CollectionAssert.AreEqual(new int?[] { null, 0, 1 }, elements.Where(e => e.Control?.Name == "Multi1").Select(e => e.Control!.Page).ToArray());
        string TextOf(DesignElement element) => Document.Substring(element.Offset, element.Length);
        Assert.AreEqual(Document[Document.IndexOf("<Form", StringComparison.Ordinal)..], TextOf(elements[0]));
        Assert.AreEqual("<Page Name=\"Second\" Caption=\"Two\"></Page>", TextOf(elements[^1]));
        StringAssert.StartsWith(TextOf(elements[8]), "<MultiPage Name=\"Multi1\"");
        StringAssert.EndsWith(TextOf(elements[8]), "</MultiPage>");
        Assert.IsEmpty(FormDesign.Elements("<Form"));
    }

    // Two at 0, one far past the last place, one that writes none, and one in a Frame.
    private const string Tabs = $"""
        <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="Form1">
          <TextBox Name="Last" TabIndex="4" />
          <Frame Name="Frame1" TabIndex="0">
            <TextBox Name="Inner" TabIndex="0" TabStop="False" />
          </Frame>
          <Image Name="Image1" />
          <CommandButton Name="Far" TabIndex="40" />
          <Label Name="Label1" TabIndex="2" />
        </Form>
        """;

    [TestMethod]
    public void AnElement_HasItsPlaceInTheTabOrder_AndWhetherTabStopsAtIt() =>
        CollectionAssert.AreEqual(
            new (string?, int?, bool)[]
            {
                (null, null, false), ("Last", 4, true), ("Frame1", 0, false), ("Inner", 1, false), ("Image1", null, false), ("Far", 2, true),
                ("Label1", 3, false),
            },
            FormDesign.Elements(Tabs).Select(e => (e.Control?.Name, e.TabIndex, e.IsTabStop)).ToArray());

    [TestMethod]
    public void TheTabOrder_IsTheRunningForms()
    {
        var running = UI.Run(() => new RDFormsFormView(FormXaml.Read(Tabs).Form!).TabOrder.Select(c => RDFormsControl.GetInstance(c)!.Name).ToArray());

        CollectionAssert.AreEqual(running,
            FormDesign.Elements(Tabs).Where(e => e.TabIndex is not null).OrderBy(e => e.TabIndex).Select(e => e.Control!.Name).ToArray());
    }
}
