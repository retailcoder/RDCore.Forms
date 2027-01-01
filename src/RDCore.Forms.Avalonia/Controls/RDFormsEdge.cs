using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// The edges VB draws around its controls.
/// </summary>
public enum RDFormsEdgeStyle
{
    /// <summary>
    /// No edge.
    /// </summary>
    None,

    /// <summary>
    /// One pixel of the window frame colour: a flat control's single border.
    /// </summary>
    Single,

    /// <summary>
    /// A sunken edge two pixels deep: a 3-D control's single border. The button shadow over the dark shadow at the top and left, and
    /// the 3-D light inside the button highlight at the bottom and right.
    /// </summary>
    Sunken,

    /// <summary>
    /// An etched line two pixels wide: a Frame's border. The button shadow, with the button highlight inside it.
    /// </summary>
    Etched,

    /// <summary>
    /// A raised edge two pixels wide: the 3-D light over the button highlight at the top and left, and the dark shadow outside the button
    /// shadow at the bottom and right.
    /// </summary>
    Raised,

    /// <summary>
    /// A ridge two pixels wide: the etched line's colours, the other way round.
    /// </summary>
    Bump,
}

/// <summary>
/// A decorator that draws one of VB's edges around its child, and insets the child by the edge's width.
/// </summary>
public sealed class RDFormsEdge : Decorator
{
    /// <summary>
    /// The edge drawn.
    /// </summary>
    public static readonly StyledProperty<RDFormsEdgeStyle> EdgeProperty = AvaloniaProperty.Register<RDFormsEdge, RDFormsEdgeStyle>(nameof(Edge));

    static RDFormsEdge()
    {
        AffectsMeasure<RDFormsEdge>(EdgeProperty);
        // Its colours are system colours, drawn in its theme variant.
        AffectsRender<RDFormsEdge>(EdgeProperty, ThemeVariantScope.ActualThemeVariantProperty);
        EdgeProperty.Changed.AddClassHandler<RDFormsEdge>((edge, _) => edge.Padding = new Thickness(WidthOf(edge.Edge)));
    }

    /// <summary>
    /// The edge drawn.
    /// </summary>
    public RDFormsEdgeStyle Edge
    {
        get => GetValue(EdgeProperty);
        set => SetValue(EdgeProperty, value);
    }

    /// <summary>
    /// How wide an edge is, in pixels: the inset of a control's client area.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>0, 1 or 2.</returns>
    public static double WidthOf(RDFormsEdgeStyle edge) => edge switch
    {
        RDFormsEdgeStyle.Single => 1,
        RDFormsEdgeStyle.Sunken or RDFormsEdgeStyle.Etched or RDFormsEdgeStyle.Raised or RDFormsEdgeStyle.Bump => 2,
        _ => 0,
    };

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var (w, h) = (Bounds.Width, Bounds.Height);
        if (w <= 0 || h <= 0)
            return;
        switch (Edge)
        {
            case RDFormsEdgeStyle.Single:
                Ring(context, 0, w, h, LineColor, LineColor);
                break;
            case RDFormsEdgeStyle.Sunken:
                Ring(context, 0, w, h, SystemColor.ButtonShadow, SystemColor.ButtonHighlight);
                Ring(context, 1, w, h, SystemColor.ThreeDDarkShadow, SystemColor.ThreeDLight);
                break;
            case RDFormsEdgeStyle.Etched:
                Ring(context, 0, w, h, SystemColor.ButtonShadow, SystemColor.ButtonHighlight);
                Ring(context, 1, w, h, SystemColor.ButtonHighlight, SystemColor.ButtonShadow);
                break;
            case RDFormsEdgeStyle.Raised:
                Ring(context, 0, w, h, SystemColor.ThreeDLight, SystemColor.ThreeDDarkShadow);
                Ring(context, 1, w, h, SystemColor.ButtonHighlight, SystemColor.ButtonShadow);
                break;
            case RDFormsEdgeStyle.Bump:
                Ring(context, 0, w, h, SystemColor.ButtonHighlight, SystemColor.ButtonShadow);
                Ring(context, 1, w, h, SystemColor.ButtonShadow, SystemColor.ButtonHighlight);
                break;
        }
    }

    // The colour of a Single edge: its control's BorderColor, where it has one.
    internal FormColor LineColor
    {
        get => lineColor;
        set
        {
            lineColor = value;
            InvalidateVisual();
        }
    }

    private FormColor lineColor = FormColor.FromSystem(SystemColor.WindowFrame);

    private void Ring(DrawingContext context, double at, double w, double h, SystemColor topLeft, SystemColor bottomRight) =>
        Ring(context, at, w, h, FormColor.FromSystem(topLeft), FormColor.FromSystem(bottomRight));

    // One pixel ring, inset by `at`: its top and left in one colour, its bottom and right in another.
    private void Ring(DrawingContext context, double at, double w, double h, FormColor topLeft, FormColor bottomRight)
    {
        var light = ComponentBinding.Brush(this, topLeft);
        var dark = ComponentBinding.Brush(this, bottomRight);
        context.FillRectangle(light, new Rect(at, at, Math.Max(0, w - 2 * at), 1));
        context.FillRectangle(light, new Rect(at, at, 1, Math.Max(0, h - 2 * at)));
        context.FillRectangle(dark, new Rect(at, h - at - 1, Math.Max(0, w - 2 * at), 1));
        context.FillRectangle(dark, new Rect(w - at - 1, at, 1, Math.Max(0, h - 2 * at)));
    }

    // The edge of a control's BorderStyle and Appearance: a single border is one pixel when flat, and sunken, raised, etched or a ridge otherwise.
    internal static RDFormsEdgeStyle Of(Model.BorderStyle border, Model.Appearance appearance) =>
        border == Model.BorderStyle.None ? RDFormsEdgeStyle.None : appearance switch
        {
            Model.Appearance.Flat => RDFormsEdgeStyle.Single,
            Model.Appearance.Raised => RDFormsEdgeStyle.Raised,
            Model.Appearance.Etched => RDFormsEdgeStyle.Etched,
            Model.Appearance.Bump => RDFormsEdgeStyle.Bump,
            _ => RDFormsEdgeStyle.Sunken,
        };
}
