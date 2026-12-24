using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class TreeViewXamlTests
{
    private static FormXamlRead Read(string items) =>
        FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"1\" Name=\"Form1\"><TreeView Name=\"Tree1\"><TreeView.Items>{items}</TreeView.Items></TreeView></Form>");

    private static string Write(params TreeItem[] items)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.TreeView, "Tree1").Set(P.TreeItems, items).SetContainer(root);
        return FormXaml.Write(new FormDefinition(root));
    }

    // The document without the white space between its elements.
    private static string Flat(string written) => string.Concat(written.Split('\n').Select(line => line.Trim()));

    [TestMethod]
    public void AnItem_IsWrittenWithItsText_WhatIsNotItsDefault_AndTheItemsUnderIt()
    {
        var written = Flat(Write(new TreeItem("Oak") { Name = "oak", Expanded = true, Items = [new("Red") { Items = [new("Leaf")] }, new("White")] }, new("Elm") { Tag = "t" }));

        StringAssert.Contains(written, "<TreeView.Items><TreeItem Text=\"Oak\" Name=\"oak\" Expanded=\"True\"><TreeItem Text=\"Red\"><TreeItem Text=\"Leaf\" /></TreeItem>"
            + "<TreeItem Text=\"White\" /></TreeItem><TreeItem Text=\"Elm\" Tag=\"t\" /></TreeView.Items>");
    }

    [TestMethod]
    public void ANameTakenAnywhereInTheTree_OrAValueThatIsNotOne_IsReported_AndItsItemStays()
    {
        var read = Read("<TreeItem Text=\"a\" Name=\"a\"><TreeItem Text=\"b\" Name=\"b\" Expanded=\"x\" /></TreeItem><TreeItem Text=\"c\" Name=\"B\"><TreeItem Name=\"A\" /></TreeItem>");

        var tree = read.Form!.Root.Contents.Single();
        CollectionAssert.AreEqual(
            new[] { new TreeItem("a") { Name = "a", Items = [new("b") { Name = "b" }] }, new TreeItem("c") { Items = [new("")] } }, tree.Get(P.TreeItems).ToArray());
        CollectionAssert.AreEqual(new[] { K.InvalidValue, K.InvalidValue, K.InvalidValue }, read.Diagnostics.Select(d => d.Kind).ToArray());
        CollectionAssert.AreEquivalent(new[] { "Items(0).Items(0).Expanded", "Items(1).Name", "Items(1).Items(0).Name" }, tree.UnmodelledProperties.Select(p => p.Name).ToArray());
    }

    [TestMethod]
    public void AnItemNestedTooDeep_IsKeptAsText()
    {
        const int depth = FormXaml.MaxNestingDepth;

        var read = Read(string.Concat(Enumerable.Repeat("<TreeItem>", depth + 1)) + string.Concat(Enumerable.Repeat("</TreeItem>", depth + 1)));

        var tree = read.Form!.Root.Contents.Single();
        Assert.AreEqual(depth, TreeItem.Everything(tree.Get(P.TreeItems)).Count());
        Assert.AreEqual(K.UnmodelledElement, read.Diagnostics.Single().Kind);
        Assert.HasCount(1, tree.UnmodelledContents);
    }

    // One index serves them all. One made for each item found would allocate more than a gigabyte.
    [TestMethod]
    public void TenThousandItemsOfAFile_AreFoundByOneIndex()
    {
        var written = Write([.. Enumerable.Range(0, 100).Select(i => new TreeItem($"p{i}") { Name = $"p{i}", Items = [.. Enumerable.Range(0, 100).Select(j => new TreeItem($"n{i}.{j}") { Name = $"n{i}.{j}" })] })]);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var tree = FormXaml.Read(written).Form!.Root.Contents.Single();
        var index = TreeItemIndex.Of(tree);
        var found = TreeItem.Everything(tree.Get(P.TreeItems)).Count(each => ReferenceEquals(TreeItems.Of(tree).FindItem(each.Item.Name), each.Item));

        Assert.AreEqual(10_100, found);
        Assert.AreSame(index, TreeItemIndex.Of(tree));
        Assert.IsLessThan(400_000_000L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
