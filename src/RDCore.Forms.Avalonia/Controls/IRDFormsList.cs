using System.Globalization;
using Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using ItemCollection = Avalonia.Controls.ItemCollection;

namespace RDCore.Forms.Avalonia.Controls;

// A ListBox's or ComboBox's list members, as a program's code calls them: the window runs them through this.
internal interface IRDFormsList
{
    int ListCount { get; }

    int ListIndex { get; set; }

    FormValue SelectedValue { get; set; }

    int NewIndex { get; }

    int TopIndex { get; set; }

    string Text { get; }

    void SetText(string text);

    void AddItem(string item, int? index = null);

    void RemoveItem(int index);

    void Clear();

    void SetItems(IReadOnlyList<ListItem> items);

    string GetList(int index);

    void SetList(int index, string text);

    int GetItemData(int index);

    void SetItemData(int index, int value);

    byte[]? GetItemIcon(int index);

    void SetItemIcon(int index, byte[]? picture);
}

// What a ListBox's and a ComboBox's list members share, and the search for a value a TreeView shares with them.
internal static class ListMembers
{
    // The text of the item at the index, or "" outside the items.
    public static string ItemAt(ItemCollection items, int index) =>
        index >= 0 && index < items.Count ? items[index] as string ?? "" : "";

    // An index outside the items: 381.
    public static void Require(int count, int index)
    {
        if (index < 0 || index >= count)
            throw new FormErrorException(FormError.InvalidPropertyArrayIndex);
    }

    // The place a new item takes in a component's items: the index given, or its place in order in a Sorted list, or else the end.
    public static int PlaceOf(ComponentInstance instance, string item, int? index)
    {
        var items = instance.Get(Properties.Items);
        var at = index ?? (instance.Get(Properties.Sorted)
            ? ListOrder.IndexOf([.. items.Select(i => i.Text)], item, CultureInfo.CurrentCulture)
            : items.Count);
        return at >= 0 && at <= items.Count ? at : throw new FormErrorException(FormError.InvalidProcedureCall);
    }

    // The value of the item at the index, or Null outside the items.
    public static FormValue ValueAt(ComponentInstance instance, int index)
    {
        var items = instance.Get(Properties.Items);
        return index >= 0 && index < items.Count ? items[index].Value : FormValue.Null;
    }

    // The index of the item a value selects, or -1 for a value with no text: the selected item where it has the value, and else the first
    // that has it. Two values are the same where their texts are, without regard to case. No such item is 380, and an object or an array 13.
    public static int IndexOfValue(ComponentInstance instance, IReadOnlyList<TextItem> items, int selected, FormValue value)
    {
        if (value.Kind is FormValueKind.Object or FormValueKind.Array)
            throw new FormErrorException(FormError.TypeMismatch);
        var text = MethodArguments.TextOf(instance, value);
        bool Has(TextItem item) => string.Equals(MethodArguments.TextOf(instance, item.Value), text, StringComparison.OrdinalIgnoreCase);
        if (selected >= 0 && selected < items.Count && Has(items[selected]))
            return selected;
        for (var index = 0; index < items.Count; index++)
            if (Has(items[index]))
                return index;
        return text.Length == 0 ? -1 : throw new FormErrorException(FormError.InvalidPropertyValue);
    }

    // VB6's ItemData of the item at the index, its value as a Long: 0 where it was given none, 13 for one that is no number, and 381
    // outside the items.
    public static int DataOf(ComponentInstance instance, int index) =>
        ListItems.Of(instance)[index] is { HasOwnValue: true } item ? MethodArguments.Long(instance, item.Value) : 0;

    // Changes the item at the index, whose text the list shows already: 381 outside the items, and 481 for an icon that is refused.
    public static void Change(ComponentInstance instance, int index, Func<ListItem, ListItem> change)
    {
        var items = ListItems.Of(instance);
        items.Replace(index, change(items[index]));
    }

    // The rows of a list's ItemsSource, a cell for each column of the list and of its longest row, or Null for no rows, as
    // MSForms' List gives. A cell that was never given is Null.
    public static FormValue Rows(ComponentInstance instance)
    {
        var items = instance.Get(Properties.Items);
        if (items.Count == 0)
            return FormValue.Null;
        var rows = new FormValue[items.Count, Math.Max(Math.Max(1, instance.Get(Properties.Columns).Count), items.Max(item => item.Cells.Count))];
        for (var row = 0; row < rows.GetLength(0); row++)
            for (var column = 0; column < rows.GetLength(1); column++)
                rows[row, column] = items[row].CellAt(column) ?? FormValue.Null;
        return FormValue.FromObject(rows);
    }

    // The items that an ItemsSource gives a list, in order in a Sorted list: none for Nothing. As MS-VBA's List, a value that is not an array is 381, Empty and
    // Null included, and an array of another shape 380. A cell that is an object or an array is 13.
    public static IReadOnlyList<ListItem> ItemsOf(ComponentInstance instance, FormValue value)
    {
        if (value is { Kind: FormValueKind.Object, ClrValue: null })
            return [];
        if (value is not { Kind: FormValueKind.Object, ClrValue: FormValue[,] rows })
            throw new FormErrorException(value.Kind == FormValueKind.Array || value.ClrValue is Array
                ? FormError.InvalidPropertyValue
                : FormError.InvalidPropertyArrayIndex);
        if (rows.Cast<FormValue>().Any(cell => cell.Kind is FormValueKind.Object or FormValueKind.Array))
            throw new FormErrorException(FormError.TypeMismatch);
        var items = Enumerable.Range(0, rows.GetLength(0)).Select(row =>
            new ListItem("") { Cells = [.. Enumerable.Range(0, rows.GetLength(1)).Select(column => rows[row, column])] }.In(instance));
        return instance.Get(Properties.Sorted)
            ? [.. items.OrderBy(item => item.Text, Comparer<string>.Create((first, second) => ListOrder.Compare(first, second, CultureInfo.CurrentCulture)))]
            : [.. items];
    }

    // The items as they are with others in the place of one, each as its list shows it.
    public static IReadOnlyList<ListItem> With(ComponentInstance instance, int index, ListItem item)
    {
        var items = instance.Get(Properties.Items);
        return [.. items.Take(index), item.In(instance), .. items.Skip(index + 1)];
    }

    // The items as their list's Columns, ValueMember and DisplayMember make them now, or null where none is another.
    public static IReadOnlyList<ListItem>? Refitted(ComponentInstance instance)
    {
        var items = instance.Get(Properties.Items);
        ListItem[] fitted = [.. items.Select(item => item.In(instance))];
        return fitted.Where((item, at) => !ReferenceEquals(item, items[at])).Any() ? fitted : null;
    }

    // Whether items have the texts a list shows, in the order it shows them.
    public static bool AreShown(IReadOnlyList<ListItem> items, ItemCollection shown) =>
        items.Count == shown.Count && items.Select(item => item.Text).SequenceEqual(shown.Cast<string>());
}
