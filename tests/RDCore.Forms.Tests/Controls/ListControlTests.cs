using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

[TestClass]
public sealed class ListControlTests
{
    private static ComponentInstance List(string name, params string[] items) =>
        new ComponentInstance(ComponentClasses.ListBox, name).SetItems(items);

    [TestMethod]
    public void AListBoxsListIndexFromCode_RaisesChangeThenClick_WhenItMoves_AndNoneWhenSetAgain()
    {
        var (index, text, raised) = UI.Run(() =>
        {
            var list = new RDFormsListBox(List("List1", "one", "two", "three"));
            var (window, sink) = ControlHost.Show(list);
            list.ListIndex = 1;
            list.ListIndex = 1;
            window.Close();
            return (list.ListIndex, list.Text, sink.Raised);
        });

        Assert.AreEqual(1, index);
        Assert.AreEqual("two", text);
        Expect.Lines(new[] { "List1.Changed", "List1.SelectionChanged", "List1.Click" }, raised);
    }

    [TestMethod]
    [DataRow("ListBox", true, "ant/3, Bee/1/k, bee/2, cat", DisplayName = "a sorted ListBox")]
    [DataRow("ComboBox", true, "ant/3, Bee/1/k, bee/2, cat", DisplayName = "a sorted ComboBox")]
    [DataRow("ListBox", false, "cat, Bee/1/k, bee/2, ant/3", DisplayName = "one that is not sorted")]
    public void TheItemsOfASortedListsFile_GoInOrder_EachWithWhatItHas(string className, bool isSorted, string expected)
    {
        var form = FormXaml.Read($"""
            <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="F"><{className} Name="L" Sorted="{isSorted}"><{className}.Items>
              <ListItem Text="cat" /><ListItem Text="Bee" Value="1" Name="k" /><ListItem Text="bee" Value="2" /><ListItem Text="ant" Value="3" />
            </{className}.Items></{className}></Form>
            """).Form!;

        var items = UI.Run(() => new RDFormsFormView(form).Form.Find("L")!.Get(P.Items));

        Assert.AreEqual(expected, string.Join(", ", items.Select(item =>
            item.Text + (item.HasOwnValue ? $"/{item.Value.AsLong()}" : "") + (item.Name.Length > 0 ? $"/{item.Name}" : ""))));
    }

    // A press on an item, held over the next two, and released: VB6 selects at the press and as the pointer reaches each item, and raises
    // one Click, at the release (lists.md). An RDForms form hears each selection, then the Click; a VB6 form that is not ported, the Click
    // alone, once.
    [TestMethod]
    public void APressDraggedOverThreeItems_IsThreeSelections_AndOneClick_ForAVisualBasicForm()
    {
        var (raised, own, legacy) = UI.Run(() =>
        {
            var list = new RDFormsListBox(List("List1", "one", "two", "three", "four"));
            var (window, sink) = ControlHost.Show((list, new Rect(10, 5, 160, 140)));
            var own = new List<string>();
            var legacy = new List<string>();
            sink.Handler = (source, definition, _) =>
            {
                if (source.Class.Events.Any(declared => declared.Name == definition.Name))
                    own.Add(definition.Name);
                if (FormsPortMap.VB6.LegacyNameOf(source, definition) is { } name)
                    legacy.Add(name);
            };
            Point At(int index) => list.ContainerFromIndex(index)!.TranslatePoint(new Point(4, 4), window)!.Value;
            window.MouseDown(At(0), MouseButton.Left);
            window.MouseMove(At(1), RawInputModifiers.LeftMouseButton);
            window.MouseMove(At(2), RawInputModifiers.LeftMouseButton);
            window.MouseUp(At(2), MouseButton.Left);
            window.Close();
            string[] values = ["Changed", "SelectionChanged", "Click", "Change"];
            return (sink.Raised.Where(e => values.Any(value => e == $"List1.{value}")).ToList(), own.Where(values.Contains).ToList(),
                legacy.Where(values.Contains).ToList());
        });

        Expect.Lines(["List1.Changed", "List1.SelectionChanged", "List1.Changed", "List1.SelectionChanged", "List1.Changed",
            "List1.SelectionChanged", "List1.Click"], raised);
        Expect.Lines(["Changed", "SelectionChanged", "Changed", "SelectionChanged", "Changed", "SelectionChanged", "Click"], own);
        Expect.Lines(["Click"], legacy);
    }

    // A press on the item that is already selected changes nothing, and raises Click alone, at the release: the handler of a ported
    // List1_Click runs for every click on an item. A press on another item selects it first, so that Click reads the new ListIndex.
    [TestMethod]
    public void APressOnAnItem_RaisesClick_AfterItsSelection_AndOnTheSelectedItemClickAlone()
    {
        var (onSelected, onAnother, legacy, index) = UI.Run(() =>
        {
            var list = new RDFormsListBox(List("List1", "one", "two", "three"));
            var (window, sink) = ControlHost.Show((list, new Rect(10, 5, 160, 140)));
            var own = new List<string>();
            var legacy = new List<string>();
            var indexAtClick = -2;
            sink.Handler = (source, definition, _) =>
            {
                if (source.Class.Events.Any(declared => declared.Name == definition.Name))
                    own.Add(definition.Name);
                if (FormsPortMap.VB6.LegacyNameOf(source, definition) is { } name)
                    legacy.Add(name);
                if (definition.Name == "Click")
                    indexAtClick = list.ListIndex;
            };
            Point At(int item) => list.ContainerFromIndex(item)!.TranslatePoint(new Point(4, 4), window)!.Value;
            string[] values = ["Changed", "SelectionChanged", "Click"];
            list.ListIndex = 1;
            own.Clear();
            legacy.Clear();
            window.MouseDown(At(1), MouseButton.Left);
            window.MouseUp(At(1), MouseButton.Left);
            var onSelected = own.Where(values.Contains).ToList();
            own.Clear();
            window.MouseDown(At(2), MouseButton.Left);
            window.MouseUp(At(2), MouseButton.Left);
            var onAnother = own.Where(values.Contains).ToList();
            window.Close();
            return (onSelected, onAnother, legacy.Where(name => name is "Click" or "Change").ToList(), indexAtClick);
        });

        Expect.Lines(["Click"], onSelected);
        Expect.Lines(["Changed", "SelectionChanged", "Click"], onAnother);
        Expect.Lines(["Click", "Click"], legacy);
        Assert.AreEqual(2, index);
    }

    [TestMethod]
    public void AListIndexOutsideTheItems_Is380_AndASelectedIndexOutsideThem381()
    {
        var (listIndex, selected) = UI.Run(() =>
        {
            var list = new RDFormsListBox(List("List1", "one"));
            return (Assert.ThrowsExactly<FormErrorException>(() => list.ListIndex = 1).Error.Number,
                Assert.ThrowsExactly<FormErrorException>(() => list.GetSelected(-1)).Error.Number);
        });

        Assert.AreEqual(380, listIndex);
        Assert.AreEqual(381, selected);
    }

    [TestMethod]
    public void AddItemAndRemoveItem_ChangeTheComponentsList_AndKeepTheSelectionOnItsItem()
    {
        var (items, text) = UI.Run(() =>
        {
            var instance = List("List1", "b", "c");
            var list = new RDFormsListBox(instance);
            var (window, _) = ControlHost.Show(list);
            list.ListIndex = 0;
            list.AddItem("a", 0);
            list.AddItem("d");
            list.RemoveItem(3);
            window.Close();
            return (instance.ItemTexts(), list.Text);
        });

        Expect.Lines(new[] { "a", "b", "c" }, items.ToArray());
        Assert.AreEqual("b", text);
    }

    // As measured with VB6: a Sorted list puts an item given no index in order, and one given an index there, out of order. The selected
    // item keeps the selection as items go in before it, with no Click, and each item keeps its ItemData.
    [TestMethod]
    [DataRow(false, DisplayName = "ListBox")]
    [DataRow(true, DisplayName = "ComboBox")]
    public void ASortedListsAddItem_PutsTheItemInOrder_OrAtTheIndexGiven(bool combo)
    {
        var (items, newIndexes, selected, data, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(combo ? ComponentClasses.ComboBox : ComponentClasses.ListBox, "List1").Set(P.Sorted, true);
            var comboBox = combo ? new RDFormsComboBox(instance) : null;
            var listBox = combo ? null : new RDFormsListBox(instance);
            var (window, sink) = ControlHost.Show(comboBox ?? (global::Avalonia.Controls.Control)listBox!);
            var indexes = new List<int>();
            void Add(string item, int? index = null)
            {
                if (comboBox is not null) comboBox.AddItem(item, index); else listBox!.AddItem(item, index);
                indexes.Add(comboBox?.NewIndex ?? listBox!.NewIndex);
            }

            Add("zebra");
            Add("Apple");
            Add("mango");
            instance.Set(P.Items, [.. instance.Get(P.Items).Select((item, index) => item with { Value = FormValue.FromLong(index + 1) })]);
            if (comboBox is not null) comboBox.ListIndex = 2; else listBox!.ListIndex = 2;
            var selectedAt = sink.Raised.Count;
            Add("banana");
            Add("aaa", 4);
            var raisedByAddItem = sink.Raised.Skip(selectedAt).ToArray();
            window.Close();
            return (instance.ItemTexts(), indexes, comboBox?.ListIndex ?? listBox!.ListIndex, instance.ItemDatas(), raisedByAddItem);
        });

        Expect.Lines(new[] { "Apple", "banana", "mango", "zebra", "aaa" }, items.ToArray());
        CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 4 }, newIndexes);
        Assert.AreEqual(3, selected);
        CollectionAssert.AreEqual(new[] { 1, 0, 2, 3, 0 }, data.ToArray());
        Assert.IsEmpty(raised);
    }

    [TestMethod]
    public void AddItemPastTheEnd_Is5()
    {
        var number = UI.Run(() => Assert.ThrowsExactly<FormErrorException>(() => new RDFormsListBox(List("List1", "a")).AddItem("x", 2)).Error.Number);

        Assert.AreEqual(5, number);
    }

    [TestMethod]
    public void AMultiSelectListsSelected_AddsAnItem_AndMovesTheFocusToIt()
    {
        var (count, index, raised) = UI.Run(() =>
        {
            var list = new RDFormsListBox(List("List1", "a", "b", "c").Set(P.SelectionMode, SelectionMode.Multiple));
            var (window, sink) = ControlHost.Show(list);
            list.SetSelected(2, true);
            list.SetSelected(0, true);
            list.SetSelected(0, true);
            window.Close();
            return (list.SelCount, list.ListIndex, sink.Raised.Count(e => e is "List1.Changed" or "List1.Click"));
        });

        Assert.AreEqual(2, count);
        Assert.AreEqual(0, index);
        Assert.AreEqual(4, raised);
    }

    [TestMethod]
    public void ADropdownListsText_SelectsTheItemWithoutRegardToCase_AndAnyOtherTextIs383()
    {
        var (index, raised, error) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ComboBox, "Combo1").SetItems(["Red", "Green"]).Set(P.DropDownStyle, DropDownStyle.DropdownList);
            var combo = new RDFormsComboBox(instance);
            var (window, sink) = ControlHost.Show(combo);
            combo.SetText("green");
            combo.SetText("green");
            var error = Assert.ThrowsExactly<FormErrorException>(() => combo.SetText("blue")).Error;
            window.Close();
            return (combo.ListIndex, sink.Raised, error);
        });

        Assert.AreEqual(1, index);
        Expect.Lines(new[] { "Combo1.Changed", "Combo1.SelectionChanged", "Combo1.Click", "Combo1.Click" }, raised);
        Assert.AreEqual(FormError.PropertyIsReadOnly("Value"), error);
    }

    [TestMethod]
    public void ADropdownCombosText_FromCode_RaisesChange_AndSelectsNoItem_EvenAnItemsText()
    {
        var (text, index, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ComboBox, "Combo1").SetItems(["Red", "Green"]);
            var combo = new RDFormsComboBox(instance);
            var (window, sink) = ControlHost.Show(combo);
            combo.SetText("Red");
            combo.SetText("Red");
            window.Close();
            return (instance.Get(P.TextValue), combo.ListIndex, sink.Raised);
        });

        Assert.AreEqual("Red", text);
        Assert.AreEqual(-1, index);
        Expect.Lines(new[] { "Combo1.Changed" }, raised);
    }

    [TestMethod]
    public void TheFactory_MakesTheControlOfEachIntrinsicClass_AndNoneForAMenu()
    {
        var made = UI.Run(() => new[]
        {
            ComponentClasses.CommandButton, ComponentClasses.TextBox, ComponentClasses.Label, ComponentClasses.Frame, ComponentClasses.CheckBox, ComponentClasses.OptionButton,
            ComponentClasses.ListBox, ComponentClasses.ComboBox, ComponentClasses.PictureBox, ComponentClasses.Image, ComponentClasses.Timer, ComponentClasses.ScrollBar,
            ComponentClasses.Shape, ComponentClasses.Line, ComponentClasses.DriveListBox, ComponentClasses.DirListBox,
            ComponentClasses.FileListBox, ComponentClasses.ProgressBar, ComponentClasses.Menu,
        }.Select(type => RDFormsControls.Create(new ComponentInstance(type, "x"))?.GetType().Name ?? "none").ToArray());

        Expect.Lines(new[]
        {
            "RDFormsCommandButton", "RDFormsTextBox", "RDFormsLabel", "RDFormsFrame", "RDFormsCheckBox", "RDFormsOptionButton",
            "RDFormsListBox", "RDFormsComboBox", "RDFormsPictureBox", "RDFormsImage", "RDFormsTimer", "RDFormsScrollBar",
            "RDFormsShape", "RDFormsLine", "RDFormsDriveListBox", "RDFormsDirListBox", "RDFormsFileListBox", "RDFormsProgressBar", "none",
        }, made);
    }

    [TestMethod]
    public void AControlForAnotherClass_IsRefused()
    {
        UI.Run(() => Assert.ThrowsExactly<ArgumentException>(() => new RDFormsTextBox(new ComponentInstance(ComponentClasses.Label, "Label1"))));
    }

    [TestMethod]
    public void ASystemColour_IsDrawnInTheWindowsPalette_AndAnRgbColourAsItIs()
    {
        Assert.AreEqual(Color.FromRgb(0xF0, 0xF0, 0xF0), FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonFace)));
        Assert.AreEqual(Color.FromRgb(0xFF, 0xFF, 0xE1), FormPalette.ToColor(FormColor.FromSystem(SystemColor.InfoBackground)));
        Assert.AreEqual(Color.FromRgb(1, 2, 3), FormPalette.ToColor(FormColor.FromRgb(1, 2, 3)));
    }

    [TestMethod]
    public void AnImageWithNothingDrawn_TakesThePointerOverItsWholeRectangle()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = ControlHost.Show(new RDFormsImage(new ComponentInstance(ComponentClasses.Image, "Image1")));
            window.MouseDown(new Point(70, 20), MouseButton.Left);
            window.MouseUp(new Point(70, 20), MouseButton.Left);
            window.Close();
            return sink.WithoutMoves;
        });

        Expect.Lines(new[]
        {
            "Image1.MouseDown(Integer 1, Integer 0, Single 60, Single 15)",
            "Image1.MouseUp(Integer 1, Integer 0, Single 60, Single 15)",
            "Image1.Click",
        }, raised);
    }

    [TestMethod]
    public void APictureBoxsBorder_IsSunkenWhen3D_AndOnePixelWhenFlat_AndItHoldsControls()
    {
        var (sunken, flat, container) = UI.Run(() =>
        {
            var sunken = new RDFormsPictureBox(new ComponentInstance(ComponentClasses.PictureBox, "Picture1"));
            var flat = new RDFormsPictureBox(new ComponentInstance(ComponentClasses.PictureBox, "Picture2").Set(P.Appearance, Appearance.Flat));
            return (sunken.Edge, flat.Edge, sunken is IRDFormsContainer && new RDFormsFrame(new ComponentInstance(ComponentClasses.Frame, "Frame1")) is IRDFormsContainer);
        });

        Assert.AreEqual(RDFormsEdgeStyle.Sunken, sunken);
        Assert.AreEqual(RDFormsEdgeStyle.Single, flat);
        Assert.IsTrue(container);
    }

    // A ListBox of a height and IntegralHeight, and a font: the component's Height in twips (15 to a pixel) and the height drawn,
    // after each height given from code, then after the font given from code.
    private static string Heights(int twips, bool integral, int[] fromCode, FormFont? font = null)
    {
        return UI.Run(() =>
        {
            var instance = List("List1", "one", "two", "three").Set(P.IntegralHeight, integral);
            var list = new RDFormsListBox(instance);
            var (window, _) = ControlHost.Show((list, new Rect(10, 5, 120, twips / 15d)));
            var heights = new List<string>();
            void Read()
            {
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                heights.Add($"{Math.Round(instance.Get(P.Height) * 15)}/{list.Bounds.Height}");
            }
            Read();
            foreach (var asked in fromCode)
            {
                instance.Set(P.Height, asked / 15d);
                Read();
            }
            if (font is { } given)
            {
                instance.Set(P.Font, given);
                Read();
            }
            window.Close();
            return string.Join(", ", heights);
        });
    }

    // As measured with VB6 at the default font: rows of 13 pixels in a border of 4, at least one row; whole pixels first.
    [TestMethod]
    [DataRow(500, "450/30")]
    [DataRow(1000, "840/56")]
    [DataRow(1100, "1035/69")]
    [DataRow(1150, "1035/69")]
    [DataRow(1300, "1230/82")]
    [DataRow(200, "255/17")]
    public void AListBoxsHeight_IsWholeRows_WhereIntegralHeightIsTrue(int twips, string expected)
    {
        Assert.AreEqual(expected, Heights(twips, true, []));
    }

    [TestMethod]
    public void AListBoxsHeightFromCode_IsWholeRowsToo_AtLeastOne_AndKeptWhereItRoundsToThem()
    {
        Assert.AreEqual("840/56, 1234/82, 840/56, 1035/69, 255/17, 255/17, 255/17", Heights(1000, true, [1234, 1000, 1150, 300, 100, 0]));
    }

    [TestMethod]
    [DataRow(500, "500/33")]
    [DataRow(1000, "1000/67")]
    [DataRow(1300, "1300/87")]
    public void WithIntegralHeightFalse_AListBox_TakesTheHeightItIsGiven(int twips, string expected)
    {
        Assert.AreEqual(expected, Heights(twips, false, []));
    }

    // MS Sans Serif 12 is drawn at its 16-pixel size, whose rows VB6 makes 20 pixels high: 69 pixels at 8 points are 64 at 12.
    [TestMethod]
    public void AFontFromCode_SnapsAListBoxToItsRows()
    {
        Assert.AreEqual("1035/69, 960/64", Heights(1100, true, [], new FormFont("MS Sans Serif", 12)));
    }

    // As measured with VB6: MS Sans Serif 27 is drawn at its 36-pixel size and 36 at its 48-pixel size, whose rows are 48 and 58
    // pixels high, so 73 pixels hold one row of either.
    [TestMethod]
    [DataRow(27, "1035/69, 780/52")]
    [DataRow(36, "1035/69, 930/62")]
    public void ALargeMSSansSerif_SnapsAListBoxToItsRows(double size, string expected)
    {
        Assert.AreEqual(expected, Heights(1100, true, [], new FormFont("MS Sans Serif", size)));
    }
}
