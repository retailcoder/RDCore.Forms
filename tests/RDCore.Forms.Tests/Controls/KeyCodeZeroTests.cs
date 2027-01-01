using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using SelectionMode = RDCore.Forms.Model.SelectionMode;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A KeyCode of 0 that a control's own KeyDown leaves stops the key, whatever it is, as in Excel: it does nothing and raises no KeyPress.
// Each row runs with the KeyCode left alone too, so that the key is known to do something.
[TestClass]
public sealed class KeyCodeZeroTests
{
    private sealed record Stroke(string Before, string After, string[] Keys);

    // A key pressed in the shown window and released, with the handler of its source's KeyDown leaving 0 where zeroIn names that source.
    // The character is typed only where the KeyDown was left unhandled, as Windows does.
    private static Stroke Press(Window window, RecordingSink sink, string? zeroIn, Func<string> state, Key key, PhysicalKey physical,
        RawInputModifiers modifiers = RawInputModifiers.None, string? text = null)
    {
        var keys = new List<string>();
        sink.Handler = (source, definition, arguments) =>
        {
            if (definition.Name is not ("KeyDown" or "KeyPress" or "KeyUp"))
                return;
            keys.Add($"{source.Name}.{definition.Name} {arguments[0].AsInteger()}");
            if (definition.Name == "KeyDown" && source.Name == zeroIn)
                arguments[0] = FormValue.FromInteger(0);
        };
        var handled = false;
        window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled = e.Handled, RoutingStrategies.Bubble, handledEventsToo: true);
        var before = state();
        window.KeyPress(key, modifiers, physical, text);
        Dispatcher.UIThread.RunJobs();
        if (text is not null && !handled)
            window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();
        window.KeyRelease(key, modifiers, physical, text);
        Dispatcher.UIThread.RunJobs();
        return new Stroke(before, state(), [.. keys]);
    }

    // The control alone on a window, focused and prepared, then the key.
    private static Stroke On<T>(Func<T> make, Action<T> prepare, Func<T, string> state, bool zero, Key key, PhysicalKey physical,
        RawInputModifiers modifiers = RawInputModifiers.None, string? text = null) where T : Control =>
        UI.Run(() =>
        {
            var control = make();
            var (window, sink) = ControlHost.Show((control, new Rect(10, 5, 160, 80)));
            control.Focus();
            Settle();
            prepare(control);
            Settle();
            var result = Press(window, sink, zero ? RDFormsControl.GetInstance(control)!.Name : null, () => state(control), key, physical,
                modifiers, text);
            window.Close();
            return result;
        });

    private static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    // The key's KeyPress, where it has one, is raised only where the KeyCode was left alone.
    private static void AssertStopped(Stroke stroke, bool zero, string control, int code, int? ascii = null)
    {
        if (zero)
            Assert.AreEqual(stroke.Before, stroke.After);
        else
            Assert.AreNotEqual(stroke.Before, stroke.After);
        string[] press = ascii is { } typed && !zero ? [$"{control}.KeyPress {typed}"] : [];
        Expect.Lines([$"{control}.KeyDown {code}", .. press, $"{control}.KeyUp {code}"], stroke.Keys);
    }

    private static RDFormsTextBox MakeTextBox() =>
        new(new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.TextValue, "abc"));

    private static string Read(RDFormsTextBox box) => $"{box.Text}|{box.SelStart}|{box.SelLength}";

    [TestMethod]
    [DataRow(Key.Delete, PhysicalKey.Delete, RawInputModifiers.None, 46, false)]
    [DataRow(Key.Delete, PhysicalKey.Delete, RawInputModifiers.None, 46, true)]
    [DataRow(Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.None, 37, false)]
    [DataRow(Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.None, 37, true)]
    [DataRow(Key.End, PhysicalKey.End, RawInputModifiers.Shift, 35, false)]
    [DataRow(Key.End, PhysicalKey.End, RawInputModifiers.Shift, 35, true)]
    public void ATextBox_KeepsItsTextCaretAndSelection(Key key, PhysicalKey physical, RawInputModifiers modifiers, int code, bool zero) =>
        AssertStopped(On(MakeTextBox, box => box.SelStart = 1, Read, zero, key, physical, modifiers), zero, "Text1", code);

    // The keys with a KeyPress, each on a control where it does something.
    [TestMethod]
    [DataRow("Text1", Key.K, PhysicalKey.K, RawInputModifiers.None, "k", 75, 107)]
    [DataRow("Text1", Key.Space, PhysicalKey.Space, RawInputModifiers.None, " ", 32, 32)]
    [DataRow("Text1", Key.Back, PhysicalKey.Backspace, RawInputModifiers.None, null, 8, 8)]
    [DataRow("Text1", Key.A, PhysicalKey.A, RawInputModifiers.Control, null, 65, 1)]
    [DataRow("Text1", Key.Enter, PhysicalKey.Enter, RawInputModifiers.None, null, 13, 13)]
    [DataRow("Combo1", Key.K, PhysicalKey.K, RawInputModifiers.None, "k", 75, 107)]
    [DataRow("Combo1", Key.Back, PhysicalKey.Backspace, RawInputModifiers.None, null, 8, 8)]
    [DataRow("List1", Key.I, PhysicalKey.I, RawInputModifiers.None, "i", 73, 105)]
    [DataRow("Command1", Key.Space, PhysicalKey.Space, RawInputModifiers.None, " ", 32, 32)]
    [DataRow("Check1", Key.Space, PhysicalKey.Space, RawInputModifiers.None, " ", 32, 32)]
    public void AKeyWithAKeyPress_DoesNothing_AndRaisesNoKeyPress(string control, Key key, PhysicalKey physical, RawInputModifiers modifiers,
        string? text, int code, int ascii)
    {
        foreach (var zero in new[] { false, true })
            AssertStopped(OnNamed(control, zero, key, physical, modifiers, text), zero, control, code, ascii);
    }

    private static Stroke OnNamed(string control, bool zero, Key key, PhysicalKey physical, RawInputModifiers modifiers, string? text)
    {
        var clicks = 0;
        var check1 = new ComponentInstance(ComponentClasses.CheckBox, "Check1");
        return control switch
        {
            "Text1" => On(() => new RDFormsTextBox(new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.MultiLine, true)
                .Set(P.TextValue, "abc")), box => box.SelStart = 1, Read, zero, key, physical, modifiers, text),
            "Combo1" => On(() => Combo(DropDownStyle.DropdownCombo), combo =>
            {
                combo.SetText("abc");
                combo.SelStart = 1;
            }, combo => $"{combo.Text}|{combo.SelStart}", zero, key, physical, modifiers, text),
            "List1" => On(() => MakeList(SelectionMode.Single), list => list.ListIndex = 1, Read, zero, key, physical, modifiers, text),
            "Command1" => On(() => new RDFormsCommandButton(new ComponentInstance(ComponentClasses.CommandButton, "Command1")),
                button => button.Click += (_, _) => clicks++, _ => $"{clicks}", zero, key, physical, modifiers, text),
            _ => On(() => new RDFormsCheckBox(check1), _ => { }, _ => $"{check1.Get(P.TriStateValue)}", zero, key, physical, modifiers, text),
        };
    }

    // A KeyDown that keeps the digits, Backspace and Delete, and sets every other KeyCode to 0. The character is typed only where the
    // KeyDown was left unhandled, as Windows does.
    [TestMethod]
    public void AKeyDownThatKeepsTheDigits_LetsNoPunctuationThrough()
    {
        var text = UI.Run(() =>
        {
            var box = new RDFormsTextBox(new ComponentInstance(ComponentClasses.TextBox, "Text1"));
            var (window, sink) = ControlHost.Show(box);
            box.Focus();
            Settle();
            sink.Handler = (_, definition, arguments) =>
            {
                if (definition.Name == "KeyDown" && arguments[0].AsInteger() is not (>= 48 and <= 57 or 8 or 46))
                    arguments[0] = FormValue.FromInteger(0);
            };
            var handled = false;
            window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled = e.Handled, RoutingStrategies.Bubble, handledEventsToo: true);
            foreach (var (key, typed) in new[] { (Key.D1, "1"), (Key.OemPeriod, "."), (Key.D5, "5"), (Key.OemMinus, "-"), (Key.A, "a") })
            {
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, typed);
                if (!handled)
                    window.KeyTextInput(typed);
                window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, typed);
                Settle();
            }
            var result = box.Text;
            window.Close();
            return result;
        });

        Assert.AreEqual("15", text);
    }

    // Space clicks a button as it goes up: one that a TextBox stopped clicks none it gave the focus to, and the next Space does.
    [TestMethod]
    public void ASpaceStoppedInATextBox_DoesNotClickTheButtonItsHandlerGaveTheFocusTo()
    {
        var (stopped, next) = UI.Run(() =>
        {
            var clicks = 0;
            var box = MakeTextBox();
            var button = new RDFormsCommandButton(new ComponentInstance(ComponentClasses.CommandButton, "Command1"));
            button.Click += (_, _) => clicks++;
            var (window, sink) = ControlHost.Show((box, new Rect(10, 5, 160, 30)), (button, new Rect(10, 50, 160, 30)));
            box.Focus();
            Settle();
            sink.Handler = (_, definition, arguments) =>
            {
                if (definition.Name != "KeyDown")
                    return;
                button.Focus();
                arguments[0] = FormValue.FromInteger(0);
            };
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Settle();
            var first = clicks;
            Press(window, sink, null, () => "", Key.Space, PhysicalKey.Space, text: " ");
            window.Close();
            return (first, clicks);
        });

        Assert.AreEqual(0, stopped);
        Assert.AreEqual(1, next);
    }

    [TestMethod]
    public void TheFormsKeyCodeOf0_LeavesTheTextBoxsDeleteToDelete()
    {
        var stroke = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d).Set(P.KeyPreview, true);
            var text1 = new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.Width, 120d).Set(P.Height, 21d).Set(P.TextValue, "abc");
            text1.SetContainer(root);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            var sink = new RecordingSink();
            RDFormsControl.SetEventSink(window, sink);
            window.Closing += (_, _) => RDFormsControl.SetEventSink(window, null);
            window.Show();
            Settle();
            var box = (RDFormsTextBox)window.View.ControlOf(text1)!;
            box.Focus();
            Settle();
            box.SelStart = 1;
            var result = Press(window, sink, "Form1", () => Read(box), Key.Delete, PhysicalKey.Delete);
            window.Close();
            return result;
        });

        Assert.AreEqual("ac|1|0", stroke.After);
        Expect.Lines(["Form1.KeyDown 46", "Form1.KeyUp 46", "Text1.KeyUp 46"], stroke.Keys);
    }

    private static RDFormsComboBox Combo(DropDownStyle style, params string[] items) =>
        new(new ComponentInstance(ComponentClasses.ComboBox, "Combo1").Set(P.DropDownStyle, style).SetItems(items));

    [TestMethod]
    [DataRow(Key.Delete, PhysicalKey.Delete, 46, false)]
    [DataRow(Key.Delete, PhysicalKey.Delete, 46, true)]
    [DataRow(Key.Home, PhysicalKey.Home, 36, false)]
    [DataRow(Key.Home, PhysicalKey.Home, 36, true)]
    public void AComboBoxsEditBox_KeepsItsTextAndCaret(Key key, PhysicalKey physical, int code, bool zero) =>
        AssertStopped(On(() => Combo(DropDownStyle.DropdownCombo), combo =>
        {
            combo.SetText("abc");
            combo.SelStart = 1;
        }, combo => $"{combo.Text}|{combo.SelStart}", zero, key, physical), zero, "Combo1", code);

    [TestMethod]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None, 40, false)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None, 40, true)]
    [DataRow(Key.F4, PhysicalKey.F4, RawInputModifiers.None, 115, false)]
    [DataRow(Key.F4, PhysicalKey.F4, RawInputModifiers.None, 115, true)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Alt, 40, false)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Alt, 40, true)]
    public void AComboBox_KeepsItsSelection_AndItsListClosed(Key key, PhysicalKey physical, RawInputModifiers modifiers, int code, bool zero) =>
        AssertStopped(On(() => Combo(DropDownStyle.DropdownList, "alpha", "beta", "gamma"), combo => combo.ListIndex = 0,
            combo => $"{combo.ListIndex}|{combo.IsDropDownOpen}", zero, key, physical, modifiers), zero, "Combo1", code);

    private static RDFormsListBox MakeList(SelectionMode mode, int count = 5) =>
        new(new ComponentInstance(ComponentClasses.ListBox, "List1")
            .SetItems(Enumerable.Range(0, count).Select(i => $"item{i:00}").ToArray()).Set(P.SelectionMode, mode));

    private static string Read(RDFormsListBox list) =>
        $"{list.ListIndex}|{string.Join(",", Enumerable.Range(0, list.ItemCount).Where(list.GetSelected))}";

    [TestMethod]
    [DataRow(SelectionMode.Single, Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None, 40, false)]
    [DataRow(SelectionMode.Single, Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None, 40, true)]
    [DataRow(SelectionMode.Single, Key.End, PhysicalKey.End, RawInputModifiers.None, 35, false)]
    [DataRow(SelectionMode.Single, Key.End, PhysicalKey.End, RawInputModifiers.None, 35, true)]
    [DataRow(SelectionMode.Extended, Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Shift, 40, false)]
    [DataRow(SelectionMode.Extended, Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Shift, 40, true)]
    public void AListBox_KeepsItsSelection(SelectionMode mode, Key key, PhysicalKey physical, RawInputModifiers modifiers, int code, bool zero) =>
        AssertStopped(On(() => MakeList(mode), list => list.ListIndex = 1, Read, zero, key, physical, modifiers), zero, "List1", code);

    // The selected item is scrolled out of view: a key brings it back, but not a stopped one.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AListBox_KeepsItsTopIndex(bool zero) =>
        AssertStopped(On(() => MakeList(SelectionMode.Single, 30), list =>
        {
            list.ListIndex = 0;
            list.TopIndex = 10;
        }, list => $"{list.TopIndex}", zero, Key.Down, PhysicalKey.ArrowDown), zero, "List1", 40);

    private static IFileSystem Folders()
    {
        var root = OperatingSystem.IsWindows() ? @"C:\keys" : "/keys";
        var files = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            [Path.Combine(root, "one")] = new MockDirectoryData(),
            [Path.Combine(root, "two")] = new MockDirectoryData(),
        }, root);
        return OperatingSystem.IsWindows() ? files : new RootDrives(files);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADirListBox_KeepsItsSelection(bool zero) =>
        AssertStopped(On(() => new RDFormsDirListBox(new ComponentInstance(ComponentClasses.DirListBox, "Dir1"), Folders()),
            list => list.ContainerFromIndex(list.SelectedIndex)!.Focus(), list => $"{list.SelectedIndex}", zero, Key.Down,
            PhysicalKey.ArrowDown), zero, "Dir1", 40);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADriveListBox_KeepsItsListClosed(bool zero) =>
        AssertStopped(On(() => new RDFormsDriveListBox(new ComponentInstance(ComponentClasses.DriveListBox, "Drive1"), Folders()),
            _ => { }, list => $"{list.IsDropDownOpen}", zero, Key.F4, PhysicalKey.F4), zero, "Drive1", 115);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADataGrid_KeepsItsSelectedRow(bool zero) =>
        AssertStopped(On(() => new RDFormsDataGrid(new ComponentInstance(ComponentClasses.DataGrid, "Grid1"))
        {
            ItemsSource = new[,] { { "a" }, { "b" }, { "c" } },
        }, grid => grid.SelectedIndex = 0, grid => $"{grid.SelectedIndex}", zero, Key.Down, PhysicalKey.ArrowDown), zero, "Grid1", 40);

    [TestMethod]
    [DataRow(Key.Right, PhysicalKey.ArrowRight, 39, false)]
    [DataRow(Key.Right, PhysicalKey.ArrowRight, 39, true)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, 40, false)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, 40, true)]
    public void ATreeView_KeepsItsSelectionAndItsExpansion(Key key, PhysicalKey physical, int code, bool zero)
    {
        TreeItem[] items =
        [
            new("first") { Name = "first", Items = [new("under") { Name = "under" }] },
            new("second") { Name = "second" },
        ];
        var instance = new ComponentInstance(ComponentClasses.TreeView, "Tree1").Set(P.TreeItems, items);

        var stroke = On(() => new RDFormsTreeView(instance), tree => tree.SelectedItem = TreeItems.Of(instance)[0],
            tree => $"{tree.SelectedItem?.Name}|{TreeItems.Of(instance)[0].Expanded}", zero, key, physical);

        AssertStopped(stroke, zero, "Tree1", code);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASpinButton_KeepsItsValue(bool zero)
    {
        var instance = new ComponentInstance(ComponentClasses.SpinButton, "Spin1").Set(P.SpinButtonValue, 10);

        AssertStopped(On(() => new RDFormsSpinButton(instance), _ => { }, _ => $"{instance.Get(P.SpinButtonValue)}", zero, Key.Up,
            PhysicalKey.ArrowUp), zero, "Spin1", 38);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATabStrip_KeepsItsSelectedTab(bool zero)
    {
        var instance = new ComponentInstance(ComponentClasses.TabStrip, "TabStrip1");

        var stroke = On(() => new RDFormsTabStrip(instance), _ => { }, _ => $"{instance.Get(P.SelectedIndex)}", zero, Key.Right,
            PhysicalKey.ArrowRight);

        // The tab's Changed and Click are not key events.
        AssertStopped(stroke, zero, "TabStrip1", 39);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMultiPage_KeepsItsSelectedPage(bool zero)
    {
        var stroke = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var multiPage = new ComponentInstance(ComponentClasses.MultiPage, "Multi1").Set(P.Width, 240d).Set(P.Height, 160d);
            multiPage.SetContainer(root);
            foreach (var name in new[] { "Page1", "Page2" })
                new ComponentInstance(ComponentClasses.Page, name).SetContainer(multiPage);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            var sink = new RecordingSink();
            RDFormsControl.SetEventSink(window, sink);
            window.Closing += (_, _) => RDFormsControl.SetEventSink(window, null);
            window.Show();
            Settle();
            window.View.ControlOf(multiPage)!.Focus();
            Settle();
            var result = Press(window, sink, zero ? "Multi1" : null, () => $"{multiPage.Get(P.SelectedIndex)}", Key.Right, PhysicalKey.ArrowRight);
            window.Close();
            return result;
        });

        AssertStopped(stroke, zero, "Multi1", 39);
    }
}
