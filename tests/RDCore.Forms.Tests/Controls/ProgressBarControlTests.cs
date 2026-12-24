using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

[TestClass]
public sealed class ProgressBarControlTests
{
    private static ComponentInstance Bar() => new(ComponentClasses.ProgressBar, "Bar1");

    // The theme's bar, which is what the user sees and a screen reader reads: its Value is the percentage that is filled.
    private static ProgressBar Drawn(RDFormsProgressBar bar) => bar.GetVisualDescendants().OfType<ProgressBar>().Single();

    [TestMethod]
    [DataRow(0d, 100d, 25d, 25d)]
    [DataRow(10d, 50d, 30d, 50d)]
    [DataRow(0.5d, 10.5d, 3d, 25d)]
    [DataRow(100d, 0d, 75d, 25d, DisplayName = "Min is the greater: it fills as Value goes down")]
    [DataRow(80d, 100d, 50d, 0d, DisplayName = "Value is before Min")]
    [DataRow(0d, 40d, 50d, 100d, DisplayName = "Value is past Max")]
    [DataRow(5d, 5d, 5d, 0d, DisplayName = "Min and Max are the same")]
    [DataRow(double.MinValue, double.MaxValue, 0d, 50d, DisplayName = "the widest range")]
    public void ItIsFilledFromMinToItsValue(double min, double max, double value, double percentage)
    {
        var filled = UI.Run(() => Drawn(new RDFormsProgressBar(Bar().Set(P.ProgressBarMin, min).Set(P.ProgressBarMax, max).Set(P.ProgressBarValue, value))).Value);

        Assert.AreEqual(percentage, filled, 1e-9);
    }

    [TestMethod]
    public void ItFollowsItsMinAndMax_AndItsValueStays()
    {
        var (filled, value) = UI.Run(() =>
        {
            var instance = Bar().Set(P.ProgressBarValue, 50d);
            var control = new RDFormsProgressBar(instance);
            // a control follows its component while it is on a form.
            var (window, _) = ControlHost.Show(control);
            var bar = Drawn(control);
            var filled = new List<double> { bar.Value };
            instance.Set(P.ProgressBarMax, 200d);
            filled.Add(bar.Value);
            instance.Set(P.ProgressBarMin, 50d);
            filled.Add(bar.Value);
            window.Close();
            return (filled, instance.Get(P.ProgressBarValue));
        });

        CollectionAssert.AreEqual(new[] { 50d, 25d, 0d }, filled);
        Assert.AreEqual(50d, value);
    }

    [TestMethod]
    public void ItRaisesChanged_OnceForEachNewValue_AndNoneForTheSameOne()
    {
        var raised = UI.Run(() =>
        {
            var instance = Bar();
            var (window, sink) = ControlHost.Show(new RDFormsProgressBar(instance));
            sink.Raised.Clear();
            instance.Set(P.ProgressBarValue, 10d);
            instance.Set(P.ProgressBarValue, 10d);
            instance.Set(P.ProgressBarMax, 50d);
            instance.Set(P.ProgressBarValue, 20d);
            window.Close();
            return sink.Raised.ToList();
        });

        Expect.Lines(["Bar1.Changed", "Bar1.Changed"], raised);
    }

    [TestMethod]
    public void AClickOnIt_RaisesMouseDownAndMouseUp_AndTakesNoFocus()
    {
        var (raised, focused) = UI.Run(() =>
        {
            var button = new RDFormsCommandButton(new ComponentInstance(ComponentClasses.CommandButton, "Command1"));
            var (window, sink) = ControlHost.Show((button, new Rect(10, 50, 80, 25)), (new RDFormsProgressBar(Bar()), new Rect(10, 10, 100, 20)));
            button.Focus();
            sink.Raised.Clear();
            window.MouseDown(new Point(60, 20), MouseButton.Left);
            window.MouseUp(new Point(60, 20), MouseButton.Left);
            var focused = button.IsFocused;
            window.Close();
            return (sink.WithoutMoves.Select(e => e.Split('(')[0]).ToList(), focused);
        });

        Expect.Lines(["Bar1.MouseDown", "Bar1.MouseUp"], raised);
        Assert.IsTrue(focused);
    }

    // Its Orientation, whatever its shape; Auto by its shape, as a scroll bar's.
    [TestMethod]
    public void ItRunsByItsOrientation_AndAnAutoOneByItsShape_AsItChanges()
    {
        var shown = UI.Run(() =>
        {
            var instance = Bar();
            var control = new RDFormsProgressBar(instance);
            var (window, _) = ControlHost.Show((control, new Rect(0, 0, 200, 20)));
            var bar = Drawn(control);
            var orientations = new List<Orientation> { bar.Orientation };
            instance.Set(P.Height, 300d);
            orientations.Add(bar.Orientation);
            instance.Set(P.Orientation, ControlOrientation.Horizontal);
            orientations.Add(bar.Orientation);
            window.Close();
            return orientations;
        });

        CollectionAssert.AreEqual(new[] { Orientation.Horizontal, Orientation.Vertical, Orientation.Horizontal }, shown);
    }

    // The theme's bar has a least size, and a form's has none.
    [TestMethod]
    [DataRow(BorderStyle.None, Appearance.ThreeD, RDFormsEdgeStyle.None, 5d)]
    [DataRow(BorderStyle.FixedSingle, Appearance.ThreeD, RDFormsEdgeStyle.Sunken, 1d)]
    [DataRow(BorderStyle.FixedSingle, Appearance.Flat, RDFormsEdgeStyle.Single, 3d)]
    public void ItsEdge_IsItsBorderStylesAndAppearances_AndASmallBarKeepsItsSize(BorderStyle border, Appearance appearance, RDFormsEdgeStyle expected, double inside)
    {
        var (edge, height) = UI.Run(() =>
        {
            var bar = new RDFormsProgressBar(Bar().Set(P.BorderStyle, border).Set(P.Appearance, appearance));
            var (window, _) = ControlHost.Show((bar, new Rect(10, 10, 100, 5)));
            var result = (bar.GetVisualChildren().OfType<RDFormsEdge>().Single().Edge, Drawn(bar).Bounds.Height);
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, edge);
        Assert.AreEqual(inside, height);
    }
}
