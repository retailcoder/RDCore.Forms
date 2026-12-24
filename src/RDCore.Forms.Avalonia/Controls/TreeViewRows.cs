using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace RDCore.Forms.Avalonia.Controls;

// An item as a TreeView shows it. Expanded is null for one with no items under it.
internal sealed record TreeViewRow(object Identity, string Text, int Depth, bool? Expanded)
{
    // What a character typed looks for.
    public override string ToString() => Text;
}

// The items a TreeView shows, one below the other: a list whose panel makes a container for the rows in view only. The focus, the keys, the
// presses and the selection are the tree's, which tells this list the row to highlight.
internal sealed class TreeViewRows : ListBox
{
    private readonly RDFormsTreeView tree;
    private readonly AvaloniaList<TreeViewRow> rows = [];

    public TreeViewRows(RDFormsTreeView tree)
    {
        this.tree = tree;
        Focusable = false;
        Background = Brushes.Transparent;
        BorderThickness = default;
        Padding = default;
        // The tree says what comes into view, and when.
        AutoScrollToSelectedItem = false;
        ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Auto);
        // A screen reader finds the items in the tree itself.
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        ItemsSource = rows;
    }

    protected override Type StyleKeyOverride => typeof(ListBox);

    public TreeViewRow? At(int index) => index >= 0 && index < rows.Count ? rows[index] : null;

    public int IndexOf(object? identity)
    {
        for (var index = 0; index < rows.Count; index++)
            if (ReferenceEquals(rows[index].Identity, identity))
                return index;
        return -1;
    }

    // Shows other rows. Those that stay at the start and at the end keep their containers, and the list its place.
    public void Show(List<TreeViewRow> shown)
    {
        var most = Math.Min(rows.Count, shown.Count);
        var (before, after) = (0, 0);
        while (before < most && rows[before] == shown[before])
            before++;
        while (after < most - before && rows[rows.Count - 1 - after] == shown[shown.Count - 1 - after])
            after++;
        if (rows.Count > before + after)
            rows.RemoveRange(before, rows.Count - before - after);
        if (shown.Count > before + after)
            rows.InsertRange(before, shown.GetRange(before, shown.Count - before - after));
    }

    public override bool UpdateSelectionFromEvent(Control container, RoutedEventArgs eventArgs) => false;

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) => new Container(this);

    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        if (item is not TreeViewRow row || container is not ListBoxItem shown)
            return;
        shown.Focusable = false;
        shown.Padding = default;
        AutomationProperties.SetName(shown, row.Text);
        var glyph = new TreeViewGlyph(row.Expanded);
        DockPanel.SetDock(glyph, Dock.Left);
        shown.Content = new DockPanel
        {
            Margin = new Thickness(TreeViewGlyph.Side * row.Depth, 1, 2, 1),
            Children = { glyph, new TextBlock { Text = row.Text } },
        };
    }

    // A row, as UI Automation selects, expands and collapses it.
    private sealed class Container : RDFormsListItem
    {
        private readonly TreeViewRows rows;

        public Container(TreeViewRows rows)
            : base(index => index == rows.SelectedIndex, (index, selected) => rows.tree.Choose(rows.At(index)?.Identity, selected)) => this.rows = rows;

        protected override AutomationPeer OnCreateAutomationPeer() => new TreeItemPeer(this, rows);
    }

    private sealed class TreeItemPeer(Container owner, TreeViewRows rows) : RDFormsListItem.Peer(owner), IExpandCollapseProvider
    {
        private TreeViewRow? Row => rows.At(rows.IndexFromContainer(Owner));

        ExpandCollapseState IExpandCollapseProvider.ExpandCollapseState => Row?.Expanded switch
        {
            true => ExpandCollapseState.Expanded,
            false => ExpandCollapseState.Collapsed,
            null => ExpandCollapseState.LeafNode,
        };

        bool IExpandCollapseProvider.ShowsMenu => false;

        void IExpandCollapseProvider.Expand() => Expand(true);

        void IExpandCollapseProvider.Collapse() => Expand(false);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TreeItem;

        private void Expand(bool expanded)
        {
            if (!IsEnabled())
                throw new ElementNotEnabledException();
            if (Row is { } row)
                rows.tree.Expand(row.Identity, expanded);
        }
    }
}

// What a press expands or collapses an item by, left of its text: an arrow that points right where the item is collapsed and down where it is
// expanded, and room alone for an item with none under it.
internal sealed class TreeViewGlyph : Control
{
    public const double Side = 16;

    static TreeViewGlyph() => AffectsRender<TreeViewGlyph>(TextElement.ForegroundProperty);

    public TreeViewGlyph(bool? expanded)
    {
        Expanded = expanded;
        Width = Side;
    }

    public bool? Expanded { get; }

    public override void Render(DrawingContext context)
    {
        if (Expanded is not { } expanded)
            return;
        // All of it takes the press, not the arrow alone.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var (centre, pen) = (new Rect(Bounds.Size).Center, new Pen(TextElement.GetForeground(this), 1.5));
        Point At(double along, double across) => centre + (expanded ? new Point(across, along) : new Point(along, across));
        context.DrawLine(pen, At(-2, -4), At(2, 0));
        context.DrawLine(pen, At(2, 0), At(-2, 4));
    }
}
