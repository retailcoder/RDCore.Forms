using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A TreeView: a control that shows a <see cref="ComponentClasses.TreeView"/> component, a list of items that have items under them.
/// </summary>
/// <remarks>
/// <para>
/// It draws its background in its <c>BackColor</c>, inside the edge its <c>BorderStyle</c> and <c>Appearance</c> give it. The items under an
/// item are shown, a step to the right of it, while it is <c>Expanded</c>.
/// </para>
/// <para>
/// A left press on an item selects it, and its release over the same item raises ItemClick, after MouseUp. A press on an item's arrow expands or
/// collapses it, and selects nothing. A double click raises one ItemClick, then DblClick, then expands or collapses the item.
/// </para>
/// <para>
/// Up, Down, Home, End, Page Up and Page Down move the selection over the items shown. Right expands the selected item, or selects the first one
/// under it. Left collapses it, or selects the one it is under. A character typed selects the next item shown whose text starts with it, without
/// regard to case. A key raises no ItemClick.
/// </para>
/// <para>
/// It raises Changed, then SelectionChanged, once each time another item is selected, whatever selects it. Where the selected item is
/// removed, none is selected, and where an item above it is collapsed, that one is.
/// </para>
/// </remarks>
public sealed class RDFormsTreeView : Control, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private readonly RDFormsEdge edge = new();
    private readonly TreeViewRows rows;
    private IBrush background = Brushes.Transparent;
    // The identities of the selected item, of the one to bring into view, and of those the pointer pressed and clicked.
    private object? selected;
    private object? reached;
    private object? pressed;
    private object? clicked;
    // The items changed since the rows were made, and the rows are to be brought up to date.
    private bool stale = true;
    private bool waiting;

    static RDFormsTreeView()
    {
        ControlKeys.Attach<RDFormsTreeView>();
        // An item is pressed before its MouseDown and MouseUp, whose handlers can change the items.
        PointerPressedEvent.AddClassHandler<RDFormsTreeView>((tree, e) => tree.Press(e), handledEventsToo: true);
        PointerReleasedEvent.AddClassHandler<RDFormsTreeView>((tree, e) => tree.Release(e), handledEventsToo: true);
        ControlEvents.AttachMouse<RDFormsTreeView>(DblClick.InPlaceOfMouseDown);
        // After AttachMouse, so that these follow DblClick and MouseUp.
        PointerPressedEvent.AddClassHandler<RDFormsTreeView>((tree, _) => tree.ToggleDoubleClicked(), handledEventsToo: true);
        PointerReleasedEvent.AddClassHandler<RDFormsTreeView>((tree, _) => tree.RaiseItemClick(), handledEventsToo: true);
        ControlEvents.AttachFocus<RDFormsTreeView>();
    }

    /// <summary>
    /// Creates a control that shows a TreeView.
    /// </summary>
    /// <param name="instance">The TreeView.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a TreeView.</exception>
    public RDFormsTreeView(ComponentInstance instance)
    {
        this.instance = instance;
        Focusable = true;
        rows = new TreeViewRows(this);
        edge.Child = rows;
        VisualChildren.Add(edge);
        LogicalChildren.Add(edge);
        // An item can only be brought into view once the rows are laid out.
        Loaded += (_, _) => Update();
        ComponentBinding.Bind(this, instance, ComponentClasses.TreeView, Apply);
    }

    /// <summary>
    /// The selected item, or <see langword="null"/> for none. Setting it expands the items it is under and brings it into view, and raises
    /// Changed, then SelectionChanged, where it is another item.
    /// </summary>
    /// <exception cref="FormErrorException">Set to an item the tree does not have: 380, Invalid property value.</exception>
    public TreeItem? SelectedItem
    {
        get => Current(selected);
        set
        {
            if (value is not null)
                Reveal(value, FormError.InvalidPropertyValue);
            Select(value?.Identity);
        }
    }

    /// <summary>
    /// The <see cref="TextItem.Value"/> of the selected item, or <c>Null</c> where there is none.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set to a value that no item has: 380, Invalid property value. Set to an object or an array: 13, Type mismatch. Nothing changes.
    /// </exception>
    /// <remarks>
    /// Setting it sets <see cref="SelectedItem"/> to the item that has the value: the selected one where that has it, and else the first of the whole
    /// tree, an item coming before those under it. Two values are the same where their texts are, without regard to case. A value with no text
    /// (<c>Null</c>, <c>Empty</c> or "") that no item has selects none.
    /// </remarks>
    public FormValue SelectedValue
    {
        get => SelectedItem?.Value ?? FormValue.Null;
        set
        {
            var items = TreeItem.Everything(Index.Top).Select(each => each.Item).ToList();
            var index = ListMembers.IndexOfValue(items, items.FindIndex(item => ReferenceEquals(item.Identity, selected)), value);
            SelectedItem = index < 0 ? null : items[index];
        }
    }

    /// <summary>
    /// Expands the items an item is under, and scrolls it into view: the item's <c>EnsureVisible</c>.
    /// </summary>
    /// <param name="item">The item, as it is or as it was before it was changed.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">The tree does not have the item: 381, Invalid property array index.</exception>
    public void EnsureVisible(TreeItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Reveal(item, FormError.InvalidPropertyArrayIndex);
    }

    private TreeItemIndex Index => TreeItemIndex.Of(instance);

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.Tree);

    /// <inheritdoc/>
    public override void Render(DrawingContext context) => context.FillRectangle(background, new Rect(Bounds.Size));

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        Update();
        var item = SelectedItem;
        if (e.Key == Key.Right)
        {
            if (item is { Items.Count: > 0, Expanded: false })
                Expand(item.Identity, true);
            else if (item is { Items.Count: > 0 })
                Reach(item.Items[0].Identity);
        }
        else if (e.Key == Key.Left)
        {
            if (item is { Items.Count: > 0, Expanded: true })
                Expand(item.Identity, false);
            else if (item is not null && Index.Find(item.Identity)?.Parent is { } above)
                Reach(above.Item.Identity);
        }
        else if (ListClicks.KeyTarget(rows, e.Key, rows.SelectedIndex) is { } target)
            Reach(rows.At(target)!.Identity);
        else
            return;
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (e.Handled || string.IsNullOrEmpty(e.Text))
            return;
        e.Handled = true;
        foreach (var character in e.Text)
        {
            Update();
            if (rows.ItemCount > 0 && ListSearch.NextStartingWith(rows.Items, rows.SelectedIndex, character) is { } index)
                Reach(rows.At(index)!.Identity);
        }
    }

    // Selects an item, or clears its selection, as an assistive tool does.
    internal void Choose(object? identity, bool chosen)
    {
        if (chosen && Current(identity) is not null)
            Reach(identity);
        else if (!chosen && ReferenceEquals(identity, selected))
            Select(null);
    }

    // Shows or hides the items under an item that has some.
    internal void Expand(object identity, bool expanded)
    {
        if (Index.Find(identity) is not { Item: { Items.Count: > 0 } item } node || item.Expanded == expanded)
            return;
        var beside = TreeItems.Of(instance, node.Parent?.Item);
        beside.Replace(beside.IndexOf(item), item with { Expanded = expanded });
    }

    private TreeItem? Current(object? identity) => identity is null ? null : Index.Find(identity)?.Item;

    // The row under the pointer.
    private TreeViewRow? RowAt(PointerEventArgs e) => rows.At(ListClicks.IndexAt(rows, rows.InputHitTest(e.GetPosition(rows))));

    private void Press(PointerPressedEventArgs e)
    {
        pressed = null;
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed || RowAt(e) is not { } row)
            return;
        if (e.Source is TreeViewGlyph { Expanded: { } expanded })
            Expand(row.Identity, !expanded);
        else if (Current(row.Identity) is not null)
        {
            pressed = row.Identity;
            Select(row.Identity);
        }
    }

    private void Release(PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left)
            return;
        clicked = pressed is not null && !FormDrags.IsDragged(e) && ReferenceEquals(RowAt(e)?.Identity, pressed) ? pressed : null;
        pressed = null;
    }

    private void ToggleDoubleClicked()
    {
        if (ControlEvents.IsSecondPress(this) && Current(pressed) is { } item)
            Expand(item.Identity, !item.Expanded);
    }

    private void RaiseItemClick()
    {
        var item = Current(clicked);
        clicked = null;
        if (item is not null && !ControlEvents.IsSecondPress(this))
            RDFormsControl.Raise(this, Events.TreeItemClick, FormValue.FromObject(item));
    }

    // Expands the items above one, which then comes into view. The error is that of an item the tree does not have.
    private void Reveal(TreeItem item, FormError notFound)
    {
        var node = Index.Find(item.Identity) ?? throw new FormErrorException(notFound);
        for (var above = node.Parent; above is not null; above = above.Parent)
            Expand(above.Item.Identity, true);
        reached = item.Identity;
        UpdateLater();
    }

    // Selects an item that is shown, and brings it into view.
    private void Reach(object? identity)
    {
        reached = identity;
        UpdateLater();
        Select(identity);
    }

    private void Select(object? identity)
    {
        if (ReferenceEquals(identity, selected))
            return;
        selected = identity;
        UpdateLater();
        ValueEvents.Selected(this);
    }

    private void ItemsChanged()
    {
        stale = true;
        UpdateLater();
        if (selected is null)
            return;
        var shown = Index.Find(selected);
        for (var above = shown?.Parent; above is not null; above = above.Parent)
            if (!above.Item.Expanded)
                shown = above;
        Select(shown?.Item.Identity);
    }

    // A program that fills the tree in a loop has its rows made once, before the next drawing or the next key.
    private void UpdateLater()
    {
        if (waiting)
            return;
        waiting = true;
        Dispatcher.UIThread.Post(Update);
    }

    private void Update()
    {
        waiting = false;
        if (stale)
        {
            stale = false;
            rows.Show([.. TreeItem.Everything(Index.Top, shownOnly: true).Select(each =>
                new TreeViewRow(each.Item.Identity, each.Item.Text, each.Depth, each.Item.Items.Count > 0 ? each.Item.Expanded : null))]);
        }
        rows.SelectedIndex = rows.IndexOf(selected);
        if (reached is null || !IsLoaded)
            return;
        if (rows.IndexOf(reached) is >= 0 and var index)
            rows.ScrollIntoView(index);
        reached = null;
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.Items):
                ItemsChanged();
                break;
            case nameof(P.BorderStyle) or nameof(P.Appearance):
                edge.Edge = RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance));
                break;
            case nameof(P.BackColor):
                background = ComponentBinding.Brush(this, e.After);
                InvalidateVisual();
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }
}
