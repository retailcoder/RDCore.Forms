using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class ListViewXamlTests
{
    private const string Ns = FormXaml.Namespace;

    private static FormXamlRead Read(string body) => FormXaml.Read($"<Form xmlns=\"{Ns}\" FormatVersion=\"1\" Name=\"Form1\">{body}</Form>");

    [TestMethod]
    public void AListViewsColumnHeaders_AreWrittenAndReadBack_AsTheSameModel()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        ColumnHeader[] headers =
        [
            new("Name") { Width = 120.5, Key = "name", Tag = "first", Icon = "folder" },
            new("Size") { Alignment = TextAlignment.RightJustify, Width = 60 },
            new("Kind") { Alignment = TextAlignment.Center },
            new(""),
        ];
        var listView = new ComponentInstance(ComponentClasses.ListView, "ListView1").Set(P.View, ListViewMode.Report).Set(P.GridLines, true)
            .Set(P.SmallIcons, "ImageList1").Set(P.ColumnHeaders, headers);
        listView.SetContainer(root);
        var written = FormXaml.Write(new FormDefinition(root));

        var read = FormXaml.Read(written);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        var back = read.Form!.Root.Contents.Single();
        CollectionAssert.AreEqual(headers, back.Get(P.ColumnHeaders).ToArray());
        Assert.AreEqual((ListViewMode.Report, true, "ImageList1"), (back.Get(P.View), back.Get(P.GridLines), back.Get(P.SmallIcons)));
        Assert.AreEqual(written, FormXaml.Write(read.Form));
        StringAssert.Contains(written, "<ListView.ColumnHeaders>");
        StringAssert.Contains(written, "<ColumnHeader Caption=\"Name\" Width=\"120.5\" Key=\"name\" Tag=\"first\" Icon=\"folder\" />");
        StringAssert.Contains(written, "<ColumnHeader Caption=\"Size\" Alignment=\"RightJustify\" Width=\"60\" />");
        StringAssert.Contains(written, "<ColumnHeader Caption=\"Kind\" Alignment=\"Center\" />");
        StringAssert.Contains(written, "<ColumnHeader Caption=\"\" />");
    }

    [TestMethod]
    public void AListViewsMultiSelect_IsWrittenAsTheBooleanAttributeMultiSelect_AndReadBack()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.ListView, "ListView1").Set(P.ListViewMultiSelect, true).SetContainer(root);

        var written = FormXaml.Write(new FormDefinition(root));
        var read = FormXaml.Read(written);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        StringAssert.Contains(written, " MultiSelect=\"True\"");
        Assert.IsTrue(read.Form!.Root.Contents.Single().Get(P.ListViewMultiSelect));
    }

    [TestMethod]
    public void AListViewWithNoColumnHeadersWritten_HasNone_AndWritesNone()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.ListView, "ListView1").SetContainer(root);

        var written = FormXaml.Write(new FormDefinition(root));
        var listView = FormXaml.Read(written).Form!.Root.Contents.Single();

        Assert.DoesNotContain("ColumnHeaders", written);
        Assert.IsEmpty(listView.Get(P.ColumnHeaders));
        Assert.IsFalse(listView.IsSet(P.ColumnHeaders));
    }

    [TestMethod]
    [DataRow("<ColumnHeader Key=\"k\" />", DisplayName = "No Caption")]
    [DataRow("<Tab Text=\"t\" />", DisplayName = "Another element")]
    public void AColumnHeaderThatIsNotOne_IsKeptAsText_AndTheOthersAreRead(string item)
    {
        var read = Read($"<ListView Name=\"ListView1\"><ListView.ColumnHeaders>{item}<ColumnHeader Caption=\"kept\" /></ListView.ColumnHeaders></ListView>");
        var listView = read.Form!.Root.Contents.Single();

        Assert.AreEqual(K.UnmodelledElement, read.Diagnostics.Single().Kind);
        Assert.AreEqual("kept", listView.Get(P.ColumnHeaders).Single().Caption);
        Assert.HasCount(1, listView.UnmodelledContents);
    }

    [TestMethod]
    [DataRow("Alignment=\"Diagonal\"", "ColumnHeaders(0).Alignment", DisplayName = "An alignment that is not one")]
    [DataRow("Alignment=\"7\"", "ColumnHeaders(0).Alignment", DisplayName = "A number that is not an alignment")]
    [DataRow("Width=\"wide\"", "ColumnHeaders(0).Width", DisplayName = "A width that is not a number")]
    [DataRow("Width=\"-1\"", "ColumnHeaders(0).Width", DisplayName = "A negative width")]
    public void AColumnHeaderValueThatIsNotOne_IsReported_AndLeftAtItsDefault(string attribute, string property)
    {
        var read = Read($"<ListView Name=\"ListView1\"><ListView.ColumnHeaders><ColumnHeader Caption=\"a\" {attribute} /></ListView.ColumnHeaders></ListView>");

        var header = read.Form!.Root.Contents.Single().Get(P.ColumnHeaders).Single();
        Assert.AreEqual(new ColumnHeader("a"), header);
        Assert.AreEqual(K.InvalidValue, read.Diagnostics.Single().Kind);
        StringAssert.Contains(read.Diagnostics.Single().Message, property);
    }
}
