using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// The box of a CheckBox and the circle of an OptionButton are whole in a control lower or narrower than the theme's box, such as one of
// VB6's 17 pixels high or 13 wide, and are the theme's in a larger one.
[TestClass]
public sealed class CheckBoxSizeTests
{
    private const double Width = 100;

    private static ComponentInstance Instance(string type, CheckAlign side = CheckAlign.Left) =>
        new ComponentInstance(ComponentClasses.All.Single(c => c.TypeName == type), "Check1").Set(P.Caption, "Go").Set(P.CheckAlign, side);

    private static Control Make(ComponentInstance instance) =>
        ReferenceEquals(instance.Class, ComponentClasses.CheckBox) ? new RDFormsCheckBox(instance) : new RDFormsOptionButton(instance);

    private static void SetState(ComponentInstance instance, bool? state)
    {
        if (ReferenceEquals(instance.Class, ComponentClasses.CheckBox))
            instance.Set(P.TriStateValue, state);
        else
            instance.Set(P.OptionButtonValue, state == true);
    }

    // The states of each: an OptionButton has no third one.
    private static bool?[] States(string type) => type == "RDForms.CheckBox" ? [false, true, null] : [false, true];

    // Where a part of the control is drawn, from the control's top left corner.
    private static Rect Of(Visual part, Control control) => new(part.TranslatePoint(default, control)!.Value, part.Bounds.Size);

    // The box, and the mark that the control's state shows, if any.
    private static (Rect Box, Rect? Mark) Laid(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        var parts = control.GetVisualDescendants().OfType<Control>().Where(part => ReferenceEquals(part.TemplatedParent, control)).ToList();
        var mark = parts.SingleOrDefault(part => part.Name is "checkMark" or "indeterminateMark" && part.IsVisible);
        return (Of(parts.Single(part => part.Name == "border"), control), mark is null ? null : Of(mark, control));
    }

    // What the theme itself lays out, in a control with all the room it asks for.
    private static (Rect Box, Rect? Mark) Theme(string type, bool? state)
    {
        ToggleButton plain = type == "RDForms.CheckBox" ? new CheckBox() : new RadioButton();
        plain.IsThreeState = true;
        plain.IsChecked = state;
        plain.Width = Width;
        plain.Height = 30;
        var window = new Window { Content = plain };
        window.Show();
        var laid = Laid(plain);
        window.Close();
        return laid;
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox", 100, 13)]
    [DataRow("RDForms.CheckBox", 100, 17)]
    [DataRow("RDForms.CheckBox", 100, 20)]
    [DataRow("RDForms.CheckBox", 100, 30)]
    [DataRow("RDForms.CheckBox", 13, 13)]
    [DataRow("RDForms.CheckBox", 13, 17)]
    [DataRow("RDForms.CheckBox", 200, 17)]
    [DataRow("RDForms.OptionButton", 100, 13)]
    [DataRow("RDForms.OptionButton", 100, 17)]
    [DataRow("RDForms.OptionButton", 100, 20)]
    [DataRow("RDForms.OptionButton", 100, 30)]
    [DataRow("RDForms.OptionButton", 13, 13)]
    [DataRow("RDForms.OptionButton", 13, 17)]
    [DataRow("RDForms.OptionButton", 200, 17)]
    public void TheBoxAndItsMark_AreInsideTheControl_AndNoLargerThanTheThemes(string type, int width, int height)
    {
        var cases = UI.Run(() =>
        {
            var measured = new List<(string Name, CheckAlign Side, (Rect Box, Rect? Mark) Theme, (Rect Box, Rect? Mark) Laid)>();
            foreach (var side in new[] { CheckAlign.Left, CheckAlign.Right })
            {
                foreach (var state in States(type))
                {
                    var instance = Instance(type, side);
                    var control = Make(instance);
                    var (window, _) = ControlHost.Show((control, new Rect(10, 10, width, height)));
                    SetState(instance, state);
                    measured.Add(($"{side}, {state?.ToString() ?? "Null"}", side, Theme(type, state), Laid(control)));
                    window.Close();
                }
            }
            return measured;
        });

        foreach (var (name, side, theme, laid) in cases)
        {
            var inside = new Rect(0, 0, width, height);
            var box = Math.Min(theme.Box.Height, Math.Min(height, width));
            var message = $"{name}: box {laid.Box}, mark {laid.Mark}";
            Assert.AreEqual(box, laid.Box.Width, 0.01, message);
            Assert.AreEqual(box, laid.Box.Height, 0.01, message);
            Assert.IsTrue(inside.Contains(laid.Box), message);
            Assert.AreEqual(height / 2d, laid.Box.Center.Y, 0.5, message);
            Assert.AreEqual(side == CheckAlign.Left ? 0 : width - box, laid.Box.Left, 0.5, message);
            Assert.AreEqual(theme.Mark is null, laid.Mark is null, message);
            if (laid.Mark is not { } mark)
                continue;
            // A shrunk mark's size is rounded to whole pixels where the theme rounds it.
            var delta = box < theme.Box.Height ? 1 : 0.01;
            var scale = box / theme.Box.Height;
            Assert.IsTrue(laid.Box.Contains(mark), message);
            Assert.AreEqual(theme.Mark!.Value.Width * scale, mark.Width, delta, message);
            Assert.AreEqual(theme.Mark!.Value.Height * scale, mark.Height, delta, message);
        }
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    public void ChangingTheSizeOfAShownControl_ShrinksTheBox_AndGivesItBack(string type)
    {
        var (before, lower, back, narrower, widened) = UI.Run(() =>
        {
            var instance = Instance(type);
            var control = Make(instance);
            var (window, _) = ControlHost.Show((control, new Rect(10, 10, Width, 30)));
            SetState(instance, true);
            var before = Laid(control);
            instance.Set(P.Height, 13d);
            var lower = Laid(control);
            instance.Set(P.Height, 30d);
            var back = Laid(control);
            instance.Set(P.Width, 13d);
            var narrower = Laid(control);
            instance.Set(P.Width, Width);
            var widened = Laid(control);
            window.Close();
            return (before, lower, back, narrower, widened);
        });

        Assert.AreEqual(13, lower.Box.Height, 0.01);
        Assert.IsTrue(lower.Box.Contains(lower.Mark!.Value), $"box {lower.Box}, mark {lower.Mark}");
        Assert.AreEqual(before, back);
        Assert.AreEqual(13, narrower.Box.Width, 0.01);
        Assert.AreEqual(13, narrower.Box.Height, 0.01);
        Assert.IsTrue(narrower.Box.Contains(narrower.Mark!.Value), $"box {narrower.Box}, mark {narrower.Mark}");
        Assert.AreEqual(before, widened);
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    public void AtVb6sHeight_TheBoxsTopAndBottomEdgesAreDrawn(string type)
    {
        const int height = 17;
        // The middle column of a box as high as the control, at the control's left edge.
        const int middle = height / 2;
        var (top, bottom) = UI.Run(() =>
        {
            var white = FormColor.FromRgb(255, 255, 255);
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, Width).Set(P.Height, 50d).Set(P.BackColor, white);
            var control = Instance(type).Set(P.Left, 10d).Set(P.Top, 10d).Set(P.Width, 60d).Set(P.Height, (double)height).Set(P.BackColor, white);
            control.SetContainer(root);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("no frame was rendered");
            bool Drawn(int y)
            {
                using var buffer = frame.Lock();
                var value = Marshal.ReadInt32(buffer.Address, (10 + y) * buffer.RowBytes + (10 + middle) * 4);
                return (byte)value + (byte)(value >> 8) + (byte)(value >> 16) < 700;
            }
            var edges = (Drawn(0), Drawn(height - 1));
            window.Close();
            return edges;
        });

        Assert.IsTrue(top, "the box's top edge is drawn");
        Assert.IsTrue(bottom, "the box's bottom edge is drawn");
    }
}
