// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Rendering;
using RDCore.Forms.Model;
using ModelTextAlignment = RDCore.Forms.Model.TextAlignment;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB OptionButton: a <see cref="RadioButton"/> that shows a <see cref="ComponentClasses.OptionButton"/> component.
/// </summary>
/// <remarks>
/// <para>
/// The option buttons in one container with the same <c>GroupName</c> are a group, the ones with none included, and selecting one clears the
/// others. A panel is no such container: two StackPanels in one Frame hold one group. The component's <c>Value</c> is the
/// button's. Setting it to False from code on the selected button leaves the group with none selected. <c>Changed</c>, then <c>Click</c>
/// are raised as a button becomes selected, whichever way: by a click, by the focus, or by code. A button that is
/// cleared, by its group or by code, raises Changed and no Click. Selecting the selected one again raises nothing. The Click is the one a
/// Visual Basic 6.0 form that is not ported hears.
/// </para>
/// <para>
/// A button that takes the focus by the keyboard or from code is selected before its GotFocus, and its Changed and Click come after the GotFocus.
/// A group is one tab stop: its selected button, or each of them where none is selected. An arrow key moves the focus to the previous
/// or next control in the container, which selects a button it lands on, and raises no key event. It raises GotFocus, LostFocus,
/// KeyDown, KeyPress, KeyUp, MouseDown, MouseMove and MouseUp. Space on the selected button raises its key events and no Click. A double
/// click's second press raises MouseDown, then DblClick. The whole rectangle takes the pointer, as a VB OptionButton's window does,
/// whatever part of it the theme draws.
/// </para>
/// <para>
/// Its <c>ButtonStyle</c> is read as it is made, and a later change is ignored. A Standard button does not draw its <c>Picture</c>. A
/// Graphical button is a push button, drawn as a <see cref="ToggleButton"/>, with the face of a graphical <see cref="RDFormsCommandButton"/>;
/// it is pushed in, and shows its <c>DownPicture</c>, while it is pressed or selected.
/// </para>
/// <para>
/// Its <c>CheckAlign</c> puts a Standard button's circle on the left of the caption or on the right. A Graphical button ignores it.
/// </para>
/// <para>
/// Its <c>Alignment</c> puts the caption at the left, the centre or the right of the room beside the circle, and a caption wider than that room
/// wraps where <c>WordWrap</c> is True. Where <c>AutoSize</c> is True, the control takes the size of its circle and its caption as a program sets
/// its caption or its font, or grows down at its width where <c>WordWrap</c> is True. On a form in the format 2026.1, a width or a height that
/// isn't written is fitted as the control is shown. A <c>BackStyle</c> of Transparent paints no background, and
/// a <c>Locked</c> one keeps its <c>Value</c> through a click, and the focus does not select it.
/// </para>
/// <para>
/// The circle of a Standard OptionButton has the theme's size. In a control lower or narrower than that circle, the circle and its mark shrink to fit in the
/// control.
/// </para>
/// </remarks>
public sealed class RDFormsOptionButton : RadioButton, ICustomHitTest, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private readonly GraphicalFace? face;
    private bool showing;
    // Set while the focus selects it, until its GotFocus has been raised.
    private bool clickAfterFocus;
    // The TabStop of the component, apart from the stop the group allows.
    private bool tabStop = true;
    private bool settingTabStop;
    // The canvas of the container whose groups it is in, while it is shown.
    private Panel? canvas;

    static RDFormsOptionButton()
    {
        ControlKeys.Attach<RDFormsOptionButton>(arrowsMoveTheFocus: true);
        ControlEvents.AttachMouse<RDFormsOptionButton>(DblClick.AfterMouseDown);
        // Before the GotFocus raised: the focus by the keyboard or from code selects the button. A press selects it on its own path.
        GotFocusEvent.AddClassHandler<RDFormsOptionButton>((option, e) =>
        {
            if (!ReferenceEquals(e.Source, option) || e is not FocusChangedEventArgs { NavigationMethod: not NavigationMethod.Pointer }
                || option.IsChecked == true || option.instance.Get(P.Locked))
                return;
            option.clickAfterFocus = true;
            option.IsChecked = true;
        }, handledEventsToo: true);
        ControlEvents.AttachFocus<RDFormsOptionButton>();
        ArrowNavigation.Attach<RDFormsOptionButton>();
        // After the GotFocus raised.
        GotFocusEvent.AddClassHandler<RDFormsOptionButton>((option, _) =>
        {
            if (!option.clickAfterFocus)
                return;
            option.clickAfterFocus = false;
            ValueEvents.Changed(option, click: true);
        }, handledEventsToo: true);
        KeyboardNavigation.IsTabStopProperty.Changed.AddClassHandler<RDFormsOptionButton>((option, e) =>
        {
            if (option.settingTabStop)
                return;
            option.tabStop = e.GetNewValue<bool>();
            option.UpdateGroupTabStops();
        });
    }

    /// <summary>
    /// Creates a button that shows an OptionButton.
    /// </summary>
    /// <param name="instance">The OptionButton.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not an OptionButton.</exception>
    public RDFormsOptionButton(ComponentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        this.instance = instance;
        if (instance.Get(P.ButtonStyle) == ButtonStyle.Graphical)
            GraphicalFace.ShowIn(this, face = new GraphicalFace());
        ComponentBinding.Bind(this, instance, ComponentClasses.OptionButton, Apply);
    }

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        CheckSide.Place(this, instance.Get(P.CheckAlign));
        CheckBoxSize.Fit(this);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => face is null ? typeof(RadioButton) : typeof(ToggleButton);

    /// <inheritdoc/>
    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        ButtonFit.FitUnwritten(instance, Frame, face?.PictureSize);
    }

    private ButtonFit.Frame Frame => face is null ? ButtonFit.WithABox(Padding) : ButtonFit.PushButton;

    /// <inheritdoc/>
    protected override void OnClick()
    {
        if (!instance.Get(P.Locked))
            base.OnClick();
    }

    /// <inheritdoc/>
    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    // The option buttons of its group, itself included: the ones of its container, and of the panels there, with its GroupName.
    private IEnumerable<RDFormsOptionButton> Group => GroupOf(instance.Get(P.GroupName));

    private IEnumerable<RDFormsOptionButton> GroupOf(string name) =>
        GroupOn(RDFormsPanel.CanvasAround(this), name) ?? [this];

    private static IEnumerable<RDFormsOptionButton>? GroupOn(Panel? canvas, string name) => canvas is null
        ? null
        : RDFormsPanel.ControlsOn(canvas).OfType<RDFormsOptionButton>().Where(o => Names.Same(o.instance.Get(P.GroupName), name));

    // What tells a container's groups from another's.
    private static readonly ConditionalWeakTable<Panel, string> ContainerIds = [];

    // Avalonia's group of a name is the whole window's, and regards case, where this one is its container's, and does not. Its group of no name is its
    // panel's, or its container's: OnPropertyChanged clears the ones in the other panels.
    private void ShowGroupName() =>
        GroupName = instance.Get(P.GroupName) is { Length: > 0 } name && RDFormsPanel.CanvasAround(this) is { } container
            ? ContainerIds.GetValue(container, _ => Guid.NewGuid().ToString("N")) + name.ToUpperInvariant()
            : null;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HeightProperty || change.Property == WidthProperty)
            CheckBoxSize.Fit(this);
        if (face is not null && (change.Property == IsPressedProperty || change.Property == IsCheckedProperty))
            face.IsDown = IsPressed || IsChecked == true;
        if (change.Property != IsCheckedProperty)
            return;
        // What Avalonia's own group has not cleared: a button in another panel of the container.
        if (IsChecked == true)
            foreach (var other in Group.Where(o => !ReferenceEquals(o, this) && o.IsChecked == true).ToList())
                other.IsChecked = false;
        // A selection by a click, by the focus or by the group clearing it goes to the component, which raises its events from it.
        if (!showing)
            instance.Set(P.OptionButtonValue, IsChecked == true);
        // Selecting it makes it its group's stop again, whatever TabStop it had.
        if (IsChecked == true)
            tabStop = true;
        UpdateGroupTabStops();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        canvas = RDFormsPanel.CanvasAround(this);
        UpdateGroupTabStops();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // The group it leaves may have lost its selected button, which makes the others tab stops again.
        var left = canvas;
        canvas = null;
        base.OnDetachedFromVisualTree(e);
        GroupOn(left, instance.Get(P.GroupName))?.FirstOrDefault(o => !ReferenceEquals(o, this))?.UpdateGroupTabStops();
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        Show(e);
        ButtonFit.Follow(instance, e, Frame, face?.PictureSize);
    }

    private void Show(ComponentPropertyChangedEventArgs e)
    {
        if (ReferenceEquals(e.Property, P.OptionButtonValue))
        {
            var selected = (bool)e.After!;
            if (IsChecked != selected)
            {
                showing = true;
                try
                {
                    IsChecked = selected;
                }
                finally
                {
                    showing = false;
                }
            }
            // A button the focus selects raises them after its GotFocus. One that is cleared raises no Click.
            if (!selected || !clickAfterFocus)
                ValueEvents.Changed(this, e, click: selected);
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
        else if (ReferenceEquals(e.Property, P.ButtonStyle))
        {
            // Kept as the button was made.
        }
        else if (ReferenceEquals(e.Property, P.GroupName))
        {
            ShowGroupName();
            UpdateGroupTabStops();
            // The group it left may have lost its selected button.
            if (e.Before is string left && !Names.Same(left, (string)e.After!))
                GroupOf(left).FirstOrDefault()?.UpdateGroupTabStops();
        }
        else if (ReferenceEquals(e.Property, P.TabStop))
        {
            tabStop = (bool)e.After!;
            UpdateGroupTabStops();
        }
        else
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
    }

    private void UpdateGroupTabStops()
    {
        var group = Group.ToList();
        var anySelected = group.Any(o => o.IsChecked == true);
        foreach (var option in group)
            option.ApplyTabStop(option.IsChecked == true || !anySelected);
    }

    private void ApplyTabStop(bool groupStop)
    {
        settingTabStop = true;
        try
        {
            KeyboardNavigation.SetIsTabStop(this, tabStop && groupStop);
        }
        finally
        {
            settingTabStop = false;
        }
    }
}
