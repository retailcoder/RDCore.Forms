using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Design;

// The outlines, cell lines and padding of panels, on the canvas of a container in a design picture. Each is a dotted line, one pixel wide, of a dark and a
// light colour by turns: whatever colour is behind it, a form's theme or a panel's BackColor, one of the two stands out from it, by 3 to 1 at least.
internal sealed class PanelLines : Control
{
    private static readonly IBrush Dark = new SolidColorBrush(Color.FromRgb(0x48, 0x48, 0x48)).ToImmutable();
    private static readonly IBrush Light = Brushes.White;

    private IReadOnlyList<Box> boxes = [];

    public PanelLines() => IsHitTestVisible = false;

    // A box whose edges are drawn, or a line where it is one pixel wide or high; Shown is the part of the canvas it can show in, where that isn't all of it,
    // and Of the panel the line is of, where it is not the canvas's own container.
    public readonly record struct Box(Rect Area, Rect? Shown, ComponentInstance? Of);

    // The panels whose lines a rendering leaves out. The window isn't drawn again for it.
    public IReadOnlySet<ComponentInstance>? LeftOut { get; set; }

    public IReadOnlyList<Box> Boxes
    {
        set
        {
            boxes = value;
            // What has no size is left out of the picture.
            (Width, Height) = (boxes.Select(box => box.Area.Right).Append(1).Max(), boxes.Select(box => box.Area.Bottom).Append(1).Max());
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        foreach (var (area, shown, of) in boxes)
        {
            if (of is not null && LeftOut?.Contains(of) == true)
                continue;
            using var clip = shown is { } part ? context.PushClip(part) : default(DrawingContext.PushedState?);
            int left = (int)Math.Round(area.X), top = (int)Math.Round(area.Y), right = (int)Math.Round(area.Right), bottom = (int)Math.Round(area.Bottom);
            if (right <= left || bottom <= top)
                continue;
            Line(context, left, top, right, top);
            if (bottom - top > 1)
                Line(context, left, top, left, bottom);
            if (bottom - top > 1 && right - left > 1)
            {
                Line(context, left, bottom - 1, right, bottom - 1);
                Line(context, right - 1, top, right - 1, bottom);
            }
        }
    }

    // From one pixel to another, which is left out, as GDI draws a dotted line.
    private static void Line(DrawingContext context, int x1, int y1, int x2, int y2)
    {
        GdiDrawing.Line(context, Light, x1, y1, x2, y2, 1, LineStyle.Solid);
        GdiDrawing.Line(context, Dark, x1, y1, x2, y2, 1, LineStyle.Dot);
    }
}
