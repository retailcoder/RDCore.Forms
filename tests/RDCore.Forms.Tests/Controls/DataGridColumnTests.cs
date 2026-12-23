using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using static RDCore.Forms.Tests.Controls.DataGridControlTests;
using static RDCore.Forms.Tests.Controls.PictureControlTests;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A DataGrid's column headers, and the lines between its columns.
[TestClass]
public sealed class DataGridColumnTests
{
    private static readonly DataGridColumn[] Columns =
    [
        new("Name") { Width = 30 },
        new("Size") { Width = 40, Alignment = RDCore.Forms.Model.TextAlignment.RightJustify },
        new("Kind") { Width = 50, Alignment = RDCore.Forms.Model.TextAlignment.Center },
    ];

    private static ComponentInstance Grid() => DataGrid().Set(P.Columns, Columns);

    private static Color System(SystemColor color) => FormPalette.ToColor(FormColor.FromSystem(color), ThemeVariant.Light);

    // The headers a DataGrid shows, left to right: text, width, alignment.
    private static (string? Text, double Width, global::Avalonia.Media.TextAlignment Alignment)[] Headers(ComponentInstance grid) => UI.Run(() =>
    {
        var control = new RDFormsDataGrid(grid);
        var (window, _) = ControlHost.Show((control, new Rect(10, 5, 100, 80)));
        var headers = control.GetVisualDescendants().OfType<TextBlock>()
            .Select(text => (Cell: (Border)text.Parent!, Text: text))
            .OrderBy(h => h.Cell.Bounds.X)
            .Select(h => (h.Text.Text, h.Cell.Bounds.Width, h.Text.TextAlignment)).ToArray();
        window.Close();
        return headers;
    });

    [TestMethod]
    public void ADataGrid_ShowsAHeaderForEachColumn_AsWideAsItsWidth_AlignedAsItsAlignment()
    {
        var headers = Headers(Grid());

        CollectionAssert.AreEqual(
            new[]
            {
                ("Name", 30d, global::Avalonia.Media.TextAlignment.Left),
                ("Size", 40d, global::Avalonia.Media.TextAlignment.Right),
                ("Kind", 50d, global::Avalonia.Media.TextAlignment.Center),
            },
            headers);
    }

    [TestMethod]
    public void AColumnsHeader_ChangesWithItsColumn()
    {
        var grid = Grid();

        var headers = UI.Run(() =>
        {
            var control = new RDFormsDataGrid(grid);
            var (window, _) = ControlHost.Show((control, new Rect(10, 5, 100, 80)));
            grid.Set(P.Columns, [new DataGridColumn("Other") { Width = 20 }]);
            var texts = control.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToArray();
            window.Close();
            return texts;
        });

        CollectionAssert.AreEqual(new[] { "Other" }, headers);
    }

    [TestMethod]
    public void HideColumnHeaders_ShowsNone()
    {
        Assert.IsEmpty(Headers(Grid().Set(P.HideColumnHeaders, true)));
    }

    [TestMethod]
    public void AHeader_IsDrawnInTheButtonFace_WithTheButtonShadowAtItsRightEdge()
    {
        var colours = UI.Run(() => Draw(Grid(), new(13, 8), new(41, 8)));

        // The body starts two pixels in: the first header is 30 pixels wide, its last pixel the shadow.
        CollectionAssert.AreEqual(new[] { System(SystemColor.ButtonFace), System(SystemColor.ButtonShadow) }, colours);
    }

    [TestMethod]
    public void GridLines_AreDrawnAtTheRightEdgeOfEachColumn_BelowTheHeaders()
    {
        var colours = UI.Run(() => Draw(Grid().Set(P.GridLines, true), new(41, 70), new(81, 70), new(30, 70), new(41, 8)));

        // The lines are the last pixel of the columns 30 and 40 wide, 12 pixels in; between them the body; headers keep their own edge.
        CollectionAssert.AreEqual(
            new[] { System(SystemColor.ButtonFace), System(SystemColor.ButtonFace), System(SystemColor.Window), System(SystemColor.ButtonShadow) },
            colours);
    }

    [TestMethod]
    public void WithoutGridLines_TheBodyIsEmpty()
    {
        var colours = UI.Run(() => Draw(Grid(), new(41, 70), new(81, 70)));

        CollectionAssert.AreEqual(new[] { System(SystemColor.Window), System(SystemColor.Window) }, colours);
    }

    [TestMethod]
    public void GridLines_AreDrawnFromTheTop_WhereTheHeadersAreHidden()
    {
        var colours = UI.Run(() => Draw(Grid().Set(P.GridLines, true).Set(P.HideColumnHeaders, true), new PixelPoint(41, 8)));

        CollectionAssert.AreEqual(new[] { System(SystemColor.ButtonFace) }, colours);
    }

    private static Color[] Draw(ComponentInstance grid, params PixelPoint[] points)
    {
        var (window, _) = ControlHost.Show((new RDFormsDataGrid(grid), new Rect(10, 5, 100, 80)));
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var colours = PixelsAt(window, points);
        window.Close();
        return colours;
    }
}
