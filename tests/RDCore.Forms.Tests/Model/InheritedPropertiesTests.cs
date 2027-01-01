using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// What a control of a 2026.1 form has from its container where it sets nothing of its own: a part of the font, a colour, the reading direction. A form in any
// other format gives its controls nothing.
[TestClass]
public sealed class InheritedPropertiesTests
{
    private static readonly FormColor Red = FormColor.FromRgb(255, 0, 0);
    private static readonly FormColor Blue = FormColor.FromRgb(0, 0, 255);
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static string Document(string body, string root = "Form", string attributes = "") =>
        $"<{root} xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\"{attributes}>{body}</{root}>";

    private static FormDefinition New(string body, string root = "Form", string attributes = "")
    {
        var read = FormXaml.Read(Document(body, root, attributes));
        Assert.IsEmpty(read.Diagnostics);
        return read.Form!;
    }

    private static string FontElement(string owner, string attributes) => $"<{owner}.Font><Font {attributes} /></{owner}.Font>";

    private static FormFont FontOf(FormDefinition form, string name) => form.Find(name)!.Get(P.Font);

    // The table of the format, written out: the classes that take each property from their container.
    [TestMethod]
    [DataRow("Font", "UserControl", "CheckBox ComboBox CommandButton Data DataGrid DirListBox DriveListBox FileListBox Frame Label ListBox MultiPage OptionButton PictureBox StatusBar TabStrip TextBox ToggleButton TreeView")]
    [DataRow("BackColor", "UserControl", "CheckBox Frame Label MultiPage OptionButton PictureBox TabStrip")]
    [DataRow("ForeColor", "UserControl", "CheckBox Frame Label MultiPage OptionButton PictureBox TabStrip")]
    [DataRow("RightToLeft", "UserControl", "CheckBox ComboBox Data Label ListBox OptionButton")]
    [DataRow("RightToLeft", "MDIForm", "CheckBox ComboBox Data Label ListBox OptionButton")]
    [DataRow("BackColor", "MDIForm", "")]
    public void TheClassesOfTheTable_HaveTheValueOfTheirContainer_AndNoOther(string name, string root, string classes)
    {
        var form = New("", root);
        var property = form.Root.Class.Property(name)!;
        object value = property == P.Font ? new FormFont("Arial", 12, 700, true, true, true, 1) : property == P.RightToLeft ? true : Red;
        Assert.IsTrue(form.Root.TrySet(property, value));

        var inheriting = new List<string>();
        foreach (var type in ComponentClasses.AddableTo(form.Root.Class).Append(ComponentClasses.Data).Where(type => type.Has(property)))
        {
            var control = form.AddControl(type, type.ClassName);
            if (Equals(value, control.GetBoxed(property)))
                inheriting.Add(type.ClassName);
            else
                Assert.AreEqual(type.DefaultOf(property), control.GetBoxed(property), type.ClassName);
        }

        Assert.AreEqual(classes, string.Join(" ", inheriting.Order(StringComparer.Ordinal)));
    }

    [TestMethod]
    public void TheNearestContainerThatSetsAColour_GivesIt_ThroughThoseThatDoNot()
    {
        var form = New("<Label Name=\"A\" /><MultiPage Name=\"M\" ForeColor=\"#0000FF\"><Page Name=\"P\"><Frame Name=\"G\"><Label Name=\"B\" />"
            + "<Label Name=\"C\" BackColor=\"ButtonFace\" /></Frame></Page></MultiPage>", attributes: " BackColor=\"#FF0000\" ForeColor=\"#FFFFFF\"");

        Assert.AreEqual((Red, FormColor.FromRgb(255, 255, 255)), (form.Find("A")!.Get(P.BackColor), form.Find("A")!.Get(P.ForeColor)));
        Assert.AreEqual((Red, Blue), (form.Find("B")!.Get(P.BackColor), form.Find("B")!.Get(P.ForeColor)));
        Assert.AreEqual((FormColor.FromSystem(SystemColor.ButtonFace), Blue), (form.Find("C")!.Get(P.BackColor), form.Find("C")!.Get(P.ForeColor)));
        Assert.IsFalse(form.Find("B")!.IsSet(P.BackColor));
    }

    [TestMethod]
    public void AValueWritten_IsTheControlsOwn_EvenWhereItIsTheContainers()
    {
        var form = New("<Label Name=\"A\" BackColor=\"#FF0000\" /><Label Name=\"B\" /><Label Name=\"C\" />", attributes: " BackColor=\"#FF0000\"");
        form.Find("C")!.Set(P.BackColor, Red);

        form.Root.Set(P.BackColor, Blue);
        Assert.AreEqual((Red, Blue, Red), (form.Find("A")!.Get(P.BackColor), form.Find("B")!.Get(P.BackColor), form.Find("C")!.Get(P.BackColor)));

        form.Find("C")!.Reset(P.BackColor);
        Assert.AreEqual(Blue, form.Find("C")!.Get(P.BackColor));
    }

    [TestMethod]
    [DataRow(FormFormat.Former)]
    [DataRow(FormFormat.VB6)]
    public void AFormInAnotherFormat_GivesItsControlsNothing(FormFormat format)
    {
        var form = New($"<Label Name=\"A\" /><Label Name=\"B\">{FontElement("Label", "Weight=\"700\"")}</Label>");
        form.Root.Format = format;
        var told = Told(form.Find("A")!);
        form.Root.Set(P.BackColor, Red).Set(P.Font, new FormFont("Arial", 12));

        Assert.AreEqual((ComponentClasses.Label.DefaultOf(P.BackColor), FormFont.Default), (form.Find("A")!.Get(P.BackColor), FontOf(form, "A")));
        Assert.AreEqual(FormFont.Default with { Weight = 700 }, FontOf(form, "B"));
        Assert.AreEqual(FormFontParts.None, form.Find("A")!.InheritedParts(P.Font));
        Assert.IsEmpty(told);

        Assert.IsTrue(form.Find("A")!.TrySet(P.Font, new FormFont("Tahoma", 9), FormFontParts.Name));
        Assert.AreEqual(new FormFont("Tahoma", 8.25), form.Find("A")!.SetValues[P.Font]);
    }

    [TestMethod]
    public void AFont_IsInheritedPartByPart()
    {
        var form = New(FontElement("Form", "Name=\"Tahoma\" Size=\"9.75\"") + "<Frame Name=\"G\">" + FontElement("Frame", "Italic=\"True\"")
            + "<Label Name=\"L\">" + FontElement("Label", "Weight=\"700\"") + "</Label></Frame>");
        Assert.AreEqual(new FormFont("Tahoma", 9.75, 700, Italic: true), FontOf(form, "L"));
        Assert.AreEqual(FormFontParts.All & ~FormFontParts.Weight, form.Find("L")!.InheritedParts(P.Font));

        form.Root.TrySet(P.Font, new FormFont("", 12), FormFontParts.Size);
        Assert.AreEqual(new FormFont("Tahoma", 12, 700, Italic: true), FontOf(form, "L"));

        form.Find("G")!.Set(P.Font, new FormFont("Arial", 9));
        Assert.AreEqual(new FormFont("Arial", 9, 700), FontOf(form, "L"));
    }

    // Each part set alone, to a value that is the container's too, and then the container's font changes in every part.
    [TestMethod]
    public void APartSet_IsTheOnlyOneTheContainerLeavesAsItIs()
    {
        var before = new FormFont("Tahoma", 9.75);
        var after = new FormFont("Arial", 12, 700, true, true, true, 2);
        foreach (var part in Enum.GetValues<FormFontParts>().Where(part => part is not (FormFontParts.None or FormFontParts.All)))
        {
            var form = New("<Label Name=\"L\" />");
            form.Root.Set(P.Font, before);
            Assert.IsTrue(form.Find("L")!.TrySet(P.Font, before, part));

            form.Root.Set(P.Font, after);

            Assert.AreEqual(after.With(before, part), FontOf(form, "L"), part.ToString());
        }
    }

    // MS Sans Serif has sizes of its own: 9 points are drawn at 8.25 in it, and at 9 in Arial.
    [TestMethod]
    public void ASizeOfItsOwn_IsDrawnAsTheNameAroundDrawsIt()
    {
        var form = New("<Label Name=\"L\">" + FontElement("Label", "Size=\"9\"") + "</Label>");
        Assert.AreEqual(8.25, FontOf(form, "L").Size);

        form.Root.Set(P.Font, new FormFont("Arial", 20.25));

        Assert.AreEqual(new FormFont("Arial", 9), FontOf(form, "L"));
    }

    private static List<string> Told(params ComponentInstance[] components)
    {
        var told = new List<string>();
        foreach (var component in components)
            component.PropertyChanged += (_, e) => told.Add($"{component} {e.Property}: {Show(e.Before)} > {Show(e.After)}");
        return told;

        static string Show(object? value) => value is FormFont font ? $"{font.Name} {font.Size.ToString(English)} {font.Weight}" : value?.ToString() ?? "";
    }

    [TestMethod]
    public void AChangeOfTheContainers_IsToldToEachControlWhoseValueChanges_AndToNoOther()
    {
        var form = New("<Label Name=\"A\" /><Frame Name=\"G\"><Label Name=\"B\">" + FontElement("Label", "Size=\"12\"")
            + "</Label></Frame><TextBox Name=\"T\" /><Label Name=\"O\" BackColor=\"#0000FF\">"
            + FontElement("Label", "Name=\"Arial\" Size=\"12\" Weight=\"400\" Italic=\"False\" Underline=\"False\" Strikethrough=\"False\" Charset=\"0\"") + "</Label>");
        var told = Told([.. form.Root.Descendants()]);

        form.Root.TrySet(P.Font, new FormFont("Tahoma", 8.25), FormFontParts.Name);
        CollectionAssert.AreEqual(new[] { "A Font: MS Sans Serif 8.25 400 > Tahoma 8.25 400", "G Font: MS Sans Serif 8.25 400 > Tahoma 8.25 400",
            "B Font: MS Sans Serif 12 400 > Tahoma 12 400", "T Font: MS Sans Serif 8.25 400 > Tahoma 8.25 400" }, told);

        told.Clear();
        form.Root.Set(P.BackColor, Red);
        form.Root.Set(P.BackColor, Red);
        form.Root.Set(P.Caption, "Orders");
        form.Root.Reset(P.BackColor);
        CollectionAssert.AreEqual(
            new[] { (Red, true), (Red, false) }.SelectMany(change => new[] { "A", "G", "B" }.Select(name =>
                change.Item2 ? $"{name} BackColor: {FormColor.FromSystem(SystemColor.ButtonFace)} > {Red}" : $"{name} BackColor: {Red} > {FormColor.FromSystem(SystemColor.ButtonFace)}")).ToArray(), told);
    }

    [TestMethod]
    public void AControlPlacedInAnotherContainer_KeepsItsOwn_AndHasTheRestFromThere()
    {
        var form = New("<Frame Name=\"G\" BackColor=\"#0000FF\" ForeColor=\"#0000FF\">" + FontElement("Frame", "Name=\"Arial\" Weight=\"700\"") + "</Frame>"
            + "<PictureBox Name=\"X\" ForeColor=\"#FF0000\"><Label Name=\"L\">" + FontElement("Label", "Size=\"12\"") + "</Label></PictureBox>", attributes: " BackColor=\"#FF0000\"");
        var (box, label) = (form.Find("X")!, form.Find("L")!);
        var told = Told(box, label);

        form.SetContainer(box, form.Find("G"));

        Assert.AreEqual((Blue, Red), (box.Get(P.BackColor), box.Get(P.ForeColor)));
        Assert.AreEqual((Blue, Red, new FormFont("Arial", 12, 700)), (label.Get(P.BackColor), label.Get(P.ForeColor), label.Get(P.Font)));
        CollectionAssert.AreEqual(new[] { "X Font: MS Sans Serif 8.25 400 > Arial 8.25 700", $"X BackColor: {Red} > {Blue}",
            "L Font: MS Sans Serif 12 400 > Arial 12 700", $"L BackColor: {Red} > {Blue}" }, told);
    }

    [TestMethod]
    public void ACopy_AndALoadedElement_InheritWhatTheirSourceDoes()
    {
        var form = New("<Label Name=\"L\" Index=\"0\">" + FontElement("Label", "Weight=\"700\"") + "</Label>");
        var loaded = form.ArrayOf("L")!.Load(1);
        var copy = form.Copy();
        form.Root.Set(P.Font, new FormFont("Arial", 12));
        copy.Root.Set(P.Font, new FormFont("Tahoma", 9));

        Assert.AreEqual(new FormFont("Arial", 12, 700), loaded.Get(P.Font));
        Assert.AreEqual(new FormFont("Tahoma", 9, 700), copy.Root.Contents[0].Get(P.Font));
    }

    // A control writes each part it sets, the default included, and no other; a root leaves its defaults out.
    [TestMethod]
    public void TheWriter_WritesThePartsTheControlSets()
    {
        var form = New("<Label Name=\"L\">" + FontElement("Label", "Weight=\"400\" Italic=\"False\"") + "</Label><Label Name=\"M\" />");
        form.Find("M")!.Set(P.Font, new FormFont("Arial", 9));
        form.Root.Set(P.Font, new FormFont("Tahoma", 9, 700));

        var written = FormXaml.Write(form);

        StringAssert.Contains(written, "<Font Weight=\"400\" Italic=\"False\" />");
        StringAssert.Contains(written, "<Font Name=\"Arial\" Size=\"9\" Weight=\"400\" Italic=\"False\" Underline=\"False\" Strikethrough=\"False\" Charset=\"0\" />");
        StringAssert.Contains(written, "<Font Name=\"Tahoma\" Size=\"9\" Weight=\"700\" />");
        var read = FormModelAssert.RoundTripsThroughXaml(form);
        Assert.AreEqual(form.Find("L")!.InheritedParts(P.Font), read.Find("L")!.InheritedParts(P.Font));
        Assert.AreEqual(FormFontParts.None, read.Find("M")!.InheritedParts(P.Font));
    }

    // A label on a form in Tahoma 9, bold: its Font element, the font a designer sets, and the element after.
    [TestMethod]
    [DataRow("", "Tahoma", 9d, 400, "<Font Weight=\"400\" />", DisplayName = "a first part")]
    [DataRow("", "Tahoma", 9d, 700, null, DisplayName = "the container's font")]
    [DataRow("<Font Italic=\"False\" />", "Arial", 9d, 700, "<Font Italic=\"False\" Name=\"Arial\" />", DisplayName = "one part more")]
    [DataRow("<Font Weight=\"400\" />", "Tahoma", 9d, 700, "<Font Weight=\"700\" />", DisplayName = "a part it has")]
    public void TheDesigner_WritesThePartsOfAFontThatChange(string element, string name, double size, int weight, string? after)
    {
        string With(string font) => Document(FontElement("Form", "Name=\"Tahoma\" Size=\"9\" Weight=\"700\"") + $"<Label Name=\"L\">{(font.Length == 0 ? "" : $"<Label.Font>{font}</Label.Font>")}</Label>");
        var source = With(element);

        var edit = FormDesign.Set(source, [new("L", null)], "Font", null, new FormFont(name, size, weight), English);

        Assert.IsNull(edit.Problem);
        if (after is null)
        {
            Assert.IsEmpty(edit.Edits);
            return;
        }
        var text = edit.Edits.Reverse().Aggregate(source, (now, change) => now[..change.Offset] + change.Text + now[(change.Offset + change.Length)..]);
        StringAssert.Contains(text, after);
        Assert.AreEqual(new FormFont(name, size, weight), FontOf(FormXaml.Read(text).Form!, "L"));
    }
}
