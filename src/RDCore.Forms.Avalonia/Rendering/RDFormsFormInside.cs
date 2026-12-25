using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Drawing;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using FormState = RDCore.Forms.Model.WindowState;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

// A form without its window: its client area in its scroller, its menu bar above it, its focus, its keys and its unload. What its public
// members do is documented on the window's, which call them (RDFormsFormWindow).
internal sealed class RDFormsFormInside : DockPanel
{
    private readonly IFormFrame frame;
    // Where the pointer was last seen, in the client area's pixels: where a menu pops up when no point is given.
    private Point pointer;
    // Enter or Esc, while a button took it, or an open list kept it, and its KeyUp is to raise nothing.
    private Key? keyUpTaken;
    // Set while QueryUnload and Unload are raised, and once the form has unloaded.
    private bool unloading;
    // The control that has VB's focus, while the form is the program's active one, and the control that last had it: VB's
    // ActiveControl, which takes the focus again as the form is activated again. The root has the focus itself where the form had
    // no control to take it.
    private Control? focused;
    private Control? activeControl;
    // The one move of the focus in progress.
    private FocusMove? move;
    // The controls whose value changed since they took the focus, and which raised no Validated for it since: their Modified.
    private readonly HashSet<Control> edits = [];
    // Set as the window closes, for good: a handler that closes it is the last one called.
    private bool closed;
    // The Frames the focus is in, the outermost first: the focus entering one raises its GotFocus, and leaving it its Validate.
    private IReadOnlyList<ComponentInstance> enteredFrames = [];
    private bool rootFocused;

    public RDFormsFormInside(IFormFrame frame, FormDefinition form, IFileSystem fileSystem)
    {
        this.frame = frame;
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

    public RDFormsProgram Program { get; set; } = RDFormsProgram.Default;

    public Action<int>? UnloadRequestHandler { get; set; }

    // Whether its QueryUnload or its Unload is being raised, or it has unloaded.
    public bool IsUnloading => unloading;

    // The handlers are the window's, not this control's: a key pressed while nothing has the focus goes to the window itself, and never reaches
    // this control.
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

    public bool Unload()
    {
        if (unloading || !Unloads(1))
            return false;
        unloading = true;
        frame.Close();
        return true;
    }

    // Whether the form unloads as its user or the system asks: not yet where a handler of the host's is set, which is called outside the close.
    public bool UnloadsAsAsked(int mode)
    {
        if (UnloadRequestHandler is not { } handler)
            return Unloads(mode);
        Dispatcher.UIThread.Post(() => handler(mode));
        return false;
    }

    // Raises QueryUnload, then Unload, and answers whether neither handler cancelled.
    private bool Unloads(int mode)
    {
        unloading = true;
        try
        {
            return !Cancelled(RDFormsControl.Raise(View, Events.QueryUnload, FormValue.FromInteger(0), FormValue.FromInteger((short)mode)))
                   && !Cancelled(RDFormsControl.Raise(View, Events.Unload, FormValue.FromInteger(0)));
        }
        finally
        {
            unloading = false;
        }
    }

    private static bool Cancelled(FormValue[]? after) =>
        after is { } arguments && arguments[0].Kind == FormValueKind.Integer && arguments[0].AsInteger() != 0;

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

    // The frame closed, for good.
    public void Closed()
    {
        foreach (var component in Controls)
            component.PropertyChanged -= OnControlChanged;
        if (ReferenceEquals(Program.Active, this))
            Program.Active = null;
        focused = null;
        rootFocused = false;
        enteredFrames = [];
        closed = true;
        move = null;
    }

    // A Default, an Enabled or a Visible can move the default look.
    private void OnControlChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        if (e.Property.Name is nameof(P.Default) or nameof(P.Enabled) or nameof(P.Visible))
            ShowTheDefault();
    }

    // The button Enter clicks has the default look: the focused CommandButton, or else the form's default button.
    public void ShowTheDefault()
    {
        var wearer = ControlKeys.Owner(FocusedElement) as RDFormsCommandButton ?? ButtonFor(P.Default);
        foreach (var component in Controls.Where(component => ReferenceEquals(component.Class, ComponentClasses.CommandButton)))
        {
            if (View.ControlOf(component) is RDFormsCommandButton button)
                button.ShowAsDefault(ReferenceEquals(button, wearer));
        }
    }

    public ComponentInstance? ActiveControl => ActiveOnTheForm() is { } control ? RDFormsControl.GetInstance(control) : null;

    // The form's own control that Holder is, or is in. A control taken out of the form is in none.
    private Control? ActiveOnTheForm()
    {
        for (Visual? visual = Holder; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Control control && RDFormsControl.GetInstance(control) is { } instance && ReferenceEquals(View.ControlOf(instance), control))
                return control;
        }
        return null;
    }

    // The control that has the focus on the form, or that a move its handlers allowed is giving it to.
    private Control? Holder => move is { Stage: not MoveStage.Asking } moving ? moving.To : activeControl;

    public bool IsEdited(Control control) => edits.Contains(control);

    // The focus moves after the call, as Windows posts its focus messages; ActiveControl names the control at once.
    public void SetFocus(Control control)
    {
        if (!frame.IsVisible)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        if (ReferenceEquals(control, View))
        {
            if (!ReferenceEquals(Program.Active, this))
                Dispatcher.UIThread.Post(frame.Activate);
            return;
        }
        if (!CanTakeTheFocus(control))
            throw new FormErrorException(FormError.InvalidProcedureCall);
        if (!ReferenceEquals(Program.Active, this))
        {
            activeControl = control;
            Dispatcher.UIThread.Post(frame.Activate);
        }
        else if (move is { Stage: MoveStage.Asking } asking)
        {
            // From a handler the move is asking: the move goes to that control, and the first one is never entered. The control the
            // move leaves has the focus already, and its own SetFocus does nothing.
            if (!ReferenceEquals(control, asking.From))
                asking.To = control;
        }
        else
        {
            // A second SetFocus before the focus has moved finishes the first move, then starts its own: the control in between is
            // entered, then left.
            if (move is { Stage: MoveStage.Asked } asked)
                Arrive(asked);
            Start(control);
        }
    }

    // The control that has the focus keeps its edit and raises its Validate in the call, where a Cancel refuses the move.
    private void Start(Control to)
    {
        if (ReferenceEquals(to, focused))
            return;
        var started = new FocusMove(focused, to);
        switch (Ask(started))
        {
            // A handler that cancels and sends the focus elsewhere only cancels, with no error.
            case MoveAnswer.Refused:
                move = null;
                if (ReferenceEquals(started.To, to))
                    throw new FormErrorException(FormError.UnspecifiedError);
                break;
            // A handler hid or disabled the control meanwhile.
            case MoveAnswer.Allowed when !CanTakeTheFocus(started.To):
                move = null;
                throw new FormErrorException(FormError.InvalidProcedureCall);
            case MoveAnswer.Allowed:
                Dispatcher.UIThread.Post(() => Arrive(started));
                break;
        }
    }

    // Asks the active control as if the focus left the form. The focus stays where it is, or goes where a handler sends it.
    public void ValidateControls()
    {
        // As before a second SetFocus, a move its handlers allowed ends first.
        if (move is { Stage: MoveStage.Asked } asked)
            Arrive(asked);
        // Called from a handler being asked, it would ask that handler again.
        if (closed || move is { Stage: MoveStage.Asking } || ActiveOnTheForm() is not { } from)
            return;
        var asking = new FocusMove(from, from);
        switch (Ask(asking))
        {
            case MoveAnswer.Refused:
                move = null;
                throw new FormErrorException(FormError.InvalidPropertyValue);
            case MoveAnswer.Allowed when !ReferenceEquals(asking.To, from):
                Dispatcher.UIThread.Post(() => Arrive(asking));
                break;
            case MoveAnswer.Allowed:
                move = null;
                break;
        }
    }

    private static bool CanTakeTheFocus(Control control) =>
        control is { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true };

    // The focus as VB moves it between forms: the old form's control's LostFocus, the old form's Deactivate, the new form's Activate,
    // then the new form's control's GotFocus. A form with no control to take the focus raises its own GotFocus and LostFocus.
    public void TakeActivation()
    {
        if (ReferenceEquals(Program.Active, this) || !Root.Get(P.Enabled))
            return;
        var previous = Program.Active;
        Program.Active = this;
        if (previous is not null)
        {
            previous.LoseFocus();
            RDFormsControl.Raise(previous.View, Events.Deactivate);
        }
        RDFormsControl.Raise(View, Events.Activate);
        if (frame.State != FormState.Minimized)
            TakeFocus();
    }

    // Gives the active form its focus, where neither it nor a control of it has it yet.
    public void TakeFocusIfNoneHasIt()
    {
        if (ReferenceEquals(Program.Active, this) && focused is null && !rootFocused)
            TakeFocus();
    }

    // The form's ActiveControl takes the focus again, or else the first control of the tab order, or else the root.
    private void TakeFocus()
    {
        var control = activeControl is not null && RDFormsControl.GetInstance(activeControl) is { } instance
                      && ReferenceEquals(View.ControlOf(instance), activeControl) && RDFormsFormView.CanTakeTheFocus(activeControl)
            ? activeControl
            : View.FirstToTakeTheFocus();
        if (control is null)
        {
            rootFocused = true;
            RDFormsControl.Raise(View, Events.GotFocus);
            return;
        }
        // The window system's focus raises it, where it moves; where it already is on the control, the window raises it.
        focused = null;
        control.Focus();
        if (focused is null)
            FocusMoved(control, got: true, toNone: false);
    }

    private void LoseFocus()
    {
        if (focused is { } control)
        {
            focused = null;
            RDFormsControl.Raise(control, Events.LostFocus);
        }
        else if (rootFocused)
        {
            rootFocused = false;
            RDFormsControl.Raise(View, Events.LostFocus);
        }
    }

    // The window system moves the focus as it activates and deactivates windows, the program's or another application's or program's,
    // taking it to no element or to another window's and giving it back; VB raises nothing for that. Between the controls of the active
    // form, the focus raises LostFocus and GotFocus as it moves.
    //
    // The control took the focus, or lost it, in the window system: to no element, where toNone is true, as the window system takes the focus from
    // the window, or to the control `to`, where the element that took it is one.
    public void FocusMoved(Control control, bool got, bool toNone, Control? to = null)
    {
        ShowTheDefault();
        if (got)
        {
            // The window system's focus, on its way to where the move goes: the control keeps VB's until then. A move made while a handler
            // pumps messages, as DoEvents does, is the user's, and the move its handlers are asked about goes there.
            if (move is { Stage: not MoveStage.Arriving, From: not null } moving)
            {
                if (moving.Stage == MoveStage.Asking && !ReferenceEquals(control, moving.From))
                    moving.To = control;
                return;
            }
            activeControl = control;
            if (!ReferenceEquals(Program.Active, this) || ReferenceEquals(control, focused))
                return;
            // The root, or a control that lost the window system's focus to none, as it was hidden or disabled.
            LoseFocus();
            focused = control;
            EnterFrames(control);
            edits.Remove(control);
            RDFormsControl.Raise(control, Events.GotFocus);
        }
        else if (ReferenceEquals(control, focused) && !toNone && frame.IsActive
                 && !(to is not null && IFormFrame.Of(to) is { } other && !ReferenceEquals(other, frame)))
        {
            if (to is not null && !(move is { Stage: MoveStage.Arriving } arriving && ReferenceEquals(to, arriving.To)) && !Leaves(control, to))
                return;
            focused = null;
            RDFormsControl.Raise(control, Events.LostFocus);
        }
    }

    // The value of a control of the form changed. Where the control has the focus, the change is an edit that the control's Validated
    // reports as the focus leaves it, and that its Modified shows meanwhile; elsewhere the change is no edit.
    public void Edited(Control control)
    {
        if (ReferenceEquals(control, Holder))
            edits.Add(control);
    }

    // Validated, for a control whose value changed since it took the focus and that raised none for it yet. A Validate handler's own
    // change of the value is part of the edit.
    private MoveAnswer Accepts(Control control)
    {
        if (closed || !edits.Remove(control))
            return closed ? MoveAnswer.Closed : MoveAnswer.Allowed;
        RDFormsControl.Raise(control, Events.Validated);
        return closed ? MoveAnswer.Closed : MoveAnswer.Allowed;
    }

    private MoveAnswer Asks(Control control, EventDefinition definition)
    {
        var cancelled = ControlEvents.Cancelled(RDFormsControl.Raise(control, definition, FormValue.FromBoolean(false)));
        return closed ? MoveAnswer.Closed : cancelled ? MoveAnswer.Refused : MoveAnswer.Allowed;
    }

    // The user's move from a control to another of the form: whether the focus goes there. Otherwise the window system's focus, which is
    // there already, is put where the handlers left it: on the control, or on another they sent it to.
    private bool Leaves(Control control, Control to)
    {
        // Its handlers are being asked already: the other control's GotFocus says where the move goes.
        if (move is { Stage: MoveStage.Asking })
            return false;
        var moving = move is { Stage: MoveStage.Asked } asked && ReferenceEquals(asked.From, control) ? asked : new FocusMove(control, to);
        moving.To = to;
        switch (Ask(moving))
        {
            case MoveAnswer.Closed:
                return false;
            case MoveAnswer.Refused:
                moving.To = control;
                break;
        }
        if (ReferenceEquals(moving.To, to))
        {
            move = null;
            return true;
        }
        Dispatcher.UIThread.Post(() => Arrive(moving));
        return false;
    }

    // Asks the control a move leaves: it raises Validate where the other control's CausesValidation is True, then each Frame the focus
    // leaves does, and a value that changed is then accepted, with Validated. Each is raised once for the move, wherever its handlers
    // send it. A handler that cancels refuses the move, one that closes the form ends it, and one that raises an error ends it with the
    // error.
    private MoveAnswer Ask(FocusMove moving)
    {
        move = moving;
        moving.Stage = MoveStage.Asking;
        try
        {
            if (moving.From is not { } from)
                return MoveAnswer.Allowed;
            while (NextToValidate(moving, from) is { } exiting)
            {
                moving.Validated.Add(exiting);
                if (Asks(exiting, Events.Validate) is not MoveAnswer.Allowed and var answer)
                    return answer;
            }
            return Accepts(from);
        }
        catch
        {
            move = null;
            throw;
        }
        finally
        {
            moving.Stage = MoveStage.Asked;
        }
    }

    // The next control to raise Validate as the focus leaves one for where its move goes now: the control, then, where it is inside
    // Frames the focus leaves, those Frames, the innermost first. A move to the control it leaves is ValidateControls', which asks every one.
    private Control? NextToValidate(FocusMove moving, Control from)
    {
        var leavesNone = ReferenceEquals(moving.To, from);
        if (RDFormsControl.GetInstance(from) is not { } instance || RDFormsControl.GetInstance(moving.To) is not { } next
            || !leavesNone && (!next.Class.Has(P.CausesValidation) || !next.Get(P.CausesValidation)))
            return null;
        List<ComponentInstance> entering = leavesNone ? [] : FramesOf(next);
        var left = FramesOf(instance).Where(frame => !entering.Contains(frame)).Reverse().ToList();
        return new[] { from }.Concat(left.Select(frame => View.ControlOf(frame)!))
            .FirstOrDefault(exiting => !moving.Validated.Contains(exiting)
                && RDFormsControl.GetInstance(exiting)!.Class.Events.Contains(Events.Validate));
    }

    // The focus goes where its move ends: to the control it names last, or back where that one can't take it any more.
    private void Arrive(FocusMove moving)
    {
        if (!ReferenceEquals(move, moving) || moving.Stage != MoveStage.Asked)
            return;
        // A LostFocus handler's SetFocus: the control that took the focus meanwhile is the one it leaves.
        if (moving.From is null && focused is { } entered && !ReferenceEquals(entered, moving.To))
        {
            moving.From = entered;
            switch (Ask(moving))
            {
                case MoveAnswer.Closed:
                    return;
                case MoveAnswer.Refused:
                    move = null;
                    return;
            }
        }
        moving.Stage = MoveStage.Arriving;
        try
        {
            if ((CanTakeTheFocus(moving.To) ? moving.To : moving.From) is not { } to)
                return;
            to.Focus();
            // The window system's focus was there already, where the user moved it as a handler pumped messages.
            if (!ReferenceEquals(to, focused) && to.IsKeyboardFocusWithin)
                FocusMoved(to, got: true, toNone: false);
        }
        finally
        {
            if (ReferenceEquals(move, moving))
                move = null;
        }
    }

    // The Frames that hold a component, the outermost first.
    private static List<ComponentInstance> FramesOf(ComponentInstance component)
    {
        var frames = new List<ComponentInstance>();
        for (var container = component.Container; container is not null; container = container.Container)
        {
            if (ReferenceEquals(container.Class, ComponentClasses.Frame))
                frames.Insert(0, container);
        }
        return frames;
    }

    // The Frames the control is in that the focus was not in raise GotFocus, the outermost first, before the control's own.
    private void EnterFrames(Control control)
    {
        var frames = RDFormsControl.GetInstance(control) is { } instance ? FramesOf(instance) : [];
        foreach (var frame in frames.Where(frame => !enteredFrames.Contains(frame)))
            RDFormsControl.Raise(View.ControlOf(frame)!, Events.GotFocus);
        enteredFrames = frames;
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

    private enum MoveStage
    {
        // The handlers of the control it leaves are being asked.
        Asking,
        // They allowed it, and the focus is still where it was.
        Asked,
        // The focus is moving.
        Arriving,
    }

    private enum MoveAnswer
    {
        Allowed,
        Refused,
        // A handler closed the form: nothing more is raised.
        Closed,
    }

    // A move of the focus, from the control that has it, or from none, to another of the form.
    private sealed class FocusMove(Control? from, Control to)
    {
        public Control? From { get; set; } = from;

        public Control To { get; set; } = to;

        public MoveStage Stage { get; set; }

        // The control or the Frames that raised Validate for it.
        public HashSet<Control> Validated { get; } = [];
    }
}
