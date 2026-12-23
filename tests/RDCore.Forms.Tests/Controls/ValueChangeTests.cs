using Avalonia;
using Avalonia.VisualTree;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// Changed is raised once whenever a control's value changes, whatever changed it, and never where it did not (the author's rule of
// 2026-12-17; a list's value is its selection). The controls raise the Click of a value too, after the Changed: it is what a Visual Basic 6.0
// form that is not ported hears, and an RDForms form's host drops it, as its classes declare none (RDFormsFormHostTests).
[TestClass]
public sealed class ValueChangeTests
{
    private static string Values(RecordingSink sink)
    {
        var result = string.Join(" ", sink.Raised.Where(e => e.EndsWith(".Changed", StringComparison.Ordinal) || e.EndsWith(".Click", StringComparison.Ordinal)));
        sink.Raised.Clear();
        return result;
    }

    private static void Press(global::Avalonia.Controls.Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static string List(ListBoxMultiSelect mode, Action<RDFormsListBox, global::Avalonia.Controls.Window> act, int selected = -1) => UI.Run(() =>
    {
        var instance = new ComponentInstance(ComponentClasses.ListBox, "List").Set(P.MultiSelect, mode).Set(P.List, ["one", "two", "three"]);
        var list = new RDFormsListBox(instance);
        var (window, sink) = ControlHost.Show((list, new Rect(10, 5, 120, 80)));
        if (selected >= 0)
            list.SetSelected(selected, true);
        list.Focus();
        sink.Raised.Clear();
        act(list, window);
        Dispatcher.UIThread.RunJobs();
        var raised = Values(sink);
        window.Close();
        return raised;
    });

    [TestMethod]
    public void ASingleSelectListsSelection_ChangedByCode_RaisesOneChange()
    {
        const ListBoxMultiSelect single = ListBoxMultiSelect.None;

        Assert.AreEqual("List.Changed List.Click", List(single, (list, _) => list.ListIndex = 1), "ListIndex");
        Assert.AreEqual("List.Changed List.Click", List(single, (list, _) => list.ListIndex = -1, selected: 1), "ListIndex -1");
        Assert.AreEqual("", List(single, (list, _) => list.ListIndex = 1, selected: 1), "the same ListIndex");
        Assert.AreEqual("List.Changed List.Click", List(single, (list, _) => list.SetSelected(1, true)), "Selected");
        Assert.AreEqual("List.Changed List.Click", List(single, (list, _) => list.SetText("TWO")), "Text");
        Assert.AreEqual("List.Click", List(single, (list, _) => list.SetText("two"), selected: 1), "the same Text");
    }

    [TestMethod]
    public void AListsSelection_ChangedByItsItems_RaisesChangeOnlyWhereASelectedItemGoes()
    {
        foreach (var mode in Enum.GetValues<ListBoxMultiSelect>())
        {
            Assert.AreEqual("List.Changed List.Click", List(mode, (list, _) => list.RemoveItem(1), selected: 1), $"{mode}: RemoveItem of the selected item");
            Assert.AreEqual("", List(mode, (list, _) => list.RemoveItem(0), selected: 1), $"{mode}: RemoveItem of another");
            Assert.AreEqual("", List(mode, (list, _) => list.AddItem("zero", 0), selected: 1), $"{mode}: AddItem before it");
            Assert.AreEqual("", List(mode, (list, _) => list.SetList(1, "TWO"), selected: 1), $"{mode}: its text");
            Assert.AreEqual("List.Changed", List(mode, (list, _) => list.Clear(), selected: 1), $"{mode}: Clear");
            Assert.AreEqual("", List(mode, (list, _) => list.Clear()), $"{mode}: Clear with none selected");
            Assert.AreEqual("List.Changed", List(mode, (list, _) => RDFormsControl.GetInstance(list)!.Set(P.List, ["four"]), selected: 1), $"{mode}: List");
        }
    }

    [TestMethod]
    [DataRow(ListBoxMultiSelect.Simple)]
    [DataRow(ListBoxMultiSelect.Extended)]
    public void AMultiSelectList_RaisesChangeForItsSelection_AndNoneForItsFocus(ListBoxMultiSelect mode)
    {
        Assert.AreEqual("List.Click", List(mode, (list, _) => list.ListIndex = 1), "ListIndex moves the focus");
        Assert.AreEqual("List.Changed List.Click", List(mode, (list, _) => list.SetSelected(1, true)), "Selected");
        Assert.AreEqual("List.Changed List.Click", List(mode, (list, _) => list.SetSelected(1, false), selected: 1), "Selected False");
        Assert.AreEqual("", List(mode, (list, _) => list.SetSelected(1, true), selected: 1), "the same Selected");
        Assert.AreEqual(mode == ListBoxMultiSelect.Extended ? "List.Changed List.Click" : "List.Click",
            List(mode, (_, window) => Press(window, Key.Down, PhysicalKey.ArrowDown)), "Down");
        Assert.AreEqual(mode == ListBoxMultiSelect.Simple ? "List.Changed List.Click" : "List.Click",
            List(mode, (_, window) => Press(window, Key.Space, PhysicalKey.Space)), "Space");
        Assert.AreEqual("List.Click", List(mode, (_, window) => Press(window, Key.Up, PhysicalKey.ArrowUp), selected: 0), "a key that selects the same item");
    }

    [TestMethod]
    public void AListsMultiSelectSetToNone_RaisesChange_WhereAnItemIsNoLongerSelected()
    {
        static void None(RDFormsListBox list) => RDFormsControl.GetInstance(list)!.Set(P.MultiSelect, ListBoxMultiSelect.None);

        Assert.AreEqual("", List(ListBoxMultiSelect.Simple, (list, _) => None(list), selected: 1));
        Assert.AreEqual("List.Changed List.Click List.Changed", List(ListBoxMultiSelect.Simple, (list, _) =>
        {
            list.SetSelected(2, true);
            None(list);
        }, selected: 1));
    }

    [TestMethod]
    public void AUsersSelectionInAList_RaisesChangeAtThePress_AndClickAtTheRelease()
    {
        Assert.AreEqual("List.Changed List.Click", List(ListBoxMultiSelect.None, (_, window) => Press(window, Key.Down, PhysicalKey.ArrowDown)));

        var (press, release, again) = UI.Run(() =>
        {
            var list = new RDFormsListBox(new ComponentInstance(ComponentClasses.ListBox, "List").Set(P.List, ["one", "two"]));
            var (window, sink) = ControlHost.Show((list, new Rect(10, 5, 120, 80)));
            var at = new Point(30, 12);
            window.MouseDown(at, MouseButton.Left);
            var pressed = Values(sink);
            window.MouseUp(at, MouseButton.Left);
            var released = Values(sink);
            // Away from the first press, so that it isn't a double click's second.
            at = new Point(110, 12);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            var result = (pressed, released, Values(sink));
            window.Close();
            return result;
        });

        Assert.AreEqual("List.Changed", press);
        Assert.AreEqual("List.Click", release);
        Assert.AreEqual("List.Click", again);
    }

    // A theme applies every property again: the list keeps its selection, and nothing changed.
    [TestMethod]
    public void ANewTheme_KeepsAListsAndACombosSelection_AndRaisesNothing()
    {
        var (raised, list, combo) = UI.Run(() =>
        {
            var list = new RDFormsListBox(new ComponentInstance(ComponentClasses.ListBox, "List").Set(P.List, ["one", "two"]));
            var combo = new RDFormsComboBox(new ComponentInstance(ComponentClasses.ComboBox, "Combo").Set(P.ComboBoxStyle, ComboBoxStyle.DropdownList)
                .Set(P.List, ["one", "two"]));
            var (window, sink) = ControlHost.Show((list, new Rect(10, 5, 120, 80)), (combo, new Rect(10, 100, 120, 21)));
            list.ListIndex = combo.ListIndex = 1;
            sink.Raised.Clear();
            window.RequestedThemeVariant = global::Avalonia.Styling.ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            var result = (Values(sink), list.ListIndex, combo.ListIndex);
            window.Close();
            return result;
        });

        Assert.AreEqual("", raised);
        Assert.AreEqual((1, 1), (list, combo));
    }

    private static string Combo(ComboBoxStyle style, Action<RDFormsComboBox, global::Avalonia.Controls.Window> act, int selected = -1) => UI.Run(() =>
    {
        var combo = new RDFormsComboBox(new ComponentInstance(ComponentClasses.ComboBox, "Combo").Set(P.ComboBoxStyle, style).Set(P.List, ["one", "two", "three"]));
        var (window, sink) = ControlHost.Show((combo, new Rect(10, 5, 120, 100)));
        combo.ListIndex = selected;
        combo.Focus();
        Dispatcher.UIThread.RunJobs();
        sink.Raised.Clear();
        act(combo, window);
        Dispatcher.UIThread.RunJobs();
        var raised = Values(sink);
        window.Close();
        return raised;
    });

    [TestMethod]
    [DataRow(ComboBoxStyle.DropdownCombo)]
    [DataRow(ComboBoxStyle.SimpleCombo)]
    [DataRow(ComboBoxStyle.DropdownList)]
    public void AComboBoxsChoice_RaisesOneChange_ThenClick(ComboBoxStyle style)
    {
        Assert.AreEqual("Combo.Changed Combo.Click", Combo(style, (combo, _) => combo.ListIndex = 1), "ListIndex");
        Assert.AreEqual("", Combo(style, (combo, _) => combo.ListIndex = 1, selected: 1), "the same ListIndex");
        Assert.AreEqual("Combo.Changed Combo.Click", Combo(style, (_, window) => Press(window, Key.Down, PhysicalKey.ArrowDown)), "Down");
        Assert.AreEqual("Combo.Changed", Combo(style, (combo, _) => combo.SetList(1, "deux"), selected: 1), "the chosen item's text");
        Assert.AreEqual("", Combo(style, (combo, _) => combo.SetList(0, "un"), selected: 1), "another item's text");
        Assert.AreEqual("", Combo(style, (combo, _) => combo.RemoveItem(0), selected: 1), "another item removed");
    }

    [TestMethod]
    [DataRow(ComboBoxStyle.DropdownCombo)]
    [DataRow(ComboBoxStyle.DropdownList)]
    public void AnItemPickedWithTheMouse_RaisesChangeWhereItIsAnother_ThenClick(ComboBoxStyle style)
    {
        static void Pick(RDFormsComboBox combo, int index)
        {
            combo.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            var item = combo.ContainerFromIndex(index)!;
            var top = global::Avalonia.Controls.TopLevel.GetTopLevel(item)!;
            var at = item.TranslatePoint(new Point(5, 5), top)!.Value;
            top.MouseDown(at, MouseButton.Left);
            top.MouseUp(at, MouseButton.Left);
        }

        Assert.AreEqual("Combo.Changed Combo.Click", Combo(style, (combo, _) => Pick(combo, 1), selected: 0));
        Assert.AreEqual("Combo.Click", Combo(style, (combo, _) => Pick(combo, 1), selected: 1));
    }

    [TestMethod]
    public void AComboBoxsText_RaisesOneChange_WithAClickWhereItChoosesAnItem()
    {
        Assert.AreEqual("Combo.Changed", Combo(ComboBoxStyle.DropdownCombo, (combo, _) => combo.SetText("two"), selected: 0), "an edit box's");
        Assert.AreEqual("Combo.Changed Combo.Click", Combo(ComboBoxStyle.DropdownList, (combo, _) => combo.SetText("two"), selected: 0), "a Dropdown List's");
        Assert.AreEqual("Combo.Click", Combo(ComboBoxStyle.DropdownList, (combo, _) => combo.SetText("two"), selected: 1), "the same one");
        Assert.AreEqual("Combo.Changed", Combo(ComboBoxStyle.DropdownList, (combo, _) => combo.Clear(), selected: 1), "Clear");
        Assert.AreEqual("Combo.Changed", Combo(ComboBoxStyle.DropdownList, (combo, _) => combo.RemoveItem(1), selected: 1), "RemoveItem");
    }

    // A handler's own assignment is a change of its own.
    [TestMethod]
    public void AValueSetByTheHandlerOfAUsersClick_RaisesWhatCodeRaises()
    {
        var raised = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.CheckBox, "Check");
            var (window, sink) = ControlHost.Show(new RDFormsCheckBox(instance));
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name == "Click" && instance.Get(P.TriStateValue) == true)
                    instance.Set(P.TriStateValue, false);
            };
            window.MouseDown(new Point(20, 10), MouseButton.Left);
            window.MouseUp(new Point(20, 10), MouseButton.Left);
            window.Close();
            return sink.Raised.Where(e => !e.Contains(".Mouse") && !e.EndsWith("Focus", StringComparison.Ordinal)).ToList();
        });

        Expect.Lines(["Check.Changed", "Check.Click", "Check.Changed", "Check.Click"], raised);
    }

    [TestMethod]
    public void AnOptionButtonSetToFalse_RaisesChangeOnly()
    {
        var raised = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.OptionButton, "Option");
            var (window, sink) = ControlHost.Show(new RDFormsOptionButton(instance));
            instance.Set(P.OptionButtonValue, true);
            sink.Raised.Clear();
            instance.Set(P.OptionButtonValue, false);
            window.Close();
            return sink.Raised.ToList();
        });

        Expect.Lines(["Option.Changed"], raised);
    }

    // Each class with a value has Changed, and none of the old names or of the Click a user's choice raised. A ListBox is the exception: it
    // keeps Click, which every click on an item raises (see AListBoxAndAFileListBox_DeclareClick_AndAComboBoxDoesNot).
    [TestMethod]
    [DataRow("RDForms.TextBox")]
    [DataRow("RDForms.ComboBox")]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    [DataRow("RDForms.ToggleButton")]
    [DataRow("RDForms.SpinButton")]
    [DataRow("RDForms.HScrollBar")]
    [DataRow("RDForms.VScrollBar")]
    [DataRow("RDForms.MultiPage")]
    [DataRow("RDForms.TabStrip")]
    [DataRow("RDForms.DataGrid")]
    public void AClassWithAValue_HasChanged_AndNeitherChangeNorBeforeUpdateNorAfterUpdateNorClick(string typeName)
    {
        var names = ComponentClasses.ByTypeName(typeName)!.Events.Select(e => e.Name).ToArray();

        CollectionAssert.Contains(names, "Changed");
        CollectionAssert.Contains(names, "Validated");
        foreach (var old in new[] { "Change", "BeforeUpdate", "AfterUpdate", "Click" })
            CollectionAssert.DoesNotContain(names, old, typeName);
    }

    [TestMethod]
    public void AListBoxAndAFileListBox_DeclareClick_AndAComboBoxDoesNot()
    {
        CollectionAssert.Contains(ComponentClasses.ListBox.Events.Select(e => e.Name).ToArray(), "Click");
        CollectionAssert.Contains(ComponentClasses.FileListBox.Events.Select(e => e.Name).ToArray(), "Click");
        CollectionAssert.DoesNotContain(ComponentClasses.ComboBox.Events.Select(e => e.Name).ToArray(), "Click");
    }

    [TestMethod]
    public void AClassThatDoesAThing_KeepsItsClick()
    {
        foreach (var type in new[] { ComponentClasses.CommandButton, ComponentClasses.Label, ComponentClasses.Frame, ComponentClasses.Image,
                     ComponentClasses.PictureBox, ComponentClasses.Form })
            CollectionAssert.Contains(type.Events.Select(e => e.Name).ToArray(), "Click", type.TypeName);
    }

    // A list and a tab control have a selection, and raise SelectionChanged; a CheckBox and an OptionButton have a value only.
    [TestMethod]
    [DataRow("RDForms.ListBox", true)]
    [DataRow("RDForms.ComboBox", true)]
    [DataRow("RDForms.MultiPage", true)]
    [DataRow("RDForms.TabStrip", true)]
    [DataRow("RDForms.DataGrid", true)]
    [DataRow("RDForms.CheckBox", false)]
    [DataRow("RDForms.OptionButton", false)]
    public void AClassWithASelection_HasSelectionChanged(string typeName, bool expected) =>
        Assert.AreEqual(expected, ComponentClasses.ByTypeName(typeName)!.Events.Contains(Events.SelectionChanged));

    // A Label's Caption and a PictureBox's Picture, set from code, raise Changed, which a VB6 form that is not ported hears as Change, as
    // VB6 documents; the same value again raises none.
    [TestMethod]
    public void ALabelsCaption_AndAPictureBoxsPicture_RaiseChanged_HeardAsChangeByAVisualBasicForm_AndNoneForTheSameValue()
    {
        var (raised, legacy) = UI.Run(() =>
        {
            var label = new ComponentInstance(ComponentClasses.Label, "Label1").Set(P.Caption, "one");
            var box = new ComponentInstance(ComponentClasses.PictureBox, "Picture1");
            var (window, sink) = ControlHost.Show((new RDFormsLabel(label), new Rect(10, 5, 80, 20)), (new RDFormsPictureBox(box), new Rect(10, 40, 80, 60)));
            var legacy = new List<string>();
            sink.Handler = (source, definition, _) =>
            {
                if (FormsPortMap.VB6.LegacyNameOf(source, definition) is { } name)
                    legacy.Add($"{source.Name}.{name}");
            };
            sink.Raised.Clear();
            var picture = Tests.Model.TestPictures.Bitmap2x2;
            label.Set(P.Caption, "two");
            label.Set(P.Caption, "two");
            box.Set(P.Picture, picture);
            box.Set(P.Picture, picture);
            window.Close();
            return (sink.Raised.ToList(), legacy);
        });

        Expect.Lines(["Label1.Changed", "Picture1.Changed"], raised);
        Expect.Lines(["Label1.Change", "Picture1.Change"], legacy);
    }

    // The handler of a Changed reads the new value, and a change a handler makes is a change of its own.
    [TestMethod]
    public void ATextsChanged_IsRaisedWithTheNewText_OncePerChange_AndNoneForTheSameText()
    {
        var (seen, same) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text").Set(P.Text, "abc");
            var (window, sink) = ControlHost.Show(new RDFormsTextBox(instance));
            var heard = new List<string>();
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name == "Changed")
                    heard.Add(instance.Get(P.Text));
            };
            instance.Set(P.Text, "abcd");
            instance.Set(P.Text, "abcd");
            instance.Set(P.Text, "x");
            window.Close();
            return (heard, heard.Count);
        });

        CollectionAssert.AreEqual(new[] { "abcd", "x" }, seen);
        Assert.AreEqual(2, same);
    }

    // SelText replaces the selection: Changed where the text changes, and none where it is the text it replaces.
    [TestMethod]
    [DataRow("abc", 1, 1, "b", 0)]
    [DataRow("abc", 1, 1, "x", 1)]
    [DataRow("abc", 1, 0, "", 0)]
    [DataRow("abc", 0, 3, "", 1)]
    public void ASelText_RaisesChangedWhereTheTextChanges_AndNoneWhereItDoesNot(string text, int start, int length, string selText, int expected)
    {
        var raised = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.TextBox, "Text").Set(P.Text, text);
            var (window, sink) = ControlHost.Show(new RDFormsTextBox(instance));
            instance.Set(P.SelStart, start).Set(P.SelLength, length);
            sink.Raised.Clear();
            instance.Set(P.SelText, selText);
            var count = sink.Raised.Count(e => e == "Text.Changed");
            window.Close();
            return count;
        });

        Assert.AreEqual(expected, raised);
    }
}
