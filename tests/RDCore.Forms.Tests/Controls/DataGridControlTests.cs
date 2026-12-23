using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using static RDCore.Forms.Tests.Controls.PictureControlTests;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

[TestClass]
public sealed class DataGridControlTests
{
    private static readonly Color Green = Color.FromRgb(0, 255, 0);

    // The control is at (10, 5), 100 by 80 pixels.
    private static readonly Rect Placed = new(10, 5, 100, 80);

    internal static ComponentInstance DataGrid() => new(ComponentClasses.DataGrid, "DataGrid1");

    private static Color System(SystemColor color) => FormPalette.ToColor(FormColor.FromSystem(color), ThemeVariant.Light);

    // The colours of the window's pixels, once a DataGrid has been drawn in it.
    private static Color[] Draw(ComponentInstance grid, params PixelPoint[] points)
    {
        var (window, _) = ControlHost.Show((new RDFormsDataGrid(grid), Placed));
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var colours = PixelsAt(window, points);
        window.Close();
        return colours;
    }

    [TestMethod]
    public void TheFactory_MakesADataGridControl()
    {
        var control = UI.Run(() => RDFormsControls.Create(DataGrid()));

        Assert.IsInstanceOfType<RDFormsDataGrid>(control);
    }

    [TestMethod]
    public void ADefaultDataGrid_IsAWindowColouredBody_InASunkenEdge()
    {
        var colours = UI.Run(() => Draw(DataGrid(), new(10, 5), new(11, 6), new(12, 7), new(50, 40)));

        // The 3-D single border is two pixels deep, the button shadow, then the dark shadow, around a window-coloured body.
        CollectionAssert.AreEqual(
            new[] { System(SystemColor.ButtonShadow), System(SystemColor.ThreeDDarkShadow), System(SystemColor.Window), System(SystemColor.Window) },
            colours);
    }

    [TestMethod]
    public void AFlatDataGrid_HasAOnePixelBorder()
    {
        var colours = UI.Run(() => Draw(DataGrid().Set(P.Appearance, Appearance.Flat), new(10, 5), new(11, 6)));

        CollectionAssert.AreEqual(new[] { System(SystemColor.WindowFrame), System(SystemColor.Window) }, colours);
    }

    [TestMethod]
    public void ABorderStyleOfNone_DrawsNoBorder()
    {
        var colours = UI.Run(() => Draw(DataGrid().Set(P.BorderStyle, BorderStyle.None), new(10, 5), new(109, 84)));

        CollectionAssert.AreEqual(new[] { System(SystemColor.Window), System(SystemColor.Window) }, colours);
    }

    [TestMethod]
    public void TheBackColor_IsTheBodysColour_AndAChangeRedrawsIt()
    {
        var (before, after) = UI.Run(() =>
        {
            var grid = DataGrid().Set(P.BackColor, FormColor.FromRgb(255, 0, 0));
            var (window, _) = ControlHost.Show((new RDFormsDataGrid(grid), Placed));
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            var red = PixelsAt(window, new PixelPoint(50, 40))[0];
            grid.Set(P.BackColor, FormColor.FromRgb(0, 255, 0));
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            var green = PixelsAt(window, new PixelPoint(50, 40))[0];
            window.Close();
            return (red, green);
        });

        Assert.AreEqual(Color.FromRgb(255, 0, 0), before);
        Assert.AreEqual(Green, after);
    }

    [TestMethod]
    public void TheForeColorAndTheFont_AreTheTextItsContentDrawsIn()
    {
        var (foreground, size, family) = UI.Run(() =>
        {
            var control = new RDFormsDataGrid(DataGrid().Set(P.ForeColor, FormColor.FromRgb(255, 0, 0)).Set(P.Font, new FormFont("Courier New", 12)));
            return (((ISolidColorBrush)TextElement.GetForeground(control)!).Color, TextElement.GetFontSize(control),
                TextElement.GetFontFamily(control).Name);
        });

        Assert.AreEqual(Color.FromRgb(255, 0, 0), foreground);
        Assert.AreEqual(16d, size);
        StringAssert.StartsWith(family, "Courier New");
    }

    [TestMethod]
    public void EnabledAndMousePointer_AreTheControls()
    {
        var (enabled, cursor) = UI.Run(() =>
        {
            var control = new RDFormsDataGrid(DataGrid().Set(P.Enabled, false).Set(P.MousePointer, MousePointer.Cross));
            return (control.IsEnabled, control.Cursor);
        });

        Assert.IsFalse(enabled);
        Assert.IsNotNull(cursor);
    }

    [TestMethod]
    public void ADataGridOfAnotherClass_IsRefused()
    {
        UI.Run(() => Assert.ThrowsExactly<ArgumentException>(() => new RDFormsDataGrid(new ComponentInstance(ComponentClasses.Label, "Label1"))));
    }
}
