using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using ScrollBars = RDCore.Forms.Model.ScrollBars;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A TextBox's MultiLine, ScrollBars, PasswordChar and MaxLength in the box, as measured with VB6, native and p-code agreeing.
[TestClass]
public sealed class TextBoxPropertyViewTests
{
    // Enter, or Ctrl+Enter, pressed and released. The window system types no character for either.
    private static void Enter(Window window, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(Key.Enter, modifiers, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        window.KeyRelease(Key.Enter, modifiers, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static List<string> Typed(RecordingSink sink) =>
        [.. sink.Raised.Where(line => line.Contains(".KeyPress(") || line.EndsWith(".Changed"))];

    private static (TextWrapping, bool, ScrollBarVisibility, ScrollBarVisibility) Lines(TextBox box) =>
        (box.TextWrapping, box.AcceptsReturn, ScrollViewer.GetHorizontalScrollBarVisibility(box), ScrollViewer.GetVerticalScrollBarVisibility(box));

    [TestMethod]
    [DataRow(false, ScrollBars.Both, TextWrapping.NoWrap, false, ScrollBarVisibility.Hidden, ScrollBarVisibility.Hidden)]
    [DataRow(true, ScrollBars.None, TextWrapping.Wrap, true, ScrollBarVisibility.Disabled, ScrollBarVisibility.Hidden)]
    [DataRow(true, ScrollBars.Horizontal, TextWrapping.NoWrap, true, ScrollBarVisibility.Visible, ScrollBarVisibility.Hidden)]
    [DataRow(true, ScrollBars.Vertical, TextWrapping.Wrap, true, ScrollBarVisibility.Disabled, ScrollBarVisibility.Visible)]
    [DataRow(true, ScrollBars.Both, TextWrapping.NoWrap, true, ScrollBarVisibility.Visible, ScrollBarVisibility.Visible)]
    public void ABoxWrapsItsLines_UnlessItIsSingleLineOrScrollsAcross_AndShowsItsScrollBarsOnlyWhenMultiLine(
        bool multiLine, ScrollBars bars, TextWrapping wrapping, bool acceptsReturn, ScrollBarVisibility across, ScrollBarVisibility down)
    {
        var (made, changed) = UI.Run(() =>
        {
            var made = new RDFormsTextBox(new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.MultiLine, multiLine).Set(P.ScrollBars, bars));
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text2");
            var changed = new RDFormsTextBox(instance);
            var (window, _) = ControlHost.Show(changed);
            instance.Set(P.MultiLine, multiLine).Set(P.ScrollBars, bars);
            var lines = (Lines(made), Lines(changed));
            window.Close();
            return lines;
        });

        Assert.AreEqual((wrapping, acceptsReturn, across, down), made);
        Assert.AreEqual((wrapping, acceptsReturn, across, down), changed);
    }

    [TestMethod]
    [DataRow(true, TextWrapping.NoWrap, ScrollBarVisibility.Hidden)]
    [DataRow(false, TextWrapping.NoWrap, ScrollBarVisibility.Hidden)]
    public void ABoxWhoseWordWrapIsFalse_KeepsEachLineWhole_AndScrollsAlongItWithNoBar(bool multiLine, TextWrapping wrapping, ScrollBarVisibility across)
    {
        var (lines, again) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.MultiLine, multiLine);
            var box = new RDFormsTextBox(instance);
            var (window, _) = ControlHost.Show(box);
            instance.Set(P.WordWrap, false);
            var lines = Lines(box);
            instance.Set(P.WordWrap, true);
            var again = Lines(box);
            window.Close();
            return (lines, again);
        });

        Assert.AreEqual((wrapping, multiLine, across, ScrollBarVisibility.Hidden), lines);
        Assert.AreEqual(multiLine ? TextWrapping.Wrap : TextWrapping.NoWrap, again.Item1);
    }

    // A form of three boxes, in the tab order Text1, Text2, Text3, with the focus in Text1.
    private static (RDFormsFormWindow Window, ComponentInstance Text1) ThreeBoxes(Action<ComponentInstance> first)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        foreach (var (name, index) in new[] { ("Text1", 0), ("Text3", 2), ("Text2", 1) })
            new ComponentInstance(ComponentClasses.TextBox, name).Set(P.Left, 8d).Set(P.Top, 8d + 70 * index).Set(P.Width, 60d).Set(P.Height, 60d)
                .Set(P.TabIndex, (short)index).SetContainer(root);
        var form = new FormDefinition(root);
        var text1 = form.Components.Single(c => c.Name == "Text1");
        first(text1);
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.View.ControlOf(text1)!.Focus();
        return (window, text1);
    }

    // From Microsoft's documentation of EnterKeyBehavior: False moves the focus whatever MultiLine is, and Ctrl+Enter types a multi-line box's line.
    [TestMethod]
    [DataRow(true, false, RawInputModifiers.None, "", "Text2")]
    [DataRow(false, false, RawInputModifiers.None, "", "Text2")]
    [DataRow(true, false, RawInputModifiers.Control, "\r\n", "Text1")]
    [DataRow(true, true, RawInputModifiers.None, "\r\n", "Text1")]
    [DataRow(false, true, RawInputModifiers.None, "", "Text1")]
    public void Enter_StaysInTheBox_OrMovesTheFocusToTheNextControl_ByEnterKeyBehavior(
        bool multiLine, bool stays, RawInputModifiers modifiers, string text, string focused)
    {
        var (held, focus) = UI.Run(() =>
        {
            var (window, text1) = ThreeBoxes(box => box.Set(P.MultiLine, multiLine).Set(P.EnterKeyBehavior, stays));
            Enter(window, modifiers);
            var focus = RDFormsControl.GetInstance((Control)window.FocusManager!.GetFocusedElement()!)!.Name;
            window.Close();
            return (text1.Get(P.TextValue), focus);
        });

        Assert.AreEqual(text, held);
        Assert.AreEqual(focused, focus);
    }

    [TestMethod]
    [DataRow("", 1)]
    [DataRow("a\r\nb", 2)]
    [DataRow("a\r\n", 2)]
    [DataRow("aaaaaaaaaaaaaaa aaaaaaaaaaaaaaa", 0)]
    public void LineCount_IsTheLinesTheBoxShows_ShownOrNot_AndTextLengthItsCharacters(string text, int lines)
    {
        var (shown, whole, hidden, single, length) = UI.Run(() =>
        {
            var (window, text1) = ThreeBoxes(box => box.Set(P.MultiLine, true).Set(P.TextValue, text));
            int LineCount() => window.Invoke(text1, Methods.LineCount, []).AsLong();
            var shown = LineCount();
            var length = window.Invoke(text1, Methods.TextLength, []).AsLong();
            text1.Set(P.Visible, false);
            var hidden = LineCount();
            text1.Set(P.Visible, true).Set(P.WordWrap, false);
            var whole = LineCount();
            text1.Set(P.MultiLine, false);
            var single = LineCount();
            window.Close();
            return (shown, whole, hidden, single, length);
        });

        if (lines > 0)
            Assert.AreEqual(lines, shown);
        else
            Assert.IsGreaterThan(1, shown);
        Assert.AreEqual(shown, hidden);
        Assert.AreEqual(lines > 0 ? lines : 1, whole);
        Assert.AreEqual(1, single);
        Assert.AreEqual(text.Length, length);
    }

    [TestMethod]
    public void TextLengthAndLineCount_AreReadOnly()
    {
        var errors = UI.Run(() =>
        {
            var (window, text1) = ThreeBoxes(_ => { });
            var errors = new[] { Methods.TextLength, Methods.LineCount }.Select(member =>
                Assert.ThrowsExactly<FormErrorException>(() => window.Assign(text1, member, [], FormValue.FromLong(1))).Error.Number).ToArray();
            window.Close();
            return errors;
        });

        CollectionAssert.AreEqual(new[] { 383, 383 }, errors);
    }

    [TestMethod]
    public void ASingleLineBox_TypesNothingForEnter_AndAMultiLineBoxTypesCRLF_ForEnterAndCtrlEnter()
    {
        var (single, singleRaised, multi, multiRaised) = UI.Run(() =>
        {
            var singleInstance = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.TextValue, "ab");
            var singleBox = new RDFormsTextBox(singleInstance);
            var (window, sink) = ControlHost.Show(singleBox);
            singleBox.Focus();
            singleBox.CaretIndex = 1;
            Enter(window);
            window.Close();

            var multiInstance = new ComponentInstance(ComponentClasses.TextBox, "Text2").Set(P.MultiLine, true).Set(P.TextValue, "ab");
            var multiBox = new RDFormsTextBox(multiInstance);
            var (multiWindow, multiSink) = ControlHost.Show(multiBox);
            multiBox.Focus();
            multiBox.CaretIndex = 1;
            Enter(multiWindow);
            Enter(multiWindow, RawInputModifiers.Control);
            multiWindow.Close();
            return (singleInstance.Get(P.TextValue), Typed(sink), multiInstance.Get(P.TextValue), Typed(multiSink));
        });

        Assert.AreEqual("ab", single);
        Expect.Lines(new[] { "Text1.KeyPress(Integer 13)" }, singleRaised);
        Assert.AreEqual("a\r\n\r\nb", multi);
        Expect.Lines(new[] { "Text2.KeyPress(Integer 13)", "Text2.Changed", "Text2.KeyPress(Integer 10)", "Text2.Changed" }, multiRaised);
    }

    [TestMethod]
    public void AKeyPressHandler_CancelsAMultiLineBoxsEnterAndCtrlEnterWithZero_OrTypesAnotherCharacter()
    {
        var text = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.MultiLine, true);
            var box = new RDFormsTextBox(instance);
            var (window, sink) = ControlHost.Show(box);
            var codes = new Queue<short>([0, 0, 65]);
            sink.Handler = (_, definition, arguments) =>
            {
                if (ReferenceEquals(definition, Events.KeyPress))
                    arguments[0] = FormValue.FromInteger(codes.Dequeue());
            };
            box.Focus();
            Enter(window);
            Enter(window, RawInputModifiers.Control);
            Enter(window);
            window.Close();
            return instance.Get(P.TextValue);
        });

        Assert.AreEqual("A", text);
    }

    [TestMethod]
    public void ACharacterTypedInAFullBox_IsAKeyPress_AndChangesNothing()
    {
        var (text, shown, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.MaxLength, 3).Set(P.TextValue, "abc");
            var box = new RDFormsTextBox(instance);
            var (window, sink) = ControlHost.Show(box);
            box.Focus();
            box.CaretIndex = 3;
            window.KeyTextInput("x");
            window.Close();
            return (instance.Get(P.TextValue), box.Text, Typed(sink));
        });

        Assert.AreEqual("abc", text);
        Assert.AreEqual("abc", shown);
        Expect.Lines(new[] { "Text1.KeyPress(Integer 120)" }, raised);
    }

    [TestMethod]
    public void ATextLongerThanALowerMaxLength_IsShownWhole_AndTypingStopsAtTheLimit()
    {
        var (shown, held, limit) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.TextValue, "abcdef").Set(P.MaxLength, 3);
            var box = new RDFormsTextBox(instance);
            var (window, _) = ControlHost.Show(box);
            var shown = box.Text;
            window.Close();
            return (shown, instance.Get(P.TextValue), box.MaxLength);
        });

        Assert.AreEqual("abcdef", shown);
        Assert.AreEqual("abcdef", held);
        Assert.AreEqual(3, limit);
    }

    [TestMethod]
    public void APasswordChar_MasksTheBox_AndTheTextIsWhatWasTyped()
    {
        var (masked, text, cleared) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.PasswordChar, "*");
            var box = new RDFormsTextBox(instance);
            var (window, _) = ControlHost.Show(box);
            box.Focus();
            window.KeyTextInput("ab");
            var masked = box.PasswordChar;
            instance.Set(P.PasswordChar, "");
            window.Close();
            return (masked, instance.Get(P.TextValue), box.PasswordChar);
        });

        Assert.AreEqual('*', masked);
        Assert.AreEqual("ab", text);
        Assert.AreEqual('\0', cleared);
    }

    // A multi-line box takes Enter, and not Tab: Tab moves the focus on through the form's order and types nothing.
    [TestMethod]
    public void TabInAMultiLineBox_MovesTheFocus_AndTypesNothing()
    {
        var (text, focused, other) = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            ComponentInstance Add(string name, double top)
            {
                var box = new ComponentInstance(ComponentClasses.TextBox, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 160d).Set(P.Height, 33d);
                box.SetContainer(root);
                return box;
            }
            var text1 = Add("Text1", 8).Set(P.MultiLine, true).Set(P.Height, 60d);
            Add("Text2", 96);
            var text3 = Add("Text3", 160);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.View.ControlOf(text1)!.Focus();
            window.KeyTextInput("x");
            var names = new List<string>();
            for (var i = 0; i < 2; i++)
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                Dispatcher.UIThread.RunJobs();
                names.Add(RDFormsControl.GetInstance((Control)window.FocusManager!.GetFocusedElement()!)!.Name);
            }
            window.KeyTextInput("y");
            window.Close();
            return (text1.Get(P.TextValue), names, text3.Get(P.TextValue));
        });

        Assert.AreEqual("x", text);
        Expect.Lines(new[] { "Text2", "Text3" }, focused);
        Assert.AreEqual("y", other);
    }
}
