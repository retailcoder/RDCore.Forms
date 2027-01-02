using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Design;

// A document that an older version wrote, with a TabStrip: a designer shows it as the MultiPage it is read as, and the first edit writes it as one.
[TestClass]
public sealed class FormerTabStripDesignTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly DesignControl Label = new("L", null), Second = DesignControl.OfPage(new("Strip", null), 1);

    private const string WithTabs = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="F">
          <!-- the strip -->
          <TabStrip Name="Strip" Left="8">
            <TabStrip.Tabs>
              <!-- the first -->
              <Tab Name="Tab1" Caption="One" />
              <Tab Name="Tab2" Caption="Two" />
            </TabStrip.Tabs>
            <TabStrip.Tag>x</TabStrip.Tag>
          </TabStrip>
          <Label Name="L" Caption="a" />
        </Form>
        """;

    private const string WithPages = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="F">
          <!-- the strip -->
          <MultiPage Name="Strip" Left="8">
            <!-- the first -->
            <Page Name="Tab1" Caption="One" />
            <Page Name="Tab2" Caption="Two" />
            <MultiPage.Tag>x</MultiPage.Tag>
          </MultiPage>
          <Label Name="L" Caption="a" />
        </Form>
        """;

    private const string NoTabs = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="F">
          <TabStrip Name="Strip" />
          <Label Name="L" Caption="a" />
        </Form>
        """;

    private const string TheTwoPages = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="F">
          <MultiPage Name="Strip">
            <Page Name="Tab1" Caption="Tab1" />
            <Page Name="Tab2" Caption="Tab2" />
          </MultiPage>
          <Label Name="L" Caption="a" />
        </Form>
        """;

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        var made = edit.Edits.Single();
        return text[..made.Offset] + made.Text + text[(made.Offset + made.Length)..];
    }

    [TestMethod]
    [DataRow(WithTabs, WithPages, "\n")]
    [DataRow(WithTabs, WithPages, "\r\n")]
    [DataRow(NoTabs, TheTwoPages, "\n")]
    [DataRow(NoTabs, TheTwoPages, "\r\n")]
    public void TheFirstEdit_WritesTheMultiPage_AndKeepsTheRestOfTheText(string document, string expected, string newLine)
    {
        document = document.ReplaceLineEndings(newLine);

        var edited = Applied(document, FormDesign.Set(document, [Label], "Caption", "b", English));

        Assert.AreEqual(expected.ReplaceLineEndings(newLine).Replace("\"a\"", "\"b\""), edited);
        Assert.IsEmpty(FormXaml.Read(edited).Diagnostics);
    }

    [TestMethod]
    [DataRow(WithTabs)]
    [DataRow(NoTabs)]
    public void APageOfTheStrip_IsEditedAsAnyOther(string document)
    {
        var edited = Applied(document, FormDesign.Set(document, [Second], "Caption", "Later", English));

        Assert.AreEqual("Later", FormXaml.Read(edited).Form!.Find("Tab2")!.Get(P.Caption));
        Assert.DoesNotContain("TabStrip", edited);
    }

    [TestMethod]
    public void AnEditThatChangesNothing_LeavesTheDocument() =>
        Assert.IsEmpty(FormDesign.Set(WithTabs, [Label], "Caption", "a", English).Edits);

    [TestMethod]
    [DataRow("<r:TabStrip Name=\"S\"/>")]
    [DataRow("<r:TabStrip Name=\"S\"></r:TabStrip>")]
    [DataRow("<r:TabStrip Name=\"S\"><r:TabStrip.Tabs/></r:TabStrip>")]
    [DataRow("<r:TabStrip Name='S'><r:TabStrip.Tabs><r:Tab Name='a'/><r:Tab Name='b'></r:Tab></r:TabStrip.Tabs></r:TabStrip>")]
    public void AStrip_OnOneLineOrWithAPrefix_IsWrittenAsTheSameForm(string strip)
    {
        var document = $"<r:Form xmlns:r=\"{FormXaml.Namespace2026_1}\" Name=\"F\">{strip}<r:Label Name=\"L\" Caption=\"a\"/></r:Form>";

        var edited = Applied(document, FormDesign.Set(document, [Label], "Caption", "b", English));

        Assert.DoesNotContain("Tab.", edited);
        Assert.DoesNotContain("TabStrip", edited);
        var read = FormXaml.Read(edited);
        Assert.IsEmpty(read.Diagnostics, edited);
        var expected = FormXaml.Read(document).Form!;
        expected.Find("L")!.Set(P.Caption, "b");
        Model.FormModelAssert.SameDocument(expected, read.Form!);
    }

    // The places are those of the text as it is, before any edit: a page that the text does not write has none.
    [TestMethod]
    [DataRow(WithTabs, "<Form <TabStrip <Tab <Tab <Label")]
    [DataRow(NoTabs, "<Form <TabStrip <Label")]
    public void TheElements_AreWhereTheTextHasThem(string document, string expected) =>
        Assert.AreEqual(expected, string.Join(" ", FormDesign.Elements(document).Select(element => document.Substring(element.Offset, element.Length).Split(' ')[0])));
}
