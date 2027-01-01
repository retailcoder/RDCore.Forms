using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A control that shows a <see cref="ComponentClasses.StackPanel"/>, a <see cref="ComponentClasses.WrapPanel"/>, a <see cref="ComponentClasses.DockPanel"/>
/// or a <see cref="ComponentClasses.GridPanel"/> that has a name, and holds the controls placed in it.
/// </summary>
/// <remarks>
/// The form's layout gives the controls their places, so this control only draws them there, and cuts off what doesn't fit. It is transparent unless the
/// panel's <c>BackColor</c> is set. It takes no focus and raises no events.
/// </remarks>
public sealed class RDFormsPanel : Control, IRDFormsContainer
{
    private readonly ComponentInstance instance;
    private IBrush? background;

    /// <summary>
    /// Creates a control that shows a panel.
    /// </summary>
    /// <param name="instance">The panel.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not one of the four panels.</exception>
    public RDFormsPanel(ComponentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (!ComponentClasses.IsPanel(instance.Class))
            throw new ArgumentException($"{instance.Name} is a {instance.Class.ClassName}, not a panel.", nameof(instance));
        this.instance = instance;
        ClipToBounds = true;
        VisualChildren.Add(ChildHost);
        LogicalChildren.Add(ChildHost);
        ComponentBinding.Bind(this, instance, instance.Class, Apply);
    }

    /// <inheritdoc/>
    public Canvas ChildHost { get; } = new();

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.Pane);

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (background is not null)
            context.FillRectangle(background, new Rect(Bounds.Size));
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            // A colour it has from its container is already drawn behind it.
            case nameof(P.BackColor):
                background = instance.IsSet(P.BackColor) ? ComponentBinding.Brush(this, e.After) : null;
                InvalidateVisual();
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }
}
