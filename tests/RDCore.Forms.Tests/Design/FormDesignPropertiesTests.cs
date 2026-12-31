using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class FormDesignPropertiesTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private const string Document = $"""
        <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="Form1" Caption="Orders">
          <TextBox Name="TextBox1" Text="abc" Left="8" Width="96" backcolor="#ff0000" />
          <TextBox Name="TextBox2" Left="8" Width="50" />
          <CheckBox Name="Check1" Index="3" TripleState="true">
            <CheckBox.Font><Font Name="Arial" Size="9" Weight="700" /></CheckBox.Font>
          </CheckBox>
          <CommandButton Name="Command1" />
          <Image Name="Image1" />
        </Form>
        """;

    [TestMethod]
    [DataRow("en-CA", "", "Arial, 9 pt")]
    [DataRow("en-CA", " Weight=\"700\" Italic=\"True\"", "Arial, 9 pt, bold, italic")]
    [DataRow("fr-CA", " Weight=\"700\" Underline=\"True\" Strikethrough=\"True\"", "Arial, 9 pt, gras, souligné, barré")]
    [DataRow("en-CA", " Weight=\"300\"", "Arial, 9 pt, weight 300")]
    public void AFont_IsShownInWords_InTheClientsLanguage(string culture, string attributes, string expected)
    {
        var document = Document.Replace(" Weight=\"700\"", attributes);

        var font = Property(FormDesign.PropertiesOf(document, [new("Check1", 3)], CultureInfo.GetCultureInfo(culture))!, "Font");

        Assert.AreEqual((expected, false), (font.Display, font.IsReadOnly));
    }

    [TestMethod]
    public void AFontsSize_IsShownWithTheClientsDecimalSeparator() =>
        Assert.AreEqual("MS Sans Serif, 8,25 pt",
            Property(FormDesign.PropertiesOf(Document, [new("Command1", null)], CultureInfo.GetCultureInfo("fr-CA"))!, "Font").Display);

    [TestMethod]
    public void DifferentFonts_AndAValueThatReadsWell_HaveNoDisplay()
    {
        Assert.IsNull(Property(Of(new("Check1", 3), new("Command1", null)), "Font").Display);
        Assert.IsNull(Property(Of(), "Caption").Display);
    }

    [TestMethod]
    public void AFont_HasItsParts_WhereTheControlsHaveTheSame()
    {
        Assert.AreEqual(new FormFont("Arial", 9, FormFont.BoldWeight), Property(Of(new DesignControl("Check1", 3)), "Font").Font);
        Assert.AreEqual(FormFont.Default, Property(Of(new("Command1", null), new("TextBox1", null)), "Font").Font);
        Assert.IsNull(Property(Of(new("Check1", 3), new("Command1", null)), "Font").Font);
        Assert.IsNull(Property(Of(), "Caption").Font);
    }

    private static IReadOnlyList<DesignProperty> Of(params DesignControl[] controls) => FormDesign.PropertiesOf(Document, controls, English)!;

    private static DesignProperty Property(IReadOnlyList<DesignProperty> properties, string name) => properties.Single(p => p.Name == name);

    [TestMethod]
    [DataRow("TextBox1", null, "Name", "TextBox1", false, DesignEditor.Text)]
    [DataRow("TextBox1", null, "Value", "abc", false, DesignEditor.Text)]
    [DataRow("TextBox1", null, "BackColor", "#FF0000", false, DesignEditor.Color)]
    [DataRow("TextBox2", null, "BackColor", "Window", true, DesignEditor.Color)]
    [DataRow("TextBox1", null, "Enabled", "True", true, DesignEditor.YesNo)]
    [DataRow("TextBox1", null, "Left", "8", false, DesignEditor.Number)]
    [DataRow("TextBox1", null, "BorderStyle", "FixedSingle", true, DesignEditor.Choice)]
    [DataRow("Check1", 3, "Index", "3", false, DesignEditor.Number)]
    [DataRow("Check1", 3, "TripleState", "True", false, DesignEditor.YesNo)]
    [DataRow("Check1", 3, "Font", "<Font Name=\"Arial\" Size=\"9\" Weight=\"700\" />", false, DesignEditor.Font)]
    [DataRow("Image1", null, "Picture", "", true, DesignEditor.None)]
    [DataRow(null, null, "Caption", "Orders", false, DesignEditor.Text)]
    public void AProperty_HasTheDocumentsValue_OrTheClasssDefault(
        string? control, int? index, string name, string value, bool isDefault, DesignEditor editor)
    {
        var property = Property(control is null ? Of() : Of(new DesignControl(control, index)), name);

        Assert.AreEqual((value, isDefault, editor), (property.Value, property.IsDefault, property.Editor));
        Assert.AreNotEqual("", property.Description);
        Assert.AreEqual(editor is DesignEditor.Choice or DesignEditor.Color or DesignEditor.YesNo, property.Choices.Count > 0);
        Assert.AreEqual(editor is DesignEditor.None || name is "Name" or "Index", property.IsReadOnly);
    }

    [TestMethod]
    public void SeveralControls_HaveThePropertiesTheyShare_AndNoValueWhereTheyDiffer()
    {
        var boxes = Of(new("TextBox1", null), new("textbox2", null));
        Assert.AreEqual("8", Property(boxes, "Left").Value);
        Assert.IsNull(Property(boxes, "Width").Value);
        Assert.IsNull(Property(boxes, "Name").Value);

        // A TextBox's Value is a text, and a CheckBox's a state.
        var mixed = Of(new("TextBox1", null), new("Check1", 3)).Select(p => p.Name).ToArray();
        CollectionAssert.Contains(mixed, "Enabled");
        CollectionAssert.DoesNotContain(mixed, "Value");
        CollectionAssert.DoesNotContain(mixed, "Index");
    }

    [TestMethod]
    public void WhatOnlyAProgramSets_IsNotListed()
    {
        CollectionAssert.DoesNotContain(Of(new DesignControl("TextBox1", null)).Select(p => p.Name).ToArray(), "SelStart");
        CollectionAssert.DoesNotContain(Of(new DesignControl("Command1", null)).Select(p => p.Name).ToArray(), "Value");
    }

    [TestMethod]
    public void AYesOrNo_HasItsTwoChoices_AsTheDocumentWritesThem()
    {
        var choices = Property(FormDesign.PropertiesOf(Document, [new("Check1", 3)], CultureInfo.GetCultureInfo("fr-CA"))!, "TripleState").Choices;

        CollectionAssert.AreEqual(new DesignChoice[] { new("True", "Vrai"), new("False", "Faux") }, choices.ToArray());
    }

    [TestMethod]
    public void AControlTheFormLacks_AndATextWithNoForm_HaveNoProperties()
    {
        Assert.IsNull(FormDesign.PropertiesOf(Document, [new("Check1", null)], English));
        Assert.IsNull(FormDesign.PropertiesOf("<Form", [], English));
        Assert.IsNull(FormDesign.PropertiesOf("<Window />", [], English));
    }

    [TestMethod]
    public void TheTexts_AreInTheCultureAsked()
    {
        var before = CultureInfo.CurrentUICulture;
        var english = Property(Of(), "Caption");
        var french = Property(FormDesign.PropertiesOf(Document, [], CultureInfo.GetCultureInfo("fr-CA"))!, "Caption");

        Assert.AreNotEqual(english.Description, french.Description);
        Assert.AreNotEqual(english.Category, french.Category);
        Assert.AreEqual(before, CultureInfo.CurrentUICulture);
    }
}
