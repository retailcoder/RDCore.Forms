using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Tests.Controls;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The focus and update events of a move made from code, in the order Excel's MSForms raises them (data/vba-probe-msforms-event-order-code.md,
// rows C1 to C9, Excel 16.0 build 20625, 64-bit). The traces are Excel's, through the port map: Enter is GotFocus and Exit is Validate. A
// control's LostFocus has no MSForms event and is left out. [set] marks where the assignment returned.
//
// Where RDForms differs from the rows, as these tests state it:
//  - SetFocus moves the focus after the call returns, as measured with VB6 (see FormMethodTests): Excel's Enter comes before the return.
//    The events of the leaving control, up to its Exit, are raised in the call, so that a Cancel can refuse the move.
[TestClass]
public sealed class FormEventOrderTests
{
    // TextBox1, TextBox2, ComboBox1, CheckBox1, OptionButton1 and Frame1 holding TextBox3, then TextBox4, in that tab order.
    private static ComponentInstance Form()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 400d);
        var top = 8d;
        ComponentInstance Add(ComponentClass type, string name, ComponentInstance container, double height = 21)
        {
            var control = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 120d).Set(P.Height, height);
            control.SetContainer(container);
            top += height + 12;
            return control;
        }
        Add(ComponentClasses.TextBox, "TextBox1", root);
        Add(ComponentClasses.TextBox, "TextBox2", root);
        Add(ComponentClasses.ComboBox, "ComboBox1", root);
        Add(ComponentClasses.CheckBox, "CheckBox1", root);
        Add(ComponentClasses.OptionButton, "OptionButton1", root);
        var frame = Add(ComponentClasses.Frame, "Frame1", root, 60);
        var inner = new ComponentInstance(ComponentClasses.TextBox, "TextBox3").Set(P.Left, 8d).Set(P.Top, 16d).Set(P.Width, 80d).Set(P.Height, 21d);
        inner.SetContainer(frame);
        Add(ComponentClasses.TextBox, "TextBox4", root);
        return root;
    }

    private static ComponentInstance Named(ComponentInstance root, string name) =>
        root.Contents.Concat(root.Contents.SelectMany(c => c.Contents)).Single(c => c.Name == name);

    private static RDFormsFormWindow Open(ComponentInstance root, RecordingSink sink)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root));
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        return window;
    }

    // SetFocus, and the jobs the focus move posts.
    private static void SetFocus(RDFormsFormWindow window, string name)
    {
        window.Invoke(Named(window.Root, name), M.SetFocus, []);
        Dispatcher.UIThread.RunJobs();
    }

    // The trace as Excel names the events: the sink's, without painting, mouse moves and LostFocus, Validate as Exit and GotFocus as Enter.
    private static List<string> Trace(RecordingSink sink) =>
    [
        .. sink.Raised
            .Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal) && !e.Contains(".MouseMove") && !e.EndsWith(".LostFocus", StringComparison.Ordinal))
            .Select(e => e.StartsWith('[') ? e : e.Replace(".Validate(Boolean False)", ".Exit").Replace(".GotFocus", ".Enter")
                .Replace("(Boolean False)", "")),
    ];

    // A form with the focus on the named control, and the sink cleared.
    private static (RDFormsFormWindow Window, RecordingSink Sink) FocusedOn(string name)
    {
        var sink = new RecordingSink();
        var window = Open(Form(), sink);
        if (name != "TextBox1")
            SetFocus(window, name);
        sink.Raised.Clear();
        return (window, sink);
    }

    private static void Mark(RecordingSink sink) => sink.Raised.Add("[set]");

    private static void Cancel(RecordingSink sink, string eventName) =>
        sink.Handler = (_, definition, arguments) =>
        {
            if (definition.Name == eventName)
                arguments[0] = FormValue.FromBoolean(true);
        };

    // C1.
    [TestMethod]
    public void C1_ATextBoxTextSetFromCode_RaisesChangeAtOnce_ThenBeforeUpdateAfterUpdateExitAndEnterAtTheNextMove()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            Named(window.Root, "TextBox1").Set(P.Text, "x");
            Mark(sink);
            SetFocus(window, "TextBox2");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Change", "[set]", "TextBox1.BeforeUpdate", "TextBox1.AfterUpdate", "TextBox1.Exit", "TextBox2.Enter"], trace);
    }

    // C2: Value is the Text.
    [TestMethod]
    public void C2_ATextBoxValueSetFromCode_RaisesWhatItsTextDoes()
    {
        // A ported form's Value is the Text, and its Enter and Exit are GotFocus and Validate: the rows' traces are RDForms' by that map.
        Assert.AreEqual("Text", FormsPortMap.MSForms.MemberOf("TextBox", "Value")?.RDFormsName);
        Assert.AreEqual("GotFocus", FormsPortMap.MSForms.EventOf("TextBox", "Enter")?.RDFormsName);
        Assert.AreEqual("Validate", FormsPortMap.MSForms.EventOf("TextBox", "Exit")?.RDFormsName);
    }

    // C3.
    [TestMethod]
    public void C3_SetFocusWithNoChange_RaisesExit_ThenEnter()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            SetFocus(window, "TextBox2");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Exit", "TextBox2.Enter"], trace);
    }

    // C4.
    [TestMethod]
    public void C4_AComboBoxTextSetFromCode_RaisesChangeAtOnce_ThenBeforeUpdateAfterUpdateExitAndEnterAtTheNextMove()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("ComboBox1");
            Named(window.Root, "ComboBox1").Set(P.Text, "x");
            Mark(sink);
            SetFocus(window, "CheckBox1");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["ComboBox1.Change", "[set]", "ComboBox1.BeforeUpdate", "ComboBox1.AfterUpdate", "ComboBox1.Exit", "CheckBox1.Enter"], trace);
    }

    [TestMethod]
    public void C5_ACheckBoxValueSetFromCode_RaisesChangeClickBeforeUpdateAndAfterUpdateAtOnce_ThenExitAndEnter()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("CheckBox1");
            Named(window.Root, "CheckBox1").Set(P.CheckBoxValue, CheckBoxValue.Checked);
            Mark(sink);
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["CheckBox1.Change", "CheckBox1.Click", "CheckBox1.BeforeUpdate", "CheckBox1.AfterUpdate", "[set]", "CheckBox1.Exit",
            "TextBox4.Enter"], trace);
    }

    [TestMethod]
    public void C6_AnOptionButtonValueSetFromCode_RaisesChangeClickBeforeUpdateAndAfterUpdateAtOnce_ThenExitAndEnter()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("OptionButton1");
            // The focus selected it: the probe's button starts unselected.
            Named(window.Root, "OptionButton1").Set(P.OptionButtonValue, false);
            sink.Raised.Clear();
            Named(window.Root, "OptionButton1").Set(P.OptionButtonValue, true);
            Mark(sink);
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["OptionButton1.Change", "OptionButton1.Click", "OptionButton1.BeforeUpdate", "OptionButton1.AfterUpdate", "[set]",
            "OptionButton1.Exit", "TextBox4.Enter"], trace);
    }

    // C7.
    [TestMethod]
    public void C7_IntoAFrame_RaisesTheFramesEnterThenTheInnerControls_OutOfIt_TheFramesExitOnly_AndTheFrameIsTheActiveControl()
    {
        var (into, activeInside, outOf, activeOutside) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox2");
            SetFocus(window, "TextBox3");
            var first = Trace(sink);
            var inside = window.ActiveControl?.Name;
            sink.Raised.Clear();
            SetFocus(window, "TextBox4");
            var second = Trace(sink);
            var outside = window.ActiveControl?.Name;
            window.Close();
            return (first, inside, second, outside);
        });

        Expect.Lines(["TextBox2.Exit", "Frame1.Enter", "TextBox3.Enter"], into);
        Assert.AreEqual("Frame1", activeInside);
        Expect.Lines(["Frame1.Exit", "TextBox4.Enter"], outOf);
        Assert.AreEqual("TextBox4", activeOutside);
    }

    // C8.
    [TestMethod]
    public void C8_ABeforeUpdateThatCancels_RefusesSetFocusWithUnspecifiedError_TheFocusStays_AndTheChangeStaysPending()
    {
        var (refused, number, active, then) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            Named(window.Root, "TextBox1").Set(P.Text, "x");
            Mark(sink);
            Cancel(sink, "BeforeUpdate");
            var error = Assert.ThrowsExactly<FormErrorException>(() => SetFocus(window, "TextBox2"));
            var first = Trace(sink);
            var stays = window.ActiveControl?.Name;
            sink.Raised.Clear();
            sink.Handler = null;
            SetFocus(window, "TextBox2");
            var second = Trace(sink);
            window.Close();
            return (first, error.Error.Number, stays, second);
        });

        Expect.Lines(["TextBox1.Change", "[set]", "TextBox1.BeforeUpdate"], refused);
        Assert.AreEqual(-2147467259, number);
        Assert.AreEqual("TextBox1", active);
        Expect.Lines(["TextBox1.BeforeUpdate", "TextBox1.AfterUpdate", "TextBox1.Exit", "TextBox2.Enter"], then);
    }

    // C9.
    [TestMethod]
    public void C9_AnExitThatCancels_RefusesSetFocusWithUnspecifiedError_TheFocusStays_AndTheNextMoveRaisesExitOnly()
    {
        var (refused, number, active, then) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            Named(window.Root, "TextBox1").Set(P.Text, "x");
            Mark(sink);
            Cancel(sink, "Validate");
            var error = Assert.ThrowsExactly<FormErrorException>(() => SetFocus(window, "TextBox2"));
            var first = Trace(sink);
            var stays = window.ActiveControl?.Name;
            sink.Raised.Clear();
            sink.Handler = null;
            SetFocus(window, "TextBox2");
            var second = Trace(sink);
            window.Close();
            return (first, error.Error.Number, stays, second);
        });

        Expect.Lines(["TextBox1.Change", "[set]", "TextBox1.BeforeUpdate", "TextBox1.AfterUpdate", "TextBox1.Exit"], refused);
        Assert.AreEqual(-2147467259, number);
        Assert.AreEqual("TextBox1", active);
        Expect.Lines(["TextBox1.Exit", "TextBox2.Enter"], then);
    }

    // The events of a click on a control, from its press to its release.
    private static List<string> ClickOn(string name)
    {
        var (window, sink) = FocusedOn("TextBox1");
        var control = window.View.ControlOf(Named(window.Root, name))!;
        var at = control.TranslatePoint(new global::Avalonia.Point(10, 10), window)!.Value;
        sink.Raised.Clear();
        window.MouseDown(at, global::Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        window.MouseUp(at, global::Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        var result = Trace(sink).Where(e => e.Contains($"{name}.") && !e.Contains(".Mouse")).ToList();
        window.Close();
        return result;
    }

    // Not measured: the author's Keys probe (check-space) raises the user's toggles. The order expected is the one measured for code.
    [TestMethod]
    [Ignore("not measured: author's Keys probe, check-space/option-space")]
    public void CheckBoxClick_RaisesClick_ThenBeforeUpdateAndAfterUpdate_ExpectedNotMeasured() =>
        Expect.Lines(["CheckBox1.Enter", "CheckBox1.Click", "CheckBox1.BeforeUpdate", "CheckBox1.AfterUpdate"], UI.Run(() => ClickOn("CheckBox1")));

    [TestMethod]
    [Ignore("not measured: author's Keys probe, check-space/option-space")]
    public void CheckBoxClick_RaisesChange_BeforeItsClick_ExpectedNotMeasured() =>
        Expect.Lines(["CheckBox1.Enter", "CheckBox1.Change", "CheckBox1.Click"], UI.Run(() => ClickOn("CheckBox1")));

    [TestMethod]
    [Ignore("not measured: author's Keys probe, check-space/option-space")]
    public void OptionButtonClick_RaisesClick_ThenBeforeUpdateAndAfterUpdate_ExpectedNotMeasured() =>
        Expect.Lines(["OptionButton1.Enter", "OptionButton1.Click", "OptionButton1.BeforeUpdate", "OptionButton1.AfterUpdate"],
            UI.Run(() => ClickOn("OptionButton1")));
}
