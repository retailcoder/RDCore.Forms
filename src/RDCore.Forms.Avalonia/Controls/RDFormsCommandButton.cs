// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using RDCore.Forms.Model;
using DrawnAlignment = Avalonia.Media.TextAlignment;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB CommandButton: a <see cref="Button"/> that shows a <see cref="ComponentClasses.CommandButton"/> component.
/// </summary>
/// <remarks>
/// <para>
/// It raises Click, GotFocus, LostFocus, KeyDown, KeyPress, KeyUp, MouseDown, MouseMove and MouseUp. Click comes before MouseUp, as in
/// VB, and Space raises KeyDown, KeyPress and KeyUp, then Click. An arrow key moves the focus to the previous or next control in its
/// container, and raises no key event. Enter on the button clicks it, with no key event, and the form's <c>DefaultButtonName</c> and
/// <c>CancelButtonName</c> make it the button that Enter and Esc click from the form's other controls
/// (<see cref="Rendering.RDFormsFormWindow"/>). On a form's window, the button
/// that Enter clicks has the default look: a border two pixels wide in the system's <c>Highlight</c> colour, and the <c>:default</c>
/// pseudo-class. Its <c>Value</c> set to True clicks it, shown or not, enabled or not (<see cref="Properties.CommandButtonValue"/>).
/// </para>
/// <para>
/// Its <c>ButtonStyle</c> is read as it is made, and a later change is ignored. A Standard button shows its caption only: its <c>Picture</c>
/// is not drawn, and its <c>BackColor</c> is not painted: its face is the system's <c>ButtonFace</c> colour, pressed or not, in the
/// button's theme variant, or nothing where its <c>BackStyle</c> is Transparent. A Graphical button paints its <c>BackColor</c>, and shows its caption at the
/// bottom and its picture centred above it, both one pixel right and down while it is pressed. While pressed it shows its
/// <c>DownPicture</c>, and while disabled its <c>DisabledPicture</c>, where it has one; a disabled button with no
/// <c>DisabledPicture</c> shows its <c>Picture</c> greyed. Its caption is in its <c>ForeColor</c>.
/// </para>
/// <para>
/// A caption wider than the button wraps where <c>WordWrap</c> is True, each line centred. Where <c>AutoSize</c> is True, the button takes the
/// size of its caption and its picture as a program sets one of them, or grows down at its width where <c>WordWrap</c> is True. Where
/// <c>TakeFocusOnClick</c> is False, a click leaves the focus where it is.
/// </para>
/// <para>
/// A Graphical button whose <c>PicturePosition</c> is set, by a program or by its form's file, lays its picture and its caption out
/// as an MSForms CommandButton does, as <see cref="RDFormsToggleButton"/> lays out its own, and one whose <c>PicturePosition</c> is not
/// set keeps VB6's layout. Its <c>MaskColor</c> and <c>UseMaskColor</c> mask its picture in either layout.
/// </para>
/// </remarks>
public sealed class RDFormsCommandButton : Button, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private readonly GraphicalFace? face;
    private Style? pressedFace;

    static RDFormsCommandButton()
    {
        ControlKeys.Attach<RDFormsCommandButton>(arrowsMoveTheFocus: true);
        ControlEvents.AttachFocus<RDFormsCommandButton>();
        ArrowNavigation.Attach<RDFormsCommandButton>();
        // Avalonia's Button raises Click in its own release handler, registered first, so MouseUp follows it.
        ClickEvent.AddClassHandler<RDFormsCommandButton>((button, _) => RDFormsControl.Raise(button, Events.Click));
        ControlEvents.AttachMouse<RDFormsCommandButton>();
        // Before the focus moves, so that the control that has it is asked nothing.
        GettingFocusEvent.AddClassHandler<RDFormsCommandButton>((button, e) =>
        {
            if (e.NavigationMethod == NavigationMethod.Pointer && !button.instance.Get(P.TakeFocusOnClick) && RDFormsControl.Owns(button, e.NewFocusedElement))
                e.TryCancel();
        });
    }

    /// <summary>
    /// Creates a button that shows a CommandButton.
    /// </summary>
    /// <param name="instance">The CommandButton.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a CommandButton.</exception>
    public RDFormsCommandButton(ComponentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        this.instance = instance;
        // A graphical button's face takes this inset away again.
        Padding = GraphicalFace.CaptionInset;
        if (instance.Get(P.ButtonStyle) == ButtonStyle.Graphical)
            GraphicalFace.ShowIn(this, face = new GraphicalFace());
        // Its system colours follow its theme variant.
        ComponentBinding.FollowVariant(this, () =>
        {
            if (face is null)
                ShowSystemFace();
            if (PseudoClasses.Contains(":default"))
                BorderBrush = ComponentBinding.Brush(this, SystemColor.Highlight);
        });
        ComponentBinding.Bind(this, instance, ComponentClasses.CommandButton, Apply);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(Button);

    /// <summary>
    /// Where a Graphical button with its <c>PicturePosition</c> set draws its picture, from its top left corner, or
    /// <see langword="null"/> where it draws none or lays it out as VB6 does.
    /// </summary>
    public Rect? PictureBounds => face?.PictureBoundsIn(this);

    /// <summary>
    /// Where a Graphical button with its <c>PicturePosition</c> set and a picture draws its caption's text, from its top left corner, or
    /// <see langword="null"/> where it lays it out as VB6 does.
    /// </summary>
    public Rect? CaptionBounds => face?.CaptionBoundsIn(this);

    // A Standard button's face is the system's button face colour, pressed or not, or none where it is transparent: the form's palette, in the
    // button's variant, never the theme's own button colours.
    private void ShowSystemFace()
    {
        var brush = instance.Get(P.BackStyle) == BackStyle.Opaque ? ComponentBinding.Brush(this, SystemColor.ButtonFace) : Brushes.Transparent;
        Background = brush;
        if (pressedFace is not null)
            Styles.Remove(pressedFace);
        // the button's style key is Button's, which a selector matches on.
        pressedFace = new Style(x => x.OfType<Button>().Class(":pressed").Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, brush) },
        };
        Styles.Add(pressedFace);
    }

    // The default look, which the form's window gives the button that Enter clicks.
    internal void ShowAsDefault(bool isDefault)
    {
        if (PseudoClasses.Contains(":default") == isDefault)
            return;
        PseudoClasses.Set(":default", isDefault);
        if (isDefault)
        {
            BorderBrush = ComponentBinding.Brush(this, SystemColor.Highlight);
            BorderThickness = new Thickness(2);
        }
        else
        {
            ClearValue(BorderBrushProperty);
            ClearValue(BorderThicknessProperty);
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (face is not null && change.Property == IsPressedProperty)
            face.IsDown = IsPressed;
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        Show(e);
        ButtonFit.Follow(instance, e, ButtonFit.PushButton, face?.PictureSize);
    }

    private void Show(ComponentPropertyChangedEventArgs e)
    {
        if (ReferenceEquals(e.Property, P.CommandButtonValue))
        {
            // True clicks the button, whether it is shown, enabled or neither, with no focus and no mouse event. Click reads True,
            // and the Value is False again after it: unset, so that a form's file holds none.
            if (e.After is true)
            {
                RDFormsControl.Raise(this, Events.Click);
                instance.Reset(P.CommandButtonValue);
            }
        }
        else if (ReferenceEquals(e.Property, P.Caption))
            GraphicalFace.ShowCaption(this, face, (string)e.After!);
        else if (ReferenceEquals(e.Property, P.PicturePosition))
        {
            // Set, from a program or a form's file, it lays the face out as MSForms' does; unset, as VB6's.
            if (face is not null)
                face.Position = instance.IsSet(P.PicturePosition) ? (PicturePosition)e.After! : null;
        }
        else if (GraphicalFace.IsDrawnByFace(e.Property))
            face?.Take(e.Property, e.After);
        else if (ReferenceEquals(e.Property, P.WordWrap))
        {
            var wraps = (bool)e.After!;
            TextBlock.SetTextWrapping(this, wraps ? TextWrapping.Wrap : TextWrapping.NoWrap);
            if (wraps)
                TextBlock.SetTextAlignment(this, DrawnAlignment.Center);
            else
                ClearValue(TextBlock.TextAlignmentProperty);
        }
        else if (face is null && ReferenceEquals(e.Property, P.BackStyle))
            ShowSystemFace();
        else if (face is not null && (ReferenceEquals(e.Property, P.BackColor) || ReferenceEquals(e.Property, P.BackStyle)))
            Background = instance.Get(P.BackStyle) == BackStyle.Opaque ? ComponentBinding.Brush(this, instance.Get(P.BackColor)) : Brushes.Transparent;
        else if (ReferenceEquals(e.Property, P.ButtonStyle) || ReferenceEquals(e.Property, P.BackColor))
        {
            // The style is kept as the button was made, and a Standard button does not paint its BackColor.
        }
        else
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
    }
}
