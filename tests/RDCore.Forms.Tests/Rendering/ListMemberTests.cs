using Avalonia.Headless;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using static RDCore.Forms.Tests.Model.TestPictures;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A ListBox's and a ComboBox's list members, as a program's code calls them on the form's window: AddItem, RemoveItem, Clear, List,
// ItemData, ItemIcon, Selected, SelectedIndex, ItemCount, NewIndex, SelCount and Text. The errors are VB6's, as lists.md gives them; List
// outside the items and List assigned are RDForms' rules, and ItemIcon is an RD-VBA addition.
[TestClass]
public sealed class ListMemberTests
{
    private const string ListBox = "RDForms.ListBox";
    private const string ComboBox = "RDForms.ComboBox";

    // A shown form with one list of the class, holding the items, and the window that shows it.
    private static (RDFormsFormWindow Window, ComponentInstance List, RecordingSink Sink) Open(string type, params string[] items) =>
        Open(ComponentClasses.All.Single(c => c.TypeName == type), null, items);

    private static (RDFormsFormWindow Window, ComponentInstance List, RecordingSink Sink) Open(ComponentClass type, DropDownStyle? style, string[] items)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        var list = new ComponentInstance(type, "List1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 120d).Set(P.Height, 90d)
            .SetItems(items);
        if (style is { } chosen)
            list.Set(P.DropDownStyle, chosen);
        list.SetContainer(root);
        var sink = new RecordingSink();
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        return (window, list, sink);
    }

    private static FormValue S(string text) => FormValue.FromString(text);

    private static FormValue I(int value) => FormValue.FromInteger((short)value);

    private static FormValue Get(RDFormsFormWindow window, ComponentInstance list, MethodDefinition member, params FormValue?[] arguments) =>
        window.Invoke(list, member, arguments, CodeUnit.VB6);

    private static void Call(RDFormsFormWindow window, ComponentInstance list, MethodDefinition member, params FormValue?[] arguments) =>
        window.Invoke(list, member, arguments, CodeUnit.VB6);

    // The items as List(0) to List(ItemCount - 1) read them.
    private static string Items(RDFormsFormWindow window, ComponentInstance list)
    {
        var count = Get(window, list, M.ItemCount).AsLong();
        return string.Join(", ", Enumerable.Range(0, count).Select(i => Get(window, list, M.List, I(i)).AsString()));
    }

    // The error a call answers with, and its description, or 0.
    private static (int Number, string Description) ErrorOf(Action call)
    {
        try
        {
            call();
            return (0, "");
        }
        catch (FormErrorException e)
        {
            return (e.Error.Number, e.Error.Description);
        }
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AddItem_AddsAtTheEnd_OrAtItsIndex_AndNewIndexIsWhereTheItemWent(string type)
    {
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(type);
            List<string> result = [$"{Get(window, list, M.NewIndex).AsInteger()}"];
            Call(window, list, M.AddItem, S("Human"));
            Call(window, list, M.AddItem, S("Merciless AI"));
            result.Add($"{Items(window, list)} | {Get(window, list, M.NewIndex).AsInteger()}");
            Call(window, list, M.AddItem, S("Random AI"), I(0));
            result.Add($"{Items(window, list)} | {Get(window, list, M.NewIndex).AsInteger()} | {Get(window, list, M.ItemData, I(0)).AsLong()}");
            window.Close();
            return result;
        });

        Expect.Lines(["-1", "Human, Merciless AI | 1", "Random AI, Human, Merciless AI | 0 | 0"], lines);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void RemoveItemAndClear_RemoveItems_AndLeaveNoNewIndex(string type)
    {
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(type);
            Call(window, list, M.AddItem, S("a"));
            Call(window, list, M.AddItem, S("b"));
            Call(window, list, M.AddItem, S("c"));
            Call(window, list, M.RemoveItem, I(1));
            List<string> result = [$"{Items(window, list)} | {Get(window, list, M.NewIndex).AsInteger()}"];
            Call(window, list, M.AddItem, S("d"));
            Call(window, list, M.Clear);
            result.Add($"{Get(window, list, M.ItemCount).AsLong()} | {Get(window, list, M.NewIndex).AsInteger()} | {list.Get(P.Items).Count}");
            window.Close();
            return result;
        });

        Expect.Lines(["a, c | -1", "0 | -1 | 0"], lines);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AnIndexOutsideTheItems_Is5ForAddItemAndRemoveItem_381ForItemData_AndListReadsEmpty(string type)
    {
        var (add, remove, data, dataSet, list, none) = UI.Run(() =>
        {
            var (window, component, _) = Open(type, "one", "two");
            var result = (ErrorOf(() => Call(window, component, M.AddItem, S("x"), I(3))).Number,
                ErrorOf(() => Call(window, component, M.RemoveItem, I(2))).Number,
                ErrorOf(() => Get(window, component, M.ItemData, I(-1))).Number,
                ErrorOf(() => window.Assign(component, M.ItemData, [I(2)], FormValue.FromLong(7))).Number,
                Get(window, component, M.List, I(2)).AsString(),
                Get(window, component, M.List, I(-1)).AsString());
            window.Close();
            return result;
        });

        Assert.AreEqual(5, add);
        Assert.AreEqual(5, remove);
        Assert.AreEqual(381, data);
        Assert.AreEqual(381, dataSet);
        Assert.AreEqual("", list);
        Assert.AreEqual("", none);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ItemData_IsTheLongOfEachItem_AndFollowsItsItem(string type)
    {
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(type);
            Call(window, list, M.AddItem, S("a"));
            window.Assign(list, M.ItemData, [I(0)], FormValue.FromLong(100000));
            Call(window, list, M.AddItem, S("b"), I(0));
            var result = $"{Get(window, list, M.ItemData, I(0)).AsLong()}, {Get(window, list, M.ItemData, I(1)).AsLong()}";
            window.Close();
            return result;
        });

        Assert.AreEqual("0, 100000", lines);
    }

    // What ItemIcon(0) to ItemIcon(ItemCount - 1) read: "gif" for the picture, "-" for Nothing.
    private static string Icons(RDFormsFormWindow window, ComponentInstance list, byte[] gif) =>
        string.Join(", ", Enumerable.Range(0, Get(window, list, M.ItemCount).AsLong()).Select(i => Get(window, list, M.ItemIcon, I(i)) switch
        {
            { Kind: FormValueKind.Object, ClrValue: null } => "-",
            { Kind: FormValueKind.Object, ClrValue: var picture } when ReferenceEquals(picture, gif) => "gif",
            var other => $"{other.Kind} {other.ClrValue}",
        }));

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ItemIcon_IsThePictureOfEachItem_AndFollowsItsItem_ThroughAddItemRemoveItemAndClear(string type)
    {
        var gif = Gif1x1;
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(type, "a", "b");
            window.Assign(list, M.ItemIcon, [I(1)], FormValue.FromObject(gif));
            var result = new List<string> { Icons(window, list, gif) };
            Call(window, list, M.AddItem, S("x"), I(0));
            result.Add(Icons(window, list, gif));
            Call(window, list, M.RemoveItem, I(1));
            result.Add(Icons(window, list, gif));
            window.Assign(list, M.ItemIcon, [I(1)], FormValue.Nothing);
            result.Add(Icons(window, list, gif));
            window.Assign(list, M.ItemIcon, [I(0)], FormValue.FromObject(gif));
            Call(window, list, M.Clear);
            Call(window, list, M.AddItem, S("y"));
            result.Add(Icons(window, list, gif));
            window.Close();
            return result;
        });

        CollectionAssert.AreEqual(new[] { "-, gif", "-, -, gif", "-, gif", "-, -", "-" }, lines);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ItemIcon_OutsideTheItemsIs381_AValueThatIsNoPictureIs13_AndAPictureTheInspectionRefusesIs481(string type)
    {
        var (read, assigned, text, number, refused) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, "a");
            var result = (ErrorOf(() => Get(window, list, M.ItemIcon, I(1))).Number,
                ErrorOf(() => window.Assign(list, M.ItemIcon, [I(1)], FormValue.FromObject(Gif1x1))).Number,
                ErrorOf(() => window.Assign(list, M.ItemIcon, [I(0)], S("a.gif"))).Number,
                ErrorOf(() => window.Assign(list, M.ItemIcon, [I(0)], FormValue.FromLong(1))).Number,
                ErrorOf(() => window.Assign(list, M.ItemIcon, [I(0)], FormValue.FromObject(Hex("89504E47")))).Number);
            window.Close();
            return result;
        });

        Assert.AreEqual(381, read);
        Assert.AreEqual(381, assigned);
        Assert.AreEqual(13, text);
        Assert.AreEqual(13, number);
        Assert.AreEqual(481, refused);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AssigningList_ChangesTheItemsText_AndKeepsItsDataAndSelection_RaisingChangeForACombosOwnText(string type)
    {
        var (lines, raised) = UI.Run(() =>
        {
            var (window, list, sink) = Open(type, "one", "two");
            window.Assign(list, M.ItemData, [I(1)], FormValue.FromLong(42));
            window.Assign(list, M.SelectedIndex, [], I(1));
            sink.Raised.Clear();
            window.Assign(list, M.List, [I(1)], S("TWO"));
            var result = $"{Items(window, list)} | {Get(window, list, M.ItemData, I(1)).AsLong()} | {Get(window, list, M.SelectedIndex).AsLong()} | "
                + string.Join(", ", list.ItemTexts());
            var outside = ErrorOf(() => window.Assign(list, M.List, [I(2)], S("three"))).Number;
            window.Close();
            return ($"{result} | {outside}", sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)).ToList());
        });

        Assert.AreEqual("one, TWO | 42 | 1 | one, TWO | 381", lines);
        Expect.Lines(type == ComboBox ? ["List1.Changed"] : [], raised);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AssigningList_KeepsTheItemsIcon_AndNewIndex(string type)
    {
        var (icons, newIndex) = UI.Run(() =>
        {
            var (window, list, _) = Open(type);
            Call(window, list, M.AddItem, S("one"));
            Call(window, list, M.AddItem, S("two"));
            var icon = PictureControlTests.Png(16, 16, [.. Enumerable.Repeat(0xFFFF0000u, 256)]);
            list.Set(P.Items, [new("one"), new("two") { Icon = icon }]);
            window.Assign(list, M.List, [I(1)], S("TWO"));
            var result = (list.ItemIcons() is [null, var kept] && ReferenceEquals(kept, icon), Get(window, list, M.NewIndex).AsInteger());
            window.Close();
            return result;
        });

        Assert.IsTrue(icons, "the item keeps its icon");
        Assert.AreEqual(1, newIndex);
    }

    [TestMethod]
    public void AssigningTheSelectedItemsList_PutsItsTextInADropdownCombosEditBox_AsADropdownListsText()
    {
        var (dropdown, list) = UI.Run(() =>
        {
            string TextAfter(DropDownStyle style)
            {
                var (window, combo, _) = Open(ComponentClasses.ComboBox, style, ["one", "two"]);
                window.Assign(combo, M.SelectedIndex, [], I(1));
                window.Assign(combo, M.List, [I(1)], S("TWO"));
                var text = $"{Get(window, combo, M.ListValue).AsString()} | {Get(window, combo, M.SelectedIndex).AsLong()}"
                    + (style == DropDownStyle.DropdownCombo ? $" | {combo.Get(P.TextValue)}" : "");
                window.Close();
                return text;
            }

            return (TextAfter(DropDownStyle.DropdownCombo), TextAfter(DropDownStyle.DropdownList));
        });

        Assert.AreEqual("TWO | 1 | TWO", dropdown);
        Assert.AreEqual("TWO | 1", list);
    }

    [TestMethod]
    public void AssigningList_OnAMultiSelectListBox_KeepsItsSelectionAndItsFocus()
    {
        var lines = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var list = new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 120d).Set(P.Height, 90d)
                .SetItems(["a", "b", "c"]).Set(P.SelectionMode, SelectionMode.Multiple);
            list.SetContainer(root);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(window, new RecordingSink());
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.Assign(list, M.Selected, [I(0)], FormValue.FromBoolean(true));
            window.Assign(list, M.Selected, [I(2)], FormValue.FromBoolean(true));
            window.Assign(list, M.SelectedIndex, [], I(1));
            window.Assign(list, M.List, [I(2)], S("C"));
            window.Assign(list, M.List, [I(1)], S("B"));
            var result = $"{Items(window, list)} | {string.Join(", ", Enumerable.Range(0, 3).Select(i => Get(window, list, M.Selected, I(i)).AsBoolean()))} | "
                + $"{Get(window, list, M.SelCount).AsInteger()} | {Get(window, list, M.SelectedIndex).AsLong()}";
            window.Close();
            return result;
        });

        Assert.AreEqual("a, B, C | True, False, True | 2 | 1", lines);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void NewIndex_IsMinus1_AfterTheComponentsListIsReplaced(string type)
    {
        var newIndex = UI.Run(() =>
        {
            var (window, list, _) = Open(type);
            Call(window, list, M.AddItem, S("one"));
            list.SetItems(["x", "y"]);
            var result = Get(window, list, M.NewIndex).AsInteger();
            window.Close();
            return result;
        });

        Assert.AreEqual(-1, newIndex);
    }

    [TestMethod]
    public void AssigningValue_SelectsAListBoxsItem_AndIsADropdownCombosEditText()
    {
        var (listBox, combo) = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, "Human", "Merciless AI");
            window.Assign(list, M.ListValue, [], S("merciless ai"));
            var listResult = $"{Get(window, list, M.SelectedIndex).AsLong()} | {Get(window, list, M.ListValue).AsString()}";
            window.Close();

            var (comboWindow, dropdown, _) = Open(ComponentClasses.ComboBox, DropDownStyle.DropdownCombo, ["Human", "Merciless AI"]);
            comboWindow.Assign(dropdown, M.ListValue, [], S("Someone"));
            var comboResult = $"{Get(comboWindow, dropdown, M.SelectedIndex).AsLong()} | {Get(comboWindow, dropdown, M.ListValue).AsString()} | {dropdown.Get(P.TextValue)}";
            comboWindow.Close();
            return (listResult, comboResult);
        });

        Assert.AreEqual("1 | Merciless AI", listBox);
        Assert.AreEqual("-1 | Someone | Someone", combo);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void SelectedIndex_SelectsAnItem_RaisingClickWhenItMoves_And380OutsideMinus1ToItemCountMinus1(string type)
    {
        var (lines, raised) = UI.Run(() =>
        {
            var (window, list, sink) = Open(type, "Human", "Merciless AI");
            List<string> result = [$"{Get(window, list, M.SelectedIndex).AsLong()}"];
            window.Assign(list, M.SelectedIndex, [], I(1));
            window.Assign(list, M.SelectedIndex, [], I(1));
            result.Add($"{Get(window, list, M.SelectedIndex).AsLong()} | {Get(window, list, M.ListValue).AsString()}");
            result.Add($"{ErrorOf(() => window.Assign(list, M.SelectedIndex, [], I(2))).Number}, {ErrorOf(() => window.Assign(list, M.SelectedIndex, [], I(-2))).Number}");
            window.Assign(list, M.SelectedIndex, [], I(-1));
            result.Add($"{Get(window, list, M.SelectedIndex).AsLong()}");
            window.Close();
            return (result, sink.Raised.Where(e => e.EndsWith(".Click", StringComparison.Ordinal)).ToList());
        });

        Expect.Lines(["-1", "1 | Merciless AI", "380, 380", "-1"], lines);
        Expect.Lines(["List1.Click", "List1.Click"], raised);
    }

    [TestMethod]
    public void ADropdownListsText_IsItsSelectedItem_AndAssigningItSelectsTheItem_Or383()
    {
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(ComponentClasses.ComboBox, DropDownStyle.DropdownList, ["Human", "Merciless AI"]);
            window.Assign(list, M.SelectedIndex, [], I(1));
            List<string> result = [Get(window, list, M.ListValue).AsString()];
            window.Assign(list, M.ListValue, [], S("human"));
            result.Add($"{Get(window, list, M.SelectedIndex).AsLong()} | {Get(window, list, M.ListValue).AsString()}");
            var (number, description) = ErrorOf(() => window.Assign(list, M.ListValue, [], S("nobody")));
            result.Add($"{number} {description}");
            window.Close();
            return result;
        });

        Expect.Lines(["Merciless AI", "0 | Human", $"383 {FormError.PropertyIsReadOnly("Value").Description}"], lines);
    }

    [TestMethod]
    [DataRow(ListBox, "ItemCount")]
    [DataRow(ListBox, "NewIndex")]
    [DataRow(ListBox, "SelCount")]
    [DataRow(ComboBox, "ItemCount")]
    [DataRow(ComboBox, "NewIndex")]
    public void AReadOnlyListProperty_Is383WithItsName_AndAValueOfTheWrongType13First(string type, string name)
    {
        var (assigned, wrongType) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, "one");
            var member = list.Class.Method(name)!;
            var result = (ErrorOf(() => window.Assign(list, member, [], I(0))), ErrorOf(() => window.Assign(list, member, [], S("x"))).Number);
            window.Close();
            return result;
        });

        Assert.AreEqual((383, FormError.PropertyIsReadOnly(name).Description), assigned);
        Assert.AreEqual(13, wrongType);
    }

    // Past an Integer's range, a Long property is still refused as read-only, and an Integer one as too large.
    [TestMethod]
    [DataRow(ListBox, "ItemCount", 383)]
    [DataRow(ComboBox, "ItemCount", 383)]
    [DataRow(ListBox, "NewIndex", 6)]
    [DataRow(ListBox, "SelCount", 6)]
    public void AReadOnlyListProperty_CoercesTheValueToItsOwnType(string type, string name, int error)
    {
        var assigned = UI.Run(() =>
        {
            var (window, list, _) = Open(type, "one");
            var number = ErrorOf(() => window.Assign(list, list.Class.Method(name)!, [], FormValue.FromLong(40000))).Number;
            window.Close();
            return number;
        });

        Assert.AreEqual(error, assigned);
    }

    [TestMethod]
    public void AListBoxsSelected_ReadsAndSetsAnItemsSelection_AndSelCountCountsThem()
    {
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, "one", "two");
            List<string> result = [$"{Get(window, list, M.Selected, I(1)).AsBoolean()} | {Get(window, list, M.SelCount).AsInteger()}"];
            window.Assign(list, M.Selected, [I(1)], FormValue.FromBoolean(true));
            result.Add($"{Get(window, list, M.Selected, I(1)).AsBoolean()} | {Get(window, list, M.SelCount).AsInteger()} | {Get(window, list, M.SelectedIndex).AsLong()}");
            result.Add($"{ErrorOf(() => Get(window, list, M.Selected, I(2))).Number}");
            window.Close();
            return result;
        });

        Expect.Lines(["False | 0", "True | 1 | 1", "381"], lines);
    }

    [TestMethod]
    public void AComboBox_HasNoSelectedAndNoSelCount_AndAListHasNoColumn()
    {
        Assert.IsNull(ComponentClasses.ComboBox.Method("Selected"));
        Assert.IsNull(ComponentClasses.ComboBox.Method("SelCount"));
        // Column is an MSForms list's. VB6's lists and RDForms' have no member of that name, and a program's call is 438.
        foreach (var list in new[] { ComponentClasses.ListBox, ComponentClasses.ComboBox })
        {
            Assert.IsNull(list.Method("Column"));
            Assert.IsNull(list.Property("Column"));
        }
    }

    // As measured with VB6: TopIndex takes 0 to ItemCount - 1, an Integer.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ATopIndex_IsAssignedAndRead_AndOutsideTheItemsIs380_AndNullIs94(string type)
    {
        var lines = UI.Run(() =>
        {
            var (window, list, sink) = Open(type, [.. Enumerable.Range(0, 30).Select(i => $"item{i:00}")]);
            sink.Raised.Clear();
            window.Assign(list, M.TopIndex, [], I(5));
            List<string> result = [$"{Get(window, list, M.TopIndex).AsInteger()} | {string.Join(", ", sink.Raised)}"];
            result.Add($"{ErrorOf(() => window.Assign(list, M.TopIndex, [], I(30))).Number}");
            result.Add($"{ErrorOf(() => window.Assign(list, M.TopIndex, [], I(-1))).Number}");
            result.Add($"{ErrorOf(() => window.Assign(list, M.TopIndex, [], FormValue.Null)).Number}");
            result.Add($"{Get(window, list, M.TopIndex).AsInteger()}");
            window.Close();
            return result;
        });

        Expect.Lines(["5 | List1.Scroll", "380", "380", "94", "5"], lines);
    }

    [TestMethod]
    public void List_WithoutItsIndex_Is449_AndWithTwo450()
    {
        var (none, two) = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, "one");
            var result = (ErrorOf(() => Get(window, list, M.List)).Number, ErrorOf(() => Get(window, list, M.List, I(0), I(0))).Number);
            window.Close();
            return result;
        });

        Assert.AreEqual(449, none);
        Assert.AreEqual(450, two);
    }

    [TestMethod]
    public void AnIndex_IsAnInteger_RoundedHalfToEven_AndNullIs94()
    {
        var (rounded, ofNull, overflow) = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, "zero", "one", "two");
            var result = (Get(window, list, M.List, FormValue.FromDouble(1.5)).AsString(),
                ErrorOf(() => Get(window, list, M.List, FormValue.Null)).Number,
                ErrorOf(() => Get(window, list, M.List, FormValue.FromLong(40000))).Number);
            window.Close();
            return result;
        });

        Assert.AreEqual("two", rounded);
        Assert.AreEqual(94, ofNull);
        Assert.AreEqual(6, overflow);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AListAddedAtRunTime_TakesTheListMembers_AsADesignedOneDoes(string type)
    {
        var lines = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var form = new FormDefinition(root);
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(window, new RecordingSink());
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var list = form.AddControl(type, "cboPlayer");
            Dispatcher.UIThread.RunJobs();
            Call(window, list, M.AddItem, S("Human"));
            Call(window, list, M.AddItem, S("Merciless AI"));
            window.Assign(list, M.SelectedIndex, [], I(1));
            var result = $"{Get(window, list, M.ItemCount).AsLong()} | {Get(window, list, M.SelectedIndex).AsLong()} | {Get(window, list, M.ListValue).AsString()}";
            window.Close();
            return result;
        });

        Assert.AreEqual("2 | 1 | Merciless AI", lines);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AListsSelectedIndexAndItemCount_AreLongs_AndListIndexAndListCountAreNoMember(string type)
    {
        var (kinds, old, past, ofNull) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, "one");
            var result = ((Get(window, list, M.SelectedIndex).Kind, Get(window, list, M.ItemCount).Kind),
                (list.Class.Method("ListIndex"), list.Class.Method("ListCount")),
                // past an Integer's range, and still the index's own error
                ErrorOf(() => window.Assign(list, M.SelectedIndex, [], FormValue.FromLong(40000))).Number,
                ErrorOf(() => window.Assign(list, M.SelectedIndex, [], FormValue.Null)).Number);
            window.Close();
            return result;
        });

        Assert.AreEqual((FormValueKind.Long, FormValueKind.Long), kinds);
        Assert.AreEqual((null, null), old);
        Assert.AreEqual(380, past);
        Assert.AreEqual(94, ofNull);
    }
}
