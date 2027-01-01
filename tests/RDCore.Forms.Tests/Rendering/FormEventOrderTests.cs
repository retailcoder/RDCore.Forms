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

// The focus and validation events of a move, as RDForms raises them: the control the focus leaves is asked Validate, then each Frame it
// leaves, the innermost first, and a value that changed since the control took the focus is then accepted, with Validated, before
// LostFocus and the next control's GotFocus. A control's LostFocus is left out of the traces, and so is the Click that a control with a
// value raises for a Visual Basic 6.0 form that is not ported. [set] marks where the assignment returned.
//
// SetFocus moves the focus after the call returns, as measured with VB6 (see FormMethodTests). The events of the leaving control, up to its
// Validated, are raised in the call, so that a Cancel can refuse the move.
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
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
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

    // The trace: the sink's, without painting, mouse moves, LostFocus, and the Click of a control with a value.
    private static List<string> Trace(RecordingSink sink) =>
    [
        .. sink.Raised
            .Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal) && !e.Contains(".MouseMove") && !e.EndsWith(".LostFocus", StringComparison.Ordinal)
                && !(e.EndsWith(".Click", StringComparison.Ordinal) && (e.StartsWith("CheckBox", StringComparison.Ordinal) || e.StartsWith("OptionButton", StringComparison.Ordinal)
                    || e.StartsWith("ComboBox", StringComparison.Ordinal) || e.StartsWith("Value.", StringComparison.Ordinal))))
            .Select(e => e.Replace("(Boolean False)", "")),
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

    [TestMethod]
    public void ATextBoxTextSetFromCode_RaisesChangedAtOnce_ThenValidateAndValidatedAtTheNextMove()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            Named(window.Root, "TextBox1").Set(P.TextValue, "x");
            Mark(sink);
            SetFocus(window, "TextBox2");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Changed", "[set]", "TextBox1.Validate", "TextBox1.Validated", "TextBox2.GotFocus"], trace);
    }

    [TestMethod]
    public void AnMSFormsTextBoxsValue_AndItsEnterAndExit_PortToTheTracedMembers()
    {
        // A ported form's Value keeps its name, and its Enter and Exit are GotFocus and Validate: Excel's traces are RDForms' by that map.
        Assert.IsNull(FormsPortMap.MSForms.MemberOf("TextBox", "Value"));
        Assert.AreEqual("GotFocus", FormsPortMap.MSForms.EventOf("TextBox", "Enter")?.RDFormsName);
        Assert.AreEqual("Validate", FormsPortMap.MSForms.EventOf("TextBox", "Exit")?.RDFormsName);
    }

    [TestMethod]
    public void SetFocusWithNoChange_RaisesExit_ThenEnter()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            SetFocus(window, "TextBox2");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate", "TextBox2.GotFocus"], trace);
    }

    [TestMethod]
    public void AComboBoxTextSetFromCode_RaisesChangedAtOnce_ThenValidateAndValidatedAtTheNextMove()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("ComboBox1");
            Named(window.Root, "ComboBox1").Set(P.TextValue, "x");
            Mark(sink);
            SetFocus(window, "CheckBox1");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["ComboBox1.Changed", "[set]", "ComboBox1.Validate", "ComboBox1.Validated", "CheckBox1.GotFocus"], trace);
    }

    [TestMethod]
    public void ACheckBoxValueSetFromCode_RaisesChangedAtOnce_ThenValidateAndValidatedAtTheNextMove()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("CheckBox1");
            Named(window.Root, "CheckBox1").Set(P.TriStateValue, true);
            Mark(sink);
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["CheckBox1.Changed", "[set]", "CheckBox1.Validate", "CheckBox1.Validated", "TextBox4.GotFocus"], trace);
    }

    [TestMethod]
    public void AnOptionButtonValueSetFromCode_RaisesChangedAtOnce_ThenValidateAndValidatedAtTheNextMove()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("OptionButton1");
            // The focus selected it: the button Excel was measured with starts unselected.
            Named(window.Root, "OptionButton1").Set(P.OptionButtonValue, false);
            sink.Raised.Clear();
            Named(window.Root, "OptionButton1").Set(P.OptionButtonValue, true);
            Mark(sink);
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["OptionButton1.Changed", "[set]", "OptionButton1.Validate", "OptionButton1.Validated", "TextBox4.GotFocus"], trace);
    }

    [TestMethod]
    public void IntoAFrame_RaisesTheFramesGotFocusThenTheInnerControls_OutOfIt_TheFieldIsAskedThenTheFrame_AndTheFieldIsTheActiveControl()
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

        Expect.Lines(["TextBox2.Validate", "Frame1.GotFocus", "TextBox3.GotFocus"], into);
        Assert.AreEqual("TextBox3", activeInside);
        Expect.Lines(["TextBox3.Validate", "Frame1.Validate", "TextBox4.GotFocus"], outOf);
        Assert.AreEqual("TextBox4", activeOutside);
    }

    [TestMethod]
    public void AValidateThatCancels_RefusesSetFocusWithUnspecifiedError_TheFocusStays_TheValueStaysModified_AndTheNextMoveAsksAgain()
    {
        var (refused, number, active, modified, then) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            Named(window.Root, "TextBox1").Set(P.TextValue, "x");
            Mark(sink);
            Cancel(sink, "Validate");
            var error = Assert.ThrowsExactly<FormErrorException>(() => SetFocus(window, "TextBox2"));
            var first = Trace(sink);
            var stays = window.ActiveControl?.Name;
            var stillModified = window.Invoke(Named(window.Root, "TextBox1"), M.Modified, []).AsBoolean();
            sink.Raised.Clear();
            sink.Handler = null;
            SetFocus(window, "TextBox2");
            var second = Trace(sink);
            window.Close();
            return (first, error.Error.Number, stays, stillModified, second);
        });

        Expect.Lines(["TextBox1.Changed", "[set]", "TextBox1.Validate"], refused);
        Assert.AreEqual(-2147467259, number);
        Assert.AreEqual("TextBox1", active);
        Assert.IsTrue(modified);
        Expect.Lines(["TextBox1.Validate", "TextBox1.Validated", "TextBox2.GotFocus"], then);
    }

    // Excel's row E14 (oracle/s41/grid-extender3.txt): a text set from code on a control without the focus is no update, once messages are pumped.
    [TestMethod]
    public void E14_ATextSetFromCode_OnAControlWithoutTheFocus_RaisesNoUpdateEvents_AsTheFocusComesAndGoes()
    {
        var trace = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("ComboBox1");
            Named(window.Root, "TextBox1").Set(P.TextValue, "7");
            Dispatcher.UIThread.RunJobs();
            SetFocus(window, "TextBox1");
            SetFocus(window, "ComboBox1");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Changed", "ComboBox1.Validate", "TextBox1.GotFocus", "TextBox1.Validate", "ComboBox1.GotFocus"], trace);
    }

    // Excel's row E15: the same for a text set before the form is shown.
    [TestMethod]
    public void E15_ATextSetFromCode_BeforeTheFormIsShown_RaisesNoUpdateEvents_AsTheFocusLeavesTheControl()
    {
        var trace = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var root = Form();
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(window, sink);
            Named(root, "TextBox1").Set(P.TextValue, "1");
            Dispatcher.UIThread.RunJobs();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            SetFocus(window, "TextBox2");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate", "TextBox2.GotFocus"], trace);
    }

    // What a SetFocus, or the user's move, from an edited TextBox1 to TextBox2 raises, with a handler, and where the focus ends.
    private static (string Raised, string Focused) Leaving(bool byUser, Action<RDFormsFormWindow, RecordingSink> arrange, Action<RDFormsFormWindow>? before = null)
    {
        var (window, sink) = FocusedOn("TextBox1");
        before?.Invoke(window);
        Named(window.Root, "TextBox1").Set(P.TextValue, "x");
        sink.Raised.Clear();
        arrange(window, sink);
        if (byUser)
            window.View.ControlOf(Named(window.Root, "TextBox2"))!.Focus();
        else
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
        Dispatcher.UIThread.RunJobs();
        var result = (string.Join(" ", Trace(sink)), window.ActiveControl?.Name ?? "");
        window.Close();
        return result;
    }

    [TestMethod]
    [DataRow("Validated", true)]
    [DataRow("Validated", false)]
    [DataRow("Validate", true)]
    [DataRow("Validate", false)]
    public void AHandlerOfTheMoveThatCallsSetFocus_SendsTheMoveThere_AndEachEventIsRaisedOnce(string handler, bool byUser)
    {
        var (raised, focused) = UI.Run(() => Leaving(byUser, (window, sink) => sink.Handler = (source, definition, _) =>
        {
            // A handler raised again and again would end the test host: 3 times shows it.
            if (source.Name == "TextBox1" && definition.Name == handler && sink.Raised.Count < 10)
                window.Invoke(Named(window.Root, "TextBox4"), M.SetFocus, []);
        }));

        Assert.AreEqual("TextBox1.Validate TextBox1.Validated TextBox4.GotFocus", raised);
        Assert.AreEqual("TextBox4", focused);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AValidateHandlerThatCallsSetFocusOnItsOwnControl_ChangesNothing(bool byUser)
    {
        var (raised, focused) = UI.Run(() => Leaving(byUser, (window, sink) => sink.Handler = (source, definition, _) =>
        {
            if (definition.Name == "Validate" && sink.Raised.Count < 10)
                window.Invoke(source, M.SetFocus, []);
        }));

        Assert.AreEqual("TextBox1.Validate TextBox1.Validated TextBox2.GotFocus", raised);
        Assert.AreEqual("TextBox2", focused);
    }

    // Excel's row exit-setfocus-cancel, without the error it gives the first SetFocus.
    [TestMethod]
    [DataRow("Validate", true, "TextBox1.Validate")]
    [DataRow("Validate", false, "TextBox1.Validate")]
    public void AHandlerThatCancelsAndCallsSetFocus_KeepsTheFocus_WithNoError(string handler, bool byUser, string expected)
    {
        var (raised, focused) = UI.Run(() => Leaving(byUser, (window, sink) => sink.Handler = (_, definition, arguments) =>
        {
            if (definition.Name != handler)
                return;
            window.Invoke(Named(window.Root, "TextBox4"), M.SetFocus, []);
            arguments[0] = FormValue.FromBoolean(true);
        }));

        Assert.AreEqual(expected, raised);
        Assert.AreEqual("TextBox1", focused);
    }

    [TestMethod]
    [DataRow("Validate", true, "TextBox1.Validate")]
    [DataRow("Validate", false, "TextBox1.Validate")]
    [DataRow("Validated", false, "TextBox1.Validate TextBox1.Validated")]
    public void AHandlerOfTheMoveThatClosesTheForm_IsTheLastEventRaised(string handler, bool byUser, string expected)
    {
        var (raised, _) = UI.Run(() => Leaving(byUser, (window, sink) => sink.Handler = (_, definition, _) =>
        {
            if (definition.Name == handler)
                window.Close();
        }));

        Assert.AreEqual(expected, raised);
    }

    [TestMethod]
    public void AHandlerOfTheMoveThatHidesItsTarget_MakesSetFocusError5_AndTheFocusStays()
    {
        var (number, focused) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name == "Validate")
                    Named(window.Root, "TextBox2").Set(P.Visible, false);
            };
            var error = Assert.ThrowsExactly<FormErrorException>(() => SetFocus(window, "TextBox2"));
            var result = (error.Error.Number, window.ActiveControl?.Name);
            window.Close();
            return result;
        });

        Assert.AreEqual(5, number);
        Assert.AreEqual("TextBox1", focused);
    }

    [TestMethod]
    [DataRow("TextBox4", "TextBox1.Validate TextBox2.GotFocus TextBox2.Validate TextBox4.GotFocus")]
    [DataRow("TextBox1", "TextBox1.Validate TextBox2.GotFocus TextBox2.Validate TextBox1.GotFocus")]
    [DataRow("TextBox2", "TextBox1.Validate TextBox2.GotFocus")]
    public void ASecondSetFocusInOneProcedure_FinishesTheFirstMove_ThenStartsItsOwn(string last, string expected)
    {
        var (raised, focused) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
            window.Invoke(Named(window.Root, last), M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var result = (string.Join(" ", Trace(sink)), window.ActiveControl?.Name);
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, raised);
        Assert.AreEqual(last, focused);
    }

    [TestMethod]
    public void AUsersMoveBeforeASetFocusArrives_TakesItsPlace_AndAsksTheControlOnce()
    {
        var (raised, focused) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
            window.View.ControlOf(Named(window.Root, "TextBox4"))!.Focus();
            Dispatcher.UIThread.RunJobs();
            var result = (string.Join(" ", Trace(sink)), window.ActiveControl?.Name);
            window.Close();
            return result;
        });

        Assert.AreEqual("TextBox1.Validate TextBox4.GotFocus", raised);
        Assert.AreEqual("TextBox4", focused);
    }

    [TestMethod]
    public void ASecondSetFocus_AsksTheControlInBetween_WhoseCancelRefusesTheSecondOnly()
    {
        var (number, raised, focused) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            Named(window.Root, "TextBox2").Set(P.CausesValidation, false);
            Cancel(sink, "Validate");
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
            var error = Assert.ThrowsExactly<FormErrorException>(() => window.Invoke(Named(window.Root, "TextBox4"), M.SetFocus, []));
            Dispatcher.UIThread.RunJobs();
            var result = (error.Error.Number, string.Join(" ", Trace(sink)), window.ActiveControl?.Name);
            window.Close();
            return result;
        });

        Assert.AreEqual(-2147467259, number);
        Assert.AreEqual("TextBox2.GotFocus TextBox2.Validate", raised);
        Assert.AreEqual("TextBox2", focused);
    }

    [TestMethod]
    public void ALostFocusHandlersSetFocus_LeavesTheControlThatTookTheFocus_WithItsValidate()
    {
        var (raised, focused) = UI.Run(() => Leaving(byUser: true, (window, sink) => sink.Handler = (source, definition, _) =>
        {
            if (source.Name == "TextBox1" && definition.Name == "LostFocus")
                window.Invoke(Named(window.Root, "TextBox4"), M.SetFocus, []);
        }));

        Assert.AreEqual("TextBox1.Validate TextBox1.Validated TextBox2.GotFocus TextBox2.Validate TextBox4.GotFocus", raised);
        Assert.AreEqual("TextBox4", focused);
    }

    // In between two SetFocus calls, the first one's control is entered: its handlers run inside the second call.
    [TestMethod]
    public void AGotFocusHandlerThatClosesTheForm_InASecondSetFocus_EndsIt_WithNoError()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            sink.Handler = (source, definition, _) =>
            {
                if (source.Name == "TextBox2" && definition.Name == "GotFocus")
                    window.Close();
            };
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
            window.Invoke(Named(window.Root, "TextBox4"), M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            return Trace(sink);
        });

        Expect.Lines(["TextBox1.Validate", "TextBox2.GotFocus"], raised);
    }

    // A handler that pumps messages, as DoEvents does, lets the user move the focus while the move is asked.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AUsersMoveWhileAHandlerPumpsMessages_IsWhereTheFocusGoes(bool byUser)
    {
        var (raised, focused) = UI.Run(() => Leaving(byUser, (window, sink) => sink.Handler = (source, definition, _) =>
        {
            if (source.Name == "TextBox1" && definition.Name == "Validate")
                window.View.ControlOf(Named(window.Root, "TextBox4"))!.Focus();
        }));

        Assert.AreEqual("TextBox1.Validate TextBox1.Validated TextBox4.GotFocus", raised);
        Assert.AreEqual("TextBox4", focused);
    }

    [TestMethod]
    public void AControlHiddenBeforeItsSetFocusArrives_TakesNoFocus_AndTheOtherKeepsIt()
    {
        var (raised, focused) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
            Named(window.Root, "TextBox2").Set(P.Visible, false);
            Dispatcher.UIThread.RunJobs();
            SetFocus(window, "TextBox4");
            var result = (string.Join(" ", Trace(sink)), window.ActiveControl?.Name);
            window.Close();
            return result;
        });

        Assert.AreEqual("TextBox1.Validate TextBox1.Validate TextBox4.GotFocus", raised);
        Assert.AreEqual("TextBox4", focused);
    }

    // The window system's focus is on TextBox2 already, which the form never entered: it comes back to TextBox1.
    [TestMethod]
    public void AUsersMoveSentToAControlHiddenSince_PutsTheFocusBack()
    {
        var (raised, focused, shown) = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name != "Validate")
                    return;
                window.Invoke(Named(window.Root, "TextBox4"), M.SetFocus, []);
                Named(window.Root, "TextBox4").Set(P.Visible, false);
            };
            window.View.ControlOf(Named(window.Root, "TextBox2"))!.Focus();
            Dispatcher.UIThread.RunJobs();
            var result = (string.Join(" ", Trace(sink)), window.ActiveControl?.Name, window.View.ControlOf(Named(window.Root, "TextBox1"))!.IsKeyboardFocusWithin);
            window.Close();
            return result;
        });

        Assert.AreEqual("TextBox1.Validate", raised);
        Assert.AreEqual("TextBox1", focused);
        Assert.IsTrue(shown);
    }

    [TestMethod]
    public void AFormClosedRightAfterAChange_RaisesNoValidated()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink, value, _) = WithValue("RDForms.CheckBox");
            Changed(window, value, 1);
            window.Close();
            Dispatcher.UIThread.RunJobs();
            return Trace(sink);
        });

        Expect.Lines(["Value.Changed"], raised);
    }

    // A handler that raises an error ends the move, and the next one asks again.
    [TestMethod]
    public void AnErrorInAHandlerOfTheMove_LeavesTheFocus_AndTheNextMoveWorks()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name == "Validate")
                    throw new InvalidOperationException("raised by the handler");
            };
            Assert.ThrowsExactly<InvalidOperationException>(() => SetFocus(window, "TextBox2"));
            sink.Handler = null;
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate", "TextBox1.Validate", "TextBox4.GotFocus"], raised);
    }

    // Right after the SetFocus that gives it the focus: the value changed before the control took the focus, so it is not modified since.
    [TestMethod]
    public void ATextSetAfterASetFocus_IsNotModified_ForTheControlTookTheFocusAfterTheChange()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            window.Invoke(Named(window.Root, "TextBox2"), M.SetFocus, []);
            Named(window.Root, "TextBox2").Set(P.TextValue, "x");
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox2.Validate", "TextBox4.GotFocus"], raised);
    }

    [TestMethod]
    public void AComboBoxsPickedItem_IsAnEdit_AsItsTypedTextIs()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("ComboBox1");
            var combo = Named(window.Root, "ComboBox1");
            combo.SetItems(["one", "two"]);
            ((RDFormsComboBox)window.View.ControlOf(combo)!).ListIndex = 1;
            SetFocus(window, "TextBox4");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["ComboBox1.Changed", "ComboBox1.SelectionChanged", "ComboBox1.Validate", "ComboBox1.Validated", "TextBox4.GotFocus"], raised);
    }

    // A Frame that holds a Frame with two TextBoxes, and a TextBox beside them, with the focus on the first inner one.
    private static (RDFormsFormWindow Window, RecordingSink Sink, ComponentInstance[] Boxes) Nested()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 400d);
        ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double top, double height)
        {
            var control = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 150d).Set(P.Height, height);
            control.SetContainer(container);
            return control;
        }
        var inner = Add(Add(root, ComponentClasses.Frame, "Outer", 8, 200), ComponentClasses.Frame, "Inner", 16, 120);
        ComponentInstance[] boxes =
        [
            Add(inner, ComponentClasses.TextBox, "One", 16, 21), Add(inner, ComponentClasses.TextBox, "Two", 48, 21),
            Add(root, ComponentClasses.TextBox, "Outside", 250, 21),
        ];
        var sink = new RecordingSink();
        var window = Open(root, sink);
        sink.Raised.Clear();
        return (window, sink, boxes);
    }

    [TestMethod]
    [DataRow(true, "One.Validate Inner.Validate Outer.Validate Outside.GotFocus Outside.Validate Outer.GotFocus Inner.GotFocus One.GotFocus")]
    [DataRow(false, "Outside.GotFocus Outside.Validate Outer.GotFocus Inner.GotFocus One.GotFocus")]
    public void NestedFrames_AreAskedAfterTheField_InnermostFirst_WhereTheOtherControlCausesValidation_AndRaiseGotFocusOutermostFirst(bool causes, string expected)
    {
        var raised = UI.Run(() =>
        {
            var (window, sink, boxes) = Nested();
            boxes[2].Set(P.CausesValidation, causes);
            window.Invoke(boxes[2], M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            window.Invoke(boxes[0], M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var result = string.Join(" ", Trace(sink));
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, raised);
    }

    [TestMethod]
    public void AMoveInsideAFrame_RaisesTheControlsEventsOnly()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink, boxes) = Nested();
            window.Invoke(boxes[1], M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["One.Validate", "Two.GotFocus"], raised);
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

    [TestMethod]
    [DataRow("CheckBox1")]
    [DataRow("OptionButton1")]
    public void AClickThatChangesAButtonsValue_RaisesChangedAlone(string name) =>
        Expect.Lines([$"{name}.GotFocus", $"{name}.Changed"], UI.Run(() => ClickOn(name)));

    private static void SetValue(ComponentInstance control, int value)
    {
        if (control.Class.Has(P.TriStateValue))
            control.Set(P.TriStateValue, value == 1);
        else
            control.Set(P.OptionButtonValue, value == 1);
    }

    private static (RDFormsFormWindow Window, RecordingSink Sink, ComponentInstance Value, ComponentInstance Other) WithValue(string typeName)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 400d);
        ComponentInstance Add(ComponentClass type, string name, double top)
        {
            var control = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 120d).Set(P.Height, 60d);
            control.SetContainer(root);
            return control;
        }
        var value = Add(ComponentClasses.ByTypeName(typeName)!, "Value", 8);
        var other = Add(ComponentClasses.TextBox, "Other", 80);
        if (value.Class.Has(P.Items))
            value.SetItems(["one", "two", "three"]);
        var sink = new RecordingSink();
        var window = Open(root, sink);
        // The focus selects an OptionButton.
        if (value.Class.Has(P.OptionButtonValue))
            value.Set(P.OptionButtonValue, false);
        Dispatcher.UIThread.RunJobs();
        sink.Raised.Clear();
        return (window, sink, value, other);
    }

    private static void Changed(RDFormsFormWindow window, ComponentInstance control, int value)
    {
        if (window.View.ControlOf(control) is RDFormsListBox list)
            list.ListIndex = value;
        else
            SetValue(control, value);
    }

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    [DataRow("RDForms.ToggleButton")]
    [DataRow("RDForms.ListBox")]
    public void AValueChangedWithTheFocus_IsModified_UntilItIsValidatedAtTheLeave_AndOneChangedIsRaisedForEachChange(string typeName)
    {
        var (changes, modified, leave, after, unfocused) = UI.Run(() =>
        {
            var (window, sink, value, other) = WithValue(typeName);
            Changed(window, value, 1);
            Changed(window, value, 0);
            var raised = Trace(sink);
            sink.Raised.Clear();
            var isModified = window.Invoke(value, M.Modified, []).AsBoolean();
            window.Invoke(other, M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var left = Trace(sink);
            var isModifiedAfter = window.Invoke(value, M.Modified, []).AsBoolean();
            sink.Raised.Clear();
            Changed(window, value, 1);
            Dispatcher.UIThread.RunJobs();
            var result = (raised, isModified, left, isModifiedAfter, Trace(sink));
            window.Close();
            return result;
        });

        // A list's value is its selection: each Changed comes with a SelectionChanged.
        string[] change = typeName == "RDForms.ListBox" ? ["Value.Changed", "Value.SelectionChanged"] : ["Value.Changed"];
        Expect.Lines([.. change, .. change], changes);
        Assert.IsTrue(modified);
        Expect.Lines(["Value.Validate", "Value.Validated", "Other.GotFocus"], leave);
        Assert.IsFalse(after);
        Expect.Lines(change, unfocused);
    }

    [TestMethod]
    public void AControlTheFocusLeavesForOneWithNoCausesValidation_IsNotAskedValidate_ButItsChangedValueIsValidated()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink, value, other) = WithValue("RDForms.CheckBox");
            other.Set(P.CausesValidation, false);
            Changed(window, value, 1);
            sink.Raised.Clear();
            window.Invoke(other, M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Value.Validated", "Other.GotFocus"], raised);
    }

    [TestMethod]
    public void AValueChangedByAValidateHandler_IsValidatedWithTheMove()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = FocusedOn("TextBox1");
            sink.Handler = (source, definition, _) =>
            {
                if (definition.Name == "Validate")
                    Named(window.Root, "TextBox1").Set(P.TextValue, "trimmed");
            };
            SetFocus(window, "TextBox2");
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate", "TextBox1.Changed", "TextBox1.Validated", "TextBox2.GotFocus"], raised);
    }

    [TestMethod]
    public void AMultiSelectListBox_IsValidatedLikeTheOthers()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink, value, other) = WithValue("RDForms.ListBox");
            value.Set(P.SelectionMode, SelectionMode.Multiple);
            ((RDFormsListBox)window.View.ControlOf(value)!).SetSelected(1, true);
            Dispatcher.UIThread.RunJobs();
            window.Invoke(other, M.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var result = Trace(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Value.Changed", "Value.SelectionChanged", "Value.Validate", "Value.Validated", "Other.GotFocus"], raised);
    }
}
