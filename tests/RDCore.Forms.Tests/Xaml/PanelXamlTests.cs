using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

// The four panels in a document of the format 2026.1, with and without a name.
[TestClass]
public sealed class PanelXamlTests
{
    private static string Form(string body) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\">{body}</Form>";

    // The document a form is written as, each run of space between elements taken out.
    private static string Written(FormDefinition form)
    {
        var text = FormXaml.Write(form);
        text = text[text.IndexOf("<Form", StringComparison.Ordinal)..];
        return string.Concat(text.Split('\n').Select(line => line.Trim()));
    }

    [TestMethod]
    [DataRow("<StackPanel Name=\"s\" Orientation=\"Horizontal\" Spacing=\"8\" Padding=\"1, 2, 3, 4\"><Label Name=\"a\" Anchor=\"Left, Right\" /></StackPanel>")]
    [DataRow("<WrapPanel Orientation=\"Vertical\" Width=\"200\" Anchor=\"Right, Bottom\" GridRow=\"1\" GridColumn=\"2\"><Label Name=\"a\" /></WrapPanel>")]
    [DataRow("<DockPanel><StackPanel Dock=\"Top\" Height=\"40\" /><GridPanel><Label Name=\"a\" GridRow=\"1\" /></GridPanel></DockPanel>")]
    [DataRow("<GridPanel Anchor=\"Left, Top, Right, Bottom\" />", DisplayName = "an empty own area")]
    [DataRow("<GridPanel RowHeights=\"32, *\" ColumnWidths=\"Auto, 2*\" Padding=\"8\" Anchor=\"Left, Top, Right, Bottom\"><Label Name=\"a\" /><StackPanel><Label Name=\"b\" /></StackPanel><Label Name=\"c\" /></GridPanel>")]
    [DataRow("<Label Name=\"a\" /><StackPanel><Label Name=\"b\" /></StackPanel><Label Name=\"c\" /><StackPanel />", DisplayName = "no own area")]
    [DataRow("<Menu Name=\"mnu\" /><GridPanel Anchor=\"Left, Top, Right, Bottom\"><Label Name=\"a\" /></GridPanel><Menu Name=\"mnuB\" />")]
    [DataRow("<Frame Name=\"f\"><GridPanel Padding=\"8\" Anchor=\"Left, Top, Right, Bottom\"><GridPanel Anchor=\"Left, Top, Right, Bottom\"><Label Name=\"a\" /></GridPanel></GridPanel></Frame>", DisplayName = "a second one is a panel")]
    [DataRow("<GridPanel Width=\"100\" Anchor=\"Left, Top, Right, Bottom\"><Label Name=\"a\" /></GridPanel>", DisplayName = "one with a size is a panel")]
    [DataRow("<StackPanel BackColor=\"#FF0000\" Visible=\"False\"><Label Name=\"a\" Left=\"5\" Dock=\"Top\" /></StackPanel>", DisplayName = "what has no effect stays")]
    public void ADocument_IsWrittenAsItWasRead(string body)
    {
        var form = FormXaml.Read(Form(body)).Form!;

        var written = Written(form);

        Assert.AreEqual(Written(FormXaml.Read(FormXaml.Write(form)).Form!), written);
        foreach (var element in body.Split('<', StringSplitOptions.RemoveEmptyEntries).Select(part => part[..part.IndexOfAny(['>', ' ', '/'], 1)]))
            Assert.AreEqual(body.Split("<" + element).Length, written.Split("<" + element).Length, $"{element} in {written}");
        Assert.AreEqual(OrderOf(body), OrderOf(written[(written.IndexOf('>') + 1)..^"</Form>".Length]));
    }

    // The elements of a text, and where each ends, without their attributes.
    private static string OrderOf(string text) => string.Concat(System.Xml.Linq.XElement.Parse($"<r>{text.Replace($" xmlns=\"{FormXaml.Namespace2026_1}\"", "")}</r>")
        .Elements().Select(Shape));

    private static string Shape(System.Xml.Linq.XElement element) =>
        $"{element.Name.LocalName}{(string?)element.Attribute("Name")}({string.Concat(element.Elements().Select(Shape))})";

    [TestMethod]
    public void WhatIsBesideAnOwnArea_IsWrittenInIt()
    {
        var form = FormXaml.Read(Form("<Label Name=\"a\" /><Slider /><GridPanel Anchor=\"Left, Top, Right, Bottom\"><Label Name=\"b\" /></GridPanel><Label Name=\"c\" />")).Form!;

        var written = Written(form);

        Assert.AreEqual("GridPanel(Labela()UnmodelledComponent()Labelb()Labelc())", OrderOf(written[(written.IndexOf('>') + 1)..^"</Form>".Length]));
    }

    [TestMethod]
    public void AnElementThatIsNotKnown_StaysAtItsPlaceInAPanel()
    {
        var form = FormXaml.Read(Form("<Slider /><StackPanel><Slider Value=\"1\" /><Label Name=\"a\" /><Slider Value=\"2\" /></StackPanel>")).Form!;

        foreach (var written in new[] { Written(form), Written(FormXaml.Read(FormXaml.Write(form)).Form!) })
        {
            Assert.AreEqual("UnmodelledComponent()StackPanel(UnmodelledComponent()Labela()UnmodelledComponent())",
                OrderOf(written[(written.IndexOf('>') + 1)..^"</Form>".Length]));
        }
    }

    [TestMethod]
    public void AllFour_AreReadWithNothingReported_AtAnyDepth()
    {
        var read = FormXaml.Read(Form("<MultiPage Name=\"m\"><Page Name=\"p\"><DockPanel><WrapPanel><StackPanel><GridPanel><Label Name=\"a\" /></GridPanel></StackPanel></WrapPanel></DockPanel></Page></MultiPage>"));

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreSame(read.Form!.Find("p"), read.Form.Find("a")!.Container);
        CollectionAssert.AreEqual(new[] { "Form1", "m", "p", "a" }, read.Form.Components.Select(component => component.Name).ToArray());
    }

    [TestMethod]
    public void AMenuItemInAPanel_IsTheForms_AndALineInAStackIsItsHolders()
    {
        var read = FormXaml.Read(Form("<GridPanel><StackPanel><Menu Name=\"mnu\" /><Line Name=\"lin\" /></StackPanel></GridPanel>"));

        CollectionAssert.AreEqual(new[] { K.MisplacedComponent, K.MisplacedComponent }, read.Diagnostics.Select(d => d.Kind).ToArray());
        Assert.AreSame(read.Form!.Root, read.Form.Find("mnu")!.Holder);
        Assert.AreEqual(ComponentClasses.GridPanel, read.Form.Find("lin")!.Holder!.Class);
    }

    [TestMethod]
    public void AValueThatIsNotOne_IsReported_AndKept()
    {
        var read = FormXaml.Read(Form("<GridPanel RowHeights=\"Big\" Padding=\"-1\" Colour=\"Red\" />"));

        CollectionAssert.AreEqual(new[] { K.InvalidValue, K.InvalidValue, K.UnknownProperty }, read.Diagnostics.Select(d => d.Kind).ToArray());
        StringAssert.Contains(FormXaml.Write(read.Form!), "Text=\"Big\"");
    }

    // A cell is named by GridRow and GridColumn alone.
    [TestMethod]
    [DataRow("GridRow=\"1\" GridColumn=\"2\"", 0)]
    [DataRow("Row=\"1\" Column=\"2\"", 2)]
    public void ACellsNames_AreTheGrids(string attributes, int unknown)
    {
        var read = FormXaml.Read(Form($"<GridPanel><Label Name=\"a\" {attributes} /></GridPanel>"));

        Assert.AreEqual(unknown, read.Diagnostics.Count(d => d.Kind == K.UnknownProperty));
        Assert.HasCount(unknown, read.Diagnostics);
        Assert.AreEqual(unknown == 0 ? (1, 2) : (0, 0), (read.Form!.Find("a")!.Get(P.GridRow), read.Form.Find("a")!.Get(P.GridColumn)));
    }

    // A document gives a program the names it can use.
    [TestMethod]
    public void TheNamesOfAForm_LeaveOutThePanelsWithoutOne()
    {
        var descriptor = FormXamlDocumentReader.DescriptorOf(Form("<StackPanel><Frame Name=\"f\"><GridPanel><Label Name=\"a\" /></GridPanel></Frame></StackPanel><GridPanel Name=\"g\" />"));

        CollectionAssert.AreEqual(new[] { "f", "g" }, descriptor.Controls.Select(control => control.Name).ToArray());
        Assert.AreEqual("a", descriptor.Controls[0].Children.Single().Name);
    }

    [TestMethod]
    public void AFormerDocument_HasNoPanels()
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"Form1\"><StackPanel Name=\"a\" /><Label Name=\"b\" GridRow=\"1\" /></Form>");

        CollectionAssert.AreEqual(new[] { K.UnmodelledElement, K.UnknownProperty }, read.Diagnostics.Select(d => d.Kind).ToArray());
        Assert.IsNull(read.Form!.Find("a"));
    }

    [TestMethod]
    public void APanelsUsualSize_AndItsDirection()
    {
        var form = FormXaml.Read(Form("<StackPanel Name=\"s\" /><WrapPanel Name=\"w\" /><DockPanel Name=\"d\" /><GridPanel Name=\"g\" />")).Form!;

        foreach (var name in new[] { "s", "w", "d", "g" })
            Assert.AreEqual((288d, 192d), (form.Find(name)!.Get(P.Width), form.Find(name)!.Get(P.Height)));
        Assert.AreEqual((PanelOrientation.Vertical, PanelOrientation.Horizontal), (form.Find("s")!.Get(P.PanelOrientation), form.Find("w")!.Get(P.PanelOrientation)));
    }
}
