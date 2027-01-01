// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

/// <summary>
/// A form's client area: a canvas that shows the controls of a <see cref="FormDefinition"/>, placed, stacked and ordered as VB
/// places, stacks and orders them.
/// </summary>
/// <remarks>
/// <para>
/// Every component of the form that <see cref="RDFormsControls.Create(ComponentInstance, IFileSystem)"/> makes a control for is shown, in its container's canvas. A
/// component it makes no control for, such as a menu item, is not shown here, and neither is anything placed in one: a form's window shows its menus
/// on its <see cref="RDFormsFormWindow.MenuBar"/>. A Timer's control is on the form and draws nothing.
/// </para>
/// <para>
/// A control's <c>Left</c>, <c>Top</c>, <c>Width</c> and <c>Height</c> are pixels whatever its container's <c>ScaleMode</c>, and
/// place it as they are. On a form in the format 2026.1 (<see cref="FormFormat.V2026_1"/>), each container has one stack, where a later control is on
/// top of the earlier ones until a <c>ZOrder</c> call moves one. On any other form, the first control the form holds is on top, and a
/// windowless control (a Label or an Image) is under every windowed one, whatever their order.
/// </para>
/// <para>
/// Tab and Shift+Tab move the focus through one order across the whole form, a control in a Frame or a PictureBox included: by
/// <c>TabIndex</c>, the order of <see cref="FormDefinition.Controls"/> deciding a tie. A <c>TabIndex</c> past the last place takes the first place no
/// other control has, in that order. The focus skips a control that cannot take it: one whose <c>TabStop</c> is
/// False, a Label or a Frame, and one that is hidden or disabled, or in a hidden or disabled container.
/// </para>
/// <para>
/// The view follows the root's <c>Width</c>, <c>Height</c>, <c>BackColor</c>, <c>Enabled</c>, <c>Font</c> and
/// <c>MousePointer</c>. A disabled root takes no input in any of its controls.
/// </para>
/// <para>
/// A control the form's <see cref="FormDefinition.AddControl(ComponentClass, string, ComponentInstance?)"/> adds is shown at once,
/// on top of the controls already in its container in the format 2026.1 and under those of its plane on any other form, and last in the form's
/// order. One that
/// <see cref="FormDefinition.RemoveControl(ComponentInstance)"/> removes goes at once, with what it holds; where the focus was in it,
/// the focus goes to the first control of the tab order that can take it.
/// </para>
/// <para>
/// The root's drawing statements draw on its <see cref="Drawing"/>, under every control. The root's <c>Picture</c> is under its
/// drawing, at its size in pixels from the top left corner, and a picture that is refused is not drawn (see <see cref="PictureError"/>).
/// </para>
/// <para>
/// A press on no control is the root's: it raises MouseDown, MouseMove and MouseUp with <c>X</c> and <c>Y</c> in the root's scale, and
/// Click after MouseUp, for every button, where the release is over the root again and over none of its controls. A double click's
/// second press raises DblClick in place of its MouseDown, and its release raises MouseUp and no Click.
/// </para>
/// </remarks>
public sealed class RDFormsFormView : Canvas
{
    // The windowless plane's top: a container would need a million windowed controls to reach it.
    private const int WindowlessTop = -1_000_000;

    static RDFormsFormView()
    {
        ControlEvents.AttachMouse<RDFormsFormView>(DblClick.InPlaceOfMouseDown);
        ControlEvents.AttachClick<RDFormsFormView>(ClickRelease.OverTheControl);
    }

    private readonly Func<ComponentInstance, Control?> create;
    private readonly Dictionary<ComponentInstance, Control> controls = new(ReferenceEqualityComparer.Instance);
    private readonly RDFormsPicture.Holder picture = new();
    private readonly PictureLayer pictureLayer = new() { ZIndex = int.MinValue };
    private readonly FormLayout? layout;
    private bool keepSystemTheme;
    // Whether a PictureBox of it, or of a UserControl on it, waits to raise Resize, and how many Resizes of the form are being raised.
    private bool holdsResizes;
    private int raisingResize;
    private bool letGo;

    /// <summary>
    /// Creates the client area of a form.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Its file lists show the machine's file system, from the process's current directory.
    /// </remarks>
    public RDFormsFormView(FormDefinition form)
        : this(form, new FileSystem())
    {
    }

    /// <summary>
    /// Creates the client area of a form, with the file system its file lists show.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="fileSystem">The file system the form's file lists show, from its current directory.</param>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="fileSystem"/> is <see langword="null"/>.</exception>
    public RDFormsFormView(FormDefinition form, IFileSystem fileSystem)
        : this(form, fileSystem, component => RDFormsControls.Create(component, fileSystem))
    {
    }

    // A design form makes its own controls: a named box for what has no look, and for a control that cannot be made.
    internal RDFormsFormView(FormDefinition form, IFileSystem fileSystem, Func<ComponentInstance, Control?> create)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(fileSystem);
        this.create = create;
        Form = form;
        // The controls are laid out before what shows them follows them, so a box's own Resize comes after the ones it causes.
        layout = FormLayout.Of(form, ContainerInside.Of);
        if (layout is not null)
            layout.Placed += OnPlaced;
        AlignLayout.Of(form);
        ListOrder.Sort(form);
        // What the form's drawing statements draw is under every control, the windowless ones included, and its picture is under that.
        Children.Add(pictureLayer);
        Drawing = new RDFormsDrawingLayer(form.Root) { ZIndex = int.MinValue };
        Children.Add(Drawing);
        Drawing.AwaitWindow();
        Place(form.Root, this);
        form.ControlAdded += Added;
        form.ControlRemoved += Removed;
        form.ContainerChanged += Moved;
        ShowTheme();
        ComponentBinding.Bind(this, form.Root, form.Root.Class, Apply);
        AddHandler(KeyDownEvent, OnKeyDown);
    }

    /// <summary>
    /// The form the view shows.
    /// </summary>
    public FormDefinition Form { get; }

    /// <summary>
    /// The surface the form's drawing statements draw on, under its controls.
    /// </summary>
    public RDFormsDrawingLayer Drawing { get; }

    /// <summary>
    /// Whether the view keeps the theme variant of what it is in.
    /// </summary>
    /// <remarks>
    /// A form that has a <c>Theme</c> ignores it: every form in the format 2026.1, and any other form whose <c>Theme</c> is set. Its view is in the
    /// variant its <c>Theme</c> names, and for <see cref="FormTheme.System"/> in the variant of what it is in. For any other form,
    /// <see langword="false"/>, the default, shows it in the light theme variant, whatever the variant around it.
    /// <see langword="true"/> shows it in the variant of what it is in: its window's, or the application's where nothing between them sets one.
    /// The form's system colours are drawn in the view's variant, with <see cref="FormPalette"/>'s palette for it, and drawn again as
    /// it changes. A form's window sets it from its own <see cref="RDFormsFormWindow.KeepSystemTheme"/>, and a UserControl's view is
    /// <see langword="true"/>, in its container's variant.
    /// </remarks>
    public bool KeepSystemTheme
    {
        get => keepSystemTheme;
        set
        {
            keepSystemTheme = value;
            ShowTheme();
        }
    }

    // The variant the form asks for, or null where it takes the one of what it is in.
    internal ThemeVariant? Variant
    {
        get
        {
            var root = Form.Root;
            if (root.Class.Has(P.Theme) && (Form.Format == FormFormat.V2026_1 || root.IsSet(P.Theme)))
            {
                return root.Get(P.Theme) switch
                {
                    FormTheme.Light => ThemeVariant.Light,
                    FormTheme.Dark => ThemeVariant.Dark,
                    _ => null,
                };
            }

            return keepSystemTheme ? null : ThemeVariant.Light;
        }
    }

    // Puts the view in its variant: its controls then draw their system colours again.
    internal void ShowTheme()
    {
        if (Variant is { } variant)
            SetValue(ThemeVariantScope.ActualThemeVariantProperty, variant);
        else
            ClearValue(ThemeVariantScope.ActualThemeVariantProperty);
    }

    /// <summary>
    /// The error the root's <c>Picture</c> was refused with, <see cref="FormError.InvalidPicture"/>, or <see langword="null"/> where
    /// it is drawn or there is none.
    /// </summary>
    public FormError? PictureError => picture.Error;

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        // The picture's layer is the whole client area, which clips it.
        pictureLayer.Arrange(new Rect(size));
        return size;
    }

    /// <summary>
    /// The controls that take part in the form's tab order, in it: every shown control whose class has a <c>TabIndex</c>, whether
    /// or not it can take the focus now.
    /// </summary>
    public IReadOnlyList<Control> TabOrder => [.. TabOrderOf().Select(c => controls[c])];

    /// <summary>
    /// Gets the control that shows a component of the form.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The control, or <see langword="null"/> where the component is not shown.</returns>
    public Control? ControlOf(ComponentInstance component) => controls.GetValueOrDefault(component);

    // Its window closed, or the placed UserControl that holds it left its form, for good: the form it shows, which outlives it, holds it no more. Its
    // controls let their components go as they leave the window.
    internal void LetGo()
    {
        letGo = true;
        if (layout is not null)
            layout.Placed -= OnPlaced;
        Form.ControlAdded -= Added;
        Form.ControlRemoved -= Removed;
        Form.ContainerChanged -= Moved;
        foreach (var control in controls.Values)
            LetGo(control);
    }

    // The order of Resize on a form in the format 2026.1. Every control is in its place, then the form raises its own, which its code can use to move some of
    // them again, and then each PictureBox whose size changed since its last one raises its own, in the order of the document. A box that code sizes raises
    // its own in the assignment, after those the layout sized for it. A form in another format holds none.

    // Set by the window: whether the form's own Resize is still to be raised.
    internal Func<bool>? IsResizeDue { get; set; }

    private bool IsTooEarly =>
        !letGo && (layout is { IsBusy: true } || IsResizeDue?.Invoke() == true || this.FindLogicalAncestorOfType<RDFormsFormView>() is { IsTooEarly: true });

    // Whether a PictureBox whose size changed is to wait: it is asked again once its turn comes.
    internal bool HoldsResize()
    {
        if (!IsTooEarly)
            return false;
        for (var view = this; view is not null; view = view.FindLogicalAncestorOfType<RDFormsFormView>())
            view.holdsResizes = true;
        return true;
    }

    // The form's own Resize. What its handler moves is laid out meanwhile, and the boxes that wait still do.
    internal void RaiseResize()
    {
        raisingResize++;
        try
        {
            RDFormsControl.Raise(this, Events.Resize);
        }
        finally
        {
            raisingResize--;
        }
    }

    internal void RaiseHeldResizes()
    {
        if (!holdsResizes || IsTooEarly)
            return;
        holdsResizes = false;
        foreach (var component in Form.Components.ToList())
        {
            // A handler can have closed the window, or removed the control.
            if (letGo)
                return;
            switch (ControlOf(component))
            {
                case RDFormsPictureBox box:
                    box.RaiseHeldResize();
                    break;
                case RDFormsUserControl { View: { } inner }:
                    inner.RaiseHeldResizes();
                    break;
            }
        }
    }

    private void OnPlaced()
    {
        if (raisingResize == 0)
            RaiseHeldResizes();
    }

    private static void LetGo(Control control) => (control as RDFormsUserControl)?.View?.LetGo();

    private void Place(ComponentInstance container, Canvas host)
    {
        int windowed = 0, windowless = WindowlessTop;
        // One stack ends at 0, as the windowed plane does, and the control on top is the last of the form's file, however the form lists them.
        var stacked = container.Contents.Select((component, at) => (component, ZIndex: at + 1 - container.Contents.Count)).ToDictionary(entry => entry.component, entry => entry.ZIndex);
        // The host has them in the order the form lists them, which settles a tie of TabIndex for the arrow keys.
        foreach (var component in Form.Listed(container))
        {
            if (create(component) is not { } control)
                continue;
            // In two planes, each control goes under the ones of its plane placed before it.
            control.ZIndex = HasOneStack ? stacked[component] : component.Class.IsWindowless ? windowless-- : windowed--;
            host.Children.Add(control);
            (control as RDFormsPictureBox)?.Drawing.AwaitWindow();
            controls.Add(component, control);
            if (control is IRDFormsContainer inner)
                Place(component, inner.ChildHost);
        }
    }

    // Makes the control of a component that holds none again, in its place, after a change to the component that the old control doesn't see.
    // Gives both, or null where the component has no control.
    internal (Control Old, Control New)? Remake(ComponentInstance component, Action change)
    {
        if (!controls.TryGetValue(component, out var old) || old.Parent is not Panel host)
            return null;
        var at = host.Children.IndexOf(old);
        host.Children.RemoveAt(at);
        change();
        if (create(component) is not { } control)
            return null;
        control.ZIndex = old.ZIndex;
        host.Children.Insert(at, control);
        controls[component] = control;
        return (old, control);
    }

    // Whether each container of the form has one stack, a later control on top, rather than VB6's two planes with the first control on top.
    private bool HasOneStack => Form.Format == FormFormat.V2026_1;

    // Whether two controls of a container are stacked together.
    private bool AreStacked(ComponentInstance one, ComponentInstance other) => HasOneStack || one.Class.IsWindowless == other.Class.IsWindowless;

    // Where the front of the stack a component is in starts.
    private int FrontOf(ComponentInstance component) => !HasOneStack && component.Class.IsWindowless ? WindowlessTop : 0;

    // A control added at run time: last in its container, so on top in one stack, and under the controls of its plane already there in two.
    private void Added(object? sender, FormControlEventArgs e)
    {
        var host = ReferenceEquals(e.Container, Form.Root) ? this : (controls.GetValueOrDefault(e.Container) as IRDFormsContainer)?.ChildHost;
        if (host is null || create(e.Control) is not { } control)
            return;
        var stack = host.Children.Where(child => RDFormsControl.GetInstance(child) is { } other && controls.ContainsKey(other)
                                                 && AreStacked(e.Control, other)).Select(child => child.ZIndex).ToList();
        control.ZIndex = stack.Count == 0 ? FrontOf(e.Control) : HasOneStack ? stack.Max() + 1 : stack.Min() - 1;
        host.Children.Add(control);
        (control as RDFormsPictureBox)?.Drawing.AwaitWindow();
        controls.Add(e.Control, control);
        // A control added with contents of its own, as a MultiPage comes with its pages.
        if (control is IRDFormsContainer inner)
            Place(e.Control, inner.ChildHost);
    }

    // A control removed at run time, with what it holds. Where the focus was in it, it goes to the first control of the tab order that
    // can take it.
    private void Removed(object? sender, FormControlEventArgs e)
    {
        if (!controls.TryGetValue(e.Control, out var control))
            return;
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual;
        var hadTheFocus = focused is not null && (ReferenceEquals(focused, control) || control.IsVisualAncestorOf(focused));
        (control.Parent as Panel)?.Children.Remove(control);
        foreach (var component in e.Control.Descendants().Prepend(e.Control))
        {
            if (controls.Remove(component, out var gone))
                LetGo(gone);
        }
        if (hadTheFocus)
            FirstToTakeTheFocus()?.Focus(NavigationMethod.Tab);
    }

    // A control a program placed in a container, the one it was in included: on top of its stack there, with what it holds. Where the
    // focus was in it, it stays there, and VB raises no LostFocus and no GotFocus for the move.
    private void Moved(object? sender, FormContainerChangedEventArgs e)
    {
        if (!controls.TryGetValue(e.Control, out var control))
            return;
        var host = ReferenceEquals(e.Container, Form.Root) ? this : (controls.GetValueOrDefault(e.Container) as IRDFormsContainer)?.ChildHost;
        if (host is null)
            return;
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as InputElement;
        var hadTheFocus = focused is not null && (ReferenceEquals(focused, control) || control.IsVisualAncestorOf(focused));
        if (!ReferenceEquals(control.Parent, host))
        {
            (control.Parent as Panel)?.Children.Remove(control);
            host.Children.Add(control);
        }
        ZOrder(control, toFront: true);
        if (hadTheFocus)
            focused!.Focus();
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        switch (e.Property.Name)
        {
            // The root's own place is on the screen, and its Visible whether its window is shown.
            case nameof(P.Left) or nameof(P.Top) or nameof(P.Visible):
                break;
            // A UserControl whose BackStyle is Transparent shows what is behind it, as VB6 shows a windowed one's container.
            case nameof(P.BackColor) or nameof(P.BackStyle):
                Background = Form.Root.Class.Has(P.BackStyle) && Form.Root.Get(P.BackStyle) == BackStyle.Transparent
                    ? null
                    : ComponentBinding.Brush(this, Form.Root.Get(P.BackColor));
                break;
            case nameof(P.Theme):
                ShowTheme();
                break;
            case nameof(P.Picture):
                if (picture.Take((byte[]?)e.After))
                    pictureLayer.Picture = Drawing.Picture = picture.Picture;
                break;
            default:
                ComponentBinding.ApplyCommon(this, e.Property, e.After);
                break;
        }
    }

    // The shown components with a TabIndex, in the form's tab order.
    private IReadOnlyList<ComponentInstance> TabOrderOf() => Model.TabOrder.Of(Form.Controls.Where(controls.ContainsKey));

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // A placed UserControl's view leaves Tab to the form it is on.
        if (e.Handled || e.Key != Key.Tab || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)
            || this.GetVisualAncestors().TakeWhile(ancestor => ancestor is not IFormFrame).Any(ancestor => ancestor is RDFormsFormView))
            return;
        e.Handled = MoveTheFocus(e.KeyModifiers == KeyModifiers.None, e.KeyModifiers);
    }

    // The focus goes to the next control of the tab order that can take it, or to the previous one. Returns whether one could.
    private bool MoveTheFocus(bool forward, KeyModifiers modifiers)
    {
        var order = TabOrderOf().Select(c => controls[c]).ToList();
        var from = Focused(order);
        // From the control after the focused one, round to the focused one itself; from the first, where none has the focus.
        var start = from is null ? (forward ? 0 : order.Count - 1) : order.IndexOf(from) + (forward ? 1 : -1);
        for (var step = 0; step < order.Count; step++)
        {
            var candidate = order[((start + (forward ? step : -step)) % order.Count + order.Count) % order.Count];
            if (!CanTakeTheFocus(candidate))
                continue;
            candidate.Focus(NavigationMethod.Tab, modifiers);
            return true;
        }
        return false;
    }

    // The focus goes from a control to the next one of its form, as with Tab. A placed UserControl's view leaves it to the form it is on.
    internal static void MoveTheFocusFrom(Control control) =>
        control.GetVisualAncestors().TakeWhile(ancestor => ancestor is not IFormFrame).OfType<RDFormsFormView>().LastOrDefault()
            ?.MoveTheFocus(forward: true, KeyModifiers.None);

    // The control of the order that has the focus, or one of whose parts has it, such as a ComboBox's text box.
    private Control? Focused(List<Control> order)
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual;
        for (var visual = focused; visual is not null && !ReferenceEquals(visual, this); visual = visual.GetVisualParent())
            if (visual is Control control && order.Contains(control))
                return control;
        return null;
    }

    // ZOrder: the control goes to the front or the back of its stack in its container, and what it holds goes with it. The form's Contents stay.
    internal void ZOrder(Control control, bool toFront)
    {
        if (control.Parent is not Panel host || RDFormsControl.GetInstance(control) is not { } component)
            return;
        var stack = host.Children
            .Where(child => !ReferenceEquals(child, control) && RDFormsControl.GetInstance(child) is { } other
                            && controls.TryGetValue(other, out var shownAs) && ReferenceEquals(shownAs, child) && AreStacked(component, other))
            .OrderByDescending(child => child.ZIndex)
            .ToList();
        stack.Insert(toFront ? 0 : stack.Count, control);
        var front = FrontOf(component);
        for (var place = 0; place < stack.Count; place++)
            stack[place].ZIndex = front - place;
    }

    // The first control of the tab order that Tab could give the focus to, or none.
    internal Control? FirstToTakeTheFocus() => TabOrderOf().Select(c => controls[c]).FirstOrDefault(CanTakeTheFocus);

    internal static bool CanTakeTheFocus(Control control) =>
        control is { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true } && KeyboardNavigation.GetIsTabStop(control);
}
