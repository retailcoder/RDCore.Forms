using System.Text;
using RDCore.Forms.Xaml;
using RDCore.SDK.Workspace.Forms;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class FormXamlDocumentReaderTests
{
    private const string Ns = FormXaml.Namespace;

    private const string Code = "Attribute VB_Name = \"Form1\"\r\nOption Explicit\r\n";

    private static readonly string Document = $"""
        <Form xmlns="{Ns}" FormatVersion="2" Name="Form1" Caption="Orders" Width="480">
          <Frame Name="Frame1" TabIndex="0">
            <TextBox Name="Text1" TabIndex="1" />
          </Frame>
          <OptionButton Name="Option1" Index="0" TabIndex="2" />
          <OptionButton Name="Option1" Index="1" TabIndex="3" />
          <UnmodelledComponent TypeName="MSComctlLib.Slider" Name="Slider1">Begin MSComctlLib.Slider Slider1</UnmodelledComponent>
          <Menu Name="mnuFile" Caption="File"><Menu Name="mnuOpen" Caption="Open" /></Menu>
        </Form>
        """;

    private static string Tree(IEnumerable<FormControlDescriptor> controls) =>
        string.Join(" ", controls.Select(c => $"{c.Class}:{c.Name}{(c.Index is { } i ? $"({i})" : "")}{(c.TabIndex is { } t ? $"#{t}" : "")}"
            + (c.Children.Count > 0 ? $"[{Tree(c.Children)}]" : "")));

    [TestMethod]
    public void AnRDFormsDocument_DeclaresItsFormAndEachOfItsControls_InTheDocumentsOrder()
    {
        var form = FormXamlDocumentReader.DescriptorOf(Document);

        Assert.AreEqual("Form1", form.Name);
        Assert.AreEqual(FormDesignerKind.RDForms, form.Kind);
        Assert.AreEqual("RDForms.Form", form.Class.ToString());
        Assert.AreEqual("Orders", form.Caption);
        Assert.AreEqual("480", form.Properties["width"]);
        Assert.AreEqual(Document, form.DesignerText);
        Assert.AreEqual(
            "RDForms.Frame:Frame1#0[RDForms.TextBox:Text1#1] RDForms.OptionButton:Option1(0)#2 RDForms.OptionButton:Option1(1)#3 "
            + "RDForms.Menu:mnuFile[RDForms.Menu:mnuOpen]",
            Tree(form.Controls));
        CollectionAssert.AreEqual(new[] { "Frame1", "Text1", "Option1", "mnuFile", "mnuOpen" }, form.DeclaredControls().Select(c => c.Name).ToArray());
    }

    // Each control's name, and the place in the document's text that its NameRange covers: "Command1 1:5 'Command1'", from 0.
    private static string[] NamePlaces(string document)
    {
        var lines = document.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        return [.. FormXamlDocumentReader.DescriptorOf(document).AllControls().Select(control => control.NameRange is { } range
            ? $"{control.Name} {range.Start.Line}:{range.Start.Character} '{lines[range.Start.Line][range.Start.Character..range.End.Character]}'"
            : $"{control.Name} nowhere")];
    }

    private static string Form(string body, string attributes = "Name=\"Board\"") => $"<Form xmlns=\"{Ns}\" FormatVersion=\"2\" {attributes}>{body}</Form>";

    [TestMethod]
    public void EachControl_HasThePlaceOfItsName_InAContainerAndAControlArrayToo() =>
        CollectionAssert.AreEqual(
            new[] { "Frame1 1:15 'Frame1'", "Text1 2:19 'Text1'", "Option1 4:22 'Option1'", "Option1 5:22 'Option1'", "mnuFile 7:14 'mnuFile'", "mnuOpen 7:50 'mnuOpen'" },
            NamePlaces(Document.ReplaceLineEndings("\n")));

    [TestMethod]
    [DataRow("\n", DisplayName = "LF")]
    [DataRow("\r\n", DisplayName = "CR LF")]
    [DataRow("\r", DisplayName = "CR")]
    public void ANameAmongAttributesOnSeveralLines_HasItsPlace(string newLine) =>
        CollectionAssert.AreEqual(
            new[] { "Command1 5:2 'Command1'" },
            NamePlaces(Form(string.Join(newLine, "", "  <CommandButton", "    Caption=\"Name\"", "    Name", " =", " 'Command1'", "  />", ""))));

    [TestMethod]
    [DataRow("\n<!-- <CommandButton Name=\"Command1\"/> -->\n<CommandButton Name=\"Command1\"/>", "Command1 2:21 'Command1'", DisplayName = "the name in a comment first")]
    [DataRow("\n<CommandButton xmlns:x=\"urn:x\" x:Name=\"Other\" Name=\"Command1\"/>", "Command1 1:52 'Command1'", DisplayName = "a Name of another namespace first")]
    [DataRow("\n<CommandButton Name=\"Comm&#97;nd1\"/>", "Command1 1:21 'Comm&#97;nd1'", DisplayName = "a character reference in the name")]
    [DataRow("\n<TextBox ContextMenu=\"mnuEdit\" Name=\"Text1\"/><Menu Name=\"mnuEdit\"/>", "Text1 1:37 'Text1', mnuEdit 1:57 'mnuEdit'", DisplayName = "a menu another control names first")]
    [DataRow("\n<MultiPage Name=\"Book\"><Page Name=\"Page1\"/></MultiPage>", "Book 1:17 'Book', Page1 1:35 'Page1'", DisplayName = "a page")]
    public void AControlsPlace_IsItsOwnNameAttribute(string body, string expected) =>
        Assert.AreEqual(expected, string.Join(", ", NamePlaces(Form(body))));

    [TestMethod]
    public void AControlNamedAsItsForm_HasItsOwnPlace() =>
        CollectionAssert.AreEqual(new[] { "Command1 1:21 'Command1'" }, NamePlaces(Form("\n<CommandButton Name=\"Command1\"/>", "Name=\"Command1\" DefaultButtonName=\"Command1\"")));

    [TestMethod]
    public void ADocumentsBytes_AreReadAsItsText_WhateverMarkItOpensOn()
    {
        var plain = FormXamlDocumentReader.Instance.Read(Encoding.UTF8.GetBytes(Document));
        var marked = FormXamlDocumentReader.Instance.Read(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Document)).ToArray());
        var utf16 = FormXamlDocumentReader.Instance.Read(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Document)).ToArray());

        Assert.AreEqual(FormDesigner.RDFormsDocumentExtension, FormXamlDocumentReader.Instance.DocumentExtension);
        foreach (var form in new[] { plain, marked, utf16 })
            Assert.AreEqual(Tree(FormXamlDocumentReader.DescriptorOf(Document).Controls), Tree(form.Controls));
    }

    [TestMethod]
    [DataRow("<Form", DisplayName = "not well-formed")]
    [DataRow("<Window xmlns=\"https://rubberduckvba.ca/schemas/rdforms\" Name=\"Form1\" />", DisplayName = "no form")]
    public void ADocumentThatHoldsNoForm_IsAnInvalidDocument(string document)
    {
        var problem = Assert.ThrowsExactly<FormDesignerFormatException>(() => FormXamlDocumentReader.DescriptorOf(document));
        Assert.AreEqual(FormDesignerFormatProblem.InvalidDocument, problem.Problem);
    }

    [TestMethod]
    public void Registered_ItIsWhatAnRDFormsModuleDeclares()
    {
        FormDesigner.Register(FormXamlDocumentReader.Instance);

        var form = FormDesigner.Read("Forms/Form1.rdform", Code, Encoding.UTF8.GetBytes(Document), out var problem);

        Assert.IsNull(problem);
        Assert.AreEqual(Tree(FormXamlDocumentReader.DescriptorOf(Document).Controls), Tree(form!.Controls));
        Assert.IsNull(FormDesigner.Read("Forms/Form1.rdform", Code, Encoding.UTF8.GetBytes("<Form"), out var invalid));
        Assert.AreEqual(FormDesignerFormatProblem.InvalidDocument, invalid?.Problem);
    }
}
