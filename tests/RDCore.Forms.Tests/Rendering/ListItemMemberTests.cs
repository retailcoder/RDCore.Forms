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

// A ListBox's and a ComboBox's Items, SelectedItem and SelectedValue, as a program's code reads them on the form's window, and what a change to an item
// does to the list that shows it.
[TestClass]
public sealed class ListItemMemberTests
{
    private const string ListBox = "RDForms.ListBox";
    private const string ComboBox = "RDForms.ComboBox";

    // A shown form with one list of the class, holding the items, and the window that shows it.
    private static (RDFormsFormWindow Window, ComponentInstance List, RecordingSink Sink) Open(string type, IReadOnlyList<ListItem> items,
        Action<ComponentInstance>? set = null)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        var list = new ComponentInstance(ComponentClasses.ByTypeName(type)!, "List1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 120d)
            .Set(P.Height, 90d).Set(P.Items, items);
        set?.Invoke(list);
        list.SetContainer(root);
        var sink = new RecordingSink();
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, list, sink);
    }

    private static FormValue Get(RDFormsFormWindow window, ComponentInstance list, MethodDefinition member) =>
        window.Invoke(list, member, [], CodeUnit.VB6);

    private static void Select(RDFormsFormWindow window, ComponentInstance list, int index) =>
        window.Assign(list, M.SelectedIndex, [], FormValue.FromLong(index));

    // SelectedItem's text, or "Nothing".
    private static string Selected(RDFormsFormWindow window, ComponentInstance list)
    {
        var item = Get(window, list, M.SelectedItem);
        Assert.AreEqual(FormValueKind.Object, item.Kind);
        return item.AsObject() is ListItem selected ? selected.Text : "Nothing";
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void SelectedItem_IsTheItemAtSelectedIndex(string type)
    {
        var (texts, same) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, [new("Oak"), new("Pine") { Tag = "evergreen" }]);
            List<string> result = [Selected(window, list)];
            Select(window, list, 1);
            result.Add(Selected(window, list));
            var isItem = ReferenceEquals(Get(window, list, M.SelectedItem).AsObject(), list.Get(P.Items)[1]);
            Select(window, list, -1);
            result.Add(Selected(window, list));
            window.Close();
            return (result, isItem);
        });

        Expect.Lines(["Nothing", "Pine", "Nothing"], texts);
        Assert.IsTrue(same);
    }

    [TestMethod]
    public void SelectedItem_OfAComboWhoseTextIsNoChoice_IsNothing()
    {
        var text = UI.Run(() =>
        {
            var (window, list, _) = Open(ComboBox, [new("Oak"), new("Pine")]);
            Select(window, list, 1);
            window.Assign(list, M.ListValue, [], FormValue.FromString("Oak"));
            var result = Selected(window, list);
            window.Close();
            return result;
        });

        Assert.AreEqual("Nothing", text);
    }

    [TestMethod]
    public void SelectedItem_OfAMultiSelectList_IsTheItemWithTheFocus_SelectedOrNot_AndNothingInAnEmptyList()
    {
        var texts = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, [new("Oak"), new("Pine"), new("Fir")], l => l.Set(P.SelectionMode, SelectionMode.Multiple));
            window.Assign(list, M.Selected, [FormValue.FromInteger(0)], FormValue.FromBoolean(true));
            Select(window, list, 2);
            List<string> result = [Selected(window, list)];
            window.Invoke(list, M.Clear, [], CodeUnit.VB6);
            result.Add(Selected(window, list));
            window.Close();
            return result;
        });

        Expect.Lines(["Fir", "Nothing"], texts);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void Items_AreTheComponentsItems_AsTheyAreAtEachRead(string type)
    {
        var (component, counts) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, [new("Oak")]);
            var items = (ListItems)Get(window, list, M.Items).AsObject()!;
            var before = items.Count;
            window.Invoke(list, M.AddItem, [FormValue.FromString("Pine"), null], CodeUnit.VB6);
            var result = (ReferenceEquals(items.Component, list), $"{before} {items.Count} {items[1].Text}");
            window.Close();
            return result;
        });

        Assert.IsTrue(component);
        Assert.AreEqual("1 2 Pine", counts);
    }

    [TestMethod]
    [DataRow(ListBox, "Items")]
    [DataRow(ListBox, "SelectedItem")]
    [DataRow(ComboBox, "Items")]
    [DataRow(ComboBox, "SelectedItem")]
    public void ItemsAndSelectedItem_Assigned_Are383WhateverTheValue(string type, string name)
    {
        var errors = UI.Run(() =>
        {
            var (window, list, _) = Open(type, [new("Oak")]);
            FormError Assigned(FormValue value) =>
                Assert.ThrowsExactly<FormErrorException>(() => window.Assign(list, list.Class.Method(name)!, [], value)).Error;
            FormError[] result = [Assigned(FormValue.Nothing), Assigned(FormValue.FromString("x")), Assigned(FormValue.FromLong(0))];
            window.Close();
            return result;
        });

        Assert.IsTrue(errors.All(error => error == FormError.PropertyIsReadOnly(name)), string.Join(", ", errors.Select(error => error.Number)));
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AnItemsTagNameValueOrIcon_Changed_KeepsTheSelection_AndRaisesNothing(string type)
    {
        var (state, raised) = UI.Run(() =>
        {
            var (window, list, sink) = Open(type, []);
            foreach (var text in new[] { "Oak", "Pine" })
                window.Invoke(list, M.AddItem, [FormValue.FromString(text), null], CodeUnit.VB6);
            Select(window, list, 1);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            var items = ListItems.Of(list);
            items.Replace(1, items[1] with { Tag = "evergreen" });
            items.Replace(1, items[1] with { Name = "pine" });
            items.Replace(1, items[1] with { Value = FormValue.FromLong(12) });
            items.Replace(0, items[0] with { Icon = Gif1x1 });
            Dispatcher.UIThread.RunJobs();
            var selected = (ListItem)Get(window, list, M.SelectedItem).AsObject()!;
            var icon = window.Invoke(list, M.ItemIcon, [FormValue.FromInteger(0)], CodeUnit.VB6).AsObject();
            var result = $"{Get(window, list, M.SelectedIndex).AsLong()} {selected.Text} {selected.Tag} {selected.Name} "
                + $"{Get(window, list, M.NewIndex).AsInteger()} {ReferenceEquals(icon, Gif1x1)}";
            window.Close();
            return (result, sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)).ToList());
        });

        Assert.AreEqual("1 Pine evergreen pine 1 True", state);
        Assert.IsEmpty(raised);
    }

    [TestMethod]
    public void AMultiSelectListsSelection_StaysAsAnItemTakesATag()
    {
        var selected = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, [new("Oak"), new("Pine"), new("Fir")], l => l.Set(P.SelectionMode, SelectionMode.Extended));
            foreach (var index in new short[] { 0, 2 })
                window.Assign(list, M.Selected, [FormValue.FromInteger(index)], FormValue.FromBoolean(true));
            var items = ListItems.Of(list);
            items.Replace(1, items[1] with { Tag = "t" });
            var control = (RDFormsListBox)window.View.ControlOf(list)!;
            var result = $"{control.GetSelected(0)} {control.GetSelected(1)} {control.GetSelected(2)} {control.ListIndex}";
            window.Close();
            return result;
        });

        Assert.AreEqual("True False True 2", selected);
    }

    // An item keeps its values and stays the same item as others go in before it, its text changes, and others are removed.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AnItemOfASortedList_KeepsItsValues_AsTheItemsAroundItChange(string type)
    {
        var (lines, same) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, [new("mango") { Name = "m", Tag = "t", Value = FormValue.FromLong(7), Icon = Gif1x1 }], l => l.Set(P.Sorted, true));
            string Items() => string.Join(", ", list.Get(P.Items).Zip(list.ItemDatas(), (i, data) => $"{i.Text}/{i.Name}/{i.Tag}/{data}/{i.Icon?.Length ?? 0}"));
            var held = list.Get(P.Items)[0];
            window.Invoke(list, M.AddItem, [FormValue.FromString("zebra"), null], CodeUnit.VB6);
            window.Invoke(list, M.AddItem, [FormValue.FromString("apple"), null], CodeUnit.VB6);
            List<string> result = [Items()];
            window.Assign(list, M.List, [FormValue.FromInteger(1)], FormValue.FromString("melon"));
            window.Assign(list, M.ItemData, [FormValue.FromInteger(1)], FormValue.FromLong(8));
            window.Invoke(list, M.RemoveItem, [FormValue.FromInteger(0)], CodeUnit.VB6);
            result.Add(Items());
            var index = ListItems.Of(list).IndexOf(held);
            window.Close();
            return (result, index == 0);
        });

        Expect.Lines([$"apple///0/0, mango/m/t/7/{Gif1x1.Length}, zebra///0/0", $"melon/m/t/8/{Gif1x1.Length}, zebra///0/0"], lines);
        Assert.IsTrue(same);
    }

    private static readonly FormValue[] Values =
        [FormValue.FromLong(12), FormValue.FromDate(new DateTime(2026, 12, 23)), FormValue.FromString("Ab"), FormValue.FromDecimal(1.50m)];

    // The list of the tests of SelectedValue: an item for each of the values, then one that was given none.
    private static ListItem[] Valued() => [.. Values.Select((value, index) => new ListItem($"Item{index}") { Value = value }), new("Oak")];

    private static int Index(RDFormsFormWindow window, ComponentInstance list) => Get(window, list, M.SelectedIndex).AsLong();

    private static void SetValue(RDFormsFormWindow window, ComponentInstance list, FormValue value) => window.Assign(list, M.SelectedValue, [], value);

    // The number of the error an assignment of SelectedValue answers with, or 0.
    private static int ErrorOfValue(RDFormsFormWindow window, ComponentInstance list, FormValue value)
    {
        try
        {
            SetValue(window, list, value);
            return 0;
        }
        catch (FormErrorException e)
        {
            return e.Error.Number;
        }
    }

    // The events raised but Paint, whose time is the renderer's.
    private static List<string> Raised(RecordingSink sink)
    {
        Dispatcher.UIThread.RunJobs();
        return [.. sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal))];
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void SelectedValue_IsTheSelectedItemsValue_OfItsOwnType_AndNullWithNone(string type)
    {
        var (none, read) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, Valued());
            var before = Get(window, list, M.SelectedValue);
            List<FormValue> result = [];
            for (var index = 0; index < list.Get(P.Items).Count; index++)
            {
                Select(window, list, index);
                result.Add(Get(window, list, M.SelectedValue));
            }
            window.Close();
            return (before, result);
        });

        Assert.AreEqual(FormValueKind.Null, none.Kind);
        CollectionAssert.AreEqual(new[] { FormValueKind.Long, FormValueKind.Date, FormValueKind.String, FormValueKind.Decimal, FormValueKind.String },
            read.Select(value => value.Kind).ToArray());
        CollectionAssert.AreEqual(Values.Append(FormValue.FromString("Oak")).ToArray(), read);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void SelectedValue_Assigned_SelectsItsItem_WithTheEventsOfSelectedIndex(string type)
    {
        var (indexes, byValue, byIndex, again) = UI.Run(() =>
        {
            var (window, list, sink) = Open(type, Valued());
            List<int> reached = [];
            sink.Raised.Clear();
            foreach (var value in Values.Append(FormValue.FromString("Oak")))
            {
                SetValue(window, list, value);
                reached.Add(Index(window, list));
            }
            var valueEvents = Raised(sink);
            sink.Raised.Clear();
            SetValue(window, list, FormValue.FromString("Oak"));
            var repeated = Raised(sink);

            Select(window, list, -1);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            for (var index = 0; index < reached.Count; index++)
                Select(window, list, index);
            var indexEvents = Raised(sink);
            window.Close();
            return (reached, valueEvents, indexEvents, repeated);
        });

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, indexes);
        Expect.Lines(["List1.Changed", "List1.SelectionChanged"], byValue.Take(2));
        Expect.Lines(byIndex, byValue);
        Assert.IsEmpty(again);
    }

    // Two values are the same where their texts are, without regard to case.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AValueOfAnotherType_OrInAnotherCase_SelectsTheItemOfItsText(string type)
    {
        var indexes = UI.Run(() =>
        {
            var (window, list, _) = Open(type, Valued());
            List<int> result = [];
            foreach (var value in new[] { FormValue.FromString("12"), FormValue.FromString("aB"), FormValue.FromDouble(12), FormValue.FromDouble(1.5),
                FormValue.FromInteger(12), FormValue.FromString("OAK") })
            {
                Select(window, list, -1);
                SetValue(window, list, value);
                result.Add(Index(window, list));
            }
            window.Close();
            return result;
        });

        CollectionAssert.AreEqual(new[] { 0, 2, 0, 3, 0, 4 }, indexes);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AValueTwoItemsHave_KeepsTheSelectedOne_AndElseSelectsTheFirst(string type)
    {
        var (indexes, raised) = UI.Run(() =>
        {
            var seven = FormValue.FromLong(7);
            var (window, list, sink) = Open(type, [new("a"), new("b") { Value = seven }, new("c") { Value = seven }]);
            SetValue(window, list, seven);
            List<int> result = [Index(window, list)];
            Select(window, list, 2);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            SetValue(window, list, seven);
            result.Add(Index(window, list));
            var events = Raised(sink);
            window.Close();
            return (result, events);
        });

        CollectionAssert.AreEqual(new[] { 1, 2 }, indexes);
        Assert.IsEmpty(raised);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AValueNoItemHas_Is380_AnObjectOrAnArray13_AndNothingChanges(string type)
    {
        var (errors, index, raised) = UI.Run(() =>
        {
            var (window, list, sink) = Open(type, Valued());
            Select(window, list, 1);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            int[] result = [ErrorOfValue(window, list, FormValue.FromLong(13)), ErrorOfValue(window, list, FormValue.FromString("Item0")),
                ErrorOfValue(window, list, FormValue.Nothing), ErrorOfValue(window, list, FormValue.FromObject(new object())),
                ErrorOfValue(window, list, FormValue.FromArray(new FormArray(FormValueKind.Empty, 0, [FormValue.FromLong(12)])))];
            var events = Raised(sink);
            var selected = Index(window, list);
            window.Close();
            return (result, selected, events);
        });

        CollectionAssert.AreEqual(new[] { 380, 380, 13, 13, 13 }, errors);
        Assert.AreEqual(1, index);
        Assert.IsEmpty(raised);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void NullEmptyOrNoText_SelectsNone_OrTheItemWhoseValueHasNoText(string type)
    {
        var (noneHasIt, oneHasIt) = UI.Run(() =>
        {
            List<int> Reached(ListItem[] items)
            {
                var (window, list, _) = Open(type, items);
                List<int> result = [];
                foreach (var value in new[] { FormValue.Null, FormValue.Empty, FormValue.FromString("") })
                {
                    Select(window, list, 0);
                    SetValue(window, list, value);
                    result.Add(Index(window, list));
                }
                window.Close();
                return result;
            }

            return (Reached([new("a"), new("b")]), Reached([new("a"), new("(none)") { Value = FormValue.FromString("") }]));
        });

        CollectionAssert.AreEqual(new[] { -1, -1, -1 }, noneHasIt);
        CollectionAssert.AreEqual(new[] { 1, 1, 1 }, oneHasIt);
    }

    [TestMethod]
    public void SelectedValue_OfAComboWhoseTextNoItemHas_IsNull_AndItsValueIsTheText()
    {
        var (value, text) = UI.Run(() =>
        {
            var (window, list, _) = Open(ComboBox, Valued());
            Select(window, list, 0);
            window.Assign(list, M.ListValue, [], FormValue.FromString("Elm"));
            var result = (Get(window, list, M.SelectedValue).Kind, Get(window, list, M.ListValue).AsString());
            window.Close();
            return result;
        });

        Assert.AreEqual(FormValueKind.Null, value);
        Assert.AreEqual("Elm", text);
    }

    // As SelectedIndex and SelectedItem: the item with the focus, selected or not.
    [TestMethod]
    public void SelectedValue_OfAMultiSelectList_IsTheFocusedItems_AndAssignedMovesTheFocusOnly()
    {
        var lines = UI.Run(() =>
        {
            var (window, list, _) = Open(ListBox, Valued(), l => l.Set(P.SelectionMode, SelectionMode.Multiple));
            string State() => $"{Get(window, list, M.SelectedValue)} | {Index(window, list)} | "
                + string.Join(" ", Enumerable.Range(0, 5).Where(i => window.Invoke(list, M.Selected, [FormValue.FromInteger((short)i)], CodeUnit.VB6).AsBoolean()));
            window.Assign(list, M.Selected, [FormValue.FromInteger(0)], FormValue.FromBoolean(true));
            window.Assign(list, M.Selected, [FormValue.FromInteger(2)], FormValue.FromBoolean(true));
            List<string> result = [State()];
            SetValue(window, list, FormValue.FromString("Oak"));
            result.Add(State());
            window.Invoke(list, M.Clear, [], CodeUnit.VB6);
            result.Add($"{Get(window, list, M.SelectedValue)}");
            window.Close();
            return result;
        });

        Expect.Lines(["String Ab | 2 | 0 2", "String Oak | 4 | 0 2", "Null"], lines);
    }

    // VB6's ItemData and an item's Value are one storage: ItemData is the value as a Long.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ItemData_IsTheItemsValueAsALong(string type)
    {
        var (assigned, read) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, [new("a"), new("b")]);
            string Data(FormValue? value)
            {
                if (value is { } given)
                    ListItems.Of(list).Replace(0, ListItems.Of(list)[0] with { Value = given });
                try
                {
                    return $"{window.Invoke(list, M.ItemData, [FormValue.FromInteger(0)], CodeUnit.VB6).AsLong()}";
                }
                catch (FormErrorException e)
                {
                    return $"error {e.Error.Number}";
                }
            }

            List<string> result = [Data(null), Data(FormValue.FromLong(12)), Data(FormValue.FromString("7")), Data(FormValue.FromString("Oak")),
                Data(FormValue.Null), Data(FormValue.FromDouble(3e9))];
            window.Assign(list, M.ItemData, [FormValue.FromInteger(1)], FormValue.FromLong(15));
            var second = list.Get(P.Items)[1].Value;
            window.Close();
            return (second, result);
        });

        Assert.AreEqual(FormValue.FromLong(15), assigned);
        Expect.Lines(["0", "12", "7", "error 13", "error 94", "error 6"], read);
    }

    // The item removed and the items added in order move the others, and each keeps its value beside it.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AnItemsValue_StaysBesideIt_AsASortedListsItemsComeAndGo(string type)
    {
        var (items, selected) = UI.Run(() =>
        {
            var (window, list, _) = Open(type, [new("Birch") { Value = FormValue.FromLong(12) }, new("Pine") { Value = FormValue.FromLong(15) }],
                l => l.Set(P.Sorted, true));
            SetValue(window, list, FormValue.FromLong(15));
            window.Invoke(list, M.AddItem, [FormValue.FromString("Ash"), null], CodeUnit.VB6);
            window.Invoke(list, M.AddItem, [FormValue.FromString("Oak"), null], CodeUnit.VB6);
            window.Invoke(list, M.RemoveItem, [FormValue.FromInteger(1)], CodeUnit.VB6);
            var result = (list.Get(P.Items).Select(item => (item.Text, item.Value)).ToArray(), Get(window, list, M.SelectedValue));
            window.Close();
            return result;
        });

        CollectionAssert.AreEqual(
            new[] { ("Ash", FormValue.FromString("Ash")), ("Oak", FormValue.FromString("Oak")), ("Pine", FormValue.FromLong(15)) }, items);
        Assert.AreEqual(FormValue.FromLong(15), selected);
    }
}
