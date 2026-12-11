using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB ListView: a control that shows a <see cref="ComponentClasses.ListView"/> component.
/// </summary>
/// <remarks>
/// <para>
/// It draws its background in its <c>BackColor</c>, inside the edge its <c>BorderStyle</c> and <c>Appearance</c> give it: a single
/// border is a sunken edge when 3-D, and one pixel when flat. Its <c>Font</c> and <c>ForeColor</c> are the text its items will draw in.
/// </para>
/// <para>
/// It has no items yet, so every view of it shows an empty body. Its <c>Checkboxes</c>, <c>FullRowSelect</c>, <c>MultiSelect</c>,
/// <c>HideSelection</c> and image lists have nothing to show until it has.
/// </para>
/// <para>
/// The report view shows its <c>ColumnHeaders</c> in a row along the top, each as wide as its <c>Width</c> in pixels, its text aligned
/// as its <c>Alignment</c> says, unless <c>HideColumnHeaders</c> is set; and, where <c>GridLines</c> is set, a line at the right edge of
/// each column below them. The other views show neither.
/// </para>
/// </remarks>
public sealed class RDFormsListView : Control
{
    private readonly ComponentInstance instance;
    private readonly Panel body = new() { ClipToBounds = true };
    private readonly RDFormsEdge edge = new();
    private readonly ListViewColumns columns = new();
    private IBrush background = Brushes.Transparent;

    /// <summary>
    /// Creates a control that shows a ListView.
    /// </summary>
    /// <param name="instance">The ListView.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a ListView.</exception>
    public RDFormsListView(ComponentInstance instance)
    {
        this.instance = instance;
        VisualChildren.Add(edge);
        LogicalChildren.Add(edge);
        body.Children.Add(columns);
        edge.Child = body;
        ComponentBinding.Bind(this, instance, ComponentClasses.ListView, Apply);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.List);

    /// <inheritdoc/>
    public override void Render(DrawingContext context) => context.FillRectangle(background, new Rect(Bounds.Size));

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.BorderStyle) or nameof(P.Appearance):
                edge.Edge = RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance));
                break;
            case nameof(P.View) or nameof(P.HideColumnHeaders) or nameof(P.GridLines) or nameof(P.ColumnHeaders):
                var report = instance.Get(P.View) == ListViewMode.Report;
                columns.Show(this, report ? instance.Get(P.ColumnHeaders) : [], !instance.Get(P.HideColumnHeaders), report && instance.Get(P.GridLines));
                break;
            case nameof(P.BackColor):
                background = ComponentBinding.Brush(this, e.After);
                InvalidateVisual();
                break;
            case nameof(P.ForeColor):
                SetValue(TextElement.ForegroundProperty, ComponentBinding.Brush(this, e.After));
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }
}
