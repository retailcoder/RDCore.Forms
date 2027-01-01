// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RDCore.Forms.Drawing;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB Line: a control that draws a <see cref="ComponentClasses.Line"/> component, pixel for pixel as VB6 draws it.
/// </summary>
/// <remarks>
/// <para>
/// Its ends, <c>X1</c>, <c>Y1</c>, <c>X2</c> and <c>Y2</c>, are in its container's scale, as
/// <see cref="DrawingScale.Of(ComponentInstance?)"/> gives it: the form's or a PictureBox's <c>ScaleMode</c>, and pixels in a Frame.
/// Each end is held as whole twips, rounded half to even, and drawn on the pixel nearest them. The line follows its ends and its
/// container's scale as they change.
/// </para>
/// <para>
/// A line one pixel wide is GDI's: every pixel from the first end up to the second, the second left out, stepping as a midpoint line
/// does, and dashed by its <c>LineStyle</c> counting pixels from the first end. A wider line is solid whatever its
/// <c>LineStyle</c> and covers both ends; across, it covers <c>LineWidth</c> rows centred on the end's row, the extra one above
/// where the width is even, and a vertical line the same in columns, the extra one to the left. Inside Solid draws as Solid, and
/// Transparent draws nothing. Every <c>DrawMode</c> draws as Copy Pen, 13.
/// </para>
/// <para>
/// It covers the rectangle around its ends and pen, and takes no input: a click on it is a click on what is under it.
/// </para>
/// </remarks>
public sealed class RDFormsLine : Control
{
    private readonly ComponentInstance instance;
    private readonly double[] twips = new double[4];
    private ComponentInstance? followed;
    private IBrush brush = Brushes.Black;
    private LineStyle style = LineStyle.Solid;
    private int width = 1;

    /// <summary>
    /// Creates a control that draws a Line.
    /// </summary>
    /// <param name="instance">The Line.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a Line.</exception>
    public RDFormsLine(ComponentInstance instance)
    {
        IsHitTestVisible = false;
        this.instance = instance;
        ComponentBinding.Bind(this, instance, ComponentClasses.Line, Apply);
    }

    /// <summary>
    /// Its first end, in whole twips from its container's inside corner.
    /// </summary>
    public Point Start => new(twips[0], twips[1]);

    /// <summary>
    /// Its second end, in whole twips from its container's inside corner.
    /// </summary>
    public Point End => new(twips[2], twips[3]);

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(instance.Container);
        Place();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Follow(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Follow(ComponentInstance? container)
    {
        if (followed is not null)
            followed.PropertyChanged -= OnContainerChanged;
        followed = container;
        if (followed is not null)
            followed.PropertyChanged += OnContainerChanged;
    }

    private void OnContainerChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        if (RDFormsDrawingLayer.AffectsScale(e.Property))
            Place();
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.X1) or nameof(P.Y1) or nameof(P.X2) or nameof(P.Y2):
                Place();
                break;
            case nameof(P.LineWidth):
                width = (short)e.After!;
                Place();
                break;
            case nameof(P.BorderColor):
                brush = ComponentBinding.Brush(this, e.After);
                InvalidateVisual();
                break;
            case nameof(P.LineStyle):
                style = (LineStyle)e.After!;
                InvalidateVisual();
                break;
            case nameof(P.DrawMode):
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }

    // The rectangle its two ends make on its container, in pixels: a level line's has no height, an upright one's no width.
    internal Rect Ends =>
        new Rect(new Point(twips[0] / ScaleModeExtensions.TwipsPerPixel, twips[1] / ScaleModeExtensions.TwipsPerPixel),
            new Point(twips[2] / ScaleModeExtensions.TwipsPerPixel, twips[3] / ScaleModeExtensions.TwipsPerPixel)).Normalize();

    // The rectangle a line covers on its container, in pixels: its pixels and the width of its pen, with a pixel to spare.
    private Rect LineBounds()
    {
        var pad = Math.Max(1, width) + 1;
        int x1 = RDFormsDrawingLayer.Pixel(twips[0]), y1 = RDFormsDrawingLayer.Pixel(twips[1]);
        int x2 = RDFormsDrawingLayer.Pixel(twips[2]), y2 = RDFormsDrawingLayer.Pixel(twips[3]);
        return new Rect(Math.Min(x1, x2) - pad, Math.Min(y1, y2) - pad, Math.Abs((double)x2 - x1) + 2 * pad + 1,
            Math.Abs((double)y2 - y1) + 2 * pad + 1);
    }

    private void Place()
    {
        var scale = RDFormsDrawingLayer.ScaleOf(instance.Container);
        (twips[0], twips[1]) = RDFormsDrawingLayer.WholeTwips(scale, instance.Get(P.X1), instance.Get(P.Y1));
        (twips[2], twips[3]) = RDFormsDrawingLayer.WholeTwips(scale, instance.Get(P.X2), instance.Get(P.Y2));
        // They count from the corner of the panel the Line is in.
        var origin = FormLayout.OriginOf(instance);
        var (x, y) = ((int)Math.Round(origin.X * ScaleModeExtensions.TwipsPerPixel), (int)Math.Round(origin.Y * ScaleModeExtensions.TwipsPerPixel));
        (twips[0], twips[1], twips[2], twips[3]) = (twips[0] + x, twips[1] + y, twips[2] + x, twips[3] + y);
        var bounds = LineBounds();
        Canvas.SetLeft(this, bounds.X);
        Canvas.SetTop(this, bounds.Y);
        ComponentBinding.CutOff(this, instance, bounds.X, bounds.Y);
        Width = bounds.Width;
        Height = bounds.Height;
        InvalidateVisual();
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var origin = LineBounds();
        GdiDrawing.Line(context, brush,
            RDFormsDrawingLayer.Pixel(twips[0]) - (int)origin.X, RDFormsDrawingLayer.Pixel(twips[1]) - (int)origin.Y,
            RDFormsDrawingLayer.Pixel(twips[2]) - (int)origin.X, RDFormsDrawingLayer.Pixel(twips[3]) - (int)origin.Y, width, style);
    }
}
