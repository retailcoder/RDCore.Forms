using System.Globalization;
using System.Xml.Linq;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using RDCore.Forms.Tests.Controls;
using RDCore.SDK.Workspace.Pictures;
using static RDCore.Forms.Tests.Model.TestPictures;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class FormXamlTests
{
    private const string Ns = FormXaml.Namespace;

    private static string Fixture(params string[] path) => Path.Combine([AppContext.BaseDirectory, "Import", "VB6", "Fixtures", .. path]);

    private static FormXamlRead Read(string body, string root = "Form", string attributes = "") =>
        FormXaml.Read($"<{root} xmlns=\"{Ns}\" FormatVersion=\"2\" Name=\"Form1\"{attributes}>{body}</{root}>");

    private static string[] Kinds(FormXamlRead read) => [.. read.Diagnostics.Select(d => $"{d.Kind} {d.Severity}")];

    // A file saved before RDForms renamed a property, as an attribute or as a property element.
    [TestMethod]
    [DataRow("TextBox", "Text", "Value", "Oak")]
    [DataRow("ComboBox", "Text", "Value", "Oak")]
    [DataRow("ComboBox", "Style", "DropDownStyle", "DropdownList")]
    [DataRow("CommandButton", "Style", "ButtonStyle", "Graphical")]
    [DataRow("CheckBox", "Style", "ButtonStyle", "Graphical")]
    [DataRow("OptionButton", "Style", "ButtonStyle", "Graphical")]
    [DataRow("MultiPage", "Style", "TabStyle", "Buttons")]
    [DataRow("MultiPage", "Value", "SelectedIndex", "1")]
    [DataRow("TabStrip", "Style", "TabStyle", "Buttons")]
    [DataRow("TabStrip", "Value", "SelectedIndex", "1")]
    [DataRow("Shape", "BorderStyle", "LineStyle", "Dash")]
    [DataRow("Shape", "BorderWidth", "LineWidth", "3")]
    [DataRow("Line", "BorderStyle", "LineStyle", "Dot")]
    [DataRow("Line", "BorderWidth", "LineWidth", "3")]
    [DataRow("PictureBox", "DrawWidth", "LineWidth", "3")]
    [DataRow("ListBox", "MultiSelect", "SelectionMode", "Extended")]
    [DataRow("FileListBox", "MultiSelect", "SelectionMode", "Extended")]
    public void AFormerName_IsReadIntoItsProperty_WithNothingReported_AndWrittenByItsNewName(string className, string former, string name,
        string text)
    {
        foreach (var body in new[]
        {
            $"<{className} Name=\"Control1\" {former}=\"{text}\" />",
            $"<{className} Name=\"Control1\"><{className}.{former}>{text}</{className}.{former}></{className}>",
        })
        {
            var read = Read(body);

            Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
            var control = read.Form!.Root.Contents.Single();
            Assert.IsEmpty(control.UnmodelledProperties);
            Assert.AreEqual(text, control.GetBoxed(control.Class.Property(name)!)!.ToString());
            var written = FormXaml.Write(read.Form!);
            StringAssert.Contains(written, $" {name}=\"{text}\"");
            Assert.DoesNotContain($" {former}=", written);
        }
    }

    // A list's selection mode was named as VB names it: None and Simple are Single and Multiple.
    [TestMethod]
    [DataRow("ListBox", "None", SelectionMode.Single)]
    [DataRow("ListBox", "Simple", SelectionMode.Multiple)]
    [DataRow("ListBox", "simple", SelectionMode.Multiple)]
    [DataRow("FileListBox", "Simple", SelectionMode.Multiple)]
    [DataRow("FileListBox", "2", SelectionMode.Extended)]
    public void AFormerSelectionMode_IsReadAsItsNewName(string className, string text, SelectionMode mode)
    {
        foreach (var body in new[]
        {
            $"<{className} Name=\"Control1\" MultiSelect=\"{text}\" />",
            $"<{className} Name=\"Control1\"><{className}.MultiSelect>{text}</{className}.MultiSelect></{className}>",
        })
        {
            var read = Read(body);

            Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
            var control = read.Form!.Root.Contents.Single();
            Assert.IsEmpty(control.UnmodelledProperties);
            Assert.AreEqual(mode, control.Get(P.SelectionMode));
        }
    }

    // A CheckBox's and an OptionButton's CheckAlign was kept as VB's Alignment, a number.
    [TestMethod]
    [DataRow("CheckBox", "0", CheckAlign.Left)]
    [DataRow("CheckBox", "1", CheckAlign.Right)]
    [DataRow("OptionButton", "1", CheckAlign.Right)]
    public void AFormerAlignmentOfABox_IsItsCheckAlign(string className, string text, CheckAlign side)
    {
        var read = Read($"<{className} Name=\"Control1\" Alignment=\"{text}\" />");

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        var control = read.Form!.Root.Contents.Single();
        Assert.IsEmpty(control.UnmodelledProperties);
        Assert.AreEqual(side, control.Get(P.CheckAlign));
    }

    [TestMethod]
    [DataRow("Form")]
    [DataRow("UserControl")]
    public void ARootsFormerDrawWidth_IsItsLineWidth(string rootClass)
    {
        var read = FormXaml.Read($"<{rootClass} xmlns=\"{Ns}\" FormatVersion=\"2\" Name=\"Root1\" DrawWidth=\"3\" />");

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual((short)3, read.Form!.Root.Get(P.LineWidth));
    }

    [TestMethod]
    public void AFormsWindowState_IsWrittenByItsName_AndReadBack()
    {
        var written = FormXaml.Write(new FormDefinition(
            new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.WindowState, WindowState.Maximized)));
        var read = FormXaml.Read(written);

        StringAssert.Contains(written, " WindowState=\"Maximized\"");
        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(WindowState.Maximized, read.Form!.Root.Get(P.WindowState));
    }

    [TestMethod]
    [DataRow("<ComboBox Name=\"Combo1\" Style=\"SimpleCombo\" DropDownStyle=\"DropdownList\" />")]
    [DataRow("<ComboBox Name=\"Combo1\" DropDownStyle=\"DropdownList\" Style=\"SimpleCombo\" />")]
    [DataRow("<ComboBox Name=\"Combo1\" DropDownStyle=\"DropdownList\"><ComboBox.Style>SimpleCombo</ComboBox.Style></ComboBox>")]
    [DataRow("<ComboBox Name=\"Combo1\" Style=\"SimpleCombo\"><ComboBox.DropDownStyle>DropdownList</ComboBox.DropDownStyle></ComboBox>")]
    public void WhereAFileHasAFormerNameAndTheNewOne_TheNewOneWins(string body)
    {
        var read = Read(body);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(DropDownStyle.DropdownList, read.Form!.Root.Contents.Single().Get(P.DropDownStyle));
    }

    [TestMethod]
    [DataRow("<TextBox Name=\"Text1\" Text=\"old\" Value=\"new\" />")]
    [DataRow("<TextBox Name=\"Text1\" Value=\"new\" Text=\"old\" />")]
    public void WhereATextBoxHasTextAndValue_TheValueWins(string body)
    {
        var read = Read(body);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual("new", read.Form!.Root.Contents.Single().Get(P.TextValue));
    }

    // A file saved when a scroll bar was one of two classes, with a property as an attribute and as a property element.
    [TestMethod]
    [DataRow("HScrollBar", ControlOrientation.Horizontal)]
    [DataRow("VScrollBar", ControlOrientation.Vertical)]
    public void AFormerScrollBarElement_IsAScrollBarOfItsOrientation_WithNothingReported(string element, ControlOrientation orientation)
    {
        var read = Read($"<Frame Name=\"Frame1\"><{element} Name=\"Bar1\" Min=\"2\"><{element}.Max>50</{element}.Max></{element}></Frame>");

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        var bar = read.Form!.Find("Bar1")!;
        Assert.AreSame(ComponentClasses.ScrollBar, bar.Class);
        Assert.AreEqual("Frame1", bar.Container!.Name);
        Assert.AreEqual((orientation, (short)2, (short)50), (bar.Get(P.Orientation), bar.Get(P.Min), bar.Get(P.Max)));
        Assert.IsEmpty(bar.UnmodelledProperties);
        var written = FormXaml.Write(read.Form!);
        StringAssert.Contains(written, "<ScrollBar ");
        StringAssert.Contains(written, $" Orientation=\"{orientation}\"");
        Assert.DoesNotContain(element, written);
    }

    [TestMethod]
    public void AFormerNamesValueThatCannotBeRead_IsKeptAsTextUnderTheNameWritten()
    {
        var read = Read("<ComboBox Name=\"Combo1\" Style=\"Sideways\" />");

        CollectionAssert.AreEqual(new[] { "InvalidValue Warning" }, Kinds(read));
        Assert.AreEqual(new UnmodelledProperty("Style", "Sideways"), read.Form!.Root.Contents.Single().UnmodelledProperties.Single());
    }

    [TestMethod]
    [DataRow("Intrinsics.frm")]
    [DataRow("Misplaced.frm")]
    [DataRow("UserScale.frm")]
    [DataRow("HexIDE", "five", "Form1.frm")]
    [DataRow("HexIDE", "imagelist-three", "Form1.frm")]
    [DataRow("HexIDE", "member-attributes", "Main.frm")]
    [DataRow("HexIDE", "richtextbox", "Form1.frm")]
    [DataRow("HexIDE", "updown", "Form1.frm")]
    public void AnImportedForm_IsWrittenAndReadBack_WithNothingReportedAndNothingLost(params string[] path)
    {
        var form = VB6FormReader.ReadFile(Fixture(path)).Form!;
        var written = FormXaml.Write(form);

        var read = FormXaml.Read(written);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(FormXaml.FormatVersion, read.FormatVersion);
        Assert.AreEqual(written, FormXaml.Write(read.Form!));
        Assert.AreEqual(form.Components.Count(), read.Form!.Components.Count());
    }

    [TestMethod]
    public void AnImportedFormsValues_ComeBackAsTheyWere()
    {
        var form = VB6FormReader.ReadFile(Fixture("Intrinsics.frm")).Form!;

        var read = FormXaml.Read(FormXaml.Write(form)).Form!;

        foreach (var (before, after) in form.Components.Zip(read.Components))
        {
            Assert.AreEqual((before.Class, before.Name, before.Index), (after.Class, after.Name, after.Index));
            Assert.AreEqual(before.Container?.Name, after.Container?.Name);
            // A picture set to none is the default, and is not written; a Null Value is written, as Null.
            CollectionAssert.AreEquivalent(before.SetValues.Where(v => v.Value is not null || v.Key.ValueType == typeof(bool?)).Select(v => v.Key).ToList(),
                after.SetValues.Keys.ToList(), before.Name);
            foreach (var (property, value) in before.SetValues)
                Assert.AreEqual(FormXamlTestValues.Text(value), FormXamlTestValues.Text(after.GetBoxed(property)), $"{before.Name}.{property.Name}");
            CollectionAssert.AreEqual(before.UnmodelledProperties, after.UnmodelledProperties, before.Name);
        }

        CollectionAssert.AreEqual(form.ControlLibraries, read.ControlLibraries);
    }

    [TestMethod]
    public void AMenusShortcut_IsWrittenAsVBWritesIt_AndReadBack()
    {
        var form = VB6FormReader.ReadFile(Fixture("Intrinsics.frm")).Form!;

        var written = FormXaml.Write(form);
        var read = FormXaml.Read(written);

        StringAssert.Contains(written, "Shortcut=\"^O\"");
        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(new MenuShortcut(79, ShortcutModifiers.Ctrl),
            read.Form!.Components.Single(c => c.Name == "mnuFileOpen").Get(P.Shortcut));
    }

    [TestMethod]
    [DataRow("+{F2}", (short)113, ShortcutModifiers.Shift)]
    [DataRow("+^{DEL}", (short)46, ShortcutModifiers.Shift | ShortcutModifiers.Ctrl)]
    public void AShortcutAttribute_IsReadAsVBWritesIt(string text, short keyCode, ShortcutModifiers modifiers)
    {
        var read = Read($"<Menu Name=\"mnuA\" Caption=\"A\" Shortcut=\"{text}\" />");

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(new MenuShortcut(keyCode, modifiers), read.Form!.Components.Single(c => c.Name == "mnuA").Get(P.Shortcut));
    }

    // The checked state is one shape in a form's file: Value is True, False or Null on a CheckBox as on a ToggleButton, with TripleState, and a
    // ListBox's CheckBoxes is a Boolean.
    [TestMethod]
    [DataRow("True", true)]
    [DataRow("False", false)]
    [DataRow("Null", null)]
    public void ACheckBoxsValue_IsTrueFalseOrNull_AndRoundTrips(string text, bool? expected)
    {
        var read = Read($"<CheckBox Name=\"Check1\" TripleState=\"True\" Value=\"{text}\" /><ListBox Name=\"List1\" CheckBoxes=\"True\" />");
        var check = read.Form!.Components.Single(c => c.Name == "Check1");
        var again = FormXaml.Read(FormXaml.Write(read.Form!)).Form!;

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(expected, check.Get(P.TriStateValue));
        Assert.IsTrue(check.Get(P.TripleState));
        Assert.AreEqual(expected, again.Components.Single(c => c.Name == "Check1").Get(P.TriStateValue));
        Assert.IsTrue(read.Form.Components.Single(c => c.Name == "List1").Get(P.CheckBoxes));
        Assert.IsTrue(again.Components.Single(c => c.Name == "List1").Get(P.CheckBoxes));
    }

    [TestMethod]
    public void ACheckBoxWithItsDefaults_WritesNoValueAndNoTripleState()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.CheckBox, "Check1").SetContainer(root);

        StringAssert.Contains(FormXaml.Write(new FormDefinition(root)), "<CheckBox Name=\"Check1\" />");
    }

    [TestMethod]
    public void ATextLongerThanItsBoxsMaxLength_IsWrittenAndReadBackWhole()
    {
        var read = Read("<TextBox Name=\"Text1\" MaxLength=\"3\" Text=\"abcdef\" />");
        var box = read.Form!.Components.Single(c => c.Name == "Text1");

        var again = FormXaml.Read(FormXaml.Write(read.Form!)).Form!.Components.Single(c => c.Name == "Text1");

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual("abcdef", box.Get(P.TextValue));
        Assert.AreEqual("abcdef", again.Get(P.TextValue));
        Assert.AreEqual(3, again.Get(P.MaxLength));
    }

    [TestMethod]
    public void AForm_IsWrittenAsTheFormatHasIt()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Caption, "Hello").Set(P.Width, 320.0)
            .Set(P.BackColor, FormColor.FromSystem(SystemColor.ButtonFace)).Set(P.ForeColor, FormColor.FromRgb(0x12, 0x34, 0xAB));
        var form = new FormDefinition(root);
        var button = new ComponentInstance(ComponentClasses.CommandButton, "Command1").Set(P.Caption, "&OK").Set(P.Font, new FormFont("Tahoma", 9, FormFont.BoldWeight));
        button.SetContainer(root);
        var option = new ComponentInstance(ComponentClasses.OptionButton, "Option1", 2).Set(P.OptionButtonValue, true);
        option.SetContainer(root);
        var list = new ComponentInstance(ComponentClasses.ListBox, "List1")
            .Set(P.Items, [new("a") { Name = "first", Tag = "t", Value = FormValue.FromLong(7) }, new("b") { Icon = Gif1x1 }])
            .Set(P.SelectionMode, SelectionMode.Extended);
        list.SetContainer(root);
        root.UnmodelledContents.Add(new UnmodelledComponent("MSComctlLib.ListViewCtrl", "ListView1", 1, "Begin MSComctlLib.ListView ListView1\r\nEnd"));

        var written = FormXaml.Write(form);

        Assert.AreEqual(
            $"""
            <Form FormatVersion="2" Name="Form1" Caption="Hello" BackColor="ButtonFace" ForeColor="#1234AB" Width="320" xmlns="{Ns}">
              <CommandButton Name="Command1" Caption="&amp;OK">
                <CommandButton.Font>
                  <Font Name="Tahoma" Size="9" Weight="700" />
                </CommandButton.Font>
              </CommandButton>
              <UnmodelledComponent TypeName="MSComctlLib.ListViewCtrl" Name="ListView1">Begin MSComctlLib.ListView ListView1&#xD;
            End</UnmodelledComponent>
              <OptionButton Name="Option1" Index="2" Value="True" />
              <ListBox Name="List1" SelectionMode="Extended">
                <ListBox.Items>
                  <ListItem Text="a" Name="first" Tag="t" Value="7" />
                  <ListItem Text="b" Icon="{Convert.ToBase64String(Gif1x1)}" />
                </ListBox.Items>
              </ListBox>
            </Form>
            """.ReplaceLineEndings("\n"), written);
    }

    [TestMethod]
    [DataRow("two\r\nlines")]
    [DataRow("a\ttab")]
    [DataRow("  spaced  ")]
    [DataRow("nul\0and\u0001control")]
    [DataRow("<&\"'>")]
    [DataRow("")]
    public void AStringOfAnyCharacters_ComesBackAsItWas(string text)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Caption, text);
        var list = new ComponentInstance(ComponentClasses.ListBox, "List1").SetItems([text]);
        list.SetContainer(root);
        root.UnmodelledProperties.Add(new UnmodelledProperty("Odd", text));
        root.UnmodelledContents.Add(new UnmodelledComponent("X.Y", "Y1", 0, text));

        var read = FormXaml.Read(FormXaml.Write(new FormDefinition(root)));

        Assert.IsEmpty(read.Diagnostics);
        var form = read.Form!.Root;
        Assert.AreEqual(text, form.Get(P.Caption));
        Assert.AreEqual(text, form.Contents.Single().ItemTexts().Single());
        Assert.AreEqual(text, form.UnmodelledProperties.Single().Text);
        Assert.AreEqual(text, form.UnmodelledContents.Single().Text);
    }

    [TestMethod]
    public void AFile_IsWrittenAsUtf8WithADeclaration_AndReadBack()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rdforms-{Guid.NewGuid():N}.xaml");
        try
        {
            FormXaml.WriteFile(new FormDefinition(new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Caption, "é")), path);

            var bytes = File.ReadAllBytes(path);
            var read = FormXaml.ReadFile(path);

            Assert.AreEqual("<?xml", System.Text.Encoding.ASCII.GetString(bytes, 0, 5));
            Assert.AreEqual("é", read.Form!.Root.Get(P.Caption));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow("", DisplayName = "an empty document")]
    [DataRow("<Form", DisplayName = "an element left open")]
    [DataRow("<!DOCTYPE Form [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\">]><Form>&b;</Form>", DisplayName = "a DTD")]
    [DataRow("<Form xmlns=\"https://rubberduckvba.ca/schemas/rdforms\" Name=\"Form1\"><Label Name=\"a\" Name=\"b\" /></Form>", DisplayName = "an attribute twice")]
    public void ADocumentThatIsNotWellFormed_HoldsNoForm(string document)
    {
        var read = FormXaml.Read(document);

        Assert.IsNull(read.Form);
        CollectionAssert.AreEqual(new[] { "MalformedDocument Error" }, Kinds(read));
    }

    [TestMethod]
    [DataRow("<Form Name=\"Form1\" />", DisplayName = "no namespace")]
    [DataRow("<Window xmlns=\"https://rubberduckvba.ca/schemas/rdforms\" Name=\"Form1\" />", DisplayName = "an element of no class")]
    [DataRow("<CommandButton xmlns=\"https://rubberduckvba.ca/schemas/rdforms\" Name=\"Form1\" />", DisplayName = "a control")]
    [DataRow("<Window xmlns=\"https://github.com/avaloniaui\" />", DisplayName = "an Avalonia window")]
    public void ADocumentWhoseRootIsNotAFormsRoot_HoldsNoForm(string document)
    {
        var read = FormXaml.Read(document);

        Assert.IsNull(read.Form);
        CollectionAssert.AreEqual(new[] { "NotAForm Error" }, Kinds(read));
    }

    [TestMethod]
    public void ARootWithNoName_LeavesTheDocumentWithNoForm()
    {
        var read = FormXaml.Read($"<UserControl xmlns=\"{Ns}\" FormatVersion=\"2\" />");

        Assert.IsNull(read.Form);
        CollectionAssert.AreEqual(new[] { "NamelessComponent Error" }, Kinds(read));
    }

    // Version 1's unit was twips where a component stated none. What its code draws and reads stays the same, and the file says so once written.
    [TestMethod]
    [DataRow("Form")]
    [DataRow("UserControl")]
    public void AVersion1Document_StatesItsTwips_AndIsWrittenAsVersion2(string root)
    {
        var body = "<PictureBox Name=\"Picture1\" /><PictureBox Name=\"Picture2\" ScaleMode=\"Pixel\" /><Line Name=\"Line1\" X1=\"150\" X2=\"450\" />"
            + "<Frame Name=\"Frame1\"><Line Name=\"Line2\" X1=\"150\" X2=\"450\" /><PictureBox Name=\"Picture3\"><Line Name=\"Line3\" X2=\"450\" /></PictureBox></Frame>";
        var first = FormXaml.Read($"<{root} xmlns=\"{Ns}\" FormatVersion=\"1\" Name=\"Form1\">{body}</{root}>");
        var written = FormXaml.Write(first.Form!);

        var again = FormXaml.Read(written);

        Assert.IsEmpty(first.Diagnostics, string.Join(Environment.NewLine, first.Diagnostics));
        Assert.AreEqual((1, 2), (first.FormatVersion, again.FormatVersion));
        Expect.Lines(
        [
            "Form1 ScaleMode=\"Twip\"",
            "Picture1 ScaleMode=\"Twip\"",
            "Picture2 ScaleMode=\"Pixel\"",
            "Line1 X1=\"150\" X2=\"450\"",
            "Frame1",
            "Line2 X1=\"10\" X2=\"30\"",
            "Picture3 ScaleMode=\"Twip\"",
            "Line3 X2=\"450\"",
        ], XDocument.Parse(written).Descendants().Select(element => string.Join(" ", element.Attributes()
            .Where(a => a.Name.LocalName is "ScaleMode" or "X1" or "X2").Select(a => a.ToString()).Prepend(element.Attribute("Name")!.Value))));
        Assert.AreEqual(written, FormXaml.Write(again.Form!));
    }

    // Version 2, or no version that can be read: pixels.
    [TestMethod]
    [DataRow(" FormatVersion=\"2\"")]
    [DataRow("")]
    public void ADocumentOfNoOlderVersion_IsInPixels_WhereItStatesNoScaleMode(string version)
    {
        var form = FormXaml.Read(
            $"<Form xmlns=\"{Ns}\"{version} Name=\"Form1\"><Frame Name=\"Frame1\"><Line Name=\"Line1\" X2=\"30\" /></Frame></Form>").Form!;

        Assert.AreEqual(ScaleMode.Pixel, form.Root.Get(P.ScaleMode));
        Assert.IsFalse(form.Root.IsSet(P.ScaleMode));
        Assert.AreEqual(30d, form.Find("Line1")!.Get(P.X2));
    }

    [TestMethod]
    public void ALaterFormatVersion_IsReadAnyway_AndNoneThatCanBeRead_IsReported()
    {
        var later = FormXaml.Read($"<Form xmlns=\"{Ns}\" FormatVersion=\"7\" Name=\"Form1\" Caption=\"Hi\" />");
        var none = FormXaml.Read($"<Form xmlns=\"{Ns}\" Name=\"Form1\" />");

        Assert.AreEqual("Hi", later.Form!.Root.Get(P.Caption));
        Assert.AreEqual(7, later.FormatVersion);
        CollectionAssert.AreEqual(new[] { "NewerFormatVersion Information" }, Kinds(later));
        Assert.IsNotNull(none.Form);
        Assert.AreEqual(0, none.FormatVersion);
        CollectionAssert.AreEqual(new[] { "InvalidValue Warning" }, Kinds(none));
    }

    // VB6's CommandButton has no ForeColor, and the model's has none.
    [TestMethod]
    public void ACommandButtonsForeColor_IsKeptAsText_AndReported()
    {
        var read = Read("""<CommandButton Name="Command1" ForeColor="#FF0000" />""");
        var button = read.Form!.Find("Command1")!;

        CollectionAssert.AreEqual(new[] { "UnknownProperty Warning" }, Kinds(read));
        CollectionAssert.AreEqual(new[] { new UnmodelledProperty("ForeColor", "#FF0000") }, button.UnmodelledProperties);
    }

    [TestMethod]
    public void WhatTheModelCannotHold_IsKeptAsText_AndReported()
    {
        var read = Read(
            """
            <CommandButton Name="Command1" Width="wide" Shape="2" Index="40000" />
            <Label Name="Label1" BackColor="#GG0000" Alignment="Sideways" />
            <Grid Name="Grid1"><Button /></Grid>
            <TextBox Caption="nameless" />
            <TextBox Name="Text1"><TextBox.Font><Font Size="9" /></TextBox.Font><Label.Font /></TextBox>
            """);
        var form = read.Form!;
        var button = form.Find("Command1")!;

        CollectionAssert.AreEqual(new[]
        {
            "InvalidValue Warning", "UnknownProperty Warning", "InvalidValue Warning", "InvalidValue Warning", "InvalidValue Warning",
            "UnmodelledElement Information", "NamelessComponent Warning", "InvalidValue Warning", "UnmodelledElement Information",
        }, Kinds(read));
        CollectionAssert.AreEqual(new[] { new UnmodelledProperty("Width", "wide"), new UnmodelledProperty("Shape", "2"), new UnmodelledProperty("Index", "40000") },
            button.UnmodelledProperties);
        Assert.IsNull(button.Index);
        Assert.IsFalse(button.IsSet(P.Width));
        CollectionAssert.AreEqual(new[] { "Grid", "RDForms.TextBox" }, form.Root.UnmodelledContents.Select(c => c.TypeName.Replace($"{{{Ns}}}", "")).ToArray());
        Assert.AreEqual(2, form.Root.UnmodelledContents[1].Position);
        Assert.AreEqual("Font", form.Find("Text1")!.UnmodelledProperties.Single().Name);
    }

    [TestMethod]
    public void AComponentInOneThatCannotHoldIt_IsPlacedInTheNearestThatCan()
    {
        var read = Read(
            """
            <Frame Name="Frame1">
              <CommandButton Name="Command1"><Label Name="Label1" /></CommandButton>
              <Menu Name="mnuFile"><Menu Name="mnuOpen" /></Menu>
            </Frame>
            """);
        var form = read.Form!;

        CollectionAssert.AreEqual(new[] { "MisplacedComponent Warning", "MisplacedComponent Warning" }, Kinds(read));
        Assert.AreEqual("Frame1", form.Find("Label1")!.Container!.Name);
        Assert.AreEqual("Form1", form.Find("mnuFile")!.Container!.Name);
        Assert.AreEqual("mnuFile", form.Find("mnuOpen")!.Container!.Name);
    }

    [TestMethod]
    public void AComponentNestedTooDeep_IsKeptAsText_WithItsContents()
    {
        var depth = FormXaml.MaxNestingDepth + 10;
        var body = string.Concat(Enumerable.Range(1, depth).Select(i => $"<Frame Name=\"Frame{i}\">")) + string.Concat(Enumerable.Repeat("</Frame>", depth));

        var read = Read(body);
        var form = read.Form!;

        CollectionAssert.AreEqual(new[] { "NestingTooDeep Warning" }, Kinds(read));
        Assert.AreEqual(FormXaml.MaxNestingDepth, form.Components.Count());
        Assert.AreEqual($"Frame{FormXaml.MaxNestingDepth}", form.Find($"Frame{FormXaml.MaxNestingDepth - 1}")!.UnmodelledContents.Single().Name);
    }

    [TestMethod]
    public void AFormNestedToTheLimit_IsWrittenAndReadBack()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var container = root;
        for (var i = 1; i < FormXaml.MaxNestingDepth; i++)
        {
            var frame = new ComponentInstance(ComponentClasses.Frame, $"Frame{i}");
            frame.SetContainer(container);
            container = frame;
        }

        var read = FormXaml.Read(FormXaml.Write(new FormDefinition(root)));

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual(FormXaml.MaxNestingDepth, read.Form!.Components.Count());
    }

    [TestMethod]
    public void APropertyElement_HoldsItsValueAsText_AndAPictureIsItsFileInBase64()
    {
        var read = Read(
            $"""
            <Label Name="Label1"><Label.Caption>two
            lines</Label.Caption></Label>
            <Image Name="Image1" Picture="{Convert.ToBase64String(Bitmap2x2)}" />
            <Image Name="Image2" Picture="not base64!" />
            """);
        var form = read.Form!;

        Assert.AreEqual("two\nlines", form.Find("Label1")!.Get(P.Caption));
        CollectionAssert.AreEqual(Bitmap2x2, form.Find("Image1")!.Get(P.Picture));
        CollectionAssert.AreEqual(new[] { "InvalidValue Warning" }, Kinds(read));
    }

    [TestMethod]
    public void APictureLargerThanAPictureCanBe_IsNotDecoded_AndIsAnInvalidValue()
    {
        var read = Read($"""<Image Name="Image1" Picture="{new string('A', (PictureHeader.MaxBytes + 8) / 3 * 4 + 4)}" />""");

        Assert.IsNull(read.Form!.Find("Image1")!.Get(P.Picture));
        CollectionAssert.AreEqual(new[] { "InvalidValue Warning" }, Kinds(read));
    }

    // What 0.2.x wrote for a list with item data and icons.
    [TestMethod]
    public void AListWrittenBefore_IsReadAsTheSameItems_WithNothingReported()
    {
        var read = Read(
            $"""
            <ListBox Name="List1" SelectionMode="Extended">
              <ListBox.List>
                <Item Text="a" ItemData="7" />
                <Item Text="b" ItemData="0" ItemIcon="{Convert.ToBase64String(Gif1x1)}" />
              </ListBox.List>
            </ListBox>
            """);
        var list = read.Form!.Find("List1")!;

        CollectionAssert.AreEqual(new ListItem[] { new("a") { Value = FormValue.FromLong(7) }, new("b") { Value = FormValue.FromLong(0), Icon = Gif1x1 } }, list.Get(P.Items).ToArray());
        Assert.IsEmpty(read.Diagnostics);
        Assert.IsEmpty(list.UnmodelledProperties);
        Assert.IsEmpty(list.UnmodelledContents);
    }

    [TestMethod]
    public void AListsItems_ComeBackAsTheyWere()
    {
        ListItem[] items = [new("Oak") { Name = "oak", Tag = "a <&> \"b\"", Value = FormValue.FromLong(-7), Icon = Gif1x1 }, new(""), new("Oak"),
            new("Oak") { Value = FormValue.FromString("007") }, new("Oak") { Value = FormValue.FromString("") }, new("Oak") { Value = FormValue.FromString("a <&>") }];
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.ComboBox, "Combo1").Set(P.Items, items).SetContainer(root);

        var read = FormXaml.Read(FormXaml.Write(new FormDefinition(root)));

        CollectionAssert.AreEqual(items, read.Form!.Find("Combo1")!.Get(P.Items).ToArray());
        Assert.IsEmpty(read.Diagnostics);
    }

    // A value written exactly as a Long is, is one; any other text is a String, and an item with no Value has its text.
    [TestMethod]
    public void AListItemsValue_IsALongWhereItIsWrittenAsOne_AndElseAString()
    {
        var read = Read(
            """
            <ListBox Name="List1"><ListBox.Items>
              <ListItem Text="a" Value="12" />
              <ListItem Text="b" Value="-7" />
              <ListItem Text="c" Value="007" />
              <ListItem Text="d" Value="+5" />
              <ListItem Text="e" Value=" 5" />
              <ListItem Text="f" Value="2147483647" />
              <ListItem Text="g" Value="2147483648" />
              <ListItem Text="h" Value="1.5" />
              <ListItem Text="i" Value="" />
              <ListItem Text="9" />
            </ListBox.Items></ListBox>
            """);

        Expect.Lines(
            ["Long 12", "Long -7", "String 007", "String +5", "String  5", "Long 2147483647", "String 2147483648", "String 1.5", "String ", "String 9"],
            read.Form!.Find("List1")!.Get(P.Items).Select(item => $"{item.Value.Kind} {item.Value.ToText(CultureInfo.InvariantCulture)}"));
        Assert.IsEmpty(read.Diagnostics);
    }

    // An older file left out an ItemData of 0, which is an item's value where another item of the list has a number.
    [TestMethod]
    [DataRow("""<ListItem Text="a" ItemData="7" /><ListItem Text="b" />""", "Long 7, Long 0", DisplayName = "one left out")]
    [DataRow("""<ListItem Text="a" ItemData="0" /><ListItem Text="b" />""", "String a, String b", DisplayName = "no number but 0")]
    [DataRow("""<ListItem Text="a" Value="x" ItemData="7" /><ListItem Text="b" ItemData="8" />""", "String x, Long 8", DisplayName = "both on one item")]
    public void AnItemDataWrittenBefore_IsReadAsTheValue_WithNothingReported(string items, string expected)
    {
        var read = Read($"""<ListBox Name="List1"><ListBox.Items>{items}</ListBox.Items></ListBox>""");
        var list = read.Form!.Find("List1")!;

        Assert.AreEqual(expected, string.Join(", ", list.Get(P.Items).Select(item => $"{item.Value.Kind} {item.Value.ToText(CultureInfo.InvariantCulture)}")));
        Assert.IsEmpty(read.Diagnostics);
        Assert.IsEmpty(list.UnmodelledProperties);
        Assert.DoesNotContain("ItemData", FormXaml.Write(read.Form!));
    }

    // The file has a Long or a text for a value; any other type of value is written as its text, in the same words everywhere.
    [TestMethod]
    public void AListItemsValueOfAnotherType_IsWrittenAsItsText()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Items,
            [new("a") { Value = FormValue.FromDecimal(1.50m) }, new("b") { Value = FormValue.FromBoolean(true) },
                new("c") { Value = FormValue.FromDate(new DateTime(2026, 12, 23)) }, new("d") { Value = FormValue.Null }]).SetContainer(root);

        var read = FormXaml.Read(FormXaml.Write(new FormDefinition(root)));

        CollectionAssert.AreEqual(
            new[] { "1.5", "True", "12/23/2026", "" }.Select(FormValue.FromString).ToArray(),
            read.Form!.Find("List1")!.Get(P.Items).Select(item => item.Value).ToArray());
    }

    [TestMethod]
    public void AListItemsValueThatIsNotOne_OrANameAnotherItemHas_IsKeptAsText_AndTheItemHasNone()
    {
        var read = Read(
            """
            <ListBox Name="List1"><ListBox.Items>
              <ListItem Text="a" Name="oak" />
              <ListItem Text="b" Name="OAK" ItemData="x" Icon="?" />
              <ListItem Text="c" />
              <ListItem Text="d" Name="" />
            </ListBox.Items></ListBox>
            """);
        var list = read.Form!.Find("List1")!;

        CollectionAssert.AreEqual(new ListItem[] { new("a") { Name = "oak" }, new("b"), new("c"), new("d") }, list.Get(P.Items).ToArray());
        CollectionAssert.AreEqual(
            new UnmodelledProperty[] { new("Items(1).Name", "OAK"), new("Items(1).ItemData", "x"), new("Items(1).Icon", "?") }, list.UnmodelledProperties);
        CollectionAssert.AreEqual(new[] { "InvalidValue Warning", "InvalidValue Warning", "InvalidValue Warning" }, Kinds(read));
    }

    [TestMethod]
    [DataRow("""<ListBox.List><Item Text="old" /></ListBox.List><ListBox.Items><ListItem Text="new" /></ListBox.Items>""")]
    [DataRow("""<ListBox.Items><ListItem Text="new" /></ListBox.Items><ListBox.List><Item Text="old" /></ListBox.List>""")]
    public void AListWithItemsUnderBothNames_HasTheNewOnes(string elements)
    {
        var read = Read($"""<ListBox Name="List1">{elements}</ListBox>""");

        CollectionAssert.AreEqual(new[] { "new" }, read.Form!.Find("List1")!.ItemTexts());
        Assert.IsEmpty(read.Diagnostics);
    }

    [TestMethod]
    public void AListsItems_HoldTheirDataAndIcons_TheOnesLeftOutAre0AndNone()
    {
        var read = Read(
            $"""
            <ComboBox Name="Combo1"><ComboBox.List>
              <Item Text="a" />
              <Item Text="b" ItemData="-5" ItemIcon="{Convert.ToBase64String(Gif1x1)}" />
              <Item ItemData="x" />
            </ComboBox.List></ComboBox>
            """);
        var combo = read.Form!.Find("Combo1")!;

        CollectionAssert.AreEqual(new[] { "a", "b", "" }, combo.ItemTexts());
        CollectionAssert.AreEqual(new[] { 0, -5, 0 }, combo.ItemDatas());
        CollectionAssert.AreEqual(new byte[]?[] { null, Gif1x1, null }, combo.ItemIcons(), new ByteArrayComparer());
        CollectionAssert.AreEqual(new[] { new UnmodelledProperty("ItemData(2)", "x") }, combo.UnmodelledProperties);
        CollectionAssert.AreEqual(new[] { "InvalidValue Warning" }, Kinds(read));
    }

    [TestMethod]
    public void EveryDocumentCutShortOrChanged_IsReadWithoutThrowing_AndAFormComesWithNoError()
    {
        var form = VB6FormReader.ReadFile(Fixture("Misplaced.frm")).Form!;
        var document = System.Text.Encoding.UTF8.GetBytes(FormXaml.Write(form));
        var read = 0;

        foreach (var bytes in Malformed(document, seed: 9, count: 1500))
        {
            var result = FormXaml.Read(System.Text.Encoding.UTF8.GetString(bytes));
            Assert.AreEqual(result.Form is null, result.Diagnostics.Any(d => d.Severity == FormXamlSeverity.Error));
            if (result.Form is { } readForm)
                Assert.IsTrue(readForm.Components.All(c => c.Class.Properties.Count > 0));
            read++;
        }

        Assert.IsGreaterThan(2000, read);
    }

    [TestMethod]
    public void TheFormatPagesExample_IsReadWithNothingReported()
    {
        var read = FormXaml.Read(
            """
            <Form FormatVersion="2" Name="Form1" Caption="Orders" Width="320" Height="240" xmlns="https://rubberduckvba.ca/schemas/rdforms">
              <Form.Font>
                <Font Name="Tahoma" Size="8.25" />
              </Form.Font>
              <Frame Name="Frame1" Caption="Ship by" Left="8" Top="8" Width="160" Height="80">
                <OptionButton Name="optShip" Index="0" Caption="&amp;Air" Value="True" Left="8" Top="16" Width="120" Height="20" />
                <OptionButton Name="optShip" Index="1" Caption="&amp;Sea" Left="8" Top="40" Width="120" Height="20" />
              </Frame>
              <ListBox Name="lstItems" Left="176" Top="8" Width="134" Height="80">
                <ListBox.Items>
                  <ListItem Text="Alpha" Name="alpha" Value="1" />
                  <ListItem Text="Beta" Value="20" Icon="R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==" />
                </ListBox.Items>
              </ListBox>
              <CommandButton Name="cmdOK" Caption="OK" Left="232" Top="192" Width="81" Height="33" />
            </Form>
            """);
        var form = read.Form!;

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual("&Sea", form.Find("optShip", 1)!.Get(P.Caption));
        Assert.AreEqual(new FormFont("Tahoma", 8.25), form.Root.Get(P.Font));
        Assert.IsNull(FormPictures.Inspect(form.Find("lstItems")!.Get(P.Items)[1].Icon, out _));
    }

    private sealed class ByteArrayComparer : System.Collections.IComparer
    {
        public int Compare(object? x, object? y) =>
            x is byte[] a && y is byte[] b ? (a.AsSpan().SequenceEqual(b) ? 0 : 1) : ReferenceEquals(x, y) || x is null && y is null ? 0 : 1;
    }
}

// A value as comparable text: a list or a picture by its contents.
internal static class FormXamlTestValues
{
    public static string? Text(object? value) => value switch
    {
        byte[] bytes => Convert.ToHexString(bytes),
        ListItem item => $"{item.Text}/{item.Name}/{item.Tag}/{item.HasOwnValue}/{item.Value.Kind}/{item.Value.ToText(CultureInfo.InvariantCulture)}/{Text(item.Icon)}",
        System.Collections.IEnumerable items and not string => string.Join("|", items.Cast<object?>().Select(Text)),
        _ => value?.ToString(),
    };
}
