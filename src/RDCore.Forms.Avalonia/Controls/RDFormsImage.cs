// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB Image: a control that shows a <see cref="ComponentClasses.Image"/> component.
/// </summary>
/// <remarks>
/// <para>
/// Its single border is the edge its <c>Appearance</c> names, a sunken one by default, and a flat one is a line of its <c>BorderColor</c>. It
/// paints its <c>BackColor</c> where its <c>BackStyle</c> is Opaque, which it is not by default. Its <c>Picture</c> is drawn inside its
/// border: stretched over the whole of it where <c>PictureSizeMode</c> is Stretch, scaled to fit it with its proportions kept and centred where it is Zoom, and otherwise
/// at its own size in pixels from the top left corner, clipped. A metafile
/// is not drawn. Neither is a picture <see cref="RDFormsPicture.Decode"/> refuses, and <see cref="PictureError"/> says why.
/// </para>
/// <para>
/// Where <c>PictureSizeMode</c> is Clip and <c>AutoSize</c> is True, its default, it takes its picture's size inside its border as its
/// <c>Picture</c> changes, its <c>PictureSizeMode</c> becomes Clip or its <c>AutoSize</c> True, and its <c>Left</c> and
/// <c>Top</c> go to whole pixels. It keeps its size where its <c>Picture</c> is cleared, and a size set by code also when the same picture is set again.
/// On a form in the format 2026.1, it also keeps a width or a height that its <c>Anchor</c> or its <c>Dock</c> gives it.
/// </para>
/// <para>
/// It takes no focus. It raises Click, DblClick, MouseDown, MouseMove and MouseUp, MouseUp before Click; Click only where the release
/// is over the image again. The whole rectangle takes the pointer, where it draws nothing too.
/// </para>
/// </remarks>
public sealed class RDFormsImage : Control, ICustomHitTest
{
    private readonly ComponentInstance instance;
    private readonly RDFormsEdge edge = new();
    private readonly RDFormsPicture.Holder picture = new();
    private IBrush background = Brushes.Transparent;
    private PictureSizeMode mode;

    static RDFormsImage()
    {
        ControlEvents.AttachMouse<RDFormsImage>(DblClick.InPlaceOfMouseDown);
        ControlEvents.AttachClick<RDFormsImage>(ClickRelease.OverTheControl);
    }

    /// <summary>
    /// Creates a control that shows an Image.
    /// </summary>
    /// <param name="instance">The Image.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not an Image.</exception>
    public RDFormsImage(ComponentInstance instance)
    {
        this.instance = instance;
        VisualChildren.Add(edge);
        LogicalChildren.Add(edge);
        ComponentBinding.Bind(this, instance, ComponentClasses.Image, Apply);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.Image);

    /// <summary>
    /// The edge its border is drawn with.
    /// </summary>
    public RDFormsEdgeStyle Edge => edge.Edge;

    /// <summary>
    /// The size in pixels of the picture it draws, or <see langword="null"/> where it draws none.
    /// </summary>
    public PixelSize? PictureSize => picture.Picture?.PixelSize;

    /// <summary>
    /// <see cref="FormError.InvalidPicture"/> where its component's <c>Picture</c> is refused and not drawn; otherwise
    /// <see langword="null"/>.
    /// </summary>
    public FormError? PictureError => picture.Error;

    /// <inheritdoc/>
    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        context.FillRectangle(background, new Rect(Bounds.Size));
        var inside = new Rect(Bounds.Size).Deflate(RDFormsEdge.WidthOf(edge.Edge));
        using (context.PushClip(inside))
        using (context.PushTransform(Matrix.CreateTranslation(inside.X, inside.Y)))
            RDFormsPicture.Draw(context, picture.Picture, inside.Size, mode);
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.BorderStyle) or nameof(P.Appearance):
                edge.Edge = EdgeOf();
                InvalidateVisual();
                break;
            case nameof(P.BorderColor):
                edge.LineColor = (FormColor)e.After!;
                break;
            case nameof(P.BackColor) or nameof(P.BackStyle):
                background = instance.Get(P.BackStyle) == BackStyle.Opaque ? ComponentBinding.Brush(this, instance.Get(P.BackColor)) : Brushes.Transparent;
                InvalidateVisual();
                break;
            case nameof(P.AutoSize):
                if (!Equals(e.Before, e.After))
                    FitToPicture();
                break;
            case nameof(P.Picture):
                if (picture.Take((byte[]?)e.After))
                {
                    InvalidateVisual();
                    FitToPicture();
                }
                break;
            case nameof(P.PictureSizeMode):
                mode = (PictureSizeMode)e.After!;
                InvalidateVisual();
                if (!Equals(e.Before, e.After))
                    FitToPicture();
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }

    private RDFormsEdgeStyle EdgeOf() => RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance));

    // An Image whose PictureSizeMode is Clip, and whose AutoSize is True, takes its picture's size, inside its border, as its picture changes or its mode becomes Clip,
    // and its Left and Top go to whole pixels. It keeps its size where it has no picture, and a width or a height that the layout gives it. It reads them and its border from its
    // component, whatever order they are applied in.
    private void FitToPicture()
    {
        if (!instance.Get(P.AutoSize) || instance.Get(P.PictureSizeMode) != PictureSizeMode.Clip || picture.Picture is not { } shown)
            return;
        var border = 2 * RDFormsEdge.WidthOf(EdgeOf());
        var (left, top) = (instance.Get(P.Left), instance.Get(P.Top));
        if (Math.Round(left) != left)
            instance.Set(P.Left, Math.Round(left));
        if (Math.Round(top) != top)
            instance.Set(P.Top, Math.Round(top));
        if (!FormLayout.Stretches(instance, across: true))
            instance.Set(P.Width, shown.PixelSize.Width + border);
        if (!FormLayout.Stretches(instance, across: false))
            instance.Set(P.Height, shown.PixelSize.Height + border);
    }
}
