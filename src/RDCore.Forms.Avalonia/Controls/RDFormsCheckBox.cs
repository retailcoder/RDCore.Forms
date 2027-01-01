// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Rendering;
using RDCore.Forms.Model;
using ModelTextAlignment = RDCore.Forms.Model.TextAlignment;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB CheckBox: a <see cref="CheckBox"/> that shows a <see cref="ComponentClasses.CheckBox"/> component.
/// </summary>
/// <remarks>
/// <para>
/// The component's <c>Value</c> is the box's: a click sets it, and a change to it from code shows in the box. A click on a checked
/// or a grayed box clears it, and on a cleared one checks it. <c>Changed</c> is raised from the component's <c>Value</c>,
/// whichever way it changed, and only when it changed, and so is the <c>Click</c> a Visual Basic 6.0 form that is not ported hears after it.
/// </para>
/// <para>
/// It raises GotFocus, LostFocus, KeyDown, KeyPress, KeyUp, MouseDown, MouseMove and MouseUp, Click before MouseUp. Space raises
/// KeyDown, KeyPress and KeyUp, then Changed and Click. An arrow key moves the focus to the previous or next control in its container, changes no
/// Value, and raises no key event. The whole rectangle takes the pointer, as a VB CheckBox's window does, whatever part of it the theme
/// draws.
/// </para>
/// <para>
/// Its <c>ButtonStyle</c> is read as it is made, and a later change is ignored. A Standard box does not draw its <c>Picture</c>. A Graphical
/// box is a push button, drawn as a <see cref="ToggleButton"/>, with the face of a graphical
/// <see cref="RDFormsCommandButton"/>; it is pushed in, and shows its <c>DownPicture</c>, while it is pressed or checked. A grayed box is
/// drawn as a cleared one.
/// </para>
/// <para>
/// Its <c>CheckAlign</c> puts a Standard box's box on the left of the caption or on the right. A Graphical box ignores it.
/// </para>
/// <para>
/// Its <c>Alignment</c> puts the caption at the left, the centre or the right of the room beside the box, and a caption wider than that room
/// wraps where <c>WordWrap</c> is True. Where <c>AutoSize</c> is True, the control takes the size of its box and its caption as a program sets
/// its caption or its font, or grows down at its width where <c>WordWrap</c> is True. On a form in the format 2026.1, a width or a height that
/// isn't written is fitted as the control is shown. A <c>BackStyle</c> of Transparent paints no background, and
/// a <c>Locked</c> one keeps its <c>Value</c> through a click.
/// </para>
/// <para>
/// The box of a Standard CheckBox has the theme's size. In a control lower or narrower than that box, the box and its mark shrink to fit in the control.
/// </para>
/// </remarks>
public sealed class RDFormsCheckBox : CheckBox, ICustomHitTest, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private readonly GraphicalFace? face;
    private bool showing;

    static RDFormsCheckBox()
    {
        ControlKeys.Attach<RDFormsCheckBox>(arrowsMoveTheFocus: true);
        ControlEvents.AttachMouse<RDFormsCheckBox>();
        ControlEvents.AttachFocus<RDFormsCheckBox>();
        ArrowNavigation.Attach<RDFormsCheckBox>();
    }

    /// <summary>
    /// Creates a box that shows a CheckBox.
    /// </summary>
    /// <param name="instance">The CheckBox.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a CheckBox.</exception>
    public RDFormsCheckBox(ComponentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        this.instance = instance;
        if (instance.Get(P.ButtonStyle) == ButtonStyle.Graphical)
            GraphicalFace.ShowIn(this, face = new GraphicalFace());
        ComponentBinding.Bind(this, instance, ComponentClasses.CheckBox, Apply);
    }

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        CheckSide.Place(this, instance.Get(P.CheckAlign));
        CheckBoxSize.Fit(this);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => face is null ? typeof(CheckBox) : typeof(ToggleButton);

    /// <inheritdoc/>
    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        ButtonFit.FitUnwritten(instance, Frame, face?.PictureSize);
    }

    private ButtonFit.Frame Frame => face is null ? ButtonFit.WithABox(Padding) : ButtonFit.PushButton;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HeightProperty || change.Property == WidthProperty)
            CheckBoxSize.Fit(this);
        if (face is not null && (change.Property == IsPressedProperty || change.Property == IsCheckedProperty))
            face.IsDown = IsPressed || IsChecked == true;
    }

    /// <inheritdoc/>
    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    /// <inheritdoc/>
    protected override void OnClick()
    {
        if (instance.Get(P.Locked))
            return;
        // The press toggles the box; the component takes the new state, and raises Changed from it.
        base.OnClick();
        if (showing)
            return;
        instance.Set(P.TriStateValue, IsChecked);
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        Show(e);
        ButtonFit.Follow(instance, e, Frame, face?.PictureSize);
    }

    private void Show(ComponentPropertyChangedEventArgs e)
    {
        if (ReferenceEquals(e.Property, P.TripleState))
            IsThreeState = (bool)e.After! || instance.Get(P.TriStateValue) is null;
        else if (ReferenceEquals(e.Property, P.TriStateValue))
        {
            var value = (bool?)e.After;
            showing = true;
            try
            {
                // Null from a click only where TripleState is True: otherwise from code or the designer, and a click clears it.
                IsThreeState = instance.Get(P.TripleState) || value is null;
                IsChecked = value;
            }
            finally
            {
                showing = false;
            }
            ValueEvents.Changed(this, e, click: true);
        }
        else if (ReferenceEquals(e.Property, P.WordWrap))
            TextBlock.SetTextWrapping(this, (bool)e.After! ? TextWrapping.Wrap : TextWrapping.NoWrap);
        else if (ReferenceEquals(e.Property, P.Alignment))
        {
            // A graphical one centres its caption under its picture.
            if (face is not null)
                return;
            TextBlock.SetTextAlignment(this, RDFormsTextBox.ToAvalonia((ModelTextAlignment)e.After!));
            HorizontalContentAlignment = ButtonFit.SideOf((ModelTextAlignment)e.After!);
        }
        else if (ReferenceEquals(e.Property, P.BackColor) || ReferenceEquals(e.Property, P.BackStyle))
            Background = instance.Get(P.BackStyle) == BackStyle.Opaque ? ComponentBinding.Brush(this, instance.Get(P.BackColor)) : Brushes.Transparent;
        else if (ReferenceEquals(e.Property, P.CheckAlign))
            CheckSide.Place(this, (CheckAlign)e.After!);
        else if (ReferenceEquals(e.Property, P.Caption))
            GraphicalFace.ShowCaption(this, face, (string)e.After!);
        else if (GraphicalFace.IsDrawnByFace(e.Property))
            face?.Take(e.Property, e.After);
        else if (!ReferenceEquals(e.Property, P.ButtonStyle))
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
    }
}
