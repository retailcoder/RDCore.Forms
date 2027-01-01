using Avalonia;
using Avalonia.Media;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

// The inside of the containers whose edges their drawing decides, as the layout of a form asks for it: a Frame's, within its edge and below its caption, and a
// page's, in the page's own coordinates. It is worked out from the component alone, its text measured on controls in no window: the form's own controls have
// no size before the form is shown, and would answer otherwise after it. Nothing is kept, so a form that outlives its window holds nothing of it.
internal static class ContainerInside
{
    public static LayoutArea? Of(ComponentInstance container) =>
        ReferenceEquals(container.Class, ComponentClasses.Frame) ? OfFrame(container)
        : ReferenceEquals(container.Class, ComponentClasses.Page) && container.Container is { } multiPage ? OfPage(multiPage)
        : null;

    private static LayoutArea OfFrame(ComponentInstance frame)
    {
        var edge = RDFormsEdge.WidthOf(RDFormsFrame.EdgeStyle);
        var top = RDFormsFrame.EdgeTop + edge;
        if (frame.Get(P.Caption) is { Length: > 0 } caption)
        {
            var text = RDFormsCaption.Present(caption);
            FormFonts.Apply(text, frame.Get(P.Font));
            text.Measure(Size.Infinity);
            top = Math.Max(top, Math.Ceiling(text.DesiredSize.Height));
        }
        return new LayoutArea(edge, top, Math.Max(0, frame.Get(P.Width) - 2 * edge), Math.Max(0, frame.Get(P.Height) - edge - top));
    }

    // Every page has the room its MultiPage's tabs and border leave, the one shown or not.
    private static LayoutArea OfPage(ComponentInstance multiPage)
    {
        var client = ClientOf(multiPage);
        return new LayoutArea(0, 0, client.Width, client.Height);
    }

    // The area a MultiPage's tabs and border leave its pages, from the MultiPage's own corner.
    public static LayoutArea ClientOf(ComponentInstance multiPage)
    {
        double width = multiPage.Get(P.Width), height = multiPage.Get(P.Height);
        var side = multiPage.Get(P.TabOrientation);
        var headers = new RDFormsTabHeaders();
        FormFonts.Apply(headers, multiPage.Get(P.Font));
        headers.Show([.. multiPage.Contents.Select(page => new TabHeader(page.Get(P.Caption), "", page.Get(P.Enabled), page.Get(P.Visible)))],
            multiPage.Get(P.SelectedIndex), multiPage.Get(P.TabStyle), side, multiPage.Get(P.MultiRow), multiPage.Get(P.TabFixedWidth),
            multiPage.Get(P.TabFixedHeight), Brushes.Transparent, null);
        headers.Measure(new Size(width, height));
        var taken = headers.DesiredSize;
        const double border = RDFormsMultiPage.BorderWidth;
        double left = border, top = border;
        if (side is TabOrientation.Left or TabOrientation.Right)
        {
            width -= Math.Ceiling(taken.Width);
            left += side is TabOrientation.Left ? Math.Ceiling(taken.Width) : 0;
        }
        else
        {
            height -= Math.Ceiling(taken.Height);
            top += side is TabOrientation.Bottom ? 0 : Math.Ceiling(taken.Height);
        }
        return new LayoutArea(left, top, Math.Max(0, width - 2 * border), Math.Max(0, height - 2 * border));
    }
}
