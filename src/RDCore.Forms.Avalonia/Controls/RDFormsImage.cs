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
/// Its single border is a sunken edge. Its <c>Picture</c> is drawn inside its border: stretched over the whole of it where
/// <c>PictureSizeMode</c> is Stretch, scaled to fit it with its proportions kept and centred where it is Zoom, and otherwise
/// at its own size in pixels from the top left corner, clipped. A metafile
/// is not drawn. Neither is a picture <see cref="RDFormsPicture.Decode"/> refuses, and <see cref="PictureError"/> says why.
/// </para>
/// <para>
/// Where <c>PictureSizeMode</c> is Clip, it takes its picture's size inside its border as its <c>Picture</c> changes or its
/// <c>PictureSizeMode</c> becomes Clip, and its <c>Left</c> and <c>Top</c> go to whole pixels. It keeps its size where its <c>Picture</c> is
/// cleared, and a size set by code also when the same picture is set again.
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
        var inside = new Rect(Bounds.Size).Deflate(RDFormsEdge.WidthOf(edge.Edge));
        using (context.PushClip(inside))
        using (context.PushTransform(Matrix.CreateTranslation(inside.X, inside.Y)))
            RDFormsPicture.Draw(context, picture.Picture, inside.Size, mode);
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.BorderStyle):
                edge.Edge = RDFormsEdge.Of((BorderStyle)e.After!, SpecialEffect.Sunken);
                InvalidateVisual();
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

    // An Image whose PictureSizeMode is Clip takes its picture's size, inside its border, as its picture changes or its mode becomes Clip,
    // and its Left and Top go to whole pixels. It keeps its size where it has no picture. It reads PictureSizeMode and BorderStyle from its
    // component, whatever order they are applied in.
    private void FitToPicture()
    {
        if (instance.Get(P.PictureSizeMode) != PictureSizeMode.Clip || picture.Picture is not { } shown)
            return;
        var border = 2 * RDFormsEdge.WidthOf(RDFormsEdge.Of(instance.Get(P.BorderStyle), SpecialEffect.Sunken));
        instance.Set(P.Left, Math.Round(instance.Get(P.Left))).Set(P.Top, Math.Round(instance.Get(P.Top)))
            .Set(P.Width, shown.PixelSize.Width + border).Set(P.Height, shown.PixelSize.Height + border);
    }
}
