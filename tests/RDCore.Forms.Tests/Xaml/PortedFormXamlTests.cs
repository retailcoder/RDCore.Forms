using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class PortedFormXamlTests
{
    private static readonly PropertyDefinition<double>[] Extents = [P.Left, P.Top, P.Width, P.Height];

    private static FormDefinition FormWith(params ComponentInstance[] controls)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        foreach (var control in controls)
            control.SetContainer(root);
        return new FormDefinition(root);
    }

    private static ComponentInstance Ported(FormDefinition form, string name) =>
        FormXaml.Read(FormXaml.WritePorted(form)).Form!.Components.Single(component => component.Name == name);

    [TestMethod]
    [DataRow(8.5, 8d)]
    [DataRow(113.33333333333333, 113d)]
    [DataRow(66.666666666666671, 67d)]
    [DataRow(-0.5, -1d)]
    [DataRow(0.2, 0d)]
    public void APlace_IsTheNearestPixel_AHalfDown(double place, double expected)
    {
        var button = new ComponentInstance(ComponentClasses.CommandButton, "Command1").Set(P.Left, place).Set(P.Top, place);

        var written = FormXaml.WritePorted(FormWith(button));

        StringAssert.Contains(written, $"Left=\"{expected}\" Top=\"{expected}\"");
    }

    [TestMethod]
    [DataRow(113.33333333333333, 113d)]
    [DataRow(8.5, 8d)]
    [DataRow(0.4, 1d)]
    [DataRow(0d, 0d)]
    public void ASize_IsTheNearestPixel_AndNoneAboveZeroBecomesZero(double size, double expected)
    {
        var button = new ComponentInstance(ComponentClasses.CommandButton, "Command1").Set(P.Width, size).Set(P.Height, size);

        var read = Ported(FormWith(button), "Command1");

        Assert.AreEqual(expected, read.Get(P.Width));
        Assert.AreEqual(expected, read.Get(P.Height));
    }

    [TestMethod]
    public void TheFormAndAControlInAFrame_AreRounded_AndAWriteKeepsTheirLengths()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var frame = new ComponentInstance(ComponentClasses.Frame, "Frame1");
        frame.SetContainer(root);
        var text = new ComponentInstance(ComponentClasses.TextBox, "Text1");
        text.SetContainer(frame);
        foreach (var component in new[] { root, text })
            foreach (var property in Extents)
                component.Set(property, 20.25);
        var form = new FormDefinition(root);

        foreach (var name in new[] { "Form1", "Text1" })
            foreach (var property in Extents)
                Assert.AreEqual(20d, Ported(form, name).Get(property), $"{name}.{property.Name}");

        Assert.AreEqual(20.25, text.Get(P.Left), "the form given stays");
        Assert.AreEqual(20.25, FormXaml.Read(FormXaml.Write(form)).Form!.Root.Get(P.Width));
    }

    [TestMethod]
    public void TheScrolledArea_TheTabs_TheColumns_AndTheStatusBarItems_AreRounded()
    {
        var frame = new ComponentInstance(ComponentClasses.Frame, "Frame1")
            .Set(P.ScrollLeft, 1.25).Set(P.ScrollTop, 2.75).Set(P.ScrollWidth, 100.25).Set(P.ScrollHeight, 0.25);
        var tabs = new ComponentInstance(ComponentClasses.TabStrip, "Tabs1").Set(P.TabFixedWidth, 30.75).Set(P.TabFixedHeight, 0d);
        var list = new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Columns, [new() { Width = 40.25 }, new() { Width = 0 }]);
        var bar = new ComponentInstance(ComponentClasses.StatusBar, "Status1").Set(P.StatusBarItems, [new() { Width = 50.75 }]);
        var form = FormWith(frame, tabs, list, bar);

        var scrolled = Ported(form, "Frame1");

        Assert.AreEqual(1d, scrolled.Get(P.ScrollLeft));
        Assert.AreEqual(3d, scrolled.Get(P.ScrollTop));
        Assert.AreEqual(100d, scrolled.Get(P.ScrollWidth));
        Assert.AreEqual(1d, scrolled.Get(P.ScrollHeight));
        Assert.AreEqual(31d, Ported(form, "Tabs1").Get(P.TabFixedWidth));
        Assert.AreEqual(0d, Ported(form, "Tabs1").Get(P.TabFixedHeight), "0 sizes a tab to its caption");
        CollectionAssert.AreEqual(new[] { 40d, 0d }, Ported(form, "List1").Get(P.Columns).Select(column => column.Width).ToArray());
        Assert.AreEqual(51d, Ported(form, "Status1").Get(P.StatusBarItems).Single().Width);
    }

    [TestMethod]
    public void AFontSize_AndAScale_StayAsTheyAre()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1")
            .Set(P.ScaleMode, ScaleMode.User).Set(P.ScaleLeft, 1.5).Set(P.ScaleTop, 2.5).Set(P.ScaleWidth, 10.5).Set(P.ScaleHeight, 20.5);
        var label = new ComponentInstance(ComponentClasses.Label, "Label1").Set(P.Font, new FormFont("Tahoma", 8.25));
        label.SetContainer(root);
        var form = new FormDefinition(root);

        var read = FormXaml.Read(FormXaml.WritePorted(form)).Form!.Root;

        Assert.AreEqual(1.5, read.Get(P.ScaleLeft));
        Assert.AreEqual(2.5, read.Get(P.ScaleTop));
        Assert.AreEqual(10.5, read.Get(P.ScaleWidth));
        Assert.AreEqual(20.5, read.Get(P.ScaleHeight));
        Assert.AreEqual(8.25, read.Contents.Single().Get(P.Font).Size);
    }

    // a VB6 file holds a Line's ends in its container's scale, and twips in a Frame, which has none: 100 twips are 6.67 pixels.
    [TestMethod]
    public void ALinesEnds_AreRounded_WhereTheyAreInPixels()
    {
        var form = VB6FormReader.Read(string.Join("\r\n",
            "VERSION 5.00",
            "Begin VB.Form Form1",
            "   Begin VB.Line Twips",
            "      X1              =   100",
            "      X2              =   1000",
            "   End",
            "   Begin VB.PictureBox Picture1",
            "      ScaleMode       =   3  'Pixel",
            "      Begin VB.Line Pixels",
            "         X1              =   10.25",
            "         X2              =   20.75",
            "      End",
            "   End",
            "   Begin VB.Frame Frame1",
            "      Begin VB.Line Framed",
            "         X1              =   100",
            "         X2              =   1000",
            "      End",
            "   End",
            "End",
            "")).Form!;

        double[] EndsOf(string name) => [Ported(form, name).Get(P.X1), Ported(form, name).Get(P.X2)];

        CollectionAssert.AreEqual(new[] { 100d, 1000d }, EndsOf("Twips"));
        CollectionAssert.AreEqual(new[] { 10d, 21d }, EndsOf("Pixels"));
        CollectionAssert.AreEqual(new[] { 7d, 67d }, EndsOf("Framed"));
    }
}
