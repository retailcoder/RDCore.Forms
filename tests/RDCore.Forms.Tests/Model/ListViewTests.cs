using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// MSComctlLib's ListView as the model has it so far: its properties and defaults, and its column headers.
[TestClass]
public sealed class ListViewTests
{
    private static Dictionary<string, long> ConstantsOf(string enumName)
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("MSComctlLib", out var library));
        return library.Enums.Single(declared => declared.Name == enumName).Members.ToDictionary(member => member.Name, member => member.Value);
    }

    [TestMethod]
    public void AListViewsDefaults_AreVB6s_ASingleLineBorderTheWindowColoursAndLargeIcons()
    {
        var listView = new ComponentInstance(ComponentClasses.ListView, "ListView1");

        Assert.AreEqual(BorderStyle.FixedSingle, listView.Get(P.BorderStyle));
        Assert.AreEqual(FormColor.FromSystem(SystemColor.Window), listView.Get(P.BackColor));
        Assert.AreEqual(FormColor.FromSystem(SystemColor.WindowText), listView.Get(P.ForeColor));
        Assert.AreEqual(ListViewMode.Icon, listView.Get(P.View));
        Assert.IsTrue(listView.Get(P.HideSelection));
        Assert.IsFalse(listView.Get(P.Checkboxes) || listView.Get(P.FullRowSelect) || listView.Get(P.GridLines) || listView.Get(P.HideColumnHeaders)
            || listView.Get(P.ListViewMultiSelect));
        Assert.AreEqual(("", "", ""), (listView.Get(P.Icons), listView.Get(P.SmallIcons), listView.Get(P.ColumnHeaderIcons)));
        Assert.IsEmpty(listView.Get(P.ColumnHeaders));
        Assert.IsFalse(listView.IsSet(P.ColumnHeaders));
    }

    [TestMethod]
    public void AListBoxAndAListView_EachHaveTheirOwnMultiSelect()
    {
        Assert.IsFalse(ComponentClasses.ListBox.Has(P.ListViewMultiSelect));
        Assert.IsFalse(ComponentClasses.ListView.Has(P.MultiSelect));
        Assert.AreEqual((typeof(bool), "MultiSelect"), (P.ListViewMultiSelect.ValueType, P.ListViewMultiSelect.Name));
    }

    [TestMethod]
    public void AListViewMode_HasTheValueOfItsConstant_InMSComctlLib()
    {
        var constants = ConstantsOf("ListViewConstants");

        foreach (var mode in Enum.GetValues<ListViewMode>())
            Assert.AreEqual((long)(int)mode, constants["lvw" + mode], mode.ToString());
        Assert.HasCount(Enum.GetValues<ListViewMode>().Length, constants);
    }

    [TestMethod]
    public void AColumnHeadersAlignment_IsTextAlignment_WithTheValueOfEachLvwColumnConstant()
    {
        var constants = ConstantsOf("ListColumnAlignmentConstants");

        Assert.AreEqual(3, constants.Count);
        Assert.AreEqual((0L, 1L, 2L), (constants["lvwColumnLeft"], constants["lvwColumnRight"], constants["lvwColumnCenter"]));
        Assert.AreEqual((0L, 1L, 2L), ((long)TextAlignment.LeftJustify, (long)TextAlignment.RightJustify, (long)TextAlignment.Center));
        Assert.AreEqual(TextAlignment.LeftJustify, new ColumnHeader("Name").Alignment);
    }

    [TestMethod]
    public void TwoColumnHeaders_AreEqualWhereTheirCaptionAndEveryMemberAre()
    {
        var header = new ColumnHeader("Size") { Alignment = TextAlignment.RightJustify, Width = 60, Key = "k", Tag = "t", Icon = "i" };

        Assert.AreEqual(header, header with { });
        foreach (var other in new[]
        {
            header with { Alignment = TextAlignment.Center }, header with { Width = 61 }, header with { Key = "K2" }, header with { Tag = "" },
            header with { Icon = "j" }, header with { Caption = "Size2" },
        })
            Assert.AreNotEqual(header, other);
    }
}
