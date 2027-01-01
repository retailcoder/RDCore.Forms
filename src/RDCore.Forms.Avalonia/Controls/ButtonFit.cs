using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using RDCore.Forms.Model;
using ModelTextAlignment = RDCore.Forms.Model.TextAlignment;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

// The size a button with AutoSize takes: its caption as shown, in its font, and its picture beside or above it, inside what it draws around them. It
// takes it as a program or a designer sets one of them, and not as its form loads, so that a form shows at the size its file gives it: only a width
// or a height that a document in the format 2026.1 does not write is fitted as the form loads. Its top left corner stays. Where WordWrap is True it
// keeps its width, and grows down to the caption's lines: a height that isn't written does so again as the layout gives the button another width.
internal static class ButtonFit
{
    // What a button draws around its caption and its picture, and the room its caption takes around the text, in pixels, and its least height.
    internal readonly record struct Frame(double Across, double Down, double TextAcross, double TextDown, double LeastHeight);

    // A push button's 4 pixels on each side, and 4 more for its caption, across and down: MSForms' layout (GraphicalFace), measured.
    public static readonly Frame PushButton = new(8, 8, 4, 4, 0);

    // The side of the theme's check box, and of an option button's circle.
    private const double Box = 18;

    // A CheckBox or an OptionButton: its box and the theme's space beside it. Two pixels more keep a line whole where its glyphs are drawn a
    // fraction wider than they are measured.
    public static Frame WithABox(Thickness space) => new(Box + Math.Max(LeastSpace, space.Left + space.Right), space.Top + space.Bottom, 2, 0, Box);

    // The space the theme leaves beside an option button's circle, which its Padding does not say.
    private const double LeastSpace = 4;

    // The pixel between a picture and a caption.
    private const double Gap = 1;

    public static void Follow(ComponentInstance button, ComponentPropertyChangedEventArgs e, Frame frame, PixelSize? picture)
    {
        if (ComponentBinding.IsReapplying(button) || !button.Get(P.AutoSize))
            return;
        var follows = ReferenceEquals(e.Property, P.AutoSize)
            || (ReferenceEquals(e.Property, P.Caption) || ReferenceEquals(e.Property, P.Font) || ReferenceEquals(e.Property, P.WordWrap)
                || ReferenceEquals(e.Property, P.Picture) || ReferenceEquals(e.Property, P.PicturePosition)) && !Equals(e.Before, e.After);
        if (follows)
            Fit(button, frame, picture, width: true, height: true);
        else if (ReferenceEquals(e.Property, P.Width) && !Equals(e.Before, e.After) && button.Held is { IsHeightFitted: true } && button.Get(P.WordWrap)
            && FormLayout.Stretches(button, across: true))
            Fit(button, frame, picture, width: false, height: true);
    }

    // As the button joins its form: a width or a height that isn't written, and that the layout does not give it.
    public static void FitUnwritten(ComponentInstance button, Frame frame, PixelSize? picture)
    {
        if (button.Format != FormFormat.V2026_1 || !button.Get(P.AutoSize))
            return;
        var across = !button.IsSet(P.Width) && !FormLayout.Stretches(button, across: true);
        var down = !button.IsSet(P.Height) && !FormLayout.Stretches(button, across: false);
        if (across || down)
            Fit(button, frame, picture, across, down);
        if (down && button.Held is { } held)
            held.IsHeightFitted = true;
    }

    private static void Fit(ComponentInstance button, Frame frame, PixelSize? picture, bool width, bool height)
    {
        var shown = RDFormsCaption.AsShown(button.Get(P.Caption));
        var position = button.Class.Has(P.PicturePosition) ? button.Get(P.PicturePosition) : PicturePosition.AboveCenter;
        var beside = picture is not null && position <= PicturePosition.RightBottom;
        var stacked = picture is not null && position is > PicturePosition.RightBottom and <= PicturePosition.BelowRight;
        var (pictureWidth, pictureHeight) = (picture?.Width ?? 0d, picture?.Height ?? 0d);
        var inside = button.Get(P.Width) - frame.Across;
        var wraps = button.Get(P.WordWrap);
        var room = wraps ? Math.Max(0, inside - frame.TextAcross - (beside ? pictureWidth + Gap : 0)) : double.PositiveInfinity;
        // Where the layout leaves it no room for its text, it doesn't get as high as a line for each letter.
        if (room == 0 && !width)
            room = double.PositiveInfinity;
        var text = TextSize(button.Get(P.Font), shown, room);
        var (textWidth, textHeight) = (text.Width + frame.TextAcross, text.Height + frame.TextDown);
        var across = beside ? pictureWidth + Gap + textWidth : Math.Max(pictureWidth, textWidth);
        var down = stacked ? pictureHeight + Gap + textHeight : Math.Max(pictureHeight, textHeight);
        if (width && (!wraps || across > inside))
            button.Set(P.Width, across + frame.Across);
        if (!height)
            return;
        var isFitted = button.Held is { IsHeightFitted: true };
        button.Set(P.Height, Math.Max(frame.LeastHeight, down + frame.Down));
        if (isFitted)
            button.Held!.IsHeightFitted = true;
    }

    // The whole pixels a text takes as Avalonia draws it, wrapped at a width.
    public static Size TextSize(FormFont font, string text, double room)
    {
        var typeface = new Typeface(FormFonts.ToFontFamily(font), font.Italic ? FontStyle.Italic : FontStyle.Normal,
            font.Bold ? FontWeight.Bold : FontWeight.Normal);
        using var layout = new TextLayout(text, typeface, FormFonts.ToFontSize(font), null,
            textWrapping: double.IsInfinity(room) ? TextWrapping.NoWrap : TextWrapping.Wrap, maxWidth: double.IsInfinity(room) ? room : Math.Max(1, room));
        // The space a line wraps at takes no room.
        return new Size(Math.Min(Math.Ceiling(layout.WidthIncludingTrailingWhitespace), Math.Max(1, room)), Math.Ceiling(layout.Height));
    }

    // The side of the button its caption is at.
    public static HorizontalAlignment SideOf(ModelTextAlignment alignment) => alignment switch
    {
        ModelTextAlignment.LeftJustify => HorizontalAlignment.Left,
        ModelTextAlignment.RightJustify => HorizontalAlignment.Right,
        _ => HorizontalAlignment.Center,
    };
}
