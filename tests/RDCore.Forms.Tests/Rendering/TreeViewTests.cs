using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A TreeView on a shown form: the rows it shows, and what a click, a key, a screen reader and a program do to its selection.
[TestClass]
public sealed class TreeViewTests
{
    // A shown form with one TreeView, tall enough for a few rows.
    private sealed class Shown
    {
        public Shown(params TreeItem[] items)
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            Tree = new ComponentInstance(ComponentClasses.TreeView, "Tree1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 200d).Set(P.Height, 160d)
                .Set(P.TreeItems, items);
            Tree.SetContainer(root);
            Window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(Window, Sink);
            Window.Closing += (_, _) => RDFormsControl.SetEventSink(Window, null);
            Window.Show();
            Settle();
            Sink.Raised.Clear();
        }

        public ComponentInstance Tree { get; }

        public RDFormsFormWindow Window { get; }

        public RecordingSink Sink { get; } = new();

        public TreeItems Items => TreeItems.Of(Tree);

        public RDFormsTreeView View => (RDFormsTreeView)Window.View.ControlOf(Tree)!;

        public TreeViewRows Rows => View.GetVisualDescendants().OfType<TreeViewRows>().Single();

        // The rows, by their texts.
        public string Texts => string.Join(" ", Rows.Items.Cast<TreeViewRow>().Select(row => row.Text));

        // The name of the selected item, and of the row highlighted for it.
        public string Selection => $"{View.SelectedItem?.Name ?? "none"} {Rows.At(Rows.SelectedIndex)?.Text ?? "none"}";

        // The events raised but for the mouse moves and the focus, by name.
        public string Events => string.Join(" ", Sink.WithoutMoves.Select(raised => raised["Tree1.".Length..].Split('(')[0]).Where(name => name != "GotFocus"));

        public static void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        public T Part<T>(string text) where T : Control =>
            Rows.ContainerFromIndex(Rows.Items.Cast<TreeViewRow>().ToList().FindIndex(row => row.Text == text))!.GetVisualDescendants().OfType<T>().First();

        public AutomationPeer Peer(string text) =>
            ControlAutomationPeer.CreatePeerForElement(Rows.ContainerFromIndex(Rows.Items.Cast<TreeViewRow>().ToList().FindIndex(row => row.Text == text))!);

        public void Press(string text, MouseButton button = MouseButton.Left) => Window.MouseDown(Middle(Part<TextBlock>(text)), button);

        public void Release(string text, MouseButton button = MouseButton.Left)
        {
            Window.MouseUp(Middle(Part<TextBlock>(text)), button);
            Settle();
        }

        public void Click(string text, MouseButton button = MouseButton.Left)
        {
            Press(text, button);
            Settle();
            Release(text, button);
        }

        public void ClickArrow(string text)
        {
            var at = Middle(Part<TreeViewGlyph>(text));
            Window.MouseDown(at, MouseButton.Left);
            Window.MouseUp(at, MouseButton.Left);
            Settle();
        }

        public void Key(Key key)
        {
            Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Settle();
        }

        private Point Middle(Control control) => control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;
    }

    private static TreeItem Item(string name, params TreeItem[] items) => new(name) { Name = name, Items = [.. items] };

    private static TreeItem Open(string name, params TreeItem[] items) => Item(name, items) with { Expanded = true };

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    // What a test reads of a form it shows, and closes.
    private static T Show<T>(TreeItem[] items, Func<Shown, T> read) => UI.Run(() =>
    {
        var shown = new Shown(items);
        try
        {
            return read(shown);
        }
        finally
        {
            shown.Window.Close();
        }
    });

    [TestMethod]
    public void TheItemsUnderAnExpandedItem_AreShown_AStepToItsRight()
    {
        var (texts, steps, opened) = Show([Open("a", Item("b", Item("c"))), Item("d")], shown =>
        {
            double Left(string text) => shown.Part<TextBlock>(text).TranslatePoint(default, shown.View)!.Value.X;
            var (texts, steps) = (shown.Texts, (Left("b") - Left("a"), Left("d") - Left("a")));
            shown.ClickArrow("b");
            return (texts, steps, shown.Texts);
        });

        Assert.AreEqual("a b d", texts);
        Assert.AreEqual(TreeViewGlyph.Side, steps.Item1, 0.5);
        Assert.AreEqual(0d, steps.Item2, 0.5);
        Assert.AreEqual("a b c d", opened);
    }

    [TestMethod]
    public void AClickOnAnItem_SelectsItAtThePress_AndRaisesItemClickWithIt_AfterMouseUp()
    {
        var (events, isItem, selection) = Show([Open("a", Item("b"))], shown =>
        {
            object? clicked = null;
            shown.Sink.Handler = (_, definition, arguments) => clicked = definition.Name == "ItemClick" ? arguments.Single().AsObject() : clicked;
            shown.Click("b");
            return (shown.Events, ReferenceEquals(clicked, shown.Items.FindItem("b")), shown.Selection);
        });

        Assert.AreEqual("Changed SelectionChanged MouseDown MouseUp ItemClick", events);
        Assert.IsTrue(isItem);
        Assert.AreEqual("b b", selection);
    }

    [TestMethod]
    public void AClickOnAnArrow_ExpandsOrCollapses_AndSelectsNothing()
    {
        var (opened, closed, events, selection) = Show([Item("a", Item("b"))], shown =>
        {
            shown.ClickArrow("a");
            var opened = shown.Texts;
            shown.ClickArrow("a");
            return (opened, shown.Texts, shown.Events, shown.Selection);
        });

        Assert.AreEqual("a b", opened);
        Assert.AreEqual("a", closed);
        Assert.IsFalse(events.Contains("Changed") || events.Contains("ItemClick"), events);
        Assert.AreEqual("none none", selection);
    }

    [TestMethod]
    public void NoItemClick_IsRaisedForTheRightButton_OrAReleaseOverAnotherItem()
    {
        var (right, events) = Show([Item("a"), Item("b")], shown =>
        {
            shown.Click("b", MouseButton.Right);
            var right = $"{shown.Events}, {shown.Selection}";
            shown.Sink.Raised.Clear();
            shown.Press("a");
            shown.Release("b");
            return (right, shown.Events);
        });

        Assert.AreEqual("MouseDown MouseUp, none none", right);
        Assert.AreEqual("Changed SelectionChanged MouseDown MouseUp", events);
    }

    [TestMethod]
    public void ADoubleClick_RaisesOneItemClick_ThenDblClick_AndExpandsTheItem()
    {
        var (events, texts) = Show([Item("a", Item("b"))], shown =>
        {
            shown.Click("a");
            shown.Click("a");
            return (shown.Events, shown.Texts);
        });

        Assert.AreEqual("Changed SelectionChanged MouseDown MouseUp ItemClick DblClick MouseUp", events);
        Assert.AreEqual("a b", texts);
    }

    [TestMethod]
    [DataRow("MouseDown", false, "Changed SelectionChanged MouseDown MouseUp ItemClick", DisplayName = "changed in MouseDown")]
    [DataRow("MouseUp", false, "Changed SelectionChanged MouseDown MouseUp ItemClick", DisplayName = "changed in MouseUp")]
    [DataRow("MouseUp", true, "Changed SelectionChanged MouseDown MouseUp Changed SelectionChanged", DisplayName = "removed in MouseUp")]
    public void AnItemClicked_IsStillClicked_AfterAHandlerChangesIt_AndNotOnceItIsRemoved(string handler, bool removes, string expected)
    {
        var events = Show([Item("a"), Item("b")], shown =>
        {
            shown.Sink.Handler = (_, definition, _) =>
            {
                if (definition.Name != handler)
                    return;
                if (removes)
                    shown.Items.Remove("b");
                else
                    shown.Items.Replace(1, shown.Items[1] with { Tag = handler });
            };
            shown.Press("b");
            shown.Release("b");
            return shown.Events;
        });

        Assert.AreEqual(expected, events);
    }

    // The item selected is c, under b, under a.
    [TestMethod]
    [DataRow("collapse", "a a", "Changed SelectionChanged", DisplayName = "hidden by a collapse: the item collapsed is selected")]
    [DataRow("remove", "none none", "Changed SelectionChanged", DisplayName = "removed with the item it is under")]
    [DataRow("clear", "none none", "Changed SelectionChanged", DisplayName = "cleared")]
    [DataRow("set", "none none", "Changed SelectionChanged", DisplayName = "others set by the property")]
    [DataRow("rename", "z z", "", DisplayName = "changed: it is the same item")]
    [DataRow("before", "c c", "", DisplayName = "another added before it")]
    public void TheSelectedItem_IsKeptWhileItIsShown_AndEachChangeOfItIsRaisedOnce(string change, string selection, string events)
    {
        var actual = Show([Open("a", Open("b", Item("c"))), Item("d")], shown =>
        {
            shown.View.SelectedItem = shown.Items.FindItem("c");
            Shown.Settle();
            shown.Sink.Raised.Clear();
            var under = TreeItems.Of(shown.Tree, shown.Items.FindItem("b"));
            Action act = change switch
            {
                "collapse" => () => shown.Items.Replace(0, shown.Items[0] with { Expanded = false }),
                "remove" => () => shown.Items.Remove("a"),
                "clear" => shown.Items.Clear,
                "set" => () => shown.Tree.Set(P.TreeItems, new[] { Item("c") }),
                "rename" => () => under.Replace(0, new TreeItem("z") { Name = "z" }),
                _ => () => under.Add("y", index: 0),
            };
            act();
            Shown.Settle();
            return (shown.Selection, shown.Events);
        });

        Assert.AreEqual((selection, events), actual);
    }

    [TestMethod]
    public void TheKeys_MoveTheSelectionOverTheItemsShown_AndExpandAndCollapse()
    {
        var (walk, texts, events) = Show([Item("a", Item("b"), Item("c")), Item("d")], shown =>
        {
            shown.Window.Invoke(shown.Tree, M.SetFocus, []);
            shown.View.SelectedItem = shown.Items[0];
            var walk = new List<string>();
            foreach (var key in new[] { Key.Right, Key.Right, Key.Down, Key.Down, Key.Up, Key.Left, Key.Left, Key.End, Key.Home, Key.Left })
            {
                shown.Key(key);
                walk.Add(shown.Selection.Split(' ')[0]);
            }

            shown.Window.KeyTextInput("D");
            Shown.Settle();
            walk.Add(shown.Selection.Split(' ')[0]);
            return (string.Join(" ", walk), shown.Texts, shown.Events);
        });

        // Right expands a, then goes to b. The first Left goes from c to a, and the second collapses it.
        Assert.AreEqual("a b c d c a a d a a d", walk);
        Assert.AreEqual("a d", texts);
        Assert.IsFalse(events.Contains("ItemClick"), events);
    }

    [TestMethod]
    public void SelectedItem_SetByAProgram_ExpandsWhatItIsUnder_AndRaisesItsChangeOnce()
    {
        var (before, same, selection, texts, events, none) = Show([Item("a", Item("b", Item("c")))], shown =>
        {
            FormValue Selected() => shown.Window.Invoke(shown.Tree, M.SelectedTreeItem, []);
            void Select(FormValue item) => shown.Window.Assign(shown.Tree, M.SelectedTreeItem, [], item);
            var before = Selected();
            var c = FormValue.FromObject(shown.Items.FindItem("c"));
            Select(c);
            Select(c);
            Shown.Settle();
            var (same, selection, texts, events) = (ReferenceEquals(Selected().AsObject(), shown.Items.FindItem("c")), shown.Selection, shown.Texts, shown.Events);
            Select(FormValue.Nothing);
            Shown.Settle();
            return (before, same, selection, texts, events, shown.Selection);
        });

        Assert.AreEqual(FormValue.Nothing, before);
        Assert.IsTrue(same);
        Assert.AreEqual("c c", selection);
        Assert.AreEqual("a b c", texts);
        Assert.AreEqual("Changed SelectionChanged", events);
        Assert.AreEqual("none none", none);
    }

    private static ItemMember EnsureVisible => ItemClass.Of(new TreeItem("")).Member("EnsureVisible")!;

    [TestMethod]
    public void AMemberAssignedWhatItCannotTake_IsAnError_AndTheSelectionStays()
    {
        var (errors, selection, isTree) = Show([Item("a"), Item("b")], shown =>
        {
            var removed = FormValue.FromObject(shown.Items[1]);
            shown.Items.Remove(1);
            shown.View.SelectedItem = shown.Items[0];
            int Error(MethodDefinition member, FormValue value) => CodeOf(() => shown.Window.Assign(shown.Tree, member, [], value));
            var errors = string.Join(" ", Error(M.SelectedTreeItem, FormValue.FromLong(1)), Error(M.SelectedTreeItem, FormValue.FromObject(new object())),
                Error(M.SelectedTreeItem, removed), Error(M.SelectedValue, FormValue.FromString("b")), Error(M.SelectedValue, FormValue.Nothing),
                Error(M.TreeItems, FormValue.Nothing), CodeOf(() => shown.Window.Invoke(shown.Tree, M.FindItem, [FormValue.FromString("b")])),
                CodeOf(() => shown.Window.InvokeItem(shown.Tree, (TreeItem)removed.AsObject()!, EnsureVisible)),
                CodeOf(() => shown.Window.InvokeItem(shown.Tree, shown.Items[0], ItemClass.Of(shown.Items[0]).Member("Text")!)));
            var items = (TreeItems)shown.Window.Invoke(shown.Tree, M.TreeItems, []).AsObject()!;
            return (errors, shown.Selection.Split(' ')[0], ReferenceEquals(items.Component, shown.Tree));
        });

        Assert.AreEqual("13 13 380 380 13 383 381 381 438", errors);
        Assert.AreEqual("a", selection);
        Assert.IsTrue(isTree);
    }

    [TestMethod]
    public void SelectedValue_IsTheSelectedItemsValue_AndSelectsTheFirstOfTheTreeThatHasOne()
    {
        var (none, first, value, kept, cleared) = Show([Item("a", Item("b") with { Value = FormValue.FromLong(7) }), Item("c") with { Value = FormValue.FromLong(7) }], shown =>
        {
            FormValue Value() => shown.Window.Invoke(shown.Tree, M.SelectedValue, []);
            void Select(FormValue value) => shown.Window.Assign(shown.Tree, M.SelectedValue, [], value);
            var none = Value();
            Select(FormValue.FromLong(7));
            var (first, value) = (shown.View.SelectedItem!.Name, Value());
            shown.View.SelectedItem = shown.Items.FindItem("c");
            Select(FormValue.FromLong(7));
            var kept = shown.View.SelectedItem!.Name;
            Select(FormValue.Null);
            return (none, first, value, kept, shown.View.SelectedItem);
        });

        Assert.AreEqual(FormValue.Null, none);
        Assert.AreEqual("b", first);
        Assert.AreEqual(FormValue.FromLong(7), value);
        Assert.AreEqual("c", kept);
        Assert.IsNull(cleared);
    }

    [TestMethod]
    public void EnsureVisible_ExpandsWhatAnItemIsUnder_AndScrollsToIt_AndSelectsNothing()
    {
        var (before, after, events) = Show([Item("a", [.. Enumerable.Range(0, 100).Select(i => Item($"n{i}"))])], shown =>
        {
            var before = shown.Texts;
            shown.Window.InvokeItem(shown.Tree, shown.Items.FindItem("n99"), EnsureVisible);
            Shown.Settle();
            var row = shown.Rows.ContainerFromIndex(100);
            return (before, row is not null && row.TranslatePoint(default, shown.View)!.Value.Y is >= 0 and < 160, shown.Events);
        });

        Assert.AreEqual("a", before);
        Assert.IsTrue(after);
        Assert.AreEqual("", events);
    }

    [TestMethod]
    public void AScreenReader_ReadsExpandsAndSelectsEachItem()
    {
        var (types, name, states, texts, selected, events) = Show([Item("a", Item("b"))], shown =>
        {
            var a = shown.Peer("a");
            var expand = a.GetProvider<IExpandCollapseProvider>()!;
            var (name, types) = (a.GetName(), (ControlAutomationPeer.CreatePeerForElement(shown.View).GetAutomationControlType(), a.GetAutomationControlType()));
            var closed = expand.ExpandCollapseState;
            expand.Expand();
            Shown.Settle();
            var texts = shown.Texts;
            var states = (closed, shown.Peer("a").GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState,
                shown.Peer("b").GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState);
            var item = shown.Peer("b").GetProvider<ISelectionItemProvider>()!;
            item.Select();
            Shown.Settle();
            var selected = (shown.Selection, shown.Peer("b").GetProvider<ISelectionItemProvider>()!.IsSelected);
            shown.Peer("a").GetProvider<IExpandCollapseProvider>()!.Collapse();
            Shown.Settle();
            return (types, name, states, $"{texts}, {shown.Texts}", selected, shown.Events);
        });

        Assert.AreEqual((AutomationControlType.Tree, AutomationControlType.TreeItem), types);
        Assert.AreEqual("a", name);
        Assert.AreEqual((ExpandCollapseState.Collapsed, ExpandCollapseState.Expanded, ExpandCollapseState.LeafNode), states);
        Assert.AreEqual("a b, a", texts);
        Assert.AreEqual(("b b", true), selected);
        // b selected, then a in its place as it is hidden.
        Assert.AreEqual("Changed SelectionChanged Changed SelectionChanged", events);
    }

    // Collapsing the item above the selected one selects it, and the handler of that adds an item before it.
    [TestMethod]
    public void AnItemCollapsedAboveTheSelectedOne_IsWhatItsAssignmentGives_WhereAHandlerAddsOneBeforeIt()
    {
        var (same, expanded, items) = Show([Open("a", Item("b"))], shown =>
        {
            shown.View.SelectedItem = shown.Items.FindItem("b");
            shown.Sink.Handler = (_, raised, _) =>
            {
                if (raised.Name == "SelectionChanged")
                    shown.Items.Add("new", index: 0);
            };
            var held = shown.Items[0];
            var assigned = (TreeItem)ItemClass.Of(held).Member("Expanded")!.Assign(shown.Tree, held, FormValue.FromBoolean(false));
            return (ReferenceEquals(held.Identity, assigned.Identity), assigned.Expanded, string.Join(" ", shown.Items.Select(item => item.Name)));
        });

        Assert.AreEqual("new a", items);
        Assert.IsTrue(same);
        Assert.IsFalse(expanded);
    }

    // A program fills the tree in a loop: the rows are made after it, and only those in view have a control.
    [TestMethod]
    public void AThousandItemsAdded_ChangeTheRowsOnce_AndOnlyThoseInViewHaveAControl()
    {
        var (changes, rows, controls) = Show([], shown =>
        {
            var changes = 0;
            ((INotifyCollectionChanged)shown.Rows.ItemsSource!).CollectionChanged += (_, _) => changes++;
            for (var i = 0; i < 1_000; i++)
                shown.Items.Add($"n{i}");
            Shown.Settle();
            return (changes, shown.Rows.ItemCount, shown.Rows.GetRealizedContainers().Count());
        });

        Assert.AreEqual(1, changes);
        Assert.AreEqual(1_000, rows);
        Assert.IsLessThan(50, controls);
    }
}
