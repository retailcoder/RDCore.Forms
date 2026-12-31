using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using RDCore.Forms.Model;
using RDCore.SDK.Workspace.Pictures;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

// The face of a graphical CommandButton, CheckBox or OptionButton, as VB6 draws it: the caption at the bottom, the picture centred
// above it (centred in the whole face where there is no caption), and both one pixel right and down while the button is down. A button
// that is down shows its DownPicture where it has one, and a disabled button its DisabledPicture, or else its Picture greyed. Where
// UseMaskColor is set, the pixels of a picture of exactly the MaskColor show the face, whichever picture is shown.
// With a Position, it lays the picture and the caption out as MSForms' buttons do (measured in Excel): the Label's layout
// (LabelFace.Layout) inside the button inset 4 pixels, the caption's box 4 pixels wider and taller than its text, with the
// text at its left and 2 pixels from its top. An empty caption takes its box too. Where there is no picture, the caption is centred.
internal sealed class GraphicalFace : Control
{
    // How much of its colour a disabled button's caption keeps, and its Picture where it has no DisabledPicture.
    private const double GreyedOpacity = 0.5;

    // MSForms' layout: the button's inside, from its edge, and the room its caption's box takes around the text.
    private static readonly Thickness Inset = new(4);
    private static readonly Thickness CaptionPadding = new(0, 2, 4, 2);

    // A push button's inset of a caption it shows alone: none above or below, so the caption has the whole height inside the border, as
    // VB6 and Windows give it. The theme's inset there cuts the foot of the letters in a button of a usual height.
    public static readonly Thickness CaptionInset = new(4, 0);

    private readonly RDFormsPicture.Holder picture = new();
    private readonly RDFormsPicture.Holder downPicture = new();
    private readonly RDFormsPicture.Holder disabledPicture = new();
    private TextBlock? caption;
    private string captionText = "";
    private PicturePosition? position;
    private Rect? pictureAt;
    private bool isDown;
    private FormColor maskColor = P.MaskColor.Default;
    private bool useMaskColor;

    public GraphicalFace() => ClipToBounds = true;

    // Where the button lays out as MSForms' do, the position of its picture; null for VB6's layout.
    public PicturePosition? Position
    {
        get => position;
        set
        {
            if (position == value)
                return;
            var mode = position is null != value is null;
            position = value;
            if (mode)
                ShowCaption(captionText);
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    // Whether the colour of a bitmap's lower-left pixel shows the face, as in MSForms, in place of the MaskColor.
    public bool MasksLowerLeft { get; init; }

    // Whether the face has a Picture.
    public bool HasPicture => picture.Picture is not null;

    // The size of its Picture, or null where it has none.
    public PixelSize? PictureSize => picture.Picture?.PixelSize;

    // The caption's control, or null where there is none.
    public TextBlock? Caption => caption;

    // Where the picture is drawn, in MSForms' layout, or null where it draws none or lays out as VB6 does.
    public Rect? PictureBounds => position is not null && Shown.Picture is not null ? pictureAt : null;

    // PictureBounds, from the top left corner of the button the face is in.
    public Rect? PictureBoundsIn(Visual button) =>
        PictureBounds is { } at && this.TranslatePoint(at.Position, button) is { } from ? new Rect(from, at.Size) : null;

    // Where the caption's text is drawn, from the top left corner of the button, in MSForms' layout with a picture, or null.
    public Rect? CaptionBoundsIn(Visual button) =>
        position is not null && HasPicture && caption is not null && caption.TranslatePoint(default, button) is { } from
            ? new Rect(from + new Vector(caption.Padding.Left, caption.Padding.Top), caption.Bounds.Size.Deflate(caption.Padding))
            : null;

    public bool IsDown
    {
        get => isDown;
        set
        {
            if (isDown == value)
                return;
            isDown = value;
            InvalidateArrange();
            InvalidateVisual();
        }
    }

    // The picture drawn now, masked, and whether it is drawn greyed.
    internal (Bitmap? Picture, bool Greyed) Shown
    {
        get
        {
            var (holder, greyed) = !IsEffectivelyEnabled
                ? disabledPicture.Picture is not null ? (disabledPicture, false) : (picture, true)
                : (isDown && downPicture.Picture is not null ? downPicture : picture, false);
            // A system mask colour names a colour of the picture: the one Windows gives it, the light palette's, under every variant.
            var mask = MasksLowerLeft ? holder.Format == PictureFormat.Bitmap ? holder.LowerLeft : null
                : useMaskColor ? FormPalette.ToColor(maskColor) : (Color?)null;
            return (holder.MaskedBy(mask), greyed);
        }
    }

    public void ShowCaption(string text)
    {
        if (caption is not null)
        {
            LogicalChildren.Remove(caption);
            VisualChildren.Remove(caption);
        }
        captionText = text;
        caption = position is null && RDFormsCaption.AsShown(text).Length == 0 ? null : RDFormsCaption.Present(text);
        if (caption is not null)
        {
            if (position is null)
                caption.HorizontalAlignment = HorizontalAlignment.Center;
            else
                caption.Padding = CaptionPadding;
            caption.Opacity = CaptionOpacity;
            LogicalChildren.Add(caption);
            VisualChildren.Add(caption);
        }
        InvalidateMeasure();
    }

    // Takes the value of one of the properties it draws with (IsDrawnByFace).
    public void Take(PropertyDefinition property, object? value)
    {
        if (ReferenceEquals(property, P.MaskColor) || ReferenceEquals(property, P.UseMaskColor))
        {
            if (ReferenceEquals(property, P.MaskColor))
                maskColor = (FormColor)value!;
            else
                useMaskColor = (bool)value!;
            InvalidateVisual();
            return;
        }
        var holder = ReferenceEquals(property, P.DownPicture) ? downPicture
            : ReferenceEquals(property, P.DisabledPicture) ? disabledPicture
            : picture;
        if (holder.Take((byte[]?)value))
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsEffectivelyEnabledProperty)
            return;
        if (caption is not null)
            caption.Opacity = CaptionOpacity;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        caption?.Measure(availableSize);
        var text = caption?.DesiredSize ?? default;
        var pixels = Shown.Picture?.PixelSize ?? default;
        return new Size(Math.Max(text.Width, pixels.Width), text.Height + pixels.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (position is { } at)
        {
            // The face is inside the button's border, which takes its part of the inset.
            var border = (Parent as TemplatedControl)?.BorderThickness ?? default;
            var inside = new Rect(finalSize).Deflate(new Thickness(Math.Max(0, Inset.Left - border.Left), Math.Max(0, Inset.Top - border.Top),
                Math.Max(0, Inset.Right - border.Right), Math.Max(0, Inset.Bottom - border.Bottom)));
            var origin = inside.Position + new Vector(Offset, Offset);
            Rect textAt;
            if (Shown.Picture is { } shown)
            {
                var (pictureIn, textIn) = LabelFace.Layout(inside.Size, shown.PixelSize, caption, at);
                (pictureAt, textAt) = (pictureIn.Translate(origin), textIn.Translate(origin));
            }
            else
            {
                caption?.Measure(Size.Infinity);
                var text = caption?.DesiredSize ?? default;
                pictureAt = null;
                textAt = new Rect(new Point(Math.Floor(Math.Max(0, (inside.Width - text.Width) / 2)),
                    Math.Floor(Math.Max(0, (inside.Height - text.Height) / 2))) + origin, text);
            }
            caption?.Arrange(textAt);
            return finalSize;
        }
        if (caption is not null)
        {
            var height = caption.DesiredSize.Height;
            caption.Arrange(new Rect(Offset, Math.Max(0, finalSize.Height - height) + Offset, finalSize.Width, height));
        }
        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        var (shown, greyed) = Shown;
        if (shown is null)
            return;
        var pixels = shown.PixelSize;
        Rect at;
        if (position is not null)
        {
            if (pictureAt is not { Width: > 0, Height: > 0 } laidOut)
                return;
            at = laidOut;
        }
        else
        {
            var above = caption is null ? Bounds.Height : Math.Max(0, Bounds.Height - caption.DesiredSize.Height);
            at = new Rect(Math.Floor((Bounds.Width - pixels.Width) / 2) + Offset, Math.Floor((above - pixels.Height) / 2) + Offset,
                pixels.Width, pixels.Height);
        }
        // MSForms shrinks a picture larger than its room to fit it.
        var mode = position is not null ? PictureSizeMode.Stretch : PictureSizeMode.Clip;
        using (context.PushTransform(Matrix.CreateTranslation(at.X, at.Y)))
        {
            if (!greyed)
                RDFormsPicture.Draw(context, shown, at.Size, mode);
            else
                using (context.PushOpacity(GreyedOpacity))
                    RDFormsPicture.Draw(context, shown, at.Size, mode);
        }
    }

    // Whether a property is one a graphical button draws with, which a Standard one ignores: its pictures and their mask.
    public static bool IsDrawnByFace(PropertyDefinition property) =>
        ReferenceEquals(property, P.Picture) || ReferenceEquals(property, P.DownPicture) || ReferenceEquals(property, P.DisabledPicture)
        || ReferenceEquals(property, P.MaskColor) || ReferenceEquals(property, P.UseMaskColor);

    // Shows a button's caption: on its face where it is graphical, or as its content.
    public static void ShowCaption(ContentControl button, GraphicalFace? face, string caption)
    {
        if (face is null)
        {
            RDFormsCaption.ShowIn(button, caption);
            return;
        }
        face.ShowCaption(caption);
        RDFormsCaption.NameFor(button, caption);
    }

    // Shows the face in a button: it takes the whole of the button inside its border. A disabled graphical button keeps its BackColor
    // and its DisabledPicture at full colour, so the button is kept from the theme's disabled fade and the face greys what VB6 greys.
    public static void ShowIn(ContentControl button, GraphicalFace face)
    {
        button.Opacity = 1;
        button.Padding = default;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        button.Content = face;
    }

    private double Offset => isDown ? 1 : 0;

    private double CaptionOpacity => IsEffectivelyEnabled ? 1 : GreyedOpacity;
}
