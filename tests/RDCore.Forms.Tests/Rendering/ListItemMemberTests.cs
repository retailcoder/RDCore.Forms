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

// A ListBox's and a ComboBox's Items and SelectedItem, as a program's code reads them on the form's window, and what a change to an item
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
        var window = new RDFormsFormWindow(new FormDefinition(root));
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
    public void AnItemsTagNameOrIcon_Changed_KeepsTheSelection_AndRaisesNothing(string type)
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
            var (window, list, _) = Open(type, [new("mango") { Name = "m", Tag = "t", ItemData = 7, Icon = Gif1x1 }], l => l.Set(P.Sorted, true));
            string Items() => string.Join(", ", list.Get(P.Items).Select(i => $"{i.Text}/{i.Name}/{i.Tag}/{i.ItemData}/{i.Icon?.Length ?? 0}"));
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
}
