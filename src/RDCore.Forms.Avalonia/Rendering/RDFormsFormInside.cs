using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Drawing;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

// A form without its window: its client area in its scroller, its menu bar above it, and what its keys and its menus do. What its public
// members do is documented on the window's, which call them (RDFormsFormWindow).
internal sealed class RDFormsFormInside : DockPanel
{
    // Where the pointer was last seen, in the client area's pixels: where a menu pops up when no point is given.
    private Point pointer;
    // Enter or Esc, while a button took it, or an open list kept it, and its KeyUp is to raise nothing.
    private Key? keyUpTaken;

    public RDFormsFormInside(FormDefinition form, IFileSystem fileSystem)
    {
        View = new RDFormsFormView(form, fileSystem);
        MenuBar = new RDFormsMenuBar(form.Root);
        DockPanel.SetDock(MenuBar, Dock.Top);
        // The client area scrolls by the form's ScrollLeft and ScrollTop, and keeps the form's size.
        Scroller = new RDFormsScroller(form.Root, View, View, followsSize: true);
        // A window of no pixels has no surface to draw: closing it fails as it renders a last frame. The window takes its content's size.
        MinWidth = 1;
        MinHeight = 1;
        Children.Add(MenuBar);
        Children.Add(Scroller);
    }

    public RDFormsFormView View { get; }

    public ScrollViewer Scroller { get; }

    public RDFormsMenuBar MenuBar { get; }

    public ComponentInstance Root => View.Form.Root;

    // The handlers are the window's, not this control's: a key pressed while nothing has the focus goes to the window itself, and an open list's
    // or menu's popup is in the window beside this control.
    public void ListenTo(Interactive window)
    {
        window.AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        window.AddHandler(KeyDownEvent, OnDialogKey, RoutingStrategies.Tunnel);
        window.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        window.AddHandler(KeyUpEvent, OnDialogKeyUp, RoutingStrategies.Tunnel);
        window.AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        window.AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        window.AddHandler(PointerMovedEvent, (_, e) => pointer = e.GetPosition(View), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(PointerPressedEvent, (_, e) => pointer = e.GetPosition(View), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(PointerReleasedEvent, OnPointerReleasedOverForm, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    public Task PopupMenuAsync(FormMenuItem menu, double? x = null, double? y = null, PopupMenuAlignment alignment = PopupMenuAlignment.Left,
        FormMenuItem? boldItem = null)
    {
        ArgumentNullException.ThrowIfNull(menu);
        if (!MenuBar.Menu.AllItems.Contains(menu))
            throw new ArgumentException($"'{menu.Component.Name}' is not one of the form's menus.", nameof(menu));
        if (menu.Items.Count == 0)
            return Task.CompletedTask;
        var at = PointOf(x, y);
        MenuBar.RaiseClick(menu);
        var popup = new ContextMenu
        {
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = alignment switch
            {
                PopupMenuAlignment.Center => PopupGravity.Bottom,
                PopupMenuAlignment.Right => PopupGravity.BottomLeft,
                _ => PopupGravity.BottomRight,
            },
            PlacementRect = new Rect(at, new Size(1, 1)),
        };
        foreach (var item in menu.Items)
            popup.Items.Add(MenuBar.Create(item));
        if (boldItem is not null)
            foreach (var shown in popup.GetLogicalDescendants().OfType<RDFormsMenuItem>().Where(shown => ReferenceEquals(shown.Item, boldItem)))
                shown.FontWeight = FontWeight.Bold;
        var closed = new TaskCompletionSource();
        popup.Closed += (_, _) =>
        {
            // The items leave the popup, so that they stop following their components.
            popup.Items.Clear();
            if (ReferenceEquals(PoppedUpMenu, popup))
                PoppedUpMenu = null;
            closed.TrySetResult();
        };
        PoppedUpMenu = popup;
        popup.Open(View);
        return closed.Task;
    }

    public ContextMenu? PoppedUpMenu { get; private set; }

    private IInputElement? FocusedElement => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

    // The form's components other than its root.
    private IEnumerable<ComponentInstance> Controls => View.Form.Components.Where(component => !ReferenceEquals(component, Root));

    public void FollowControls()
    {
        foreach (var component in Controls)
        {
            component.PropertyChanged -= OnControlChanged;
            component.PropertyChanged += OnControlChanged;
        }
    }

    public void LeaveControls()
    {
        foreach (var component in Controls)
            component.PropertyChanged -= OnControlChanged;
    }

    // A Default, an Enabled or a Visible can move the default look.
    private void OnControlChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        if (e.Property.Name is nameof(P.Default) or nameof(P.Enabled) or nameof(P.Visible))
            ShowTheDefault();
    }

    // The button Enter clicks has the default look: the focused CommandButton, or else the form's default button.
    internal void ShowTheDefault()
    {
        var wearer = ControlKeys.Owner(FocusedElement) as RDFormsCommandButton ?? ButtonFor(P.Default);
        foreach (var component in Controls.Where(component => ReferenceEquals(component.Class, ComponentClasses.CommandButton)))
        {
            if (View.ControlOf(component) is RDFormsCommandButton button)
                button.ShowAsDefault(ReferenceEquals(button, wearer));
        }
    }

    // Whether a key is the root's: none of the form's controls has the focus, or, where the root's KeyPreview is True, one that
    // raises no key events of its own does. A control that raises its own gives the root the key first itself.
    private bool KeyIsTheRoots(object? source)
    {
        if (!View.IsEffectivelyEnabled)
            return false;
        // The key's own element first: a combo's open list is in a popup, whose focus is not the window's, and whose element is the
        // combo's.
        var owner = ControlKeys.Owner(source) ?? ControlKeys.Owner(FocusedElement);
        if (ReferenceEquals(owner, View))
            owner = null;
        return owner is not IRaisesKeyEvents && (owner is null || Root.Get(P.KeyPreview));
    }

    // A menu item's shortcut chooses it before any control or the root sees the key. Where two items share one, the first in the
    // form's order has it.
    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !View.IsEffectivelyEnabled || ShortcutKeys.Of(e.Key, e.KeyModifiers) is not { } pressed
            || MenuBar.Menu.AllItems.FirstOrDefault(item => item.Shortcut == pressed && !item.IsSeparator) is not { } chosen)
            return;
        e.Handled = true;
        MenuBar.Choose(chosen);
    }

    // A point in the root's scale as the client area's pixels, the pointer's coordinate for one not given.
    private Point PointOf(double? x, double? y)
    {
        var (across, down) = RDFormsDrawingLayer.ScaleOf(Root).ToTwips(x ?? 0, y ?? 0);
        return new Point(x is null ? pointer.X : across / ScaleModeExtensions.TwipsPerPixel,
            y is null ? pointer.Y : down / ScaleModeExtensions.TwipsPerPixel);
    }

    // A right release over a component whose ContextMenu names one of the form's menus pops it up, at the pointer, after the
    // component's own MouseUp, and its Click where it raises one.
    private void OnPointerReleasedOverForm(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right || !View.IsEffectivelyEnabled || ComponentUnder(e.Source) is not { } component
            || !component.Class.Has(P.ContextMenu) || component.Get(P.ContextMenu) is not { Length: > 0 } name
            || MenuBar.Menu.AllItems.FirstOrDefault(item => string.Equals(item.Component.Name, name, StringComparison.OrdinalIgnoreCase))
                is not { } menu)
            return;
        pointer = e.GetPosition(View);
        _ = PopupMenuAsync(menu);
    }

    // The innermost component of the client area a pointer event came from: the root for the area itself, none outside it.
    private ComponentInstance? ComponentUnder(object? source)
    {
        for (var visual = source as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (ReferenceEquals(visual, View))
                return Root;
            if (visual is Control control && RDFormsControl.GetInstance(control) is { } instance && !ReferenceEquals(instance, Root))
                return View.IsVisualAncestorOf(control) ? instance : null;
        }
        return null;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !KeyIsTheRoots(e.Source) || KeyCodes.Of(e) is not { } code)
            return;
        FormKeys.Raise(View, Events.KeyDown, code, ControlEvents.ShiftOf(e.KeyModifiers));
        // Backspace and Ctrl+A type a character with no text, as in a TextBox, and so do Enter and Esc.
        if (e.Key == Key.Back)
            FormKeys.Raise(View, Events.KeyPress, 8);
        else if (e.Key == Key.A && e.KeyModifiers == KeyModifiers.Control)
            FormKeys.Raise(View, Events.KeyPress, 1);
        else if (ControlKeys.AsciiOf(e) is { } ascii)
            FormKeys.Raise(View, Events.KeyPress, ascii);
    }

    // Enter clicks the focused CommandButton, or else the form's default button, and Esc the form's cancel button, before any key
    // event, the root's included, and the key raises no KeyUp after it. An open list keeps both keys, and raises no KeyUp for one
    // where the form has a button for it.
    private void OnDialogKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
            return;
        keyUpTaken = null;
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || !View.IsEffectivelyEnabled)
            return;
        var owner = ControlKeys.Owner(e.Source) ?? ControlKeys.Owner(FocusedElement);
        var button = ButtonFor(e.Key == Key.Enter ? P.Default : P.Cancel);
        if (owner is RDFormsComboBox { IsDropDownOpen: true })
        {
            if (button is not null)
                keyUpTaken = e.Key;
            return;
        }
        if (e.Key == Key.Enter && owner is RDFormsCommandButton focused)
            button = focused;
        if (button is null)
            return;
        e.Handled = true;
        keyUpTaken = e.Key;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private void OnDialogKeyUp(object? sender, KeyEventArgs e)
    {
        if (keyUpTaken != e.Key)
            return;
        keyUpTaken = null;
        e.Handled = true;
    }

    // The button that Enter or Esc clicks: the first of the form's CommandButtons whose Default or Cancel is True, while it is shown
    // and enabled. One that is hidden or disabled takes no key.
    private RDFormsCommandButton? ButtonFor(PropertyDefinition<bool> property) =>
        View.Form.Components.FirstOrDefault(component => ReferenceEquals(component.Class, ComponentClasses.CommandButton) && component.Get(property))
            is { } chosen && View.ControlOf(chosen) is RDFormsCommandButton { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } button
            ? button
            : null;

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && KeyIsTheRoots(e.Source) && KeyCodes.Of(e) is { } code)
            FormKeys.Raise(View, Events.KeyUp, code, ControlEvents.ShiftOf(e.KeyModifiers));
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        // A character outside ASCII raises no KeyPress, as in a TextBox.
        if (e.Handled || string.IsNullOrEmpty(e.Text) || e.Text.Any(character => character > 127) || !KeyIsTheRoots(e.Source))
            return;
        foreach (var character in e.Text)
            FormKeys.Raise(View, Events.KeyPress, (short)character);
    }
}
