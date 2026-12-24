using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class StatusBarXamlTests
{
    // What each member is read as: GoldenRoundTripTests writes and reads an item with every one off its default.
    [TestMethod]
    public void AnItem_IsWrittenWithItsCaption_AndWhatIsNotItsDefault()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.StatusBar, "Status1").Set(P.StatusBarItems, [new(), new() { Name = "row", Caption = "Row 1", Spring = true }])
            .SetContainer(root);

        var written = FormXaml.Write(new FormDefinition(root));

        StringAssert.Contains(written, "<StatusBar.Items>");
        StringAssert.Contains(written, "<StatusBarItem Caption=\"\" />");
        StringAssert.Contains(written, "<StatusBarItem Name=\"row\" Caption=\"Row 1\" Spring=\"True\" />");
    }

    [TestMethod]
    public void AValueThatIsNotOne_OrAnotherItemsName_IsReported_AndItsItemStays()
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"1\" Name=\"Form1\"><StatusBar Name=\"Status1\"><StatusBar.Items>"
            + "<StatusBarItem Name=\"a\" Width=\"-1\" Alignment=\"9\" Spring=\"x\" /><StatusBarItem Name=\"A\" /><StatusBarItem Caption=\"b\" Width=\"0\" />"
            + "</StatusBar.Items></StatusBar></Form>");

        var bar = read.Form!.Root.Contents.Single();
        CollectionAssert.AreEqual(new[] { new StatusBarItem { Name = "a" }, new StatusBarItem(), new StatusBarItem { Caption = "b", Width = 0 } }, bar.Get(P.StatusBarItems).ToArray());
        CollectionAssert.AreEqual(new[] { K.InvalidValue, K.InvalidValue, K.InvalidValue, K.InvalidValue }, read.Diagnostics.Select(d => d.Kind).ToArray());
        CollectionAssert.AreEquivalent(new[] { "Items(0).Width", "Items(0).Alignment", "Items(0).Spring", "Items(1).Name" }, bar.UnmodelledProperties.Select(p => p.Name).ToArray());
    }
}
