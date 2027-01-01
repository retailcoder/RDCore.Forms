using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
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

// A StatusBar on a shown form: how its items are laid out, and the events a click on one raises.
[TestClass]
public sealed class StatusBarTests
{
    // A shown form with one StatusBar at its bottom, 24 pixels high.
    private sealed class Shown
    {
        public Shown(params StatusBarItem[] items)
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 420d).Set(P.Height, 240d);
            Bar = new ComponentInstance(ComponentClasses.StatusBar, "Status1").Set(P.Height, 24d).Set(P.StatusBarItems, items);
            Bar.SetContainer(root);
            Window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(Window, Sink);
            Window.Closing += (_, _) => RDFormsControl.SetEventSink(Window, null);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            Sink.Raised.Clear();
        }

        public ComponentInstance Bar { get; }

        public RDFormsFormWindow Window { get; }

        public RecordingSink Sink { get; } = new();

        public RDFormsStatusBar View => (RDFormsStatusBar)Window.View.ControlOf(Bar)!;

        public Border[] Cells => [.. View.Children.OfType<Border>()];

        public string[] Captions => [.. Cells.Select(cell => cell.Child is TextBlock text ? text.Text ?? "" : "an icon")];

        // The events raised but for the mouse moves, by name.
        public string[] Events => [.. Sink.WithoutMoves.Select(raised => raised["Status1.".Length..].Split('(')[0])];

        public void Press(int cell, MouseButton button = MouseButton.Left) => Mouse(cell, point => Window.MouseDown(point, button));

        public void Release(int cell, MouseButton button = MouseButton.Left) => Mouse(cell, point => Window.MouseUp(point, button));

        public void Click(int cell, MouseButton button = MouseButton.Left)
        {
            Press(cell, button);
            Release(cell, button);
        }

        private void Mouse(int cell, Action<Point> act)
        {
            var shown = Cells[cell];
            act(shown.TranslatePoint(new Point(shown.Bounds.Width / 2, shown.Bounds.Height / 2), Window)!.Value);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [TestMethod]
    public void AnItem_IsAsWideAsItsWidthOrItsText_AndTheSpringOnesShareWhatIsLeft()
    {
        var (bar, widths, lefts, text) = UI.Run(() =>
        {
            var shown = new Shown(new() { Spring = true }, new() { Width = 60 }, new() { Width = 50, Visible = false },
                new() { Caption = "Ready", AutoSize = true }, new() { Spring = true });
            var cells = shown.Cells;
            var result = (shown.View.Bounds.Width, cells.Select(cell => cell.Bounds.Width).ToArray(), cells.Select(cell => cell.Bounds.X).ToArray(),
                cells[2].Child!.Bounds.Width);
            shown.Window.Close();
            return result;
        });

        Assert.HasCount(4, widths, "a hidden item takes no room");
        Assert.AreEqual(60d, widths[1]);
        Assert.IsGreaterThan(0d, text);
        // Four pixels on each side of the text, and the line at the item's right.
        Assert.AreEqual(text + 9, widths[2], 1d);
        Assert.AreEqual((bar - 60 - widths[2]) / 2, widths[0], 1d);
        Assert.AreEqual(widths[0], widths[3], 1d);
        Assert.AreEqual(widths[0] + widths[1] + widths[2], lefts[3], 1d);
    }

    [TestMethod]
    public void ACaption_IsShownOverTheItems_UntilItIsEmpty_AndIsNoItemToClick()
    {
        var (items, covered, width, events, back) = UI.Run(() =>
        {
            var shown = new Shown(new() { Caption = "Ready" }, new() { Caption = "Row 1" });
            var items = shown.Captions;
            shown.Bar.Set(P.Caption, "Saves the file");
            Dispatcher.UIThread.RunJobs();
            var (covered, width) = (shown.Captions, shown.View.Bounds.Width - shown.Cells[0].Bounds.Width);
            shown.Click(0);
            var events = shown.Events;
            shown.Bar.Set(P.Caption, "");
            var result = (items, covered, width, events, shown.Captions);
            shown.Window.Close();
            return result;
        });

        Expect.Lines(["Ready", "Row 1"], items);
        Expect.Lines(["Saves the file"], covered);
        Assert.AreEqual(0d, width, 1d);
        Expect.Lines(["MouseDown", "MouseUp"], events);
        Expect.Lines(["Ready", "Row 1"], back);
    }

    [TestMethod]
    public void AClickOnAnItem_RaisesItemClickWithIt_AfterMouseUp()
    {
        var (events, isItem) = UI.Run(() =>
        {
            var shown = new Shown(new(), new() { Name = "row" });
            object? clicked = null;
            shown.Sink.Handler = (_, definition, arguments) => clicked = definition.Name == "ItemClick" ? arguments.Single().AsObject() : clicked;
            shown.Click(1);
            var result = (shown.Events, ReferenceEquals(clicked, StatusBarItems.Of(shown.Bar)["row"]));
            shown.Window.Close();
            return result;
        });

        Expect.Lines(["MouseDown", "MouseUp", "ItemClick"], events);
        Assert.IsTrue(isItem);
    }

    [TestMethod]
    public void NoItemClick_IsRaisedForADisabledItem_AnotherButton_OrAReleaseOverAnotherItem()
    {
        var events = UI.Run(() =>
        {
            var shown = new Shown(new() { Enabled = false }, new(), new());
            shown.Click(0);
            shown.Click(2, MouseButton.Right);
            shown.Press(1);
            shown.Release(2);
            var result = shown.Events;
            shown.Window.Close();
            return result;
        });

        Expect.Lines(["MouseDown", "MouseUp", "MouseDown", "MouseUp", "MouseDown", "MouseUp"], events);
    }

    [TestMethod]
    public void ADoubleClick_RaisesOneItemClick_ThenDblClick()
    {
        var events = UI.Run(() =>
        {
            var shown = new Shown(new StatusBarItem());
            shown.Click(0);
            shown.Click(0);
            var result = shown.Events;
            shown.Window.Close();
            return result;
        });

        Expect.Lines(["MouseDown", "MouseUp", "ItemClick", "DblClick", "MouseUp"], events);
    }

    // A program shows where the pointer is, or what it does, in another item as the mouse is used.
    [TestMethod]
    [DataRow("MouseDown", false, "MouseDown, MouseUp, ItemClick", DisplayName = "changed in MouseDown")]
    [DataRow("MouseUp", false, "MouseDown, MouseUp, ItemClick", DisplayName = "changed in MouseUp")]
    [DataRow("MouseUp", true, "MouseDown, MouseUp", DisplayName = "removed in MouseUp")]
    public void AnItemClicked_IsStillClicked_AfterAHandlerChangesIt_AndNotOnceItIsRemoved(string handler, bool removes, string expected)
    {
        var events = UI.Run(() =>
        {
            var shown = new Shown(new(), new());
            shown.Sink.Handler = (_, definition, _) =>
            {
                var items = StatusBarItems.Of(shown.Bar);
                if (definition.Name != handler)
                    return;
                if (removes)
                    items.Remove(1);
                else
                    items.Replace(1, items[1] with { Caption = handler });
            };
            shown.Press(1);
            shown.Release(1);
            var result = shown.Events;
            shown.Window.Close();
            return result;
        });

        Assert.AreEqual(expected, string.Join(", ", events));
    }

    [TestMethod]
    public void AnItem_IsNamedForAScreenReader_ByItsText_OrItsTooltipWhereItHasNone()
    {
        var (names, type, tips) = UI.Run(() =>
        {
            var shown = new Shown(new() { Caption = "Ready", ToolTipText = "What it does" }, new() { Icon = Gif1x1, ToolTipText = "Printer" }, new());
            var result = (shown.Cells.Select(cell => ControlAutomationPeer.CreatePeerForElement(cell).GetName()).ToArray(),
                ControlAutomationPeer.CreatePeerForElement(shown.View).GetAutomationControlType(),
                shown.Cells.Select(cell => ToolTip.GetTip(cell) as string).ToArray());
            shown.Window.Close();
            return result;
        });

        Expect.Lines(["Ready", "Printer", ""], names);
        Assert.AreEqual(AutomationControlType.StatusBar, type);
        CollectionAssert.AreEqual(new[] { "What it does", "Printer", null }, tips);
    }

    [TestMethod]
    public void AnItemsAlignment_PutsItsTextAtThatSide_AndItsIconIsShown()
    {
        var (left, right, captions) = UI.Run(() =>
        {
            var shown = new Shown(new() { Caption = "a" }, new() { Caption = "a", Alignment = TextAlignment.RightJustify },
                new() { Caption = "a", Alignment = TextAlignment.Center }, new() { Icon = Gif1x1 });
            // The room at the left and at the right of each text, inside its item.
            var room = shown.Cells.Take(3).Select(cell => (Left: cell.Child!.Bounds.X, Right: cell.Bounds.Width - cell.Child.Bounds.Right)).ToArray();
            var result = (room.Select(r => r.Left).ToArray(), room.Select(r => r.Right).ToArray(), shown.Captions);
            shown.Window.Close();
            return result;
        });

        Assert.AreEqual(4d, left[0], 1d);
        Assert.AreEqual(5d, right[1], 1d);
        Assert.AreEqual(left[2], right[2], 2d);
        Assert.IsGreaterThan(10d, left[2]);
        Assert.AreEqual("an icon", captions[3]);
    }

    [TestMethod]
    public void Items_AreTheStatusBarsItems_AndCannotBeAssigned()
    {
        var (isBar, error) = UI.Run(() =>
        {
            var shown = new Shown();
            var items = (StatusBarItems)shown.Window.Invoke(shown.Bar, M.StatusBarItems, []).AsObject()!;
            var refused = Assert.ThrowsExactly<FormErrorException>(() => shown.Window.Assign(shown.Bar, M.StatusBarItems, [], FormValue.Nothing));
            shown.Window.Close();
            return (ReferenceEquals(items.Component, shown.Bar), refused.Error.Number);
        });

        Assert.IsTrue(isBar);
        Assert.AreEqual(383, error);
    }
}
