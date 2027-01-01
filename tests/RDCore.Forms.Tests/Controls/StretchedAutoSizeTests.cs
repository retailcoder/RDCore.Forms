using Avalonia.Threading;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A control with AutoSize and WordWrap that the layout stretches: it opens as high as it is after its form is resized to the same width.
[TestClass]
public sealed class StretchedAutoSizeTests
{
    private const string Caption = "Caption=\"A note that is long enough to be wrapped over a few lines when the form it is on is narrow, as it can be\" AutoSize=\"True\" WordWrap=\"True\"";
    private const string Label = $"<Label Name=\"x\" {Caption} Anchor=\"Left, Top, Right\" />";

    private static string Document(string body, int width, string ns = FormXaml.Namespace2026_1) =>
        $"<Form xmlns=\"{ns}\" Name=\"F\" Width=\"{width}\" Height=\"300\">{body}</Form>";

    private static double Height(FormDefinition form) => form.Find("x")!.Get(P.Height);

    // The heights of x on a form opened at 300, narrowed to 180, and back at 300; and opened at 180.
    private static (double Opened, double Narrowed, double Back, double OpenedNarrow) HeightsOf(string body) => UI.Run(() =>
    {
        var form = FormXaml.Read(Document(body, 300)).Form!;
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var opened = Height(form);
        form.Root.Set(P.Width, 180d);
        var narrowed = Height(form);
        form.Root.Set(P.Width, 300d);
        var back = Height(form);
        window.Close();
        var narrow = FormXaml.Read(Document(body, 180)).Form!;
        window = new RDFormsFormWindow(narrow, TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var openedNarrow = Height(narrow);
        window.Close();
        return (opened, narrowed, back, openedNarrow);
    });

    [TestMethod]
    [DataRow(Label, DisplayName = "on the form")]
    [DataRow($"<Label Name=\"x\" {Caption} Anchor=\"Left, Top, Right\" Height=\"107\" />", DisplayName = "on the form, with a written height")]
    [DataRow($"<Form.Font><Font Name=\"Arial\" Size=\"18\" /></Form.Font>{Label}", DisplayName = "in the form's font")]
    [DataRow($"<Label Name=\"x\" {Caption} Dock=\"Top\" />", DisplayName = "docked")]
    [DataRow($"<StackPanel Anchor=\"Left, Top, Right, Bottom\">{Label}<CommandButton /></StackPanel>", DisplayName = "in a StackPanel")]
    [DataRow($"<GridPanel Anchor=\"Left, Top, Right, Bottom\" ColumnWidths=\"20, *\" RowHeights=\"Auto, *\"><DockPanel GridColumn=\"1\" Anchor=\"Left, Top, Right\" Height=\"200\">{Label}</DockPanel></GridPanel>",
        DisplayName = "in a DockPanel in a cell")]
    [DataRow($"<GridPanel Anchor=\"Left, Top, Right, Bottom\" RowHeights=\"Auto, *\">{Label}</GridPanel>", DisplayName = "in an Auto row")]
    [DataRow($"<Frame Name=\"fra\" Anchor=\"Left, Top, Right\" Height=\"200\"><StackPanel Anchor=\"Left, Top, Right, Bottom\">{Label}</StackPanel></Frame>", DisplayName = "in a Frame")]
    // The button that is fitted after the box widens its column, and narrows the box's.
    [DataRow($"<GridPanel Anchor=\"Left, Top, Right, Bottom\" ColumnWidths=\"*, Auto\"><CheckBox Name=\"x\" {Caption} Anchor=\"Left, Top, Right\" />"
        + "<CommandButton Name=\"b\" GridColumn=\"1\" Caption=\"A button with a long caption\" AutoSize=\"True\" WordWrap=\"False\" /></GridPanel>", DisplayName = "a CheckBox whose column narrows")]
    public void ItOpensAsHighAsItsTextWrapsThere(string body)
    {
        var (opened, narrowed, back, openedNarrow) = HeightsOf(body);
        var designed = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Document(body, 180));
            return design.Places.Single(place => place.Name == "x").Bounds.Height;
        });

        Assert.AreEqual((opened, openedNarrow, openedNarrow), (back, narrowed, designed));
        Assert.IsGreaterThan(opened, openedNarrow);
    }

    // What is under it in a StackPanel is under its last line as the form opens.
    [TestMethod]
    public void WhatIsUnderIt_IsUnderItsText_AsTheFormOpens()
    {
        var (bottom, top) = UI.Run(() =>
        {
            var form = FormXaml.Read(Document($"<StackPanel Anchor=\"Left, Top, Right, Bottom\">{Label}<CommandButton Name=\"b\" /></StackPanel>", 180)).Form!;
            _ = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            return (Height(form), form.Find("b")!.Get(P.Top));
        });

        Assert.AreEqual(bottom, top);
    }

    // A box's written height is kept, at any width, and one that the program sets is kept from then on.
    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("CommandButton")]
    public void AHeightThatIsGiven_IsKept(string type)
    {
        var (opened, narrowed, back, openedNarrow) = HeightsOf($"<{type} Name=\"x\" {Caption} Anchor=\"Left, Top, Right\" Height=\"77\" />");
        var set = UI.Run(() =>
        {
            var form = FormXaml.Read(Document($"<{type} Name=\"x\" {Caption} Anchor=\"Left, Top, Right\" />", 300)).Form!;
            _ = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            form.Find("x")!.Set(P.Height, 77d);
            form.Root.Set(P.Width, 180d);
            return Height(form);
        });

        Assert.AreEqual((77d, 77d, 77d, 77d, 77d), (opened, narrowed, back, openedNarrow, set));
    }

    // Held to all its sides, a label has the height the layout gives it.
    [TestMethod]
    public void AHeightTheLayoutGives_IsKept()
    {
        var (opened, narrowed, back, openedNarrow) = HeightsOf($"<Label Name=\"x\" {Caption} Anchor=\"Left, Top, Right, Bottom\" />");

        Assert.AreEqual((300d, 300d, 300d, 300d), (opened, narrowed, back, openedNarrow));
    }

    // The layout gives a stretched picture's width, and the picture its height.
    [TestMethod]
    [DataRow("Image", 30d)]
    [DataRow("PictureBox", 34d)]
    public void AStretchedPicture_KeepsTheWidthTheLayoutGives(string type, double high)
    {
        var (opened, narrowed) = UI.Run(() =>
        {
            var picture = Convert.ToBase64String(PictureControlTests.Png(50, 30));
            var form = FormXaml.Read(Document($"<{type} Name=\"x\" AutoSize=\"True\" Anchor=\"Left, Top, Right\" Picture=\"{picture}\" />", 300)).Form!;
            _ = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            var opened = (form.Find("x")!.Get(P.Width), Height(form));
            form.Root.Set(P.Width, 180d);
            return (opened, (form.Find("x")!.Get(P.Width), Height(form)));
        });

        Assert.AreEqual((300d, high), opened);
        Assert.AreEqual((180d, high), narrowed);
    }

    // A box in a column that the others leave nothing doesn't make its row as high as a line for each letter.
    [TestMethod]
    public void ABoxWithNoWidthLeft_IsOneLineHigh()
    {
        var (none, one) = UI.Run(() =>
        {
            var form = FormXaml.Read(Document($"<GridPanel Anchor=\"Left, Top, Right, Bottom\" RowHeights=\"Auto\" ColumnWidths=\"*, 300\"><CheckBox Name=\"x\" {Caption} Anchor=\"Left, Top, Right\" />"
                + "<CheckBox Name=\"one\" GridColumn=\"1\" Caption=\"a\" AutoSize=\"True\" /></GridPanel>", 300)).Form!;
            _ = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            return (Height(form), form.Find("one")!.Get(P.Height));
        });

        Assert.AreEqual(one, none);
    }

    // A size that isn't written is fitted, and a written one stays.
    [TestMethod]
    [DataRow("", false, false)]
    [DataRow("Width=\"200\"", true, false)]
    [DataRow("Height=\"50\"", false, true)]
    [DataRow("Width=\"200\" Height=\"50\"", true, true)]
    public void ALabelsSizeThatIsNotWritten_IsFittedToItsCaption(string size, bool keepsWidth, bool keepsHeight)
    {
        var (width, height, usual) = UI.Run(() =>
        {
            var form = FormXaml.Read(Document($"<Label Name=\"x\" Caption=\"a\" AutoSize=\"True\" {size} /><Label Name=\"usual\" />", 300)).Form!;
            _ = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            return (form.Find("x")!.Get(P.Width), Height(form), form.Find("usual")!.Get(P.Width));
        });

        Assert.AreEqual(keepsWidth, width == 200, $"{width}");
        Assert.AreEqual(!keepsWidth, width > 0 && width < usual, $"{width}");
        Assert.AreEqual(keepsHeight, height == 50, $"{height}");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Width=\"200\" Height=\"50\"")]
    public void AFormerFormsLabel_KeepsItsSize(string size)
    {
        var (before, after) = UI.Run(() =>
        {
            var form = FormXaml.Read(Document($"<Label Name=\"x\" {Caption} {size} />", 300, FormXaml.Namespace)).Form!;
            var label = form.Find("x")!;
            var before = (label.Get(P.Width), label.Get(P.Height));
            _ = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            return (before, (label.Get(P.Width), label.Get(P.Height)));
        });

        Assert.AreEqual(before, after);
    }
}
