// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A scroll bar: a control that shows a <see cref="ComponentClasses.ScrollBar"/> component.
/// </summary>
/// <remarks>
/// <para>
/// It is horizontal or vertical by the component's <c>Orientation</c>. Auto follows its shape: horizontal where it is wider than it is
/// tall. It turns as its <c>Orientation</c>, <c>Width</c> or <c>Height</c> changes.
/// </para>
/// <para>
/// The component's <c>Value</c> is the bar's: moving the thumb sets it, to a whole number, and a change to it from code moves the
/// thumb. Its arrows move it by <c>SmallChange</c>, and a click on its track by <c>LargeChange</c>. <c>Changed</c> is raised each time
/// it changes, except while the thumb is dragged: a drag raises <c>Scroll</c> at each whole number the thumb reaches, and one
/// <c>Changed</c> as it is released where the value differs from the one it started at.
/// </para>
/// <para>
/// With the focus, the arrow keys move it by <c>SmallChange</c> and Page Up and Page Down by <c>LargeChange</c>: Left, Up and Page Up
/// toward <c>Min</c>, and the others toward <c>Max</c>. Home takes it to the lower of <c>Min</c> and <c>Max</c>, and End to the higher. Each raises <c>Changed</c> where
/// the value changes.
/// </para>
/// <para>
/// It raises KeyDown, KeyPress and KeyUp, the form's first where its <c>KeyPreview</c> is True: KeyDown before the key moves it, and
/// KeyUp after. A <c>KeyCode</c> of 0 left by the form's KeyDown or its own cancels the key.
/// </para>
/// <para>
/// <c>Min</c> is at its left or top end and <c>Max</c> at its right or bottom end, so a <c>Min</c> greater than <c>Max</c> runs it
/// the other way.
/// </para>
/// <para>
/// It takes the focus, and raises GotFocus and LostFocus.
/// </para>
/// </remarks>
public sealed class RDFormsScrollBar : ScrollBar, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;
    private bool syncing;
    // The value a drag of the thumb started at, while it lasts; and whether the value being set came from the thumb's drag.
    private short? dragFrom;
    private bool tracking;

    static RDFormsScrollBar()
    {
        FocusableProperty.OverrideDefaultValue<RDFormsScrollBar>(true);
        ControlEvents.AttachFocus<RDFormsScrollBar>();
        ControlKeys.Attach<RDFormsScrollBar>(zeroCancelsTheKey: true);
        Thumb.DragStartedEvent.AddClassHandler<RDFormsScrollBar>((bar, _) => bar.dragFrom = bar.instance.Get(P.ScrollBarValue));
        Thumb.DragCompletedEvent.AddClassHandler<RDFormsScrollBar>((bar, _) => bar.EndDrag());
    }

    /// <summary>
    /// Creates a control that shows a scroll bar.
    /// </summary>
    /// <param name="instance">The ScrollBar.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a ScrollBar.</exception>
    public RDFormsScrollBar(ComponentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        this.instance = instance;
        AllowAutoHide = false;
        Visibility = ScrollBarVisibility.Visible;
        ComponentBinding.Bind(this, instance, ComponentClasses.ScrollBar, Apply);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(ScrollBar);

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ValueProperty || syncing)
            return;
        tracking = dragFrom is not null;
        try
        {
            instance.Set(P.ScrollBarValue, ToVB(Value));
        }
        finally
        {
            tracking = false;
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None)
            return;
        double? target = e.Key switch
        {
            Key.Left or Key.Up => Value - SmallChange,
            Key.Right or Key.Down => Value + SmallChange,
            Key.PageUp => Value - LargeChange,
            Key.PageDown => Value + LargeChange,
            Key.Home => ToAvalonia(Math.Min(instance.Get(P.Min), instance.Get(P.Max))),
            Key.End => ToAvalonia(Math.Max(instance.Get(P.Min), instance.Get(P.Max))),
            _ => null,
        };
        if (target is not { } to)
            return;
        e.Handled = true;
        Value = Math.Clamp(to, Minimum, Maximum);
    }

    // The thumb released: one Changed, where the drag moved the value.
    private void EndDrag()
    {
        if (dragFrom is not { } from)
            return;
        dragFrom = null;
        if (instance.Get(P.ScrollBarValue) != from)
            ValueEvents.Changed(this);
    }

    private bool Reversed => instance.Get(P.Min) > instance.Get(P.Max);

    // Avalonia's range is ascending; a reversed bar maps each position the other way.
    private short ToVB(double value)
    {
        var min = instance.Get(P.Min);
        var max = instance.Get(P.Max);
        var position = Math.Round(Reversed ? (double)min + max - value : value, MidpointRounding.AwayFromZero);
        return (short)Math.Clamp(position, Math.Min(min, max), Math.Max(min, max));
    }

    private double ToAvalonia(short value) => Reversed ? (double)instance.Get(P.Min) + instance.Get(P.Max) - value : value;

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        // A scroll bar's Value is the ScrollBarValue property, named Value as in VB.
        if (ReferenceEquals(e.Property, P.ScrollBarValue))
        {
            Sync(() => Value = ToAvalonia((short)e.After!));
            // A drag's Changed comes at the thumb's release.
            if (!tracking)
                ValueEvents.Changed(this, e);
            else if (!Equals(e.Before, e.After))
                RDFormsControl.Raise(this, Events.Scroll);
            return;
        }
        switch (e.Property.Name)
        {
            case nameof(P.Min) or nameof(P.Max):
                Sync(() =>
                {
                    Minimum = Math.Min(instance.Get(P.Min), instance.Get(P.Max));
                    Maximum = Math.Max(instance.Get(P.Min), instance.Get(P.Max));
                    Value = ToAvalonia(instance.Get(P.ScrollBarValue));
                });
                break;
            case nameof(P.SmallChange):
                SmallChange = (short)e.After!;
                break;
            case nameof(P.LargeChange):
                LargeChange = (short)e.After!;
                break;
            case nameof(P.Orientation) or nameof(P.Width) or nameof(P.Height):
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                Orientation = instance.IsHorizontal ? Orientation.Horizontal : Orientation.Vertical;
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }

    private void Sync(Action action)
    {
        syncing = true;
        try
        {
            action();
        }
        finally
        {
            syncing = false;
        }
    }
}
