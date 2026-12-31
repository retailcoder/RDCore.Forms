using System.Globalization;
using System.Text;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using RDCore.SDK.Workspace.Forms;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Xaml;

// The format 2026.1: what tells it from a former document, what each of the two means, and what is kept for a later version.
[TestClass]
public sealed class Format2026Tests
{
    private const string New = FormXaml.Namespace2026_1;
    private const string Former = FormXaml.Namespace;

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static string Form(string body, string attributes = "") => $"<Form xmlns=\"{New}\" Name=\"Form1\"{attributes}>{body}</Form>";

    private static string FormerForm(string body, string attributes = "") => $"<Form xmlns=\"{Former}\" FormatVersion=\"2\" Name=\"Form1\"{attributes}>{body}</Form>";

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        foreach (var each in edit.Edits.Reverse())
            text = text.Remove(each.Offset, each.Length).Insert(each.Offset, each.Text);
        return text;
    }

    private static T InCulture<T>(string name, Func<T> answer)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        try
        {
            return answer();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    // What the platform says of a form's document that is not read.
    private static string? Said(string document, string culture = "en-US") => InCulture(culture, () =>
    {
        FormDesigner.Register(FormXamlDocumentReader.Instance);
        Assert.IsNull(FormDesigner.Read("Forms/Form1.rdform", "Attribute VB_Name = \"Form1\"\r\n", Encoding.UTF8.GetBytes(document), out var problem));
        return problem?.Message;
    });

    [TestMethod]
    [DataRow(New, FormFormat.V2026_1)]
    [DataRow(Former, FormFormat.Former)]
    public void TheNamespaceOfTheRoot_IsTheFormatOfTheForm_AndOfItsControls(string ns, FormFormat format)
    {
        var form = FormXaml.Read($"<Form xmlns=\"{ns}\" Name=\"Form1\"><Frame Name=\"Frame1\"><Label Name=\"Label1\" /></Frame></Form>").Form!;

        Assert.AreEqual(format, form.Format);
        Assert.AreEqual(format, form.Find("Label1")!.Format);
        Assert.AreEqual(format, form.Copy().Format);
    }

    [TestMethod]
    [DataRow("2027.1")]
    [DataRow("2026.2")]
    [DataRow("2026.10")]
    [DataRow("2026.1.1")]
    public void ALaterFormat_IsNoForm_AndOneMessageWithBothFormats(string format)
    {
        // Nothing else is said, whatever the later format has: here a root and an attribute that nothing knows.
        var document = $"<Window xmlns=\"https://rubberduckvba.ca/schemas/{format}/rdforms\" Colour=\"Red\" />";
        var read = InCulture("en-US", () => FormXaml.Read(document));

        Assert.IsNull(read.Form);
        var said = read.Diagnostics.Single();
        Assert.AreEqual((K.LaterFormat, FormXamlSeverity.Error), (said.Kind, said.Severity));
        StringAssert.Contains(said.Message, format);
        Assert.AreEqual($"Form1.xaml is in format {format}. This version of RDForms reads formats up to 2026.1.", Said(document));
        Assert.AreEqual($"Form1.xaml est au format {format}. Cette version de RDForms lit les formats jusqu'à 2026.1.", Said(document, "fr-CA"));
    }

    [TestMethod]
    [DataRow("https://rubberduckvba.ca/schemas/2025.9/rdforms")]
    [DataRow("https://rubberduckvba.ca/schemas/2026.01/rdforms")]
    [DataRow("https://rubberduckvba.ca/schemas/next/rdforms")]
    [DataRow("https://rubberduckvba.ca/schemas//rdforms")]
    [DataRow("https://rubberduckvba.ca/schemas/2027.1/rdforms/")]
    [DataRow("https://example.com/schemas/2027.1/rdforms")]
    [DataRow("")]
    public void AnyOtherNamespace_IsNotAForm(string ns) =>
        Assert.AreEqual(K.NotAForm, FormXaml.Read($"<Form xmlns=\"{ns}\" Name=\"Form1\" />").Diagnostics.Single().Kind);

    [TestMethod]
    [DataRow("Form")]
    [DataRow("MDIForm")]
    [DataRow("UserControl")]
    [DataRow("PropertyPage")]
    public void EachRoot_IsWrittenWithItsNamespaceFirst_AndReadBack(string rootClass)
    {
        var root = new ComponentInstance(ComponentClasses.ByTypeName("RDForms." + rootClass)!, "Root1") { Format = FormFormat.V2026_1 };
        new ComponentInstance(ComponentClasses.Timer, "Timer1").SetContainer(root);

        var written = FormXaml.Write(new FormDefinition(root));

        Assert.AreEqual($"<{rootClass} xmlns=\"{New}\" Name=\"Root1\">\n  <Timer Name=\"Timer1\" />\n</{rootClass}>", written);
        Assert.AreEqual(written, FormXaml.Write(FormXaml.Read(written).Form!));
    }

    [TestMethod]
    public void ANewForm_IsWrittenInTheFormatAsked()
    {
        Assert.AreEqual($"<Form xmlns=\"{New}\" Name=\"Board\" Caption=\"Board\" StartUpPosition=\"WindowsDefault\" Width=\"480\" Height=\"320\" />",
            FormDesign.EmptyForm("Board", FormFormat.V2026_1));
        Assert.AreEqual($"<Form FormatVersion=\"2\" Name=\"Board\" Caption=\"Board\" StartUpPosition=\"WindowsDefault\" Width=\"320\" Height=\"240\" xmlns=\"{Former}\" />",
            FormDesign.EmptyForm("Board", FormFormat.Former));
    }

    [TestMethod]
    public void AFormerForm_IsWrittenAsAFormerForm()
    {
        var written = FormXaml.Write(FormXaml.Read(FormerForm("<Label Name=\"Label1\" Caption=\"{draft}\" />")).Form!);

        Assert.AreEqual($"<Form FormatVersion=\"2\" Name=\"Form1\" xmlns=\"{Former}\">\n  <Label Name=\"Label1\" Caption=\"{{draft}}\" />\n</Form>", written);
    }

    [TestMethod]
    public void ANamespaceTypedLast_StaysLast_AsTheDesignerEdits()
    {
        var text = $"<Form Name=\"Form1\" xmlns=\"{New}\">\n  <Label Name=\"Label1\" Left=\"8\" Top=\"8\" />\n</Form>";
        Assert.IsEmpty(FormXaml.Read(text).Diagnostics);

        var moved = Applied(text, FormDesign.Place(text, [new(new("Label1", null), 16, 24, 96, 24)], English));
        var titled = Applied(moved, FormDesign.Set(moved, [], "Caption", "Orders", English));

        Assert.AreEqual($"<Form Name=\"Form1\" xmlns=\"{New}\" Caption=\"Orders\">\n  <Label Name=\"Label1\" Left=\"16\" Top=\"24\" />\n</Form>", titled);
    }

    // An attribute that is not known, and the comment beside its control, stay as the designer moves the control.
    [TestMethod]
    public void WhatIsNotKnown_IsReported_AndStaysInTheText()
    {
        var text = Form("\n  <!-- who --> <TextBox Name=\"Text1\" Colour=\"Red\" Left=\"8\" Top=\"8\" Width=\"90\" Height=\"20\" />\n");

        var said = FormXaml.Read(text).Diagnostics.Single();
        var moved = Applied(text, FormDesign.Place(text, [new(new("Text1", null), 16, 24, 90, 20)], English));

        Assert.AreEqual((K.UnknownProperty, FormXamlSeverity.Warning, 2), (said.Kind, said.Severity, said.Line));
        Assert.AreEqual(text.Replace("Left=\"8\" Top=\"8\"", "Left=\"16\" Top=\"24\""), moved);
    }

    // The names of older files, each with a value a former document takes.
    [TestMethod]
    [DataRow("<CheckBox Name=\"C\" Style=\"Graphical\" />", K.UnknownProperty)]
    [DataRow("<TextBox Name=\"C\" Text=\"Oak\" />", K.UnknownProperty)]
    [DataRow("<HScrollBar Name=\"C\" />", K.UnmodelledElement)]
    [DataRow("<ListBox Name=\"C\"><ListBox.List><Item Text=\"Oak\" /></ListBox.List></ListBox>", K.UnmodelledElement)]
    public void AFormerName_IsReadInAFormerDocumentOnly(string body, K kind)
    {
        Assert.IsEmpty(FormXaml.Read(FormerForm(body)).Diagnostics);
        Assert.AreEqual(kind, FormXaml.Read(Form(body)).Diagnostics.Single().Kind);
    }

    // The side of a box had this name first, and the caption's side has it now. An older version wrote the first as a number.
    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    public void ANumberForTheAlignmentOfABox_IsTheSideOfTheBox_InAFormerDocumentOnly(string box)
    {
        var body = $"<{box} Name=\"C\" Alignment=\"1\" />";

        Assert.AreEqual((CheckAlign.Right, TextAlignment.LeftJustify), Sides(FormerForm(body)));
        Assert.AreEqual((CheckAlign.Left, TextAlignment.RightJustify), Sides(Form(body)));

        static (CheckAlign, TextAlignment) Sides(string document)
        {
            var control = FormXaml.Read(document).Form!.Find("C")!;
            return (control.Get(P.CheckAlign), control.Get(P.Alignment));
        }
    }

    [TestMethod]
    public void AFormerMemberOfAnItem_IsReadInAFormerDocumentOnly()
    {
        const string body = "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"Oak\" ItemData=\"7\" /></ListBox.Items></ListBox>"
            + "<ImageList Name=\"I\"><ImageList.ListImages><ListImage Picture=\"AAAA\" Key=\"oak\" /></ImageList.ListImages></ImageList>";

        Assert.AreEqual("7 oak", Members(FormerForm(body)));
        Assert.AreEqual("Oak ", Members(Form(body)));

        static string Members(string document)
        {
            var form = FormXaml.Read(document).Form!;
            return $"{form.Find("L")!.Get(P.Items)[0].Value.ToText(CultureInfo.InvariantCulture)} {form.Find("I")!.Get(P.ListImages)[0].Name}";
        }
    }

    [TestMethod]
    public void AFormatVersion_IsAnAttributeThatIsNotKnown()
    {
        var read = FormXaml.Read(Form("<PictureBox Name=\"P\" />", " FormatVersion=\"1\""));

        Assert.AreEqual(K.UnknownProperty, read.Diagnostics.Single().Kind);
        Assert.AreEqual(ScaleMode.Pixel, read.Form!.Find("P")!.Get(P.ScaleMode));
    }

    // The table of the format's page. These numbers never change: a document without a size means them.
    [TestMethod]
    [DataRow("Label", "", 96, 24)]
    [DataRow("TextBox", "", 96, 24)]
    [DataRow("ComboBox", "", 96, 24)]
    [DataRow("CommandButton", "", 96, 32)]
    [DataRow("ToggleButton", "", 96, 32)]
    [DataRow("CheckBox", "", 144, 24)]
    [DataRow("OptionButton", "", 144, 24)]
    [DataRow("ListBox", "", 96, 96)]
    [DataRow("PictureBox", "", 96, 96)]
    [DataRow("Image", "", 96, 96)]
    [DataRow("Frame", "", 288, 192)]
    [DataRow("MultiPage", "", 240, 160)]
    [DataRow("TabStrip", "", 240, 160)]
    [DataRow("DataGrid", "", 240, 120)]
    [DataRow("TreeView", "", 160, 160)]
    [DataRow("DriveListBox", "", 160, 24)]
    [DataRow("DirListBox", "", 160, 120)]
    [DataRow("FileListBox", "", 160, 120)]
    [DataRow("Shape", "", 96, 64)]
    [DataRow("StatusBar", "", 240, 24)]
    [DataRow("Data", "", 160, 24)]
    [DataRow("ScrollBar", "", 17, 85)]
    [DataRow("ScrollBar", "Vertical", 17, 85)]
    [DataRow("ScrollBar", "Horizontal", 85, 17)]
    [DataRow("SpinButton", "", 17, 34)]
    [DataRow("SpinButton", "Vertical", 17, 34)]
    [DataRow("SpinButton", "Horizontal", 34, 17)]
    [DataRow("ProgressBar", "", 160, 24)]
    [DataRow("ProgressBar", "Horizontal", 160, 24)]
    [DataRow("ProgressBar", "Vertical", 24, 160)]
    public void ASizeThatIsNotWritten_IsTheClasssUsualOne_AndIs0InAFormerDocument(string className, string orientation, double width, double height)
    {
        var body = $"<{className} Name=\"C\"{(orientation.Length > 0 ? $" Orientation=\"{orientation}\"" : "")} />";
        var control = FormXaml.Read(Form(body)).Form!.Find("C")!;
        var former = FormXaml.Read(FormerForm(body)).Form!.Find("C")!;

        Assert.AreEqual((width, height), (control.Get(P.Width), control.Get(P.Height)));
        Assert.AreEqual(height, control.GetBoxed(P.Height));
        Assert.IsFalse(control.IsSet(P.Width) || control.IsSet(P.Height));
        Assert.AreEqual((0d, 0d), (former.Get(P.Width), former.Get(P.Height)));
    }

    [TestMethod]
    [DataRow("Form")]
    [DataRow("MDIForm")]
    [DataRow("UserControl")]
    [DataRow("PropertyPage")]
    public void ARootWithNoSize_Is480By320(string rootClass)
    {
        var root = FormXaml.Read($"<{rootClass} xmlns=\"{New}\" Name=\"Root1\" />").Form!.Root;

        Assert.AreEqual((480d, 320d), (root.Get(P.Width), root.Get(P.Height)));
    }

    [TestMethod]
    public void OneSizeWritten_LeavesTheOtherTheUsualOne_AndTakingItBackGivesTheUsualOneAgain()
    {
        var control = FormXaml.Read(Form("<CommandButton Name=\"C\" Width=\"0\" />")).Form!.Find("C")!;
        Assert.AreEqual((0d, 32d), (control.Get(P.Width), control.Get(P.Height)));

        object? after = null;
        control.PropertyChanged += (_, e) => after = e.After;
        control.Reset(P.Width);

        Assert.AreEqual(96d, after);
        Assert.AreEqual(96d, control.Get(P.Width));
    }

    [TestMethod]
    public void AControlThatCodeAdds_Is80By32_InEachFormat()
    {
        foreach (var document in new[] { Form(""), FormerForm("") })
        {
            var added = FormXaml.Read(document).Form!.AddControl("RDForms.Label", "Label1");
            Assert.AreEqual((80d, 32d), (added.Get(P.Width), added.Get(P.Height)));
        }
    }

    // Each document has its reserved thing on line 4, and another one after it.
    [TestMethod]
    [DataRow("<GridPanel />", "GridPanel")]
    [DataRow("<StackPanel Name=\"pnl\"><Label Name=\"L\" /></StackPanel>", "StackPanel")]
    [DataRow("<Frame Name=\"F\"><WrapPanel /></Frame>", "WrapPanel")]
    [DataRow("<MultiPage Name=\"M\"><Page Name=\"P\"><DockPanel /></Page></MultiPage>", "DockPanel")]
    [DataRow("<Label Name=\"L\"><GridPanel /></Label>", "GridPanel", DisplayName = "in a control that holds none")]
    [DataRow("<Label Name=\"L\" ViewModel=\"Customer\" />", "ViewModel")]
    [DataRow("<Label Name=\"L\" bindingcontext=\"\" />", "bindingcontext")]
    [DataRow("<Label Name=\"L\"><Label.ViewModel>Customer</Label.ViewModel></Label>", "ViewModel")]
    [DataRow("<Label Name=\"L\" Caption=\"{Binding Name}\" />", "{Binding Name}")]
    [DataRow("<Label Name=\"L\" Left=\"{Binding X}\" />", "{Binding X}")]
    [DataRow("<Label Name=\"L\" Colour=\"{Binding C}\" />", "{Binding C}", DisplayName = "a property that is not known")]
    [DataRow("<Label Name=\"{Binding N}\" />", "{Binding N}")]
    [DataRow("<Label Name=\"L\"><Label.Caption>{Binding Name}</Label.Caption></Label>", "{Binding Name}")]
    [DataRow("<Label Name=\"L\"><Label.Font><Font Name=\"Arial\" Size=\"{Binding S}\" /></Label.Font></Label>", "{Binding S}")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"{Binding T}\" /></ListBox.Items></ListBox>", "{Binding T}")]
    [DataRow("<TreeView Name=\"L\"><TreeView.Items><TreeItem Text=\"a\"><TreeItem Text=\"{Binding T}\" /></TreeItem></TreeView.Items></TreeView>", "{Binding T}")]
    [DataRow("<StatusBar Name=\"L\"><StatusBar.Items><StatusBarItem Caption=\"{Binding T}\" /></StatusBar.Items></StatusBar>", "{Binding T}")]
    [DataRow("<TabStrip Name=\"L\"><TabStrip.Tabs><Tab Name=\"a\" Caption=\"{Binding T}\" /></TabStrip.Tabs></TabStrip>", "{Binding T}")]
    [DataRow("<DataGrid Name=\"L\"><DataGrid.Columns><Column Caption=\"{Binding T}\" /></DataGrid.Columns></DataGrid>", "{Binding T}")]
    [DataRow("<ImageList Name=\"L\"><ImageList.ListImages><ListImage Picture=\"{Binding T}\" /></ImageList.ListImages></ImageList>", "{Binding T}")]
    public void SomethingReserved_IsNoForm_AndOneMessageThatNamesTheFirst(string body, string named)
    {
        foreach (var newLine in new[] { "\n", "\r\n" })
        {
            var document = Form(string.Join(newLine, "", "<!-- GridPanel -->", "<Label Name=\"Before\" Colour=\"Red\" />", body, "<GridPanel /><Label Name=\"After\" Colour=\"Red\" />", ""));
            var read = InCulture("en-US", () => FormXaml.Read(document));

            Assert.IsNull(read.Form);
            Assert.AreEqual(new FormXamlDiagnostic(K.ReservedForLaterVersion, FormXamlSeverity.Error, 4, $"{named} needs a later version of RDForms."),
                read.Diagnostics.Single());
            Assert.AreEqual($"Form1.xaml, line 4: {named} needs a later version of RDForms.", Said(document));
        }
    }

    [TestMethod]
    public void SomethingReserved_IsSaidInFrench_AndToTheDesigner_WhichChangesNothing()
    {
        var document = Form("\n<Label Name=\"L\" /><GridPanel />");

        StringAssert.Contains(Said(document, "fr-CA"), "GridPanel exige une version plus récente de RDForms.");
        var edit = FormDesign.Set(document, [new("L", null)], "Caption", "Oak", English);
        Assert.AreEqual("GridPanel needs a later version of RDForms.", edit.Problem);
        Assert.IsEmpty(edit.Edits);
        Assert.IsEmpty(FormXaml.NameRangesOf(document, "L"));
    }

    [TestMethod]
    [DataRow("<Label Name=\" \" />")]
    [DataRow("<Label Name=\"{} \" />")]
    public void AControlWhoseNameIsBlank_IsReportedAndLeftOut(string body)
    {
        var read = FormXaml.Read(Form(body));

        Assert.AreEqual(K.NamelessComponent, read.Diagnostics.Single().Kind);
        Assert.IsEmpty(read.Form!.Root.Contents);
    }

    // What only looks reserved: a form with one opens.
    [TestMethod]
    [DataRow("<!-- <GridPanel /> -->")]
    [DataRow("<Slider><GridPanel ViewModel=\"a\" /></Slider>", DisplayName = "in an element that is not known")]
    [DataRow("<Slider Value=\"{Binding V}\" />", DisplayName = "on an element that is not known")]
    [DataRow("<x:GridPanel xmlns:x=\"urn:x\" />", DisplayName = "an element of another namespace")]
    [DataRow("<Label Name=\"L\" xmlns:x=\"urn:x\" x:ViewModel=\"{a}\" />", DisplayName = "an attribute of another namespace")]
    [DataRow("<Form.ControlLibraries><ControlLibrary Id=\"{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}\" Version=\"2.0\" FileName=\"MSCOMCTL.OCX\" /></Form.ControlLibraries>")]
    [DataRow("<Label Name=\"L\"><Label.UnmodelledProperties><UnmodelledProperty Name=\"Object\" Text=\"{831FDD16}\" /></Label.UnmodelledProperties></Label>")]
    [DataRow("<UnmodelledComponent TypeName=\"a\" Name=\"b\">{831FDD16}</UnmodelledComponent>")]
    [DataRow("<Label Name=\"L\" Caption=\" {draft}\" />")]
    public void WhatOnlyLooksReserved_LeavesTheForm(string body)
    {
        var form = FormXaml.Read(Form(body)).Form;

        Assert.IsNotNull(form);
        Assert.IsNotNull(FormXaml.Read(FormXaml.Write(form)).Form);
    }

    [TestMethod]
    public void NothingIsReserved_InAFormerDocument()
    {
        var form = FormXaml.Read(FormerForm("<StackPanel Name=\"a\" /><Label Name=\"L\" ViewModel=\"a\" Caption=\"{Binding Name}\" />"
            + "<ListBox Name=\"B\"><ListBox.Items><ListItem Text=\"{}a\" /></ListBox.Items></ListBox>")).Form!;

        Assert.AreEqual("{Binding Name}", form.Find("L")!.Get(P.Caption));
        Assert.AreEqual("{}a", form.Find("B")!.Get(P.Items)[0].Text);
    }

    [TestMethod]
    [DataRow("{}{draft}", "{draft}")]
    [DataRow("{}{}", "{}")]
    [DataRow("{}", "")]
    [DataRow("a {b}", "a {b}")]
    public void TwoBracesBeforeAText_AreNotPartOfIt(string written, string text)
    {
        var read = FormXaml.Read(Form($"<Label Name=\"A\" Caption=\"{written}\" /><Label Name=\"B\"><Label.Caption>{written}</Label.Caption></Label>"
            + $"<ListBox Name=\"C\"><ListBox.Items><ListItem Text=\"{written}\" /></ListBox.Items></ListBox>"));

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual(text, read.Form!.Find("A")!.Get(P.Caption));
        Assert.AreEqual(text, read.Form!.Find("B")!.Get(P.Caption));
        Assert.AreEqual(text, read.Form!.Find("C")!.Get(P.Items)[0].Text);
    }

    // Every place a text goes: the writer puts the braces that the reader takes.
    [TestMethod]
    [DataRow("{draft}")]
    [DataRow("{}")]
    [DataRow("{}{a}")]
    public void ATextThatStartsWithABrace_IsWrittenSoThatItIsReadBack(string text)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1") { Format = FormFormat.V2026_1 }.Set(P.Caption, text);
        void Put(ComponentInstance control) => control.SetContainer(root);
        Put(new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Items, [new ListItem(text) { Name = text, Tag = text, Value = FormValue.FromString(text + "v") }]));
        Put(new ComponentInstance(ComponentClasses.StatusBar, "Status1").Set(P.StatusBarItems, [new StatusBarItem { Name = text, Caption = text, ToolTipText = text, Tag = text }]));
        Put(new ComponentInstance(ComponentClasses.TreeView, "Tree1").Set(P.TreeItems, [new TreeItem(text) { Items = [new TreeItem(text)] }]));
        Put(new ComponentInstance(ComponentClasses.TabStrip, "Tabs1").Set(P.Tabs, [new Tab(text, text)]));
        Put(new ComponentInstance(ComponentClasses.DataGrid, "Grid1").Set(P.Columns, [new Column(text) { Name = text }]));
        Put(new ComponentInstance(ComponentClasses.ImageList, "Images1").Set(P.ListImages, [new ListImage([1, 2, 3]) { Name = text }]));

        Model.FormModelAssert.RoundTripsThroughXaml(new FormDefinition(root));
    }

    [TestMethod]
    public void TheDesigner_WritesATextThatStartsWithABrace_SoThatTheFormStillOpens()
    {
        var text = Form("<Label Name=\"A\" /><Label Name=\"B\" Caption=\"Oak\" /><Label Name=\"C\"><Label.Caption>Oak</Label.Caption></Label>");
        DesignControl[] labels = [new("A", null), new("B", null), new("C", null)];

        var edited = Applied(text, FormDesign.Set(text, labels, "Caption", "{draft}", English));

        CollectionAssert.AreEqual(new[] { "{draft}", "{draft}", "{draft}" }, FormXaml.Read(edited).Form!.Root.Contents.Select(c => c.Get(P.Caption)).ToArray());
        Assert.IsEmpty(FormDesign.Set(edited, labels, "Caption", "{draft}", English).Edits);
        var former = FormerForm("<Label Name=\"A\" Caption=\"Oak\" />");
        StringAssert.Contains(Applied(former, FormDesign.Set(former, [new("A", null)], "Caption", "{draft}", English)), "Caption=\"{draft}\"");
    }

    [TestMethod]
    public void AFont_IsChangedInItsElement() =>
        StringAssert.Contains(Applied(Font, FormDesign.Set(Font, [new("L", null)], "Font", null, new FormFont("Arial", 12), English)),
            "<Label.Font><Font Name=\"Arial\" Size=\"12\" /><!-- mine --></Label.Font>");

    private static readonly string Font = Form("<Label Name=\"L\"><Label.Font><Font Name=\"Arial\" Size=\"9\" /><!-- mine --></Label.Font></Label>");

    [TestMethod]
    public void TheDesignPicture_IsMadeAgain_WhereOnlyTheFormatChanges() => UI.Run(() =>
    {
        using var design = new DesignForm();
        const string body = "<CommandButton Name=\"C\" Left=\"8\" Top=\"8\" />";
        design.Read(FormerForm(body, " Width=\"300\" Height=\"200\""));

        design.Read(Form(body, " Width=\"300\" Height=\"200\""));

        var place = design.Places.Single(p => p.Name == "C");
        Assert.AreEqual((96d, 32d), (place.Bounds.Width, place.Bounds.Height));
    });
}
