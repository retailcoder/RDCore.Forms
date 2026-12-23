using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// The DataGrid in the model: its defaults and its columns.
[TestClass]
public sealed class DataGridModelTests
{
    [TestMethod]
    public void ADataGridsDefaults_AreASingleLineBorderTheWindowColoursAndNoColumns()
    {
        var grid = new ComponentInstance(ComponentClasses.DataGrid, "DataGrid1");

        Assert.AreEqual(BorderStyle.FixedSingle, grid.Get(P.BorderStyle));
        Assert.AreEqual(FormColor.FromSystem(SystemColor.Window), grid.Get(P.BackColor));
        Assert.AreEqual(FormColor.FromSystem(SystemColor.WindowText), grid.Get(P.ForeColor));
        Assert.IsFalse(grid.Get(P.GridLines) || grid.Get(P.HideColumnHeaders));
        Assert.IsEmpty(grid.Get(P.Columns));
        Assert.IsFalse(grid.IsSet(P.Columns));
    }

    [TestMethod]
    public void TwoColumnsOfOneName_AreRefused_WhateverTheCase_AndTwoWithNoneAreNot()
    {
        Assert.IsFalse(P.Columns.Valid!([new("a") { Name = "Price" }, new("b") { Name = "PRICE" }]));
        Assert.IsTrue(P.Columns.Valid!([new("a"), new("a"), new("a") { Name = "Price" }]));
    }

    [TestMethod]
    public void TwoColumns_AreEqualWhereTheirCaptionAndEveryMemberAre()
    {
        var column = new DataGridColumn("Size") { Name = "n", Alignment = TextAlignment.RightJustify, Width = 60, Tag = "t" };

        Assert.AreEqual(column, column with { });
        foreach (var other in new[]
        {
            column with { Alignment = TextAlignment.Center }, column with { Width = 61 }, column with { Name = "m" }, column with { Tag = "" },
            column with { Caption = "Size2" },
        })
            Assert.AreNotEqual(column, other);
    }
}
