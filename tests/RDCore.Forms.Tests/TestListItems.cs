using RDCore.Forms.Model;

namespace RDCore.Forms.Tests;

// A list's items by their texts, for a test that says nothing of an item's other values.
internal static class TestListItems
{
    internal static ComponentInstance SetItems(this ComponentInstance list, IReadOnlyList<string> texts) =>
        list.Set(Properties.Items, [.. texts.Select(text => new ListItem(text))]);

    internal static string[] ItemTexts(this ComponentInstance list) => [.. list.Get(Properties.Items).Select(item => item.Text)];

    internal static int[] ItemDatas(this ComponentInstance list) => [.. list.Get(Properties.Items).Select(item => item.ItemData)];

    internal static byte[]?[] ItemIcons(this ComponentInstance list) => [.. list.Get(Properties.Items).Select(item => item.Icon)];
}
