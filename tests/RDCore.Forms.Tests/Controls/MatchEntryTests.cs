using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// What typing selects in a ListBox and in a ComboBox, by its MatchEntry.
[TestClass]
public sealed class MatchEntryTests
{
    private static readonly string[] Trees = ["Ash", "Birch", "Beech", "Bald Cypress", "Cedar"];

    private static readonly string[] Typed = ["b", "e", "b"];

    private static ComponentInstance Of(ComponentClass type, MatchEntry? match)
    {
        var instance = new ComponentInstance(type, "Trees").SetItems(Trees);
        return match is { } set ? instance.Set(P.MatchEntry, set) : instance;
    }

    // The selected index after each character.
    private static int[] Selected(SelectingItemsControl control) => UI.Run(() =>
    {
        var (window, _) = ControlHost.Show(control);
        control.Focus();
        Dispatcher.UIThread.RunJobs();
        var selected = Typed.Select(text =>
        {
            window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
            return control.SelectedIndex;
        }).ToArray();
        window.Close();
        return selected;
    });

    // "be" is Beech where the characters add up, and "beb" is no item, so that the last b starts again after Beech. No item starts with e.
    [TestMethod]
    [DataRow(null, new[] { 1, 1, 2 }, DisplayName = "FirstLetter by default")]
    [DataRow(MatchEntry.FirstLetter, new[] { 1, 1, 2 })]
    [DataRow(MatchEntry.Complete, new[] { 1, 2, 3 })]
    [DataRow(MatchEntry.None, new[] { -1, -1, -1 })]
    public void AListBox_SelectsByItsMatchEntry(MatchEntry? match, int[] expected) =>
        CollectionAssert.AreEqual(expected, Selected(UI.Run(() => new RDFormsListBox(Of(ComponentClasses.ListBox, match)))));

    [TestMethod]
    [DataRow(null, new[] { 1, 2, 3 }, DisplayName = "Complete by default")]
    [DataRow(MatchEntry.FirstLetter, new[] { 1, 1, 2 })]
    [DataRow(MatchEntry.None, new[] { -1, -1, -1 })]
    public void ADropdownList_SelectsByItsMatchEntry(MatchEntry? match, int[] expected) =>
        CollectionAssert.AreEqual(expected, Selected(UI.Run(() =>
            new RDFormsComboBox(Of(ComponentClasses.ComboBox, match).Set(P.DropDownStyle, DropDownStyle.DropdownList)))));

    // The selection moved by code between two characters starts the word again: the e that follows is no item's first letter.
    [TestMethod]
    public void AnotherChangeOfTheSelection_StartsAListBoxsWordAgain()
    {
        var selected = UI.Run(() =>
        {
            var list = new RDFormsListBox(Of(ComponentClasses.ListBox, MatchEntry.Complete));
            var (window, _) = ControlHost.Show(list);
            list.Focus();
            window.KeyTextInput("b");
            list.ListIndex = 4;
            window.KeyTextInput("e");
            window.Close();
            return list.ListIndex;
        });

        Assert.AreEqual(4, selected);
    }

    [TestMethod]
    [DataRow(null, "Beech")]
    [DataRow(MatchEntry.FirstLetter, "Birch,Beech,Bald Cypress")]
    [DataRow(MatchEntry.None, "")]
    public void ADropdownCombosList_OpensOnWhatItsMatchEntryMatches(MatchEntry? match, string expected)
    {
        var (shown, text) = UI.Run(() =>
        {
            var instance = Of(ComponentClasses.ComboBox, match);
            var combo = new RDFormsComboBox(instance);
            var (window, _) = ControlHost.Show(combo);
            combo.Focus();
            Dispatcher.UIThread.RunJobs();
            window.KeyTextInput("be");
            Dispatcher.UIThread.RunJobs();
            var shown = combo.IsDropDownOpen
                ? string.Join(",", Enumerable.Range(0, Trees.Length).Where(i => combo.ContainerFromIndex(i)?.IsVisible == true).Select(i => Trees[i]))
                : "";
            window.Close();
            return (shown, instance.Get(P.TextValue));
        });

        Assert.AreEqual(expected, shown);
        Assert.AreEqual("be", text);
    }
}
