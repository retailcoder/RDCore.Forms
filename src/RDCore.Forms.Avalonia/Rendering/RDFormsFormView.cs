// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
/// place it as they are. In each container the first control the form holds is on top until a <c>ZOrder</c> call moves one, and a
/// windowless control (a Label or an Image) is under every windowed one, whatever their order.
/// </para>
/// <para>
/// Tab and Shift+Tab move the focus through one order across the whole form, a control in a Frame or a PictureBox included: by
/// <c>TabIndex</c>, the order the form holds them in deciding a tie. A <c>TabIndex</c> past the last place takes the first place no
/// other control has, in the order the form holds them. The focus skips a control that cannot take it: one whose <c>TabStop</c> is
/// False, a Label or a Frame, and one that is hidden or disabled, or in a hidden or disabled container.
/// </para>
/// <para>
/// The view follows the root's <c>Width</c>, <c>Height</c>, <c>BackColor</c>, <c>Enabled</c>, <c>Font</c> and
/// <c>MousePointer</c>. A disabled root takes no input in any of its controls.
/// </para>
/// <para>
/// A control the form's <see cref="FormDefinition.AddControl(ComponentClass, string, ComponentInstance?)"/> adds is shown at once,
/// under the controls of its plane already in its container, and last in the form's order. One that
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
/// <para>
/// What the user drags over the view, a component of one of the program's forms or another program's text and files, raises DragOver, and DragDrop
/// as it is dropped, on the innermost component under
/// the pointer whose <c>AllowDrop</c> is True. Where there is none, the pointer shows that it cannot be dropped. A view with no event sink
/// takes no drop, and leaves a drag over it to the host. On Linux, nothing is dragged between programs.
/// </para>
/// <para>
/// A component whose <c>DragMode</c> is Automatic is dragged once the pointer has moved 4 pixels from a press of the left button on it, across or
/// down, and a shorter move is a click. A TextBox is dragged by its selected text. A component raises DragStart before its drag, and
/// DragEnd once, after it. The drag starts once the form's handlers have returned, and a press starts one drag at most. As it starts, the component
/// loses the pointer: it raises no MouseUp and no Click for that press. Other programs are given the text of the DragStart's <c>Data</c>. A view that
/// loses its event sink during a drag of one of its components raises the DragEnd to that sink, with an effect of None.
/// </para>
/// </remarks>
public sealed class RDFormsFormView : Canvas
{
    // The windowless plane's top: a container would need a million windowed controls to reach it.
    private const int WindowlessTop = -1_000_000;

    static RDFormsFormView()
    {
        ControlEvents.AttachMouse<RDFormsFormView>(DblClick.InPlaceOfMouseDown, inScale: true);
        ControlEvents.AttachClick<RDFormsFormView>(ClickRelease.OverTheControl);
    }

    private readonly IFileSystem fileSystem;
    private readonly Dictionary<ComponentInstance, Control> controls = new(ReferenceEqualityComparer.Instance);
    // The shown components, in the order the form holds them.
    private readonly List<ComponentInstance> shown = [];
    private readonly RDFormsPicture.Holder picture = new();
    private readonly PictureLayer pictureLayer = new() { ZIndex = int.MinValue };
    private readonly FormDrops drops;
    private bool keepSystemTheme;

    // The drags of the form's components.
    internal FormDrags Drags { get; }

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
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(fileSystem);
        this.fileSystem = fileSystem;
        Form = form;
        // The aligned boxes are laid out before their controls follow them, so a box's own Resize comes after the ones it causes.
        AlignLayout.Of(form);
        // What the form's drawing statements draw is under every control, the windowless ones included, and its picture is under that.
        Children.Add(pictureLayer);
        Drawing = new RDFormsDrawingLayer(form.Root) { ZIndex = int.MinValue };
        Children.Add(Drawing);
        Drawing.AwaitWindow();
        Place(form.Root, this);
        form.ControlAdded += (_, e) => Added(e);
        form.ControlRemoved += (_, e) => Removed(e);
        form.ContainerChanged += (_, e) => Moved(e);
        SetValue(ThemeVariantScope.ActualThemeVariantProperty, ThemeVariant.Light);
        ComponentBinding.Bind(this, form.Root, form.Root.Class, Apply);
        AddHandler(KeyDownEvent, OnKeyDown);
        drops = new FormDrops(this);
        Drags = new FormDrags(this);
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
    /// <see langword="false"/>, the default, shows the form in the light theme variant, whatever the variant around it.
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
            if (value)
                ClearValue(ThemeVariantScope.ActualThemeVariantProperty);
            else
                SetValue(ThemeVariantScope.ActualThemeVariantProperty, ThemeVariant.Light);
        }
    }

    /// <summary>
    /// The error the root's <c>Picture</c> was refused with, <see cref="FormError.InvalidPicture"/>, or <see langword="null"/> where
    /// it is drawn or there is none.
    /// </summary>
    public FormError? PictureError => picture.Error;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RDFormsControl.EventSinkProperty)
            return;
        FormDrops.SinkChanged(this);
        if (change.NewValue is null)
            Drags.End();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        drops.Forget();
        Drags.Forget();
    }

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

    private void Place(ComponentInstance container, Canvas host)
    {
        int windowed = 0, windowless = WindowlessTop;
        foreach (var component in container.Contents)
        {
            if (RDFormsControls.Create(component, fileSystem) is not { } control)
                continue;
            // Each control goes under the ones of its plane placed before it.
            control.ZIndex = component.Class.IsWindowless ? windowless-- : windowed--;
            host.Children.Add(control);
            (control as RDFormsPictureBox)?.Drawing.AwaitWindow();
            controls.Add(component, control);
            shown.Add(component);
            if (control is IRDFormsContainer inner)
                Place(component, inner.ChildHost);
        }
    }

    // A control added at run time: last in its container, so under the controls of its plane already there, and last in the form's
    // order, which breaks a tie of TabIndex.
    private void Added(FormControlEventArgs e)
    {
        var host = ReferenceEquals(e.Container, Form.Root) ? this : (controls.GetValueOrDefault(e.Container) as IRDFormsContainer)?.ChildHost;
        if (host is null || RDFormsControls.Create(e.Control, fileSystem) is not { } control)
            return;
        var windowless = e.Control.Class.IsWindowless;
        var plane = host.Children.Where(child => RDFormsControl.GetInstance(child) is { } other && controls.ContainsKey(other)
                                                 && other.Class.IsWindowless == windowless).Select(child => child.ZIndex).ToList();
        control.ZIndex = plane.Count == 0 ? (windowless ? WindowlessTop : 0) : plane.Min() - 1;
        host.Children.Add(control);
        (control as RDFormsPictureBox)?.Drawing.AwaitWindow();
        controls.Add(e.Control, control);
        shown.Add(e.Control);
        // A control added with contents of its own, as a MultiPage comes with its pages.
        if (control is IRDFormsContainer inner)
            Place(e.Control, inner.ChildHost);
    }

    // A control removed at run time, with what it holds. Where the focus was in it, it goes to the first control of the tab order that
    // can take it.
    private void Removed(FormControlEventArgs e)
    {
        if (!controls.TryGetValue(e.Control, out var control))
            return;
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual;
        var hadTheFocus = focused is not null && (ReferenceEquals(focused, control) || control.IsVisualAncestorOf(focused));
        (control.Parent as Panel)?.Children.Remove(control);
        foreach (var component in e.Control.Descendants().Prepend(e.Control))
        {
            controls.Remove(component);
            shown.Remove(component);
        }
        if (hadTheFocus)
            FirstToTakeTheFocus()?.Focus(NavigationMethod.Tab);
    }

    // A control a program placed in a container, the one it was in included: on top of its plane there, with what it holds. Where the
    // focus was in it, it stays there, and VB raises no LostFocus and no GotFocus for the move.
    private void Moved(FormContainerChangedEventArgs e)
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
    private List<ComponentInstance> TabOrderOf()
    {
        var indexed = shown.Where(c => c.Class.Has(P.TabIndex)).ToList();
        var places = new Dictionary<ComponentInstance, int>(ReferenceEqualityComparer.Instance);
        foreach (var component in indexed)
            places[component] = component.Get(P.TabIndex);
        var taken = places.Values.Where(place => place < indexed.Count).ToHashSet();
        foreach (var component in indexed.Where(c => places[c] >= indexed.Count))
        {
            var free = Enumerable.Range(0, indexed.Count).First(place => !taken.Contains(place));
            places[component] = free;
            taken.Add(free);
        }
        // OrderBy is stable, so a tie keeps the form's order.
        return [.. indexed.OrderBy(c => places[c])];
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // A placed UserControl's view leaves Tab to the form it is on.
        if (e.Handled || e.Key != Key.Tab || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)
            || this.FindAncestorOfType<RDFormsFormView>() is not null)
            return;
        var order = TabOrderOf().Select(c => controls[c]).ToList();
        var forward = e.KeyModifiers == KeyModifiers.None;
        var from = Focused(order);
        // From the control after the focused one, round to the focused one itself; from the first, where none has the focus.
        var start = from is null ? (forward ? 0 : order.Count - 1) : order.IndexOf(from) + (forward ? 1 : -1);
        for (var step = 0; step < order.Count; step++)
        {
            var candidate = order[((start + (forward ? step : -step)) % order.Count + order.Count) % order.Count];
            if (!CanTakeTheFocus(candidate))
                continue;
            e.Handled = true;
            candidate.Focus(NavigationMethod.Tab, e.KeyModifiers);
            return;
        }
    }

    // The control of the order that has the focus, or one of whose parts has it, such as a ComboBox's text box.
    private Control? Focused(List<Control> order)
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual;
        for (var visual = focused; visual is not null && !ReferenceEquals(visual, this); visual = visual.GetVisualParent())
            if (visual is Control control && order.Contains(control))
                return control;
        return null;
    }

    // ZOrder: the control goes to the front or the back of its plane in its container, and what it holds goes with it.
    internal void ZOrder(Control control, bool toFront)
    {
        if (control.Parent is not Panel host || RDFormsControl.GetInstance(control) is not { } component)
            return;
        var windowless = component.Class.IsWindowless;
        var plane = host.Children
            .Where(child => !ReferenceEquals(child, control) && RDFormsControl.GetInstance(child) is { } other
                            && controls.TryGetValue(other, out var shownAs) && ReferenceEquals(shownAs, child) && other.Class.IsWindowless == windowless)
            .OrderByDescending(child => child.ZIndex)
            .ToList();
        plane.Insert(toFront ? 0 : plane.Count, control);
        var top = windowless ? WindowlessTop : 0;
        for (var place = 0; place < plane.Count; place++)
            plane[place].ZIndex = top - place;
    }

    // The first control of the tab order that Tab could give the focus to, or none.
    internal Control? FirstToTakeTheFocus() => TabOrderOf().Select(c => controls[c]).FirstOrDefault(CanTakeTheFocus);

    internal static bool CanTakeTheFocus(Control control) =>
        control is { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true } && KeyboardNavigation.GetIsTabStop(control);
}
