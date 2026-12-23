using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// CheckAlign places the box of a CheckBox and the circle of an OptionButton: on the left of the caption, or at the control's right edge.
[TestClass]
public sealed class CheckAlignControlTests
{
    private static readonly Rect Cell = new(10, 10, 100, 30);

    private static ComponentInstance Instance(string type, CheckAlign side) =>
        new ComponentInstance(ComponentClasses.All.Single(c => c.TypeName == type), "Check1").Set(P.Caption, "Go").Set(P.CheckAlign, side);

    private static Control Make(ComponentInstance instance) =>
        ReferenceEquals(instance.Class, ComponentClasses.CheckBox) ? new RDFormsCheckBox(instance) : new RDFormsOptionButton(instance);

    private static void Select(ComponentInstance instance)
    {
        if (ReferenceEquals(instance.Class, ComponentClasses.CheckBox))
            instance.Set(P.TriStateValue, true);
        else
            instance.Set(P.OptionButtonValue, true);
    }

    private static bool IsSelected(ComponentInstance instance) =>
        ReferenceEquals(instance.Class, ComponentClasses.CheckBox) ? instance.Get(P.TriStateValue) == true : instance.Get(P.OptionButtonValue);

    // Where a part of the control is drawn, from the control's top left corner.
    private static Rect Of(Visual part, Control control) => new(part.TranslatePoint(default, control)!.Value, part.Bounds.Size);

    // The box or the circle, its mark, and the caption, as they are laid out.
    private static (Rect Box, Rect Mark, Rect Caption) Laid(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        var parts = control.GetVisualDescendants().OfType<Control>().Where(part => ReferenceEquals(part.TemplatedParent, control)).ToList();
        return (Of(parts.Single(part => part.Name == "border"), control), Of(parts.Single(part => part.Name == "checkMark"), control),
            Of(control.GetVisualDescendants().OfType<TextBlock>().Single(), control));
    }

    private static void AssertOnTheLeft((Rect Box, Rect Mark, Rect Caption) laid)
    {
        Assert.AreEqual(0, laid.Box.Left, 0.5, $"Box {laid.Box}");
        Assert.IsTrue(laid.Caption.Left >= laid.Box.Right, $"Box {laid.Box}, caption {laid.Caption}");
        Assert.IsTrue(laid.Box.Contains(laid.Mark.Center), $"Box {laid.Box}, mark {laid.Mark}");
    }

    private static void AssertOnTheRight((Rect Box, Rect Mark, Rect Caption) laid)
    {
        Assert.AreEqual(Cell.Width, laid.Box.Right, 0.5, $"Box {laid.Box}");
        Assert.AreEqual(0, laid.Caption.Left, 0.5, $"Caption {laid.Caption}");
        Assert.IsTrue(laid.Caption.Right <= laid.Box.Left, $"Box {laid.Box}, caption {laid.Caption}");
        Assert.IsTrue(laid.Box.Contains(laid.Mark.Center), $"Box {laid.Box}, mark {laid.Mark}");
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    public void TheBox_IsOnTheSideCheckAlignNames(string type)
    {
        var (left, right) = UI.Run(() =>
        {
            var first = Instance(type, CheckAlign.Left);
            var second = Instance(type, CheckAlign.Right);
            var one = Make(first);
            var other = Make(second);
            var (window, _) = ControlHost.Show((one, Cell), (other, Cell.Translate(new Vector(120, 0))));
            // One group of option buttons: each is measured while it is the selected one, whose mark is drawn.
            Select(first);
            var selected = Laid(one);
            Select(second);
            var result = (selected, Laid(other));
            window.Close();
            return result;
        });

        AssertOnTheLeft(left);
        AssertOnTheRight(right);
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    public void ChangingCheckAlignOnAShownForm_MovesTheBox_AndBack(string type)
    {
        var (before, moved, back) = UI.Run(() =>
        {
            var instance = Instance(type, CheckAlign.Left);
            var control = Make(instance);
            var (window, _) = ControlHost.Show((control, Cell));
            Select(instance);
            var before = Laid(control);
            instance.Set(P.CheckAlign, CheckAlign.Right);
            var moved = Laid(control);
            instance.Set(P.CheckAlign, CheckAlign.Left);
            var back = Laid(control);
            window.Close();
            return (before, moved, back);
        });

        AssertOnTheRight(moved);
        AssertOnTheLeft(back);
        Assert.AreEqual(before, back);
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox", 20)]
    [DataRow("RDForms.CheckBox", 101)]
    [DataRow("RDForms.OptionButton", 20)]
    [DataRow("RDForms.OptionButton", 101)]
    public void WithTheBoxOnTheRight_AClickOnTheCaptionOrOnTheBox_ChecksIt(string type, int x)
    {
        var selected = UI.Run(() =>
        {
            var instance = Instance(type, CheckAlign.Right);
            var (window, _) = ControlHost.Show((Make(instance), Cell));
            window.MouseDown(new Point(x, 25), MouseButton.Left);
            window.MouseUp(new Point(x, 25), MouseButton.Left);
            var result = IsSelected(instance);
            window.Close();
            return result;
        });

        Assert.IsTrue(selected);
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    public void AGraphicalOne_IgnoresCheckAlign(string type)
    {
        var (left, right) = UI.Run(() =>
        {
            var one = Make(Instance(type, CheckAlign.Left).Set(P.ButtonStyle, ButtonStyle.Graphical));
            var instance = Instance(type, CheckAlign.Left).Set(P.ButtonStyle, ButtonStyle.Graphical);
            var other = Make(instance);
            var (window, _) = ControlHost.Show((one, Cell), (other, Cell.Translate(new Vector(120, 0))));
            instance.Set(P.CheckAlign, CheckAlign.Right);
            Dispatcher.UIThread.RunJobs();
            var result = (Of(one.GetVisualDescendants().OfType<TextBlock>().Single(), one),
                Of(other.GetVisualDescendants().OfType<TextBlock>().Single(), other));
            window.Close();
            return result;
        });

        Assert.AreEqual(left, right);
    }

    [TestMethod]
    public void ACheckAlignThatIsNeitherSide_IsRefused()
    {
        var instance = new ComponentInstance(ComponentClasses.CheckBox, "Check1");

        Assert.IsFalse(instance.TrySet(P.CheckAlign, (CheckAlign)2));
    }
}
