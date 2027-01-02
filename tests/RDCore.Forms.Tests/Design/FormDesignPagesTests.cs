using System.Globalization;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Xaml;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Design;

// The pages of two MultiPages have the same names, and a Label has one of them too: what a designer does to a page is done to that one.
[TestClass]
public sealed class FormDesignPagesTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private const string Former = $"xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\"";
    private const string Latest = $"xmlns=\"{FormXaml.Namespace2026_1}\"";

    private static readonly DesignControl A = new("A", null), B = new("B", 1);

    private static string Document(string format) => $"""
        <Form {format} Name="F">
          <MultiPage Name="A">
            <Page Name="Page1" Caption="A1" />
            <Page Name="Page2" Caption="A2" />
          </MultiPage>
          <MultiPage Name="B" Index="1">
            <Page Name="Page1" Caption="B1" />
            <Page Name="Page2" Caption="B2" />
          </MultiPage>
          <Label Name="Page1" Caption="L" />
        </Form>
        """;

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        foreach (var made in edit.Edits.Reverse())
            text = text[..made.Offset] + made.Text + text[(made.Offset + made.Length)..];
        return text;
    }

    private static string CaptionOf(string text, DesignControl control) =>
        FormDesign.PropertiesOf(text, [control], English)!.Single(property => property.Name == "Caption").Value!;

    [TestMethod]
    [DataRow(Former)]
    [DataRow(Latest)]
    public void APage_IsReadAndSetInItsOwnMultiPage(string format)
    {
        var document = Document(format);
        var page = DesignControl.OfPage(B, 0);

        var edit = FormDesign.Set(document, [page], "Caption", "New", English);

        Assert.AreEqual("B1", CaptionOf(document, page));
        Assert.AreEqual(document.Replace("B1", "New"), Applied(document, edit));
        Assert.AreEqual(page, edit.Select.Single());
    }

    [TestMethod]
    [DataRow(Former)]
    [DataRow(Latest)]
    public void APage_IsDeletedFromItsOwnMultiPage(string format)
    {
        var document = Document(format);

        var edited = Applied(document, FormDesign.Delete(document, [DesignControl.OfPage(B, 0)], English));

        var form = FormXaml.Read(edited).Form!;
        Assert.AreEqual("A1 A2 B2 L", string.Join(" ", form.Components.Where(c => c.Class.ClassName is "Page" or "Label")
            .Select(c => c.Get(RDCore.Forms.Model.Properties.Caption))));
    }

    [TestMethod]
    [DataRow(Former)]
    [DataRow(Latest)]
    public void AControl_IsAddedToThePageNamed(string format)
    {
        var document = Document(format);

        var edit = FormDesign.Add(document, "TextBox", DesignControl.OfPage(B, 1), null, 1, 2, null, null, English);

        var added = FormXaml.Read(Applied(document, edit)).Form!.Find(edit.Select.Single().Name)!;
        Assert.AreEqual("B2", added.Container!.Get(RDCore.Forms.Model.Properties.Caption));
    }

    [TestMethod]
    [DataRow(Former)]
    [DataRow(Latest)]
    public void APageThatIsAdded_IsTheOneSelected(string format)
    {
        var document = Document(format);

        var edit = FormDesign.Add(document, "Page", B, null, 0, 0, null, null, English);

        Assert.AreEqual(DesignControl.OfPage(B, 2), edit.Select.Single());
        Assert.AreEqual("Page3", CaptionOf(Applied(document, edit), edit.Select.Single()));
    }

    [TestMethod]
    public void APageThatIsAddedToTheFormShown_IsTheOneSelected()
    {
        var document = Document(Latest);

        var edit = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(document);
            return design.Add(document, "Page", B, null, null, 0, 0, null, null, English);
        });

        Assert.AreEqual(DesignControl.OfPage(B, 2), edit.Select.Single());
        Assert.AreEqual("Page3", CaptionOf(Applied(document, edit), edit.Select.Single()));
    }

    [TestMethod]
    public void TheElements_TellThePagesAndTheLabelApart()
    {
        var document = Document(Latest);

        var elements = FormDesign.Elements(document).Where(element => element.Control is not null)
            .ToDictionary(element => element.Control!, element => document.Substring(element.Offset, element.Length));

        StringAssert.Contains(elements[DesignControl.OfPage(A, 0)], "A1");
        StringAssert.Contains(elements[DesignControl.OfPage(B, 0)], "B1");
        StringAssert.StartsWith(elements[new("Page1", null)], "<Label");
    }

    [TestMethod]
    [DataRow(Former)]
    [DataRow(Latest)]
    public void APageWithANameOfItsOwn_IsFoundByIt(string format)
    {
        var document = $"""
            <Form {format} Name="F">
              <MultiPage Name="M">
                <Page Name="First" Caption="One" />
                <Page Name="Second" Caption="Two" />
              </MultiPage>
              <Label Name="Second" Index="0" Caption="L" />
            </Form>
            """;

        var edit = FormDesign.Set(document, [new("first", null)], "Caption", "New", English);

        Assert.AreEqual(document.Replace("One", "New"), Applied(document, edit));
        Assert.AreEqual(DesignControl.OfPage(new("M", null), 0), edit.Select.Single());
        // The label of the control array has the other page's name.
        Assert.AreEqual("L", CaptionOf(document, new("Second", 0)));
        Assert.IsNull(FormDesign.PropertiesOf(document, [new("Second", null)], English));
    }

    // A name alone does not say which of two pages is meant, and a control goes before a page.
    [TestMethod]
    public void AName_FindsAControl_AndNoPage()
    {
        var document = Document(Latest);

        Assert.AreEqual("L", CaptionOf(document, new("Page1", null)));
        Assert.IsNotNull(FormDesign.Set(document, [new("Page2", null)], "Caption", "x", English).Problem);
        Assert.IsNull(FormDesign.PropertiesOf(document, [DesignControl.OfPage(new("Page1", null), 0)], English));
        StringAssert.Contains(FormDesign.Delete(document, [DesignControl.OfPage(B, 2)], English).Problem, "B(1).Pages(2)");
    }
}
