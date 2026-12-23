using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class DataGridXamlTests
{
    private const string Ns = FormXaml.Namespace;

    private static FormXamlRead Read(string body) => FormXaml.Read($"<Form xmlns=\"{Ns}\" FormatVersion=\"1\" Name=\"Form1\">{body}</Form>");

    [TestMethod]
    public void ADataGridsColumns_AreWrittenAndReadBack_AsTheSameModel()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        DataGridColumn[] columns =
        [
            new("Name") { Name = "colName", Width = 120.5, Tag = "first" },
            new("Size") { Alignment = TextAlignment.RightJustify, Width = 60 },
            new("Kind") { Alignment = TextAlignment.Center },
            new(""),
        ];
        var grid = new ComponentInstance(ComponentClasses.DataGrid, "DataGrid1").Set(P.GridLines, true).Set(P.Columns, columns);
        grid.SetContainer(root);
        var written = FormXaml.Write(new FormDefinition(root));

        var read = FormXaml.Read(written);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        var back = read.Form!.Root.Contents.Single();
        CollectionAssert.AreEqual(columns, back.Get(P.Columns).ToArray());
        Assert.IsTrue(back.Get(P.GridLines));
        Assert.AreEqual(written, FormXaml.Write(read.Form));
        StringAssert.Contains(written, "<DataGrid.Columns>");
        StringAssert.Contains(written, "<DataGridColumn Name=\"colName\" Caption=\"Name\" Width=\"120.5\" Tag=\"first\" />");
        StringAssert.Contains(written, "<DataGridColumn Caption=\"Size\" Alignment=\"RightJustify\" Width=\"60\" />");
        StringAssert.Contains(written, "<DataGridColumn Caption=\"Kind\" Alignment=\"Center\" />");
        StringAssert.Contains(written, "<DataGridColumn Caption=\"\" />");
    }

    [TestMethod]
    public void ADataGridWithNoColumnsWritten_HasNone_AndWritesNone()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.DataGrid, "DataGrid1").SetContainer(root);

        var written = FormXaml.Write(new FormDefinition(root));
        var grid = FormXaml.Read(written).Form!.Root.Contents.Single();

        Assert.DoesNotContain("Columns", written);
        Assert.IsEmpty(grid.Get(P.Columns));
        Assert.IsFalse(grid.IsSet(P.Columns));
    }

    [TestMethod]
    [DataRow("<DataGridColumn Name=\"k\" />", DisplayName = "No Caption")]
    [DataRow("<Tab Text=\"t\" />", DisplayName = "Another element")]
    [DataRow("<DataGridColumn Name=\"KEPT\" Caption=\"again\" />", DisplayName = "Another column's name")]
    public void AColumnThatIsNotOne_IsKeptAsText_AndTheOthersAreRead(string item)
    {
        var read = Read($"<DataGrid Name=\"DataGrid1\"><DataGrid.Columns><DataGridColumn Name=\"kept\" Caption=\"kept\" />{item}</DataGrid.Columns></DataGrid>");
        var grid = read.Form!.Root.Contents.Single();

        Assert.AreEqual(K.UnmodelledElement, read.Diagnostics.Single().Kind);
        Assert.AreEqual("kept", grid.Get(P.Columns).Single().Caption);
        Assert.HasCount(1, grid.UnmodelledContents);
    }

    [TestMethod]
    [DataRow("Alignment=\"Diagonal\"", "Columns(0).Alignment", DisplayName = "An alignment that is not one")]
    [DataRow("Alignment=\"7\"", "Columns(0).Alignment", DisplayName = "A number that is not an alignment")]
    [DataRow("Width=\"wide\"", "Columns(0).Width", DisplayName = "A width that is not a number")]
    [DataRow("Width=\"-1\"", "Columns(0).Width", DisplayName = "A negative width")]
    public void AColumnValueThatIsNotOne_IsReported_AndLeftAtItsDefault(string attribute, string property)
    {
        var read = Read($"<DataGrid Name=\"DataGrid1\"><DataGrid.Columns><DataGridColumn Caption=\"a\" {attribute} /></DataGrid.Columns></DataGrid>");

        var header = read.Form!.Root.Contents.Single().Get(P.Columns).Single();
        Assert.AreEqual(new DataGridColumn("a"), header);
        Assert.AreEqual(K.InvalidValue, read.Diagnostics.Single().Kind);
        StringAssert.Contains(read.Diagnostics.Single().Message, property);
    }
}
