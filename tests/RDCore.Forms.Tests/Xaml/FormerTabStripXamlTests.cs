using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class FormerTabStripXamlTests
{
    private const string Ns = FormXaml.Namespace;

    private static FormXamlRead Read(string body) => FormXaml.Read($"<Form xmlns=\"{Ns}\" FormatVersion=\"2\" Name=\"Form1\">{body}</Form>");

    private static ComponentInstance Placed(ComponentInstance container, ComponentInstance component)
    {
        component.SetContainer(container);
        return component;
    }

    [TestMethod]
    public void AMultiPage_ItsPages_AndTheControlsOnThem_AreWrittenAndReadBack()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var multiPage = Placed(root, new ComponentInstance(ComponentClasses.MultiPage, "MultiPage1")
            .Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 200d).Set(P.Height, 120d).Set(P.SelectedIndex, 1).Set(P.TabStyle, TabStyle.Buttons)
            .Set(P.TabOrientation, TabOrientation.Left).Set(P.MultiRow, true).Set(P.TabFixedWidth, 60d));
        Placed(multiPage, new ComponentInstance(ComponentClasses.Page, "Page1").Set(P.Caption, "&General"));
        var page2 = Placed(multiPage, new ComponentInstance(ComponentClasses.Page, "Page2").Set(P.Caption, "More").Set(P.ToolTipText, "The rest")
            .Set(P.Enabled, false));
        Placed(page2, new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.Left, 4d).Set(P.TextValue, "x"));
        var written = FormXaml.Write(new FormDefinition(root));

        var read = FormXaml.Read(written);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(written, FormXaml.Write(read.Form!));
        var back = read.Form!.Root.Contents.Single();
        Assert.AreSame(ComponentClasses.MultiPage, back.Class);
        Assert.AreEqual(1, back.Get(P.SelectedIndex));
        Assert.AreEqual(TabStyle.Buttons, back.Get(P.TabStyle));
        Assert.AreEqual(TabOrientation.Left, back.Get(P.TabOrientation));
        Assert.IsTrue(back.Get(P.MultiRow));
        Assert.AreEqual(60d, back.Get(P.TabFixedWidth));
        CollectionAssert.AreEqual(new[] { "&General", "More" }, back.Contents.Select(p => p.Get(P.Caption)).ToArray());
        Assert.IsFalse(back.Contents[1].Get(P.Enabled));
        Assert.AreEqual("Text1", back.Contents[1].Contents.Single().Name);
        StringAssert.Contains(written, " TabStyle=\"Buttons\"");
        StringAssert.Contains(written, " SelectedIndex=\"1\"");
    }

    // A TabStrip that an older version wrote is read as a MultiPage whose pages hold nothing, in every format, and is written as one.
    [TestMethod]
    [DataRow("FormatVersion=\"1\"")]
    [DataRow("FormatVersion=\"2\"")]
    [DataRow("")]
    public void ATabStrip_IsReadAsAMultiPage_WithAPageForEachTab(string version)
    {
        var ns = version.Length == 0 ? FormXaml.Namespace2026_1 : Ns;
        var read = FormXaml.Read($"<Form xmlns=\"{ns}\" {version} Name=\"Form1\"><TabStrip Name=\"TabStrip1\" Left=\"8\" TabStyle=\"Buttons\" SelectedIndex=\"1\"><TabStrip.Tabs>"
            + "<Tab Name=\"Tab1\" Caption=\"&amp;One\" /><Tab Name=\"Tab2\" Caption=\"Two\" ToolTipText=\"Second\" Enabled=\"False\" Visible=\"False\" Tag=\"t\" />"
            + "</TabStrip.Tabs><TabStrip.Tag>kept</TabStrip.Tag></TabStrip></Form>");

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        var strip = read.Form!.Root.Contents.Single();
        Assert.AreSame(ComponentClasses.MultiPage, strip.Class);
        Assert.AreEqual(("TabStrip1", 8d, TabStyle.Buttons, 1, "kept"),
            (strip.Name, strip.Get(P.Left), strip.Get(P.TabStyle), strip.Get(P.SelectedIndex), strip.Get(P.Tag)));
        Assert.AreEqual("Tab1|&One||True|True| Tab2|Two|Second|False|False|t", string.Join(" ", strip.Contents.Select(page => string.Join("|",
            page.Name, page.Get(P.Caption), page.Get(P.ToolTipText), page.Get(P.Enabled), page.Get(P.Visible), page.Get(P.Tag)))));
        Assert.IsTrue(strip.Contents.All(page => page.Class == ComponentClasses.Page && page.Contents.Count == 0));

        var back = Model.FormModelAssert.RoundTripsThroughXaml(read.Form);
        Assert.HasCount(2, back.Root.Contents.Single().Contents);
        Assert.DoesNotContain("TabStrip.", FormXaml.Write(read.Form));
        Assert.DoesNotContain("<TabStrip", FormXaml.Write(read.Form));
    }

    [TestMethod]
    public void ATabStripWithNoTabsWritten_HasTheTwoItHad_AndOneWithAnEmptyList_HasNone()
    {
        var unwritten = Read("<TabStrip Name=\"TabStrip1\" SelectedIndex=\"1\" />");
        var empty = Read("<TabStrip Name=\"TabStrip1\"><TabStrip.Tabs /></TabStrip>");

        Assert.IsEmpty(unwritten.Diagnostics);
        Assert.IsEmpty(empty.Diagnostics);
        var strip = unwritten.Form!.Root.Contents.Single();
        Assert.AreEqual("Tab1 Tab2", string.Join(" ", strip.Contents.Select(page => page.Name)));
        Assert.AreEqual("Tab1 Tab2", string.Join(" ", strip.Contents.Select(page => page.Get(P.Caption))));
        Assert.AreEqual(1, strip.Get(P.SelectedIndex));
        Assert.IsEmpty(empty.Form!.Root.Contents.Single().Contents);
    }

    // Two TabStrips named their tabs alike, and a tab could have a control's name.
    [TestMethod]
    public void TwoTabStripsWithTheSameTabs_AndAControlNamedAsATab_AreEachRead()
    {
        var form = Read("<TabStrip Name=\"A\" /><TabStrip Name=\"B\" /><TextBox Name=\"Tab1\" />").Form!;

        Assert.AreEqual("A B Tab1", string.Join(" ", form.Controls.Select(control => control.Name)));
        Assert.AreSame(ComponentClasses.TextBox, form.Find("Tab1")!.Class);
        Assert.IsTrue(form.Root.Contents.Take(2).All(strip => strip.Contents.Count == 2));
    }

    [TestMethod]
    public void ATabsFlagThatIsNotOne_IsKeptAsTextOnItsPage_WithItsLine()
    {
        var read = Read("\n<TabStrip Name=\"TabStrip1\"><TabStrip.Tabs>\n<Tab Name=\"A\" Caption=\"a\" Enabled=\"maybe\" /></TabStrip.Tabs></TabStrip>");
        var page = read.Form!.Root.Contents.Single().Contents.Single();

        Assert.AreEqual(("A", "a"), (page.Name, page.Get(P.Caption)));
        Assert.AreEqual((K.InvalidValue, 3), (read.Diagnostics.Single().Kind, read.Diagnostics.Single().Line));
        Assert.AreEqual("Enabled", page.UnmodelledProperties.Single().Name);
    }

    [TestMethod]
    public void APageOutsideAMultiPage_IsKeptAsText_AndAControlInAMultiPage_GoesOnItsForm()
    {
        var read = Read("<Page Name=\"Page1\"><TextBox Name=\"Text1\" /></Page>"
                        + "<MultiPage Name=\"MultiPage1\"><TextBox Name=\"Text2\" /><Page Name=\"Page2\" /></MultiPage>");
        var root = read.Form!.Root;

        CollectionAssert.AreEqual(new[] { K.UnplaceableComponent, K.MisplacedComponent }, read.Diagnostics.Select(d => d.Kind).ToArray());
        Assert.AreEqual("Page1", root.UnmodelledContents.Single().Name);
        CollectionAssert.AreEqual(new[] { "MultiPage1", "Text2" }, root.Contents.Select(c => c.Name).ToArray());
        Assert.AreEqual("Page2", root.Contents[0].Contents.Single().Name);
    }
}
