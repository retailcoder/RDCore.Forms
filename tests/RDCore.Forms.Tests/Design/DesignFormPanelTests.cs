using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

// The outlines, cell lines and padding of panels, in the design picture and not in a running form.
[TestClass]
public sealed class DesignFormPanelTests
{
    // Six pixels of a dotted line, from its start: dark (D) and light (L).
    private const string Dotted = "DDDLLL";

    private static string Form(string inner) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"frm\" Width=\"300\" Height=\"200\" BackColor=\"#808080\">{inner}</Form>";

    private static DesignPicture Drawn(string inner) => Headless.Headless.Run(() =>
    {
        using var design = new DesignForm();
        design.Read(Form(inner));
        return design.Draw()!;
    });

    private static string Across(DesignPicture picture, int x, int y) => string.Concat(Enumerable.Range(x, 6).Select(at => At(picture, at, y)));

    private static string Down(DesignPicture picture, int x, int y) => string.Concat(Enumerable.Range(y, 6).Select(at => At(picture, x, at)));

    private static char At(DesignPicture picture, int x, int y) => Convert.ToHexString(picture.Pixels.AsSpan((y * picture.Width + x) * 4, 3)) switch
    {
        "484848" => 'D',
        "FFFFFF" => 'L',
        _ => '.',
    };

    private const string Place = "Left=\"20\" Top=\"30\" Width=\"100\" Height=\"60\"";

    [TestMethod]
    [DataRow("<StackPanel " + Place + " />", DisplayName = "without a name")]
    [DataRow("<WrapPanel Name=\"p\" " + Place + " />", DisplayName = "with a name")]
    [DataRow("<DockPanel Name=\"p\" BackColor=\"#102030\" " + Place + " />", DisplayName = "with a BackColor")]
    public void APanel_HasAnOutline(string panel)
    {
        var picture = Drawn(panel);

        Expect([Dotted, Dotted, Dotted, Dotted, "......"],
            [Across(picture, 20, 30), Across(picture, 20, 89), Down(picture, 20, 30), Down(picture, 119, 30), Across(picture, 40, 60)]);
    }

    [TestMethod]
    public void ARunningForm_ShowsNoLines()
    {
        var document = Form($"<GridPanel Name=\"g\" {Place} Padding=\"4\" ColumnWidths=\"40, *\" RowHeights=\"Auto, *\" /><StackPanel Left=\"150\" Top=\"30\" Width=\"8\" Height=\"8\" />");
        var colours = Headless.Headless.Run(() =>
        {
            var view = new RDFormsFormView(FormXaml.Read(document).Form!);
            var window = new Window { Content = view, SizeToContent = SizeToContent.WidthAndHeight };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new PixelSize(300, 200));
            bitmap.Render(view);
            using var stream = new MemoryStream();
            bitmap.Save(stream);
            window.Close();
            using var drawn = SkiaSharp.SKBitmap.Decode(stream.ToArray());
            return drawn.Pixels.Distinct().Select(colour => colour.ToString()).ToList();
        });

        Expect(["#ff808080"], colours);
    }

    private const string Cells = "ColumnWidths=\"40, *\" RowHeights=\"20, *\" />";

    [TestMethod]
    [DataRow("<GridPanel Name=\"g\" " + Place + " " + Cells, 20, 30, DisplayName = "of a panel with a name")]
    [DataRow("<GridPanel " + Place + " " + Cells, 20, 30, DisplayName = "of a panel without a name")]
    [DataRow("<GridPanel Anchor=\"Left, Top, Right, Bottom\" " + Cells, 0, 0, DisplayName = "of a form")]
    public void CellsHaveALineBetweenThem(string panel, int x, int y)
    {
        var picture = Drawn(panel);

        Expect([Dotted, Dotted], [Down(picture, x + 39, y + 20), Across(picture, x + 40, y + 19)]);
    }

    [TestMethod]
    [DataRow("<StackPanel Name=\"s\" Padding=\"8\" " + Place + " />", 28, 38, DisplayName = "of a panel")]
    [DataRow("<GridPanel Anchor=\"Left, Top, Right, Bottom\" Padding=\"10\" />", 10, 10, DisplayName = "of a form")]
    public void ThePadding_HasALine(string panel, int x, int y) => Assert.AreEqual(Dotted, Across(Drawn(panel), x, y));

    private const string OwnArea = "<GridPanel Anchor=\"Left, Top, Right, Bottom\" ";

    [TestMethod]
    [DataRow(OwnArea + "RowHeights=\"Auto, *\" />", 0, 15, Dotted, DisplayName = "an empty row")]
    [DataRow(OwnArea + "RowHeights=\"*, Auto\" />", 0, 184, Dotted, DisplayName = "an empty last row, which grows into the form")]
    [DataRow(OwnArea + "RowHeights=\"Auto, *\"><Label Name=\"l\" Caption=\"\" BackColor=\"#808080\" Left=\"50\" Top=\"0\" Width=\"40\" Height=\"10\" /></GridPanel>", 0, 15, "......", DisplayName = "a low row that holds a control")]
    [DataRow("<StackPanel Left=\"20\" Top=\"30\" Width=\"4\" Height=\"4\" /><Label Name=\"l\" Caption=\"\" Left=\"10\" Top=\"10\" Width=\"80\" Height=\"80\" />", 20, 45, Dotted, DisplayName = "a small panel, under a Label")]
    public void WhatIsEmptyAndSmall_IsDrawn16PixelsHigh(string panel, int x, int y, string expected) =>
        Assert.AreEqual(expected, Across(Drawn(panel), x, y));

    [TestMethod]
    public void AContainerInAPanelWithoutAName_HasTheClientAreaThatThePanelShows()
    {
        var client = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form($"<DockPanel {Place}><PictureBox Name=\"pic\" BorderStyle=\"None\" Left=\"10\" Top=\"10\" Width=\"200\" Height=\"200\" /></DockPanel>"));
            return design.Places.Single(place => place.Name == "pic").Client;
        });

        Assert.AreEqual(new Rect(30, 40, 90, 50), client);
    }

    private static void Expect(IEnumerable<string> expected, IEnumerable<string> actual) =>
        Assert.AreEqual(string.Join(Environment.NewLine, expected), string.Join(Environment.NewLine, actual));
}
