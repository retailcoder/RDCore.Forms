// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.LogicalTree;
using Avalonia.Media;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB PictureBox: a control that shows a <see cref="ComponentClasses.PictureBox"/> component, and holds the controls placed in it.
/// </summary>
/// <remarks>
/// <para>
/// Its border is a sunken edge when 3-D and one pixel when flat. The controls it holds are placed inside the border, from its client
/// origin. Its <c>Picture</c> is drawn at its own size in pixels from the client origin, clipped, under the controls it holds. A
/// metafile is not drawn. Neither is a picture <see cref="RDFormsPicture.Decode"/> refuses, and <see cref="PictureError"/> says why. Its
/// drawing statements draw on its <see cref="Drawing"/>, over its picture and under its controls.
/// </para>
/// <para>
/// Where <c>AutoSize</c> is set, it takes its picture's size inside its border as its <c>Picture</c> changes or its <c>AutoSize</c>
/// is set. It keeps its size where its <c>Picture</c> is cleared or its <c>AutoSize</c> is cleared, and a size set by code also when
/// the same picture is set again. On a form in the format 2026.1, it also keeps a width or a height that its <c>Anchor</c> or its <c>Dock</c> gives it.
/// </para>
/// <para>
/// It raises Resize inside the change, as its size in whole pixels or its border's width changes after it is made: one for a
/// <c>Move</c> or a picture that <c>AutoSize</c> fits, which set both sizes. A change of less than a pixel, the same size, a position, its
/// <c>Visible</c> and its scale raise none. It raises Resize whether or not it or its form is shown. On a form in the format 2026.1, a box
/// that the layout of the form sizes raises it once every control has its place, and after the form's own Resize.
/// </para>
/// <para>
/// It takes the focus, whether or not it holds controls. It raises Click, DblClick, GotFocus, LostFocus, MouseDown, MouseMove and
/// MouseUp, MouseUp before Click; Click only where the release is over the PictureBox again. A press on a control it holds is that
/// control's. Its mouse events' X and Y are in its own scale. It raises Changed as its <c>Picture</c> changes, from code.
/// </para>
/// <para>
/// With the focus, it raises KeyDown and KeyUp for every key, the arrow keys included, and KeyPress for a key that types a character. An
/// arrow does not move the focus. Tab moves it, and the control that has it then raises KeyUp. Enter or Esc that a default or cancel button
/// takes raises no KeyUp. A key pressed in a control it holds is that control's. These key rules were not measured with VB6: RDForms sets them.
/// </para>
/// </remarks>
public sealed class RDFormsPictureBox : Control, IRDFormsContainer, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private readonly RDFormsEdge edge = new();
    private readonly RDFormsPicture.Holder picture = new();
    private readonly PictureLayer layer = new();
    private IBrush background = Brushes.Transparent;
    // Its size in whole pixels and its border's width, as of its last Resize, and the changes in progress that raise one Resize between
    // them. As it is made, it is in no window yet, and the Resizes its values raise reach no handler.
    private (double Width, double Height, double Border) extent;
    private int resizing;
    // Whether its Resize waits for the rest of its form.
    private bool waits;

    static RDFormsPictureBox()
    {
        ControlEvents.AttachMouse<RDFormsPictureBox>(DblClick.InPlaceOfMouseDown);
        ControlEvents.AttachClick<RDFormsPictureBox>(ClickRelease.OverTheControl);
        FocusableProperty.OverrideDefaultValue<RDFormsPictureBox>(true);
        ControlEvents.AttachFocus<RDFormsPictureBox>();
        ControlKeys.Attach<RDFormsPictureBox>();
    }

    /// <summary>
    /// Creates a control that shows a PictureBox.
    /// </summary>
    /// <param name="instance">The PictureBox.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a PictureBox.</exception>
    public RDFormsPictureBox(ComponentInstance instance)
    {
        this.instance = instance;
        VisualChildren.Add(edge);
        LogicalChildren.Add(edge);
        // What its drawing statements draw is over its picture and under the controls it holds. The layer is made first: it reads the
        // picture the binding decodes.
        Drawing = new RDFormsDrawingLayer(instance);
        ComponentBinding.Bind(this, instance, ComponentClasses.PictureBox, Apply);
        edge.Child = new Panel { Children = { layer, Drawing, ChildHost } };
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new RDFormsControlAutomationPeer(this, AutomationControlType.Image);

    /// <inheritdoc/>
    public Canvas ChildHost { get; } = new();

    /// <summary>
    /// The surface its drawing statements draw on.
    /// </summary>
    public RDFormsDrawingLayer Drawing { get; }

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
    public override void Render(DrawingContext context) => context.FillRectangle(background, new Rect(Bounds.Size));

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            case nameof(P.BorderStyle) or nameof(P.Appearance):
                edge.Edge = RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance));
                Resized();
                break;
            case nameof(P.Width) or nameof(P.Height):
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                Resized();
                break;
            case nameof(P.AutoSize):
                if (!Equals(e.Before, e.After))
                    FitToPicture();
                break;
            case nameof(P.BackColor):
                background = ComponentBinding.Brush(this, e.After);
                InvalidateVisual();
                break;
            case nameof(P.Picture):
                if (picture.Take((byte[]?)e.After))
                {
                    layer.Picture = picture.Picture;
                    Drawing.Picture = picture.Picture;
                    FitToPicture();
                }
                // Changed as the Picture changes, where VB6's PictureBox raises Change.
                ValueEvents.Changed(this, e);
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }

    // A PictureBox whose AutoSize is set takes its picture's size inside its border, as its picture changes or its AutoSize is set.
    // It keeps its size where it has no picture, and a width or a height that the layout gives it. It reads AutoSize, BorderStyle and Appearance from its component, whatever order
    // they are applied in.
    private void FitToPicture()
    {
        if (!instance.Get(P.AutoSize) || picture.Picture is not { } shown)
            return;
        var border = 2 * RDFormsEdge.WidthOf(RDFormsEdge.Of(instance.Get(P.BorderStyle), instance.Get(P.Appearance)));
        Resizing(() => FormLayout.Together(instance, () =>
        {
            if (!FormLayout.Stretches(instance, across: true))
                instance.Set(P.Width, shown.PixelSize.Width + border);
            if (!FormLayout.Stretches(instance, across: false))
                instance.Set(P.Height, shown.PixelSize.Height + border);
        }));
    }

    // Makes the changes, a Move's or a fit's, and raises one Resize at most for them all.
    internal void Resizing(Action change)
    {
        resizing++;
        try
        {
            change();
        }
        finally
        {
            resizing--;
        }
        Resized();
    }

    // Raises Resize where its extent differs from its last one: a value applied again raises nothing. Where it is too early, its view asks it again.
    private void Resized()
    {
        if (resizing > 0)
            return;
        waits = Extent() != extent && this.FindLogicalAncestorOfType<RDFormsFormView>()?.HoldsResize() == true;
        if (!waits && Extent() != extent)
            RaiseResize();
    }

    // Its turn came. One that code is sizing waits for nothing: it raises its own as the change ends.
    internal void RaiseHeldResize()
    {
        if (waits)
            Resized();
    }

    // Raises Resize whatever its size, as its form is first shown.
    internal void RaiseResize()
    {
        extent = Extent();
        waits = false;
        RDFormsControl.Raise(this, Events.Resize);
    }

    // VB6 raises Resize as the window's size in whole pixels, or its client area, changes: part of a pixel changes neither.
    private (double, double, double) Extent() =>
        (Math.Round(instance.Get(P.Width), MidpointRounding.AwayFromZero), Math.Round(instance.Get(P.Height), MidpointRounding.AwayFromZero),
         RDFormsEdge.WidthOf(edge.Edge));
}
