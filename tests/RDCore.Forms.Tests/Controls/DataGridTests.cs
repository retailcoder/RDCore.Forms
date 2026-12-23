using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A DataGrid's rows: the texts each cell shows, the selection and its events, and the scrolling.
[TestClass]
public sealed class DataGridTests
{
    private static readonly string[,] Wood = { { "Oak", "12.5" }, { "Pine", "7" } };

    private static readonly DataGridColumn[] NameAndPrice = [new("Name") { Width = 60 }, new("Price") { Width = 50 }];

    private sealed record Shown(Window Window, RecordingSink Sink, RDFormsDataGrid Grid)
    {
        public ListBox Rows => Grid.GetVisualDescendants().OfType<ListBox>().Single();

        // The Changed and SelectionChanged raised since the last call.
        public string Changes()
        {
            Settle();
            var raised = string.Join(" ", Sink.Raised.Where(e => e.EndsWith("Changed", StringComparison.Ordinal)));
            Sink.Raised.Clear();
            return raised;
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        public void Press(int row, MouseButton button = MouseButton.Left)
        {
            var at = Rows.ContainerFromIndex(row)!.TranslatePoint(new Point(5, 5), Window)!.Value;
            Window.MouseDown(at, button);
            Window.MouseUp(at, button);
        }

        public void Key(Key key, PhysicalKey physical)
        {
            Window.KeyPress(key, RawInputModifiers.None, physical, null);
            Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            Settle();
        }

        // The rows shown from the top, each with its cells' texts from the left.
        public string[] Texts() => [.. Rows.GetVisualDescendants().OfType<ListBoxItem>().Where(row => row.IsVisible).OrderBy(row => row.Bounds.Y)
            .Select(row => string.Join("|", row.GetVisualDescendants().OfType<TextBlock>().OrderBy(cell => cell.Bounds.X).Select(cell => cell.Text)))];

        // Where a text shown starts, from the grid's left.
        public double LeftOf(string text) =>
            Grid.GetVisualDescendants().OfType<TextBlock>().Single(cell => cell.Text == text).TranslatePoint(default, Grid)!.Value.X;
    }

    // Shows a grid of 200 by 120 pixels, runs the test on it, and closes its window.
    private static T With<T>(string[,]? rows, DataGridColumn[] columns, Func<Shown, T> test) => UI.Run(() =>
    {
        var grid = new RDFormsDataGrid(new ComponentInstance(ComponentClasses.DataGrid, "Grid1").Set(P.Columns, columns)) { ItemsSource = rows };
        var (window, sink) = ControlHost.Show((grid, new Rect(10, 5, 200, 120)));
        var shown = new Shown(window, sink, grid);
        shown.Settle();
        sink.Raised.Clear();
        var result = test(shown);
        window.Close();
        return result;
    });

    private static string[,] Numbered(int rows)
    {
        var texts = new string[rows, 1];
        for (var i = 0; i < rows; i++)
            texts[i, 0] = $"row {i}";
        return texts;
    }

    [TestMethod]
    public void EachText_IsInItsRow_UnderItsColumnsHeader_AndAPressOnTheSecondRowSelectsIt()
    {
        var (texts, name, oak, price, twelve, selected, focused) = With(Wood, NameAndPrice, shown =>
        {
            var (name, oak, price, twelve) = (shown.LeftOf("Name"), shown.LeftOf("Oak"), shown.LeftOf("Price"), shown.LeftOf("12.5"));
            shown.Press(1);
            return (shown.Texts(), name, oak, price, twelve, shown.Grid.SelectedIndex, shown.Grid.IsFocused);
        });

        Expect.Lines(["Oak|12.5", "Pine|7"], texts);
        Assert.AreEqual((name, price), (oak, twelve));
        Assert.AreEqual(60, price - name);
        Assert.AreEqual(1, selected);
        Assert.IsTrue(focused, "the grid itself has the focus");
    }

    [TestMethod]
    [DataRow(1, "Oak", "Pine", DisplayName = "Fewer columns than the source")]
    [DataRow(3, "Oak|12.5|", "Pine|7|", DisplayName = "More columns than the source")]
    [DataRow(0, "Oak|12.5", "Pine|7", DisplayName = "No columns")]
    public void AColumn_ShowsTheSourcesAtItsPosition(int columns, string first, string second)
    {
        var texts = With(Wood, [.. Enumerable.Range(0, columns).Select(i => new DataGridColumn($"C{i}") { Width = 40 })], shown => shown.Texts());

        Expect.Lines([first, second], texts);
    }

    [TestMethod]
    public void ASourcesFirstRowAndColumn_AreTheGrids_WhateverItsBounds()
    {
        var rows = (string[,])Array.CreateInstance(typeof(string), [2, 2], [1, 2]);
        Array.Copy(Wood, rows, Wood.Length);

        Expect.Lines(["Oak|12.5", "Pine|7"], With(rows, NameAndPrice, shown => shown.Texts()));
    }

    [TestMethod]
    public void WithNoColumns_TheSourcesAreAsWide_AndHaveNoHeader()
    {
        var (apart, texts) = With(Wood, [], shown =>
            (shown.LeftOf("12.5") - shown.LeftOf("Oak"), shown.Grid.GetVisualDescendants().OfType<TextBlock>().Count()));

        // Half of the 196 pixels inside the edge.
        Assert.AreEqual(98d, apart);
        Assert.AreEqual(4, texts);
    }

    [TestMethod]
    public void APress_RaisesChangedThenSelectionChangedOnce_ANewRowOnly_AndNoClick()
    {
        var (first, same, right) = With(Wood, NameAndPrice, shown =>
        {
            shown.Press(1);
            var first = shown.Sink.WithoutMoves.Select(e => e.Split('(')[0]).ToArray();
            shown.Sink.Raised.Clear();
            shown.Press(1);
            var same = shown.Changes();
            shown.Press(0, MouseButton.Right);
            shown.Press(0, MouseButton.Middle);
            return (first, same, shown.Changes() + shown.Grid.SelectedIndex);
        });

        Expect.Lines(["Grid1.GotFocus", "Grid1.Changed", "Grid1.SelectionChanged", "Grid1.MouseDown", "Grid1.MouseUp"], first);
        Assert.AreEqual("", same);
        Assert.AreEqual("1", right);
    }

    [TestMethod]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, 2, 3)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, 49, 49)]
    [DataRow(Key.Down, PhysicalKey.ArrowDown, -1, 0)]
    [DataRow(Key.Up, PhysicalKey.ArrowUp, 2, 1)]
    [DataRow(Key.Up, PhysicalKey.ArrowUp, 0, 0)]
    [DataRow(Key.Home, PhysicalKey.Home, 2, 0)]
    [DataRow(Key.End, PhysicalKey.End, 2, 49)]
    [DataRow(Key.Left, PhysicalKey.ArrowLeft, 2, 2)]
    [DataRow(Key.Right, PhysicalKey.ArrowRight, 2, 2)]
    public void AKey_MovesTheSelection_AndRaisesTheChangeOnceWhereItMoved(Key key, PhysicalKey physical, int from, int to)
    {
        var (raised, selected, view) = With(Numbered(50), [], shown =>
        {
            shown.Grid.SelectedIndex = from;
            shown.Grid.Focus();
            _ = shown.Changes();
            shown.Key(key, physical);
            return (shown.Changes(), shown.Grid.SelectedIndex, shown.Texts());
        });

        Assert.AreEqual(to, selected);
        Assert.AreEqual(from == to ? "" : "Grid1.Changed Grid1.SelectionChanged", raised);
        CollectionAssert.Contains(view, $"row {to}", "the selected row is in view");
    }

    [TestMethod]
    public void PageDownAndPageUp_MoveByThePageShown()
    {
        var (down, up, raised) = With(Numbered(50), [], shown =>
        {
            shown.Grid.SelectedIndex = 0;
            shown.Grid.Focus();
            _ = shown.Changes();
            shown.Key(Key.PageDown, PhysicalKey.PageDown);
            var down = shown.Grid.SelectedIndex;
            shown.Key(Key.PageUp, PhysicalKey.PageUp);
            return (down, shown.Grid.SelectedIndex, shown.Changes());
        });

        Assert.IsTrue(down is > 1 and < 20, $"{down}");
        Assert.AreEqual(0, up);
        Assert.AreEqual("Grid1.Changed Grid1.SelectionChanged Grid1.Changed Grid1.SelectionChanged", raised);
    }

    [TestMethod]
    public void CodeAndAnAssistiveTool_RaiseTheChangeOnce_WithTheNewRowRead()
    {
        var (code, same, tool, seen) = With(Wood, NameAndPrice, shown =>
        {
            var seen = new List<int>();
            shown.Sink.Handler = (_, raised, _) =>
            {
                if (raised.Name == "Changed")
                    seen.Add(shown.Grid.SelectedIndex);
            };
            shown.Grid.SelectedIndex = 1;
            var code = shown.Changes();
            shown.Grid.SelectedIndex = 1;
            var same = shown.Changes();
            ControlAutomationPeer.CreatePeerForElement(shown.Rows.ContainerFromIndex(0)!).GetProvider<ISelectionItemProvider>()!.Select();
            return (code, same, shown.Changes(), string.Join(" ", seen));
        });

        Assert.AreEqual("Grid1.Changed Grid1.SelectionChanged", code);
        Assert.AreEqual("", same);
        Assert.AreEqual("Grid1.Changed Grid1.SelectionChanged", tool);
        Assert.AreEqual("1 0", seen);
    }

    [TestMethod]
    [DataRow(1, "Grid1.Changed Grid1.SelectionChanged", "-1 of 3")]
    [DataRow(-1, "", "")]
    public void ANewSource_SelectsNoRow_AndRaisesTheChangeWhereOneWasSelected_AfterItsRowsAreIn(int selected, string expected, string read)
    {
        var (raised, seen, texts) = With(Wood, [], shown =>
        {
            shown.Grid.SelectedIndex = selected;
            _ = shown.Changes();
            var seen = "";
            shown.Sink.Handler = (_, raised, _) =>
            {
                if (raised.Name == "Changed")
                    seen += $"{shown.Grid.SelectedIndex} of {shown.Grid.ItemCount}";
            };
            shown.Grid.ItemsSource = Numbered(3);
            return (shown.Changes(), seen, shown.Texts());
        });

        Assert.AreEqual(expected, raised);
        Assert.AreEqual(read, seen);
        Expect.Lines(["row 0", "row 1", "row 2"], texts);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "No columns")]
    [DataRow(1, DisplayName = "A column")]
    public void ARowOutOfView_SelectedFromCode_IsBroughtIntoView(int columns)
    {
        var (before, after) = With(Numbered(50), [.. NameAndPrice.Take(columns)], shown =>
        {
            var before = shown.Texts();
            shown.Grid.SelectedIndex = 30;
            shown.Settle();
            return (before, shown.Texts());
        });

        CollectionAssert.DoesNotContain(before, "row 30");
        CollectionAssert.Contains(after, "row 30");
    }

    [TestMethod]
    public void AHundredThousandRows_MakeContainersForTheRowsInViewOnly()
    {
        var (top, end, inView, last) = With(Numbered(100_000), [], shown =>
        {
            var rows = shown.Rows;
            var top = rows.GetRealizedContainers().Count();
            var panel = (VirtualizingStackPanel)rows.ItemsPanelRoot!;
            var inView = rows.Scroll!.Viewport.Height / rows.ContainerFromIndex(0)!.Bounds.Height * (1 + 2 * panel.CacheLength);
            shown.Grid.Focus();
            shown.Key(Key.End, PhysicalKey.End);
            return (top, rows.GetRealizedContainers().Count(), (int)Math.Ceiling(inView) + 1, shown.Texts()[^1]);
        });

        Assert.IsTrue(top > 1 && top <= inView, $"{top} containers, {inView} rows in view");
        Assert.IsTrue(end > 1 && end <= inView, $"{end} containers, {inView} rows in view");
        Assert.AreEqual("row 99999", last);
    }

    [TestMethod]
    public void RightScrollsSideways_WithTheHeaders_AndAMoveDownKeepsThePlace()
    {
        var (before, header, cell, after) = With(Wood, [new("Name") { Width = 150 }, new("Price") { Width = 150 }], shown =>
        {
            shown.Grid.SelectedIndex = 0;
            shown.Grid.Focus();
            var before = shown.LeftOf("Price");
            shown.Key(Key.Right, PhysicalKey.ArrowRight);
            var (header, cell) = (shown.LeftOf("Price"), shown.LeftOf("12.5"));
            shown.Key(Key.Down, PhysicalKey.ArrowDown);
            return (before, header, cell, shown.LeftOf("Price"));
        });

        Assert.IsLessThan(before, header);
        Assert.AreEqual(header, cell);
        Assert.AreEqual(header, after);
    }
}
