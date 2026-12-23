using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A DataGrid: a control that shows a <see cref="ComponentClasses.DataGrid"/> component, a table of texts whose rows a program assigns.
/// </summary>
/// <remarks>
/// <para>
/// It draws its background in its <c>BackColor</c>, inside the edge its <c>BorderStyle</c> and <c>Appearance</c> give it: a single
/// border is a sunken edge when 3-D, and one pixel when flat. Its <c>Font</c> and <c>ForeColor</c> are those of its rows' text.
/// </para>
/// <para>
/// Each of its <c>Columns</c> shows the column of <see cref="ItemsSource"/> at the same position, as wide as its <c>Width</c>, its text
/// aligned as its <c>Alignment</c> says. A column past the source's is empty, and a source's column past the last one is not shown. A grid
/// with no <c>Columns</c> shows every column of its source, all of equal width.
/// </para>
/// <para>
/// The headers of its <c>Columns</c> are in a row along the top, unless <c>HideColumnHeaders</c> is set. Where <c>GridLines</c> is set, a
/// line is drawn at the right edge of each column.
/// </para>
/// <para>
/// A left press on a row selects it. Up, Down, Home, End, Page Up and Page Down move the selection, and Left and Right scroll sideways. It
/// raises Changed, then SelectionChanged, once each time the selected row changes, whatever changes it.
/// </para>
/// </remarks>
public sealed class RDFormsDataGrid : Control, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private readonly RDFormsEdge edge = new();
    private readonly DataGridColumns headers = new() { RenderTransform = new TranslateTransform() };
    private readonly DataGridRows rows = new();
    private IBrush background = Brushes.Transparent;
    // Set while the grid changes the selection itself, and reports the change once it is done.
    private bool selecting;

    static RDFormsDataGrid()
    {
        ControlKeys.Attach<RDFormsDataGrid>();
        ControlEvents.AttachMouse<RDFormsDataGrid>(DblClick.InPlaceOfMouseDown);
        ControlEvents.AttachFocus<RDFormsDataGrid>();
    }

    /// <summary>
    /// Creates a control that shows a DataGrid.
    /// </summary>
    /// <param name="instance">The DataGrid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a DataGrid.</exception>
    public RDFormsDataGrid(ComponentInstance instance)
    {
        this.instance = instance;
        Focusable = true;
        var body = new DockPanel { ClipToBounds = true };
        DockPanel.SetDock(headers, Dock.Top);
        body.Children.Add(headers);
        body.Children.Add(rows);
        edge.Child = body;
        VisualChildren.Add(edge);
        LogicalChildren.Add(edge);
        rows.AddHandler(ScrollViewer.ScrollChangedEvent, (_, _) => ((TranslateTransform)headers.RenderTransform!).X = -(rows.Scroll?.Offset.X ?? 0));
        // The user's press, or an assistive tool's selection.
        rows.SelectionChanged += (_, _) =>
        {
            if (!selecting)
                ValueEvents.Selected(this);
        };
        ComponentBinding.Bind(this, instance, ComponentClasses.DataGrid, Apply);
    }

    /// <summary>
    /// The texts of the rows: the first dimension is the rows and the second the columns, whatever their lower bounds; or
    /// <see langword="null"/> for no rows. Setting it replaces every row and selects none, and raises Changed, then SelectionChanged, where a
    /// row was selected.
    /// </summary>
    public string[,]? ItemsSource
    {
        get => rows.Texts;
        set
        {
            var selected = SelectedIndex >= 0;
            Quietly(() => rows.ShowRows(value));
            if (selected)
                ValueEvents.Selected(this);
        }
    }

    /// <summary>
    /// The number of rows.
    /// </summary>
    public int ItemCount => rows.ItemCount;

    /// <summary>
    /// The selected row, from 0, or -1 for none. Setting it brings the row into view, and raises Changed, then SelectionChanged, where it is
    /// another row.
    /// </summary>
    /// <exception cref="FormErrorException">Set outside -1 to <see cref="ItemCount"/> - 1: 380, Invalid property value.</exception>
    public int SelectedIndex
    {
        get => rows.SelectedIndex;
        set
        {
            if (value < -1 || value >= ItemCount)
                throw new FormErrorException(FormError.InvalidPropertyValue);
            if (value == SelectedIndex)
                return;
            Quietly(() => rows.SelectedIndex = value);
            ValueEvents.Selected(this);
        }
    }

    private void Quietly(Action change)
    {
        selecting = true;
        try
        {
            change();
        }
        finally
        {
            selecting = false;
        }
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.List);

    /// <inheritdoc/>
    public override void Render(DrawingContext context) => context.FillRectangle(background, new Rect(Bounds.Size));

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key is Key.Left or Key.Right)
        {
            if (rows.Scroll is ScrollViewer viewer)
                (e.Key == Key.Left ? (Action)viewer.LineLeft : viewer.LineRight)();
            e.Handled = true;
        }
        else if (ListClicks.KeyTarget(rows, e.Key, SelectedIndex) is { } target)
        {
            ListClicks.Reach(rows, target);
            SelectedIndex = target;
            e.Handled = true;
        }
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.BorderStyle) or nameof(P.Appearance):
                edge.Edge = RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance));
                break;
            case nameof(P.Columns) or nameof(P.HideColumnHeaders) or nameof(P.GridLines):
                var columns = instance.Get(P.Columns);
                headers.Show(columns, instance.Get(P.HideColumnHeaders) ? [] : columns.Select(column => DataGridColumns.Header(this, column)));
                rows.ShowColumns(columns, instance.Get(P.GridLines) ? ComponentBinding.Brush(this, SystemColor.ButtonFace) : null);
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
