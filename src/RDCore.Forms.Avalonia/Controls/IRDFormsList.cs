using System.Globalization;
using Avalonia.Controls;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// A ListBox's or ComboBox's list members, as a program's code calls them: the window runs them through this.
internal interface IRDFormsList
{
    int ListCount { get; }

    int ListIndex { get; set; }

    int NewIndex { get; }

    int TopIndex { get; set; }

    string Text { get; }

    void SetText(string text);

    void AddItem(string item, int? index = null);

    void RemoveItem(int index);

    void Clear();

    string GetList(int index);

    void SetList(int index, string text);

    int GetItemData(int index);

    void SetItemData(int index, int value);

    byte[]? GetItemIcon(int index);

    void SetItemIcon(int index, byte[]? picture);
}

// What a ListBox's and a ComboBox's list members share.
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

    // Changes the item at the index, whose text the list shows already: 381 outside the items, and 481 for an icon that is refused.
    public static void Change(ComponentInstance instance, int index, Func<ListItem, ListItem> change)
    {
        var items = ListItems.Of(instance);
        items.Replace(index, change(items[index]));
    }

    // Whether items have the texts a list shows, in the order it shows them.
    public static bool AreShown(IReadOnlyList<ListItem> items, ItemCollection shown) =>
        items.Count == shown.Count && items.Select(item => item.Text).SequenceEqual(shown.Cast<string>());
}
