using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// Enter and Esc, with and without a Default and a Cancel button, as measured with VB6, native and p-code agreeing. The KeyDown that the
// control with the focus raises before one of those buttons is clicked, and what its KeyCode of 0 does, are as measured in Excel.
[TestClass]
public sealed class DefaultCancelTests
{
    private static ComponentInstance Root() =>
        new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double top)
    {
        var component = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 120d).Set(P.Height, 33d);
        component.SetContainer(container);
        return component;
    }

    // A form holding the control under test, then Command1, the default button, and Command2, the cancel button, where it has them.
    private static (ComponentInstance Root, ComponentInstance Control) Form(string type, bool buttons)
    {
        var root = Root();
        var control = Add(root, ComponentClasses.ByTypeName("RDForms." + type)!, type == "CommandButton" ? "Command3" : "Control1", 8);
        if (type == "OptionButton")
            control.Set(P.OptionButtonValue, true);
        Add(root, ComponentClasses.CommandButton, "Command1", 96).Set(P.Default, buttons);
        Add(root, ComponentClasses.CommandButton, "Command2", 160).Set(P.Cancel, buttons);
        return (root, control);
    }

    // The window, with the control focused, where there is one, and what was raised so far forgotten.
    private static RDFormsFormWindow Open(ComponentInstance root, ComponentInstance? focused, RecordingSink sink)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (focused is not null)
            window.View.ControlOf(focused)!.Focus();
        Dispatcher.UIThread.RunJobs();
        sink.Raised.Clear();
        return window;
    }

    // A key pressed and released. The window system types no character for Enter or Esc.
    private static void Press(RDFormsFormWindow window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var physical = key == Key.Enter ? PhysicalKey.Enter : PhysicalKey.Escape;
        window.KeyPress(key, modifiers, physical, null);
        Dispatcher.UIThread.RunJobs();
        window.KeyRelease(key, modifiers, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static List<string> Raised(RecordingSink sink) => [.. sink.WithoutMoves];

    private static List<string> KeysAndClicks(RecordingSink sink) =>
        [.. sink.Raised.Where(line => line.Contains(".Key", StringComparison.Ordinal) || line.EndsWith(".Click", StringComparison.Ordinal))];

    [TestMethod]
    [DataRow("TextBox", false)]
    [DataRow("TextBox", true)]
    [DataRow("ListBox", false)]
    [DataRow("ComboBox", false)]
    [DataRow("CheckBox", false)]
    [DataRow("CheckBox", true)]
    [DataRow("OptionButton", false)]
    public void EnterAndEsc_RaiseTheControlsKeyDown_ThenClickTheDefaultAndTheCancelButton_WithNoEventOfTheFormsUnderKeyPreview(string type,
        bool preview)
    {
        var raised = UI.Run(() =>
        {
            var (root, control) = Form(type, buttons: true);
            root.Set(P.KeyPreview, preview);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            Press(window, Key.Enter);
            Press(window, Key.Escape);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Command1.Click", "Control1.KeyDown(Integer 27, Integer 0)", "Command2.Click"],
            raised);
    }

    // The last Enter is left alone: it clicks the button again.
    [TestMethod]
    [DataRow("TextBox", false)]
    [DataRow("TextBox", true)]
    [DataRow("ListBox", false)]
    [DataRow("CheckBox", false)]
    public void EnterAndEscThatTheControlsKeyDownStops_ClickNoButton_AndRaiseTheControlsKeyUpAlone(string type, bool preview)
    {
        var raised = UI.Run(() =>
        {
            var (root, control) = Form(type, buttons: true);
            root.Set(P.KeyPreview, preview);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            sink.Handler = (_, definition, arguments) =>
            {
                if (ReferenceEquals(definition, Events.KeyDown))
                    arguments[0] = FormValue.FromInteger(0);
            };
            Press(window, Key.Enter);
            Press(window, Key.Escape);
            sink.Handler = null;
            Press(window, Key.Enter);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Control1.KeyUp(Integer 13, Integer 0)",
            "Control1.KeyDown(Integer 27, Integer 0)", "Control1.KeyUp(Integer 27, Integer 0)",
            "Control1.KeyDown(Integer 13, Integer 0)", "Command1.Click"], raised);
    }

    // If KeyCode = vbKeyReturn Then KeyCode = 0: Text2.SetFocus
    [TestMethod]
    public void AKeyDownThatMovesToTheNextBoxOnEnter_MovesTheFocus_AndClicksNoDefaultButton()
    {
        var (raised, focused) = UI.Run(() =>
        {
            var (root, control) = Form("TextBox", buttons: true);
            var text2 = Add(root, ComponentClasses.TextBox, "Text2", 48);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            sink.Handler = (source, definition, arguments) =>
            {
                if (!ReferenceEquals(source, control) || !ReferenceEquals(definition, Events.KeyDown) || arguments[0].AsInteger() != 13)
                    return;
                arguments[0] = FormValue.FromInteger(0);
                window.Invoke(text2, M.SetFocus, []);
            };
            Press(window, Key.Enter);
            var result = (KeysAndClicks(sink), window.ActiveControl?.Name);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Text2.KeyUp(Integer 13, Integer 0)"], raised);
        Assert.AreEqual("Text2", focused);
    }

    // The KeyDown leaves the KeyCode alone, but its default button can no longer be clicked. The KeyUp is RDForms' own: not measured.
    [TestMethod]
    [DataRow("disabled")]
    [DataRow("hidden")]
    [DataRow("removed")]
    public void ADefaultButtonThatTheKeyDownDisablesHidesOrRemoves_IsNotClicked(string how)
    {
        var raised = UI.Run(() =>
        {
            var (root, control) = Form("TextBox", buttons: false);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            // Added at run time, as the only kind of button that a program can remove.
            var added = window.View.Form.AddControl(ComponentClasses.CommandButton, "Command4").Set(P.Visible, true).Set(P.Default, true);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Press(window, Key.Enter);
            sink.Handler = (_, definition, _) =>
            {
                if (!ReferenceEquals(definition, Events.KeyDown))
                    return;
                if (how == "removed")
                    window.View.Form.RemoveControl(added);
                else
                    added.Set(how == "hidden" ? P.Visible : P.Enabled, false);
            };
            Press(window, Key.Enter);
            var result = KeysAndClicks(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Command4.Click",
            "Control1.KeyDown(Integer 13, Integer 0)", "Control1.KeyUp(Integer 13, Integer 0)"], raised);
    }

    [TestMethod]
    public void AKeyDownThatUnloadsTheForm_ClicksNoDefaultButton()
    {
        var (raised, visible) = UI.Run(() =>
        {
            var (root, control) = Form("TextBox", buttons: true);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            sink.Handler = (_, definition, _) =>
            {
                if (ReferenceEquals(definition, Events.KeyDown))
                    window.Unload();
            };
            // The key goes up in no window: the form's is closed.
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            return (KeysAndClicks(sink), window.IsVisible);
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)"], raised);
        Assert.IsFalse(visible);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EnterOnAFocusedCommandButton_ClicksIt_WithNoKeyEvent_WhetherOrNotTheFormHasADefaultButton(bool buttons)
    {
        var raised = UI.Run(() =>
        {
            var (root, command3) = Form("CommandButton", buttons);
            var sink = new RecordingSink();
            var window = Open(root, command3, sink);
            Press(window, Key.Enter);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Command3.Click"], raised);
    }

    // Not measured: RDForms' own, the rule of a single-line box kept for a multi-line one.
    [TestMethod]
    public void EnterInAMultiLineBox_ClicksTheDefaultButton_AndCtrlEnterTypesANewLine()
    {
        var (raised, text) = UI.Run(() =>
        {
            var (root, control) = Form("TextBox", buttons: true);
            control.Set(P.MultiLine, true);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            Press(window, Key.Enter);
            Press(window, Key.Enter, RawInputModifiers.Control);
            var result = Raised(sink).Where(line => !line.Contains(".Key")).ToList();
            window.Close();
            return (result, control.Get(P.TextValue));
        });

        Expect.Lines(["Command1.Click", "Control1.Changed"], raised);
        Assert.AreEqual("\r\n", text);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EscOnACommandButton_RaisesItsKeyDown_ThenClicksTheCancelButton_UnlessItLeaves0(bool zero)
    {
        var raised = UI.Run(() =>
        {
            var (root, command3) = Form("CommandButton", buttons: true);
            var sink = new RecordingSink();
            var window = Open(root, command3, sink);
            sink.Handler = (_, definition, arguments) =>
            {
                if (zero && ReferenceEquals(definition, Events.KeyDown))
                    arguments[0] = FormValue.FromInteger(0);
            };
            Press(window, Key.Escape);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Command3.KeyDown(Integer 27, Integer 0)", zero ? "Command3.KeyUp(Integer 27, Integer 0)" : "Command2.Click"], raised);
    }

    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ListBox")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    public void WithNeitherButton_EnterAndEsc_RaiseKeyDownKeyPressAndKeyUp_OnTheControl_AndClickNothing(string type)
    {
        var (raised, value) = UI.Run(() =>
        {
            var (root, control) = Form(type, buttons: false);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            Press(window, Key.Enter);
            Press(window, Key.Escape);
            var result = (Raised(sink), type == "CheckBox" ? control.Get(P.TriStateValue) : false);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Control1.KeyPress(Integer 13)", "Control1.KeyUp(Integer 13, Integer 0)",
            "Control1.KeyDown(Integer 27, Integer 0)", "Control1.KeyPress(Integer 27)", "Control1.KeyUp(Integer 27, Integer 0)"], raised);
        Assert.AreEqual<bool?>(false, value);
    }

    [TestMethod]
    public void WithNoCancelButton_EscOnACommandButton_RaisesItsKeyEvents()
    {
        var raised = UI.Run(() =>
        {
            var (root, command3) = Form("CommandButton", buttons: false);
            var sink = new RecordingSink();
            var window = Open(root, command3, sink);
            Press(window, Key.Escape);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Command3.KeyDown(Integer 27, Integer 0)", "Command3.KeyPress(Integer 27)", "Command3.KeyUp(Integer 27, Integer 0)"], raised);
    }

    [TestMethod]
    public void CtrlEnter_IsAKey_WithKeyAscii10_AndClicksNoDefaultButton()
    {
        var raised = UI.Run(() =>
        {
            var (root, text) = Form("TextBox", buttons: true);
            var sink = new RecordingSink();
            var window = Open(root, text, sink);
            Press(window, Key.Enter, RawInputModifiers.Control);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 2)", "Control1.KeyPress(Integer 10)", "Control1.KeyUp(Integer 13, Integer 2)"], raised);
    }

    [TestMethod]
    [DataRow(Key.Enter, true)]
    [DataRow(Key.Enter, false)]
    [DataRow(Key.Escape, true)]
    [DataRow(Key.Escape, false)]
    public void EnterOrEscInAnOpenList_ClosesIt_ClicksNoButton_AndRaisesItsKeyUpOnlyWhereTheFormHasNoButtonForIt(Key key, bool buttons)
    {
        var (raised, open) = UI.Run(() =>
        {
            var root = Root();
            var combo1 = Add(root, ComponentClasses.ComboBox, "Combo1", 8).Set(P.Height, 21d).Set(P.DropDownStyle, DropDownStyle.DropdownList)
                .SetItems(["alpha", "beta"]);
            Add(root, ComponentClasses.CommandButton, "Command1", 96).Set(P.Default, buttons);
            Add(root, ComponentClasses.CommandButton, "Command2", 160).Set(P.Cancel, buttons);
            var sink = new RecordingSink();
            var window = Open(root, combo1, sink);
            var combo = (RDFormsComboBox)window.View.ControlOf(combo1)!;
            combo.ListIndex = 0;
            combo.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Press(window, key);
            var result = (Raised(sink), combo.IsDropDownOpen);
            window.Close();
            return result;
        });

        var code = key == Key.Enter ? 13 : 27;
        List<string> expected = [$"Combo1.KeyDown(Integer {code}, Integer 0)", $"Combo1.KeyPress(Integer {code})"];
        if (!buttons)
            expected.Add($"Combo1.KeyUp(Integer {code}, Integer 0)");
        Expect.Lines(expected, raised);
        Assert.IsFalse(open);
    }

    // An Enter that the form's default button does not take: Shift+Enter in a box, and Enter in a combo's open list.
    [TestMethod]
    [DataRow("TextBox", RawInputModifiers.Shift, "Control1.KeyDown(Integer 13, Integer 1)|Control1.KeyUp(Integer 13, Integer 1)")]
    [DataRow("ComboBox", RawInputModifiers.None, "Control1.KeyDown(Integer 13, Integer 0)")]
    public void AnEnterThatTheFocusedControlStops_DoesNothing_AndClicksNoDefaultButton(string type, RawInputModifiers modifiers, string events)
    {
        var (raised, text, open) = UI.Run(() =>
        {
            var (root, control) = Form(type, buttons: true);
            if (type == "TextBox")
                control.Set(P.MultiLine, true);
            else
                control.Set(P.Height, 21d).Set(P.DropDownStyle, DropDownStyle.DropdownList).SetItems(["alpha", "beta"]);
            var sink = new RecordingSink();
            var window = Open(root, control, sink);
            var combo = window.View.ControlOf(control) as RDFormsComboBox;
            if (combo is not null)
            {
                combo.ListIndex = 0;
                combo.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();
                sink.Raised.Clear();
            }
            sink.Handler = (_, definition, arguments) =>
            {
                if (ReferenceEquals(definition, Events.KeyDown))
                    arguments[0] = FormValue.FromInteger(0);
            };
            Press(window, Key.Enter, modifiers);
            var result = (Raised(sink), combo is null ? control.Get(P.TextValue) : "", combo?.IsDropDownOpen);
            window.Close();
            return result;
        });

        Expect.Lines(events.Split('|'), raised);
        Assert.AreEqual("", text);
        Assert.AreEqual<bool?>(type == "ComboBox" ? true : null, open);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADefaultButtonHiddenOrDisabled_TakesNoKey(bool hidden)
    {
        var raised = UI.Run(() =>
        {
            var (root, text) = Form("TextBox", buttons: true);
            var command1 = root.Contents.Single(component => component.Name == "Command1");
            command1.Set(hidden ? P.Visible : P.Enabled, false);
            var sink = new RecordingSink();
            var window = Open(root, text, sink);
            Press(window, Key.Enter);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Control1.KeyPress(Integer 13)", "Control1.KeyUp(Integer 13, Integer 0)"], raised);
    }

    [TestMethod]
    public void OfTwoDefaultButtons_TheFirstTheFormHolds_TakesEnter()
    {
        var raised = UI.Run(() =>
        {
            var (root, text) = Form("TextBox", buttons: true);
            root.Contents.Single(component => component.Name == "Command2").Set(P.Default, true);
            var sink = new RecordingSink();
            var window = Open(root, text, sink);
            Press(window, Key.Enter);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Control1.KeyDown(Integer 13, Integer 0)", "Command1.Click"], raised);
    }

    [TestMethod]
    public void OnAFormWithNoControls_EnterAndEsc_RaiseTheFormsKeyDownKeyPressAndKeyUp()
    {
        var raised = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, null, sink);
            Press(window, Key.Enter);
            Press(window, Key.Escape);
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.KeyDown(Integer 13, Integer 0)", "Form1.KeyPress(Integer 13)", "Form1.KeyUp(Integer 13, Integer 0)",
            "Form1.KeyDown(Integer 27, Integer 0)", "Form1.KeyPress(Integer 27)", "Form1.KeyUp(Integer 27, Integer 0)"], raised);
    }
}
