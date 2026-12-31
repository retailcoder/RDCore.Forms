using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.LogicalTree;
using Avalonia.Styling;

namespace RDCore.Forms.Avalonia.Rendering;

// The focus frame of a theme, which its control lets go of as it loses the focus. An AdornerLayer listens to the adorned control and to each of its
// parents, and goes on after the frame is taken out of it, so that each focus as with Tab would leave one more frame there for as long as the control
// lives (AvaloniaUI/Avalonia#23349, not fixed in 12.2.2; without use once it is). The layer stops listening when the frame, still in it, adorns nothing.
internal sealed class FocusFrame(ITemplate<Control> theme) : ITemplate<Control>
{
    // Once the window has its theme. The style is the window's, so it reaches the layers of its popups too: a dropped list's, a menu's.
    public static void Follow(Window window, Visual content)
    {
        if (AdornerLayer.GetAdornerLayer(content) is not { DefaultFocusAdorner: { } theme and not FocusFrame } layer)
            return;
        window.Styles.Add(new Style(x => x.OfType<AdornerLayer>())
        {
            Setters = { new Setter(AdornerLayer.DefaultFocusAdornerProperty, new FocusFrame(theme)) },
        });
        layer.ApplyStyling();
    }

    public Control Build()
    {
        var frame = theme.Build();
        frame.DetachedFromLogicalTree += LetGo;
        return frame;
    }

    object? ITemplate.Build() => Build();

    // A panel takes a child out of the logical tree first: the layer is still the frame's visual parent here.
    private static void LetGo(object? sender, LogicalTreeAttachmentEventArgs e) => AdornerLayer.SetAdornedElement((Visual)sender!, null);
}
