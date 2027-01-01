using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The focus as the program's active form changes, as measured with VB6, native and p-code agreeing: the old form's control's
// LostFocus, the old form's Deactivate, the new form's Activate, then the new form's control's GotFocus. A form keeps the control
// that last had the focus, and gives it the focus again as it is activated again.
[TestClass]
public sealed class FormFocusTests
{
    // A form holding a control of each class named, one under the other, each named for its class and its place (TextBox1, Label2).
    private static ComponentInstance Form(string name, params ComponentClass[] classes)
    {
        var root = new ComponentInstance(ComponentClasses.Form, name).Set(P.Width, 320d).Set(P.Height, 240d);
        var top = 8d;
        foreach (var (type, index) in classes.Select((type, index) => (type, index)))
        {
            var control = new ComponentInstance(type, $"{type.ClassName}{index + 1}").Set(P.Left, 8d).Set(P.Top, top)
                .Set(P.Width, 120d).Set(P.Height, 21d);
            control.SetContainer(root);
            top += 33;
        }
        return root;
    }

    private static RDFormsFormWindow Open(ComponentInstance root, RecordingSink sink, RDFormsProgram? program = null)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance) { Program = program ?? RDFormsProgram.Default };
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        return window;
    }

    private static List<string> Raised(RecordingSink sink) => [.. sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal))];

    [TestMethod]
    public void Shown_TheFirstControlOfTheTabOrder_TakesTheFocus_AfterActivate()
    {
        var raised = UI.Run(() =>
        {
            var root = Form("Form1", ComponentClasses.TextBox, ComponentClasses.TextBox);
            // The second box is first in the tab order.
            root.Contents[1].Set(P.TabIndex, (short)0);
            root.Contents[0].Set(P.TabIndex, (short)1);
            var sink = new RecordingSink();
            var window = Open(root, sink);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Activate", "TextBox2.GotFocus"], raised);
    }

    [TestMethod]
    public void AFormWhoseControlsCannotTakeTheFocus_RaisesItsOwnGotFocus_AfterActivate()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Form("Form1", ComponentClasses.Label, ComponentClasses.Frame), sink);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Activate", "Form1.GotFocus"], raised);
    }

    [TestMethod]
    public void AnotherFormShown_ThenTheFirstActivatedAgain_EachFormsControlLosesTheFocusBeforeItsDeactivate_AndTheControlThatHadItTakesItBack()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox, ComponentClasses.TextBox), sink);
            first.View.ControlOf(first.Root.Contents[1])!.Focus();
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            var second = Open(Form("Form2", ComponentClasses.TextBox), sink);
            first.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = Raised(sink);
            second.Close();
            first.Close();
            return result;
        });

        Expect.Lines(["Form2.Resize", "TextBox2.LostFocus", "Form1.Deactivate", "Form2.Activate", "TextBox1.GotFocus",
            "TextBox1.LostFocus", "Form2.Deactivate", "Form1.Activate", "TextBox2.GotFocus"], raised);
    }

    [TestMethod]
    public void AnotherApplicationTakingTheActivationAndGivingItBack_RaisesNoFocusEvent()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var form = Open(Form("Form1", ComponentClasses.TextBox), sink);
            sink.Raised.Clear();
            var other = new Window();
            other.Show();
            Dispatcher.UIThread.RunJobs();
            form.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = Raised(sink);
            other.Close();
            form.Close();
            return result;
        });

        Assert.IsEmpty(raised);
    }

    // As with another application's window: each program keeps its own active form, and nothing is raised on either program's forms as
    // the activation moves between their windows (for the forms of one program, see AnotherFormShown_ThenTheFirstActivatedAgain_...).
    [TestMethod]
    public void AnotherProgramsFormShown_ThenTheFirstActivatedAgain_RaisesNothingOnTheFirst_AndOnlyTheShowOnTheOther()
    {
        var (mine, theirs) = UI.Run(() =>
        {
            var mySink = new RecordingSink();
            var myForm = Open(Form("Form1", ComponentClasses.TextBox), mySink, new RDFormsProgram());
            mySink.Raised.Clear();
            var theirSink = new RecordingSink();
            var theirForm = Open(Form("Form2", ComponentClasses.TextBox), theirSink, new RDFormsProgram());
            myForm.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = (Raised(mySink), Raised(theirSink));
            theirForm.Close();
            myForm.Close();
            return result;
        });

        Assert.IsEmpty(mine);
        Expect.Lines(["Form2.Resize", "Form2.Activate", "TextBox1.GotFocus"], theirs);
    }

    [TestMethod]
    public void AWindowGivenNoProgram_IsAWindowOfTheDefaultProgram()
    {
        var program = UI.Run(() => new RDFormsFormWindow(new FormDefinition(Form("Form1")), TestLetCoercion.Instance).Program);

        Assert.AreSame(RDFormsProgram.Default, program);
    }

    [TestMethod]
    public void TheFocusMovedBetweenTheActiveFormsControls_RaisesValidateThenLostFocusThenGotFocus()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Form("Form1", ComponentClasses.TextBox, ComponentClasses.TextBox), sink);
            sink.Raised.Clear();
            window.View.ControlOf(window.Root.Contents[1])!.Focus();
            Dispatcher.UIThread.RunJobs();
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate(Boolean False)", "TextBox1.LostFocus", "TextBox2.GotFocus"], raised);
    }

    // A closing form, and the keys of the form behind it. Windows activates the form behind before the other is closed, and other window
    // systems after. The headless platform activates none itself: the tests do, in the order they are about.

    private static ComponentInstance Splash(string name = "Form2") => Form(name, ComponentClasses.Label);

    private static void Activate(RDFormsFormWindow window)
    {
        window.Activate();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Close(RDFormsFormWindow window)
    {
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static void PressF5(RDFormsFormWindow window) => window.KeyPress(Key.F5, RawInputModifiers.None, PhysicalKey.F5, null);

    [TestMethod]
    [DataRow(false, false, DisplayName = "a form of labels")]
    [DataRow(false, true, DisplayName = "a form of labels, hidden first")]
    [DataRow(true, false, DisplayName = "a form with a text box")]
    public void AFormClosed_BehindTheActiveOne_LeavesItItsKeys_AndRaisesNoFocusEvent(bool hasTextBox, bool hiddenFirst)
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), sink);
            var second = Open(hasTextBox ? Form("Form2", ComponentClasses.TextBox) : Splash(), new RecordingSink());
            if (hiddenFirst)
                second.Hide();
            Activate(first);
            sink.Raised.Clear();
            Close(second);
            PressF5(first);
            var result = Raised(sink);
            first.Close();
            return result;
        });

        Expect.Lines(["TextBox1.KeyDown(Integer 116, Integer 0)"], raised);
    }

    [TestMethod]
    public void AFormOfLabelsClosed_ThenTheOtherActivated_GivesItItsKeys_AfterActivateAndGotFocus()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), sink);
            var second = Open(Splash(), new RecordingSink());
            sink.Raised.Clear();
            Close(second);
            Activate(first);
            PressF5(first);
            var result = Raised(sink);
            first.Close();
            return result;
        });

        Expect.Lines(["Form1.Activate", "TextBox1.GotFocus", "TextBox1.KeyDown(Integer 116, Integer 0)"], raised);
    }

    [TestMethod]
    public void AFormOfLabels_ThatItsOwnKeyDownCloses_LeavesTheOtherFormItsKeys()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), sink);
            var itsSink = new RecordingSink();
            var second = Open(Splash(), itsSink);
            sink.Raised.Clear();
            itsSink.Handler = (_, definition, _) =>
            {
                if (!ReferenceEquals(definition, Events.KeyDown))
                    return;
                Activate(first);
                Close(second);
            };
            PressF5(second);
            PressF5(first);
            var result = Raised(sink);
            first.Close();
            return result;
        });

        Expect.Lines(["Form1.Activate", "TextBox1.GotFocus", "TextBox1.KeyDown(Integer 116, Integer 0)"], raised);
    }

    [TestMethod]
    public void AFormOfLabelsClosed_WhileAnotherProgramsFormIsActive_LeavesThatFormItsKeys()
    {
        var (mine, theirs) = UI.Run(() =>
        {
            var mySink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), mySink);
            var second = Open(Splash(), new RecordingSink());
            Activate(first);
            var theirSink = new RecordingSink();
            var their = Open(Form("Form3", ComponentClasses.TextBox), theirSink, new RDFormsProgram());
            mySink.Raised.Clear();
            theirSink.Raised.Clear();
            Close(second);
            PressF5(their);
            var result = (Raised(mySink), Raised(theirSink));
            their.Close();
            first.Close();
            return result;
        });

        Assert.IsEmpty(mine);
        Expect.Lines(["TextBox1.KeyDown(Integer 116, Integer 0)"], theirs);
    }

    [TestMethod]
    public void AFormOfLabelsClosed_WhileACombosListIsOpen_LeavesTheListItsKeys()
    {
        var raised = UI.Run(() =>
        {
            var root = Form("Form1", ComponentClasses.ComboBox);
            root.Contents[0].Set(P.DropDownStyle, DropDownStyle.DropdownList).SetItems(["alpha", "beta"]);
            var sink = new RecordingSink();
            var first = Open(root, sink);
            var second = Open(Splash(), new RecordingSink());
            Activate(first);
            var combo = (RDFormsComboBox)first.View.ControlOf(root.Contents[0])!;
            // An item selected, so that the open list puts the focus on it.
            combo.ListIndex = 0;
            combo.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Close(second);
            first.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            var result = Raised(sink);
            first.Close();
            return result;
        });

        Expect.Lines(["ComboBox1.KeyDown(Integer 40, Integer 0)", "ComboBox1.Changed", "ComboBox1.SelectionChanged", "ComboBox1.Click"], raised);
    }

    // The focus leaving a text box and coming back would lose its selection, and the character would be typed beside it.
    [TestMethod]
    public void AFormOfLabelsClosed_WhileTheUserTypes_KeepsTheTextBoxsSelection()
    {
        var text = UI.Run(() =>
        {
            var root = Form("Form1", ComponentClasses.TextBox);
            var box = root.Contents[0].Set(P.TextValue, "abc");
            var first = Open(root, new RecordingSink());
            var second = Open(Splash(), new RecordingSink());
            Activate(first);
            box.Set(P.SelStart, 1);
            box.Set(P.SelLength, 1);
            Close(second);
            first.KeyTextInput("x");
            var result = box.Get(P.TextValue);
            first.Close();
            return result;
        });

        Assert.AreEqual("axc", text);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "in a Frame")]
    [DataRow(true, DisplayName = "in a UserControl")]
    public void AFormOfLabelsClosed_LeavesTheKeysToAControlInAContainer(bool inUserControl)
    {
        var raised = UI.Run(() =>
        {
            var root = Form("Form1", ComponentClasses.TextBox);
            var held = new ComponentInstance(ComponentClasses.TextBox, "Text2").Set(P.Left, 8d).Set(P.Top, 16d).Set(P.Width, 80d).Set(P.Height, 21d);
            ComponentInstance container;
            if (inUserControl)
            {
                var gauge = new ComponentInstance(ComponentClasses.UserControl, "Gauge").Set(P.Width, 120d).Set(P.Height, 80d);
                held.SetContainer(gauge);
                container = new ComponentInstance(UserControlClasses.Of(new FormDefinition(gauge), "Project1"), "Gauge1");
            }
            else
            {
                container = new ComponentInstance(ComponentClasses.Frame, "Frame1");
                held.SetContainer(container);
            }
            container.Set(P.Left, 8d).Set(P.Top, 60d).Set(P.Width, 120d).Set(P.Height, 80d).SetContainer(root);
            var sink = new RecordingSink();
            var first = Open(root, sink);
            var second = Open(Splash(), new RecordingSink());
            Activate(first);
            // A placed UserControl shows its own copy of the controls.
            var box = first.View.ControlOf(container) is RDFormsUserControl shown
                ? shown.View!.ControlOf(shown.UserControl.Find("Text2")!)!
                : first.View.ControlOf(held)!;
            box.Focus();
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Close(second);
            PressF5(first);
            var result = Raised(sink);
            first.Close();
            return result;
        });

        Expect.Lines(["Text2.KeyDown(Integer 116, Integer 0)"], raised);
    }

    // A host disables the program's other windows while a form is modal, and enables them once it has closed: the window system has activated
    // the form behind by then.
    [TestMethod]
    [DataRow(false, DisplayName = "a form of labels")]
    [DataRow(true, DisplayName = "a form with a text box")]
    public void AModalFormClosed_GivesTheFormBehindItsKeys_AndItsControlsGotFocus_OnceItIsEnabled(bool hasTextBox)
    {
        var (disabled, enabled) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), sink);
            first.IsEnabled = false;
            var modal = Open(hasTextBox ? Form("Form2", ComponentClasses.TextBox) : Splash(), new RecordingSink());
            sink.Raised.Clear();
            Activate(first);
            Close(modal);
            var whileDisabled = Raised(sink);
            sink.Raised.Clear();
            first.IsEnabled = true;
            PressF5(first);
            var result = (whileDisabled, Raised(sink));
            first.Close();
            return result;
        });

        Expect.Lines(["Form1.Activate"], disabled);
        Expect.Lines(["TextBox1.GotFocus", "TextBox1.KeyDown(Integer 116, Integer 0)"], enabled);
    }

    [TestMethod]
    public void AFormClosed_OverAModalForm_LeavesTheModalFormItsKeys_AndGivesTheDisabledFormNothing()
    {
        var (behind, modalRaised) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), sink);
            first.IsEnabled = false;
            var modalSink = new RecordingSink();
            var modal = Open(Form("Form2", ComponentClasses.TextBox), modalSink);
            var over = Open(Splash("Form3"), new RecordingSink());
            Activate(modal);
            sink.Raised.Clear();
            modalSink.Raised.Clear();
            Close(over);
            PressF5(modal);
            var result = (Raised(sink), Raised(modalSink));
            modal.Close();
            first.Close();
            return result;
        });

        Assert.IsEmpty(behind);
        Expect.Lines(["TextBox1.KeyDown(Integer 116, Integer 0)"], modalRaised);
    }

    // What the window system tells a window as another application takes the activation from it. Avalonia keeps it off its public API.
    private static void LeaveForAnotherApplication(RDFormsFormWindow window)
    {
        ((Action?)typeof(IWindowBaseImpl).GetProperty("Deactivated")!.GetValue(window.PlatformImpl))!();
        ((Action?)typeof(ITopLevelImpl).GetProperty("LostFocus")!.GetValue(window.PlatformImpl))!();
        Dispatcher.UIThread.RunJobs();
    }

    [TestMethod]
    [DataRow(false, DisplayName = "modeless")]
    [DataRow(true, DisplayName = "modal")]
    public void AFormClosed_WhileAnotherApplicationIsActive_GivesTheFormBehindNothing_UntilItIsActivated(bool modal)
    {
        var (away, back) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Form("Form1", ComponentClasses.TextBox), sink);
            first.IsEnabled = !modal;
            var second = Open(Splash(), new RecordingSink());
            Activate(first);
            LeaveForAnotherApplication(first);
            sink.Raised.Clear();
            Close(second);
            first.IsEnabled = true;
            Dispatcher.UIThread.RunJobs();
            var whileAway = Raised(sink);
            if (first.IsActive || first.FocusManager?.GetFocusedElement() is not null)
                whileAway.Add("active or focused");
            Activate(first);
            PressF5(first);
            var result = (whileAway, Raised(sink));
            first.Close();
            return result;
        });

        Assert.IsEmpty(away);
        Expect.Lines(modal ? ["TextBox1.GotFocus", "TextBox1.KeyDown(Integer 116, Integer 0)"] : ["TextBox1.KeyDown(Integer 116, Integer 0)"], back);
    }
}
