using Avalonia.Controls;
using Avalonia.Layout;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A progress bar: a control that shows a <see cref="ComponentClasses.ProgressBar"/> component.
/// </summary>
/// <remarks>
/// <para>
/// It is filled from its <c>Min</c> end to its <c>Value</c>: from the left where it is horizontal, and from the bottom where it is vertical. It
/// is empty where <c>Min</c> and <c>Max</c> are the same, and a <c>Value</c> that a new <c>Min</c> or <c>Max</c> leaves outside them fills it
/// as the nearer of the two does. Its <c>Orientation</c> is a scroll bar's: Auto follows its shape.
/// </para>
/// <para>
/// Its edge is the one its <c>BorderStyle</c> and <c>Appearance</c> give it: a single border is a sunken edge when 3-D, and one pixel when flat.
/// </para>
/// <para>
/// It raises Changed each time its <c>Value</c> changes, then draws everything that waits to be drawn on the program's windows, while the
/// program runs: see <see cref="RDFormsFormWindow.DrawProgress"/>. It takes no focus, and raises MouseDown, MouseMove and MouseUp.
/// </para>
/// </remarks>
public sealed class RDFormsProgressBar : Control
{
    private readonly ComponentInstance instance;
    private readonly RDFormsEdge edge = new();
    // From 0 to 100, which a screen reader reads. The theme gives a bar a least size, which a small one of a form does not have.
    private readonly ProgressBar bar = new() { MinWidth = 0, MinHeight = 0 };

    static RDFormsProgressBar() => ControlEvents.AttachMouse<RDFormsProgressBar>();

    /// <summary>
    /// Creates a control that shows a progress bar.
    /// </summary>
    /// <param name="instance">The ProgressBar.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a ProgressBar.</exception>
    public RDFormsProgressBar(ComponentInstance instance)
    {
        this.instance = instance;
        edge.Child = bar;
        VisualChildren.Add(edge);
        LogicalChildren.Add(edge);
        ComponentBinding.Bind(this, instance, ComponentClasses.ProgressBar, Apply);
    }

    // Halves, so that the distance between two ends of the largest numbers is a number.
    private double Filled()
    {
        var min = instance.Get(P.ProgressBarMin) / 2;
        var range = instance.Get(P.ProgressBarMax) / 2 - min;
        return range == 0 ? 0 : Math.Clamp((instance.Get(P.ProgressBarValue) / 2 - min) / range, 0, 1) * 100;
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.Min) or nameof(P.Max):
                bar.Value = Filled();
                break;
            // The ProgressBarValue property, named Value as a scroll bar's.
            case "Value":
                bar.Value = Filled();
                ValueEvents.Changed(this, e);
                if (!Equals(e.Before, e.After) && TopLevel.GetTopLevel(this) is RDFormsFormWindow window)
                    ProgressDrawing.Changed(window);
                break;
            case nameof(P.BorderStyle) or nameof(P.Appearance):
                edge.Edge = RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance));
                break;
            case nameof(P.Orientation) or nameof(P.Width) or nameof(P.Height):
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                bar.Orientation = instance.IsHorizontal ? Orientation.Horizontal : Orientation.Vertical;
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }
}
