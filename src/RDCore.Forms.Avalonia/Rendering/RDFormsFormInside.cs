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
using RDCore.Forms.Avalonia.Dialogs;
using RDCore.Forms.Drawing;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using FormState = RDCore.Forms.Model.WindowState;
using ItemCollection = RDCore.Forms.Model.ItemCollection;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

// A form without its window: its client area in its scroller, its menu bar above it, its focus, its keys, its unload, and its
// members as a program calls them. What its public members do is documented on the window's, which call them (RDFormsFormWindow).
internal sealed class RDFormsFormInside : DockPanel
{
    // The root's four values that a program reads as the window's.
    public static readonly PropertyDefinition<double>[] Extents = [P.Left, P.Top, P.Width, P.Height];

    private readonly IFormFrame frame;
    // Where the pointer was last seen, in the client area's pixels: where a menu pops up when no point is given.
    private Point pointer;
    // Enter or Esc, while the form has a button for it and it is down, and whether its KeyUp is raised: on the control that has the
    // focus alone, where that control's KeyDown came first and no button was clicked.
    private (Key Key, bool Raised)? keyUpTaken;
    // Set while QueryUnload and Unload are raised, and once the form has unloaded.
    private bool unloading;
    // The control that has VB's focus, while the form is the program's active one, and the control that last had it: VB's
    // ActiveControl, which takes the focus again as the form is activated again. The root has the focus itself where the form had
    // no control to take it.
    private Control? focused;
    private Control? activeControl;
    // On a UserForm, the control of each Frame and page that had the focus last, itself or by one in it: the container's ActiveControl.
    private readonly Dictionary<ComponentInstance, ComponentInstance> activeIn = new(ReferenceEqualityComparer.Instance);
    // The one move of the focus in progress.
    private FocusMove? move;
    // The controls whose value changed since they took the focus, and which raised no Validated for it since: their Modified.
    private readonly HashSet<Control> edits = [];
    // Set as the window closes, for good: a handler that closes it is the last one called.
    private bool closed;
    // Set as the form is hidden, and cleared by an Activate raised while it is on the screen: a form shown again raises one.
    private bool activateOwed;
    // The Frames the focus is in, the outermost first: the focus entering one raises its GotFocus, and leaving it its Validate.
    private IReadOnlyList<ComponentInstance> enteredFrames = [];
    private bool rootFocused;
    // Whether the form's controls are followed: from the frame's opening until it closes.
    private bool follows;

    public RDFormsFormInside(IFormFrame frame, FormDefinition form, IFileSystem fileSystem)
    {
        this.frame = frame;
        View = new RDFormsFormView(form, fileSystem);
        // After the view's own, so that a control removed is out of the view, and the focus where it goes.
        form.ControlAdded += OnControlAdded;
        form.ControlRemoved += OnControlRemoved;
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
        follows = true;
        foreach (var component in Controls)
            Follow(component);
    }

    private void Follow(ComponentInstance component)
    {
        component.PropertyChanged -= OnControlChanged;
        component.PropertyChanged += OnControlChanged;
    }

    private void OnControlAdded(object? sender, FormControlEventArgs e)
    {
        if (!follows)
            return;
        foreach (var component in e.Control.Descendants().Prepend(e.Control))
            Follow(component);
    }

    // A control taken out of the form, with what it holds: the form keeps nothing of them, and they nothing of the form, whatever the
    // program still holds.
    private void OnControlRemoved(object? sender, FormControlEventArgs e)
    {
        foreach (var component in e.Control.Descendants().Prepend(e.Control))
            component.PropertyChanged -= OnControlChanged;
        edits.RemoveWhere(edited => !IsInTheView(edited));
        if (focused is not null && !IsInTheView(focused))
            focused = null;
        if (activeControl is not null && !IsInTheView(activeControl))
            activeControl = null;
        foreach (var (container, active) in activeIn)
        {
            if (!IsOfTheForm(container) || !IsOfTheForm(active))
                activeIn.Remove(container);
        }
        enteredFrames = [.. enteredFrames.Where(frame => View.ControlOf(frame) is not null)];
    }

    private bool IsInTheView(Control control) => ReferenceEquals(control, View) || View.IsVisualAncestorOf(control);

    public bool IsClosed => closed;

    // The frame closed, for good. The form's model holds nothing of it from now on: a program can hold the model, and the closed window goes all the same.
    public void Closed()
    {
        closed = true;
        follows = false;
        View.Form.ControlAdded -= OnControlAdded;
        View.Form.ControlRemoved -= OnControlRemoved;
        View.LetGo();
        MenuBar.LetGo();
        foreach (var component in Controls)
            component.PropertyChanged -= OnControlChanged;
        if (ReferenceEquals(Program.Active, this))
            Program.Active = null;
        focused = null;
        rootFocused = false;
        enteredFrames = [];
        move = null;
    }

    // The frame was hidden. The form stays the program's active one, so that it raises its Deactivate as another of its forms is
    // activated.
    public void Hidden() => activateOwed = true;

    private void RaiseActivate()
    {
        activateOwed = false;
        RDFormsControl.Raise(View, Events.Activate);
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

    // The form's ActiveControl, for the form itself, and for a Frame or a page where it is in it. On a UserForm, a Frame's or a page's is a control placed in
    // it, which can be a Frame that holds the one with the focus, and it stays once the focus has left.
    private ComponentInstance? ActiveIn(ComponentInstance container)
    {
        var active = ActiveControl;
        if (!Root.IsOnUserForm || ReferenceEquals(container, Root))
            return active is not null && (ReferenceEquals(container, Root) || container.Descendants().Contains(active)) ? active : null;
        for (var control = active; control is not null; control = control.Container)
        {
            if (ReferenceEquals(control.Container, container))
                return control;
        }
        return activeIn.GetValueOrDefault(container);
    }

    private void MakeActive(Control control)
    {
        activeControl = control;
        if (!Root.IsOnUserForm)
            return;
        for (var active = RDFormsControl.GetInstance(control); active?.Container is { } container; active = container)
            activeIn[container] = active;
    }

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

    public FormValue Invoke(ComponentInstance component, MethodDefinition method, IReadOnlyList<FormValue?> arguments, CodeUnit unit = CodeUnit.Pixel)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(arguments);
        Dispatcher.UIThread.VerifyAccess();
        if (IsAnsweredByTheForm(component, method))
        {
            MethodArguments.Of(method, arguments);
            return ReferenceEquals(method, Methods.Count) ? Integer(View.Form.Controls.Count)
                : ReferenceEquals(method, Methods.FileTitle) ? FormValue.FromString(Path.GetFileName(component.Get(P.FileName)))
                : ReferenceEquals(method, Methods.PageIndex) ? FormValue.FromLong(Pages.Of(View.Form, component.Container!).IndexOf(component))
                : FormValue.FromObject(ItemsOf(component, method) is { } items ? items
                    : ReferenceEquals(method, Methods.SelectedTab) ? Tabs.Of(component).SelectedItem
                    : ReferenceEquals(method, Methods.Pages) ? Pages.Of(View.Form, component)
                    : ReferenceEquals(method, Methods.SelectedPage) ? Pages.Of(View.Form, component).SelectedItem
                    : ReferenceEquals(method, Methods.Controls) ? ContainerControls.Of(View.Form, component)
                    : ReferenceEquals(method, Methods.ActiveControl) ? ActiveIn(component)
                    : unit == CodeUnit.VB6 ? Root : component.Container);
        }
        var control = ReferenceEquals(component, Root) ? View : View.ControlOf(component)
            ?? throw new ArgumentException($"'{component.Name}' is not shown on the form.", nameof(component));
        if (control is IRDFormsList hosted && Porting.MSFormsListMembers.Has(component.Class, method))
            return MSFormsListAnswers.Invoke(component, hosted, method, MethodArguments.Given(method, arguments));
        if (!ReferenceEquals(component.Class.Method(method.Name), method))
            throw new ArgumentException($"{component.Class.TypeName} has no method {method.Name}.", nameof(method));
        var given = MethodArguments.Of(method, arguments);
        if (ReferenceEquals(method, Methods.Move))
            Move(component, control, given, unit);
        else if (ReferenceEquals(method, Methods.SetFocus))
            SetFocus(control);
        else if (ReferenceEquals(method, Methods.ZOrder))
        {
            var toFront = given[0] is not { } position || ToFront(position);
            if (!ReferenceEquals(control, View))
                View.ZOrder(control, toFront);
            else if (frame.IsVisible)
                frame.ZOrder(toFront);
        }
        else if (ReferenceEquals(method, Methods.ValidateControls))
            ValidateControls();
        else if (ReferenceEquals(method, Methods.Refresh))
            Refresh(component, control);
        else if (ReferenceEquals(method, Methods.UpdateRecord) && control is RDFormsData updated)
            updated.UpdateRecord();
        else if (ReferenceEquals(method, Methods.UpdateControls) && control is RDFormsData updating)
            updating.UpdateControls();
        else if (ReferenceEquals(method, Methods.Modified))
            return FormValue.FromBoolean(edits.Contains(control));
        else if (ReferenceEquals(method, Methods.WindowState))
            return Integer((int)frame.State);
        else if (ReferenceEquals(method, Methods.TextLength))
            return FormValue.FromLong(TextOf(control).Length);
        else if (ReferenceEquals(method, Methods.MatchFound) && control is RDFormsComboBox matching)
            return FormValue.FromBoolean(matching.MatchFound);
        else if (control is RDFormsTabStrip strip && ClientMember(strip, method) is { } place)
            return place;
        else if (ReferenceEquals(method, Methods.DropDown) && control is RDFormsComboBox dropping)
            dropping.ShowDropDown();
        else if (ReferenceEquals(method, Methods.LineCount) && Root.IsOnUserForm && control is RDFormsTextBox
            && !(frame.IsVisible && ReferenceEquals(control, Holder)))
            throw new FormErrorException(FormError.UserFormNeedsTheFocus(method.Name));
        else if (ReferenceEquals(method, Methods.LineCount))
            return FormValue.FromLong(control is RDFormsTextBox box ? box.LineCount : 1);
        else if (ScaleMember(component, control, method, given) is { } length)
            return length;
        else if (control is IRDFormsList list && ListMember(component, list, method, given) is { } result)
            return result;
        else if (control is RDFormsDataGrid grid && GridMember(grid, method) is { } read)
            return read;
        else if (control is IFileSystemList files && FileSystemMember(files, method, given) is { } held)
            return held;
        else if (control is RDFormsTreeView tree && TreeMember(component, tree, method, given) is { } answer)
            return answer;
        else
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
        return FormValue.Empty;
    }

    // The area a TabStrip's tabs leave, as the TabStrip is laid out now.
    private static FormValue? ClientMember(RDFormsTabStrip strip, MethodDefinition method)
    {
        strip.UpdateLayout();
        return ReferenceEquals(method, Methods.ClientLeft) ? FormValue.FromDouble(strip.ClientLeft)
            : ReferenceEquals(method, Methods.ClientTop) ? FormValue.FromDouble(strip.ClientTop)
            : ReferenceEquals(method, Methods.ClientWidth) ? FormValue.FromDouble(strip.ClientWidth)
            : ReferenceEquals(method, Methods.ClientHeight) ? FormValue.FromDouble(strip.ClientHeight)
            : null;
    }

    private static string TextOf(Control control) => control switch
    {
        RDFormsTextBox box => box.Text ?? "",
        RDFormsComboBox combo => combo.Text,
        _ => "",
    };

    // The items of a component, where the property is the one that gives them: Items, Tabs or ListImages.
    private static ItemCollection? ItemsOf(ComponentInstance component, MethodDefinition property) =>
        ItemClass.ItemsOf(component) is { } items && property.Value?.TypeName == items.Class.CollectionName ? items : null;

    // Whether the form itself answers a property of a component of it, one with no control among them: a Timer's Parent, an ImageList's
    // ListImages. All are read-only but a page's Index.
    private bool IsAnsweredByTheForm(ComponentInstance component, MethodDefinition method) =>
        (ReferenceEquals(method, Methods.Parent) || ReferenceEquals(method, Methods.ActiveControl) || ReferenceEquals(method, Methods.Count)
            || ReferenceEquals(method, Methods.SelectedTab) || ReferenceEquals(method, Methods.FileTitle) || ReferenceEquals(method, Methods.Pages)
            || ReferenceEquals(method, Methods.SelectedPage) || ReferenceEquals(method, Methods.PageIndex) || ReferenceEquals(method, Methods.Controls)
            || ItemsOf(component, method) is not null)
        && ReferenceEquals(component.Class.Method(method.Name), method) && IsOfTheForm(component);

    private bool IsOfTheForm(ComponentInstance component)
    {
        var outermost = component;
        while (outermost.Container is { } container)
            outermost = container;
        return ReferenceEquals(outermost, Root);
    }

    public void InvokeItem(ComponentInstance component, ComponentItem item, ItemMember member)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(member);
        Dispatcher.UIThread.VerifyAccess();
        var control = View.ControlOf(component) ?? throw new ArgumentException($"'{component.Name}' is not shown on the form.", nameof(component));
        if (control is not RDFormsTreeView tree || item is not TreeItem branch || !ReferenceEquals(member, ItemClass.EnsureVisible))
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
        tree.EnsureVisible(branch);
    }

    public Task<bool> ShowCommonDialogAsync(ComponentInstance dialog, MethodDefinition method, IReadOnlyList<FormValue?> arguments)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(arguments);
        Dispatcher.UIThread.VerifyAccess();
        if (!ReferenceEquals(dialog.Class, ComponentClasses.CommonDialog) || !IsOfTheForm(dialog))
            throw new ArgumentException($"'{dialog.Name}' is not a CommonDialog of the form.", nameof(dialog));
        if (!(ReferenceEquals(method, Methods.ShowOpen) || ReferenceEquals(method, Methods.ShowSave) || ReferenceEquals(method, Methods.ShowPrinter)))
            throw new ArgumentException($"{method.Name} shows no dialog.", nameof(method));
        return CommonDialogs.ShowAsync(dialog, method, arguments, PickFile ?? (request => CommonDialogs.PickAsync(frame.StorageProvider, request)));
    }

    public Func<FileRequest, Task<FileAnswer?>>? PickFile { get; set; }

    public void Assign(ComponentInstance component, MethodDefinition property, IReadOnlyList<FormValue?> arguments, FormValue value)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(arguments);
        Dispatcher.UIThread.VerifyAccess();
        if (IsAnsweredByTheForm(component, property))
        {
            MethodArguments.Of(property, arguments);
            if (ReferenceEquals(property, Methods.PageIndex))
            {
                Pages.Of(View.Form, component.Container!).Move(component, MethodArguments.Long(value));
                return;
            }
            if (ReferenceEquals(property, Methods.Count))
                MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull);
            throw new FormErrorException(FormError.PropertyIsReadOnly(property.Name));
        }
        var control = ReferenceEquals(component, Root) ? View : View.ControlOf(component)
            ?? throw new ArgumentException($"'{component.Name}' is not shown on the form.", nameof(component));
        if (property.IsProperty && control is IRDFormsList hosted && Porting.MSFormsListMembers.Has(component.Class, property))
        {
            MSFormsListAnswers.Assign(component, hosted, property, MethodArguments.Given(property, arguments), value);
            return;
        }
        if (!property.IsProperty || !ReferenceEquals(component.Class.Method(property.Name), property))
            throw new ArgumentException($"{component.Class.TypeName} has no property {property.Name} that its window answers.", nameof(property));
        var given = MethodArguments.Of(property, arguments);
        if (ReferenceEquals(property, Methods.WindowState))
        {
            var wanted = (FormState)MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull);
            if (!P.WindowState.Accepts(wanted))
                throw new FormErrorException(FormError.InvalidPropertyValue);
            Root.Set(P.WindowState, wanted);
            return;
        }
        if (control is RDFormsDataGrid grid)
        {
            AssignGrid(grid, property, value);
            return;
        }
        if (control is not (IRDFormsList or IFileSystemList or RDFormsTreeView or RDFormsTextBox or RDFormsTabStrip))
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
        if (property.IsReadOnly)
        {
            // The value is coerced first, to the property's type: a value of the wrong type is 13, as measured with VB6. No value is coerced to
            // an object.
            if (property.Value!.TypeName == "Long")
                MethodArguments.Long(value);
            else if (property.Value.TypeName == "Integer")
                MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull);
            else if (property.Value.TypeName == "Boolean")
                MethodArguments.Boolean(value);
            else if (property.Value.TypeName == "Double")
                MethodArguments.Single(value);
            throw new FormErrorException(FormError.PropertyIsReadOnly(property.Name));
        }
        if (control is IFileSystemList files)
        {
            AssignFileSystem(files, property, given, value);
            return;
        }
        if (control is RDFormsTreeView tree)
        {
            AssignTree(tree, property, value);
            return;
        }
        var list = (IRDFormsList)control;
        if (ReferenceEquals(property, Methods.List))
            list.SetList(Index(given[0]!.Value), MethodArguments.String(value));
        else if (ReferenceEquals(property, Methods.ItemData))
            list.SetItemData(Index(given[0]!.Value), MethodArguments.Long(value));
        else if (ReferenceEquals(property, Methods.ItemIcon))
            list.SetItemIcon(Index(given[0]!.Value), MethodArguments.Picture(value));
        else if (ReferenceEquals(property, Methods.Selected) && list is RDFormsListBox selecting)
            selecting.SetSelected(Index(given[0]!.Value), MethodArguments.Boolean(value));
        else if (ReferenceEquals(property, Methods.SelectedIndex))
            list.ListIndex = MethodArguments.Long(value);
        else if (ReferenceEquals(property, Methods.SelectedValue))
            list.SelectedValue = value;
        else if (ReferenceEquals(property, Methods.ListValue))
            list.SetText(MethodArguments.String(value));
        else if (ReferenceEquals(property, Methods.TopIndex))
            list.TopIndex = MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull);
        else
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
    }

    // A DataGrid's own property, read, or null for a method that is not one.
    private static FormValue? GridMember(RDFormsDataGrid grid, MethodDefinition property)
    {
        if (ReferenceEquals(property, Methods.ItemsSource))
            return grid.ItemsSource is { } rows ? FormValue.FromObject(rows) : FormValue.Empty;
        if (ReferenceEquals(property, Methods.SelectedIndex))
            return FormValue.FromLong(grid.SelectedIndex);
        return ReferenceEquals(property, Methods.ItemCount) ? FormValue.FromLong(grid.ItemCount) : null;
    }

    private static void AssignGrid(RDFormsDataGrid grid, MethodDefinition property, FormValue value)
    {
        if (ReferenceEquals(property, Methods.ItemsSource))
        {
            grid.ItemsSource = value switch
            {
                { Kind: FormValueKind.Empty } or { Kind: FormValueKind.Object, ClrValue: null } => null,
                { Kind: FormValueKind.Object, ClrValue: string[,] rows } => rows,
                _ => throw new FormErrorException(FormError.InvalidPropertyValue),
            };
            return;
        }
        var number = MethodArguments.Long(value);
        if (property.IsReadOnly)
            throw new FormErrorException(FormError.PropertyIsReadOnly(property.Name));
        grid.SelectedIndex = number;
    }

    // A TreeView's own member, or null for a method that is not one.
    private static FormValue? TreeMember(ComponentInstance component, RDFormsTreeView tree, MethodDefinition method, FormValue?[] given)
    {
        if (ReferenceEquals(method, Methods.FindItem))
            return FormValue.FromObject(TreeItems.Of(component).FindItem(MethodArguments.String(given[0]!.Value)));
        if (ReferenceEquals(method, Methods.SelectedTreeItem))
            return tree.SelectedItem is { } item ? FormValue.FromObject(item) : FormValue.Nothing;
        return ReferenceEquals(method, Methods.SelectedValue) ? tree.SelectedValue : null;
    }

    private static void AssignTree(RDFormsTreeView tree, MethodDefinition property, FormValue value)
    {
        if (ReferenceEquals(property, Methods.SelectedValue))
            tree.SelectedValue = value;
        else
            tree.SelectedItem = value switch
            {
                { Kind: FormValueKind.Object, ClrValue: null } => null,
                { Kind: FormValueKind.Object, ClrValue: TreeItem item } => item,
                _ => throw new FormErrorException(FormError.TypeMismatch),
            };
    }

    // A property of a DriveListBox, a DirListBox or a FileListBox, read, or null for a method that is not one.
    private static FormValue? FileSystemMember(IFileSystemList list, MethodDefinition property, FormValue?[] given)
    {
        if (ReferenceEquals(property, Methods.SelectedIndex))
            return FormValue.FromLong(list.ListIndex);
        if (ReferenceEquals(property, Methods.ItemCount))
            return FormValue.FromLong(list.ListCount);
        if (ReferenceEquals(property, Methods.ReadOnlyList))
            return FormValue.FromString(list.GetList(Index(given[0]!.Value)));
        return list switch
        {
            RDFormsDriveListBox drives when ReferenceEquals(property, Methods.Drive) => FormValue.FromString(drives.Drive),
            RDFormsDirListBox folders when ReferenceEquals(property, Methods.Path) => FormValue.FromString(folders.Path),
            RDFormsFileListBox files when ReferenceEquals(property, Methods.Path) => FormValue.FromString(files.Path),
            RDFormsFileListBox files when ReferenceEquals(property, Methods.FileName) => FormValue.FromString(files.FileName),
            RDFormsFileListBox files when ReferenceEquals(property, Methods.Selected) => FormValue.FromBoolean(files.GetSelected(Index(given[0]!.Value))),
            _ => null,
        };
    }

    private static void AssignFileSystem(IFileSystemList list, MethodDefinition property, FormValue?[] given, FormValue value)
    {
        if (ReferenceEquals(property, Methods.SelectedIndex))
            list.ListIndex = MethodArguments.Long(value);
        else if (ReferenceEquals(property, Methods.Drive) && list is RDFormsDriveListBox drives)
            drives.Drive = MethodArguments.String(value);
        else if (ReferenceEquals(property, Methods.Path) && list is RDFormsDirListBox folders)
            folders.Path = MethodArguments.String(value);
        else if (ReferenceEquals(property, Methods.Path) && list is RDFormsFileListBox listing)
            listing.Path = MethodArguments.String(value);
        else if (ReferenceEquals(property, Methods.FileName) && list is RDFormsFileListBox naming)
            naming.FileName = MethodArguments.String(value);
        else if (ReferenceEquals(property, Methods.Selected) && list is RDFormsFileListBox selecting)
            selecting.SetSelected(Index(given[0]!.Value), MethodArguments.Boolean(value));
        else
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
    }

    // A list member's call or read, or null for a method that is not one.
    private static FormValue? ListMember(ComponentInstance component, IRDFormsList list, MethodDefinition method, FormValue?[] given)
    {
        if (ReferenceEquals(method, Methods.AddItem))
            list.AddItem(MethodArguments.String(given[0]!.Value), given[1] is { } index ? Index(index) : null);
        else if (ReferenceEquals(method, Methods.RemoveItem))
            list.RemoveItem(Index(given[0]!.Value));
        else if (ReferenceEquals(method, Methods.Clear))
            list.Clear();
        else if (ReferenceEquals(method, Methods.List))
            return FormValue.FromString(list.GetList(Index(given[0]!.Value)));
        else if (ReferenceEquals(method, Methods.ItemData))
            return FormValue.FromLong(list.GetItemData(Index(given[0]!.Value)));
        else if (ReferenceEquals(method, Methods.ItemIcon))
            return FormValue.FromObject(list.GetItemIcon(Index(given[0]!.Value)));
        else if (ReferenceEquals(method, Methods.SelectedItem))
        {
            // An empty multi-select list's focus is at 0, where it has no item.
            var items = ListItems.Of(component);
            return list.ListIndex is var selectedIndex && selectedIndex >= 0 && selectedIndex < items.Count
                ? FormValue.FromObject(items[selectedIndex]) : FormValue.Nothing;
        }
        else if (ReferenceEquals(method, Methods.Selected) && list is RDFormsListBox selected)
            return FormValue.FromBoolean(selected.GetSelected(Index(given[0]!.Value)));
        else if (ReferenceEquals(method, Methods.SelectedIndex))
            return FormValue.FromLong(list.ListIndex);
        else if (ReferenceEquals(method, Methods.SelectedValue))
            return list.SelectedValue;
        else if (ReferenceEquals(method, Methods.ItemCount))
            return FormValue.FromLong(list.ListCount);
        else if (ReferenceEquals(method, Methods.NewIndex))
            return Integer(list.NewIndex);
        else if (ReferenceEquals(method, Methods.SelCount) && list is RDFormsListBox counted)
            return Integer(counted.SelCount);
        else if (ReferenceEquals(method, Methods.ListValue))
            return FormValue.FromString(list.Text);
        else if (ReferenceEquals(method, Methods.TopIndex))
            return Integer(list.TopIndex);
        else
            return null;
        return FormValue.Empty;
    }

    // An item's index, an Integer: Null is 94.
    private static short Index(FormValue index) => MethodArguments.Integer(index, ofNull: FormError.InvalidUseOfNull);

    // A count or an index of a list, an Integer as VB6 types it, or a Long past an Integer's range.
    private static FormValue Integer(int value) =>
        value is >= short.MinValue and <= short.MaxValue ? FormValue.FromInteger((short)value) : FormValue.FromLong(value);

    public double ExtentOf(PropertyDefinition<double> property, CodeUnit unit)
    {
        CheckExtent(property);
        return CodeUnits.ToCode(Root, property, frame.ExtentOf(property), unit);
    }

    public void SetExtent(PropertyDefinition<double> property, double value, CodeUnit unit)
    {
        CheckExtent(property);
        CheckCanMove();
        frame.SetExtent(property, CodeUnits.FromCode(Root, property, value, unit));
    }

    // A program can't move or size a window that is minimised or maximised, as measured with VB6. Before the window is shown, it is neither,
    // whatever state was asked for.
    private void CheckCanMove()
    {
        if (frame.State != FormState.Normal)
            throw new FormErrorException(FormError.FormCantBeMovedOrSized);
    }

    private static void CheckExtent(PropertyDefinition<double> property)
    {
        ArgumentNullException.ThrowIfNull(property);
        Dispatcher.UIThread.VerifyAccess();
        if (!CodeUnits.IsExtent(property))
            throw new ArgumentException($"{property.Name} is not a position or a size of the window.", nameof(property));
    }

    private void Move(ComponentInstance component, Control control, FormValue?[] given, CodeUnit unit)
    {
        var root = ReferenceEquals(component, Root);
        if (root)
            CheckCanMove();
        // Every value is checked before any is set.
        var moves = new List<(PropertyDefinition<double> Property, double Pixels)>();
        for (var i = 0; i < given.Length && given[i] is { } value; i++)
        {
            var coded = (double)MethodArguments.Single(value);
            if (i >= 2 && coded < 0)
                throw new FormErrorException(FormError.InvalidProcedureCall);
            var twips = CodeUnits.FromCode(component, Extents[i], coded, unit) * ScaleModeExtensions.TwipsPerPixel;
            if (unit == CodeUnit.VB6)
                twips = Math.Round(twips);
            if (twips is < int.MinValue or > int.MaxValue)
                throw new FormErrorException(FormError.Overflow);
            moves.Add((Extents[i], twips / ScaleModeExtensions.TwipsPerPixel));
        }
        // The root's two sizes raise one Resize, and so do a PictureBox's.
        if (root)
        {
            frame.Move(moves);
            return;
        }
        // A size moves a control held to its right or its bottom side, or to none: it is set first, and the control goes where it is asked to.
        if (component.Format == FormFormat.V2026_1)
            moves = [.. moves.Skip(2), .. moves.Take(2)];
        void SetAll()
        {
            foreach (var (property, pixels) in moves)
                component.Set(property, pixels);
        }
        if (control is RDFormsPictureBox box)
            box.Resizing(SetAll);
        else
            SetAll();
    }

    // The focus moves after the call, as Windows posts its focus messages; ActiveControl names the control at once.
    private void SetFocus(Control control)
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
            MakeActive(control);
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
    private void ValidateControls()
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

    private static bool ToFront(FormValue position) =>
        MethodArguments.Integer(position, ofNull: FormError.TypeMismatch) switch
        {
            0 => true,
            1 => false,
            _ => throw new FormErrorException(FormError.InvalidProcedureCall),
        };

    // A length that a form or a PictureBox measures or converts in its scale, or null for a method that is not one.
    private static FormValue? ScaleMember(ComponentInstance component, Control control, MethodDefinition method, FormValue?[] given)
    {
        var across = ReferenceEquals(method, Methods.ScaleX);
        if (across || ReferenceEquals(method, Methods.ScaleY))
        {
            var length = MethodArguments.Single(given[0]!.Value);
            var from = TwipsPerUnit(component, given[1], Himetric, across);
            var to = TwipsPerUnit(component, given[2], (short)ScaleMode.User, across);
            return LengthOf(length * from / to);
        }
        if ((control is RDFormsFormView view ? view.Drawing : (control as RDFormsPictureBox)?.Drawing) is not { } surface)
            return null;
        return ReferenceEquals(method, Methods.TextWidth) ? LengthOf(surface.TextWidth(MethodArguments.String(given[0]!.Value)))
            : ReferenceEquals(method, Methods.TextHeight) ? LengthOf(surface.TextHeight(MethodArguments.String(given[0]!.Value)))
            : null;
    }

    // vbHimetric, a scale of ScaleX and ScaleY that no ScaleMode is: 2540 to the inch.
    private const short Himetric = 8;

    // The twips in one unit of a scale ScaleX or ScaleY is given. 0, User, is the component's own scale, whatever its ScaleMode.
    private static double TwipsPerUnit(ComponentInstance component, FormValue? given, short leftOut, bool across)
    {
        var number = given is { } value ? MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull) : leftOut;
        if (number == Himetric)
            return Units.TwipsPerDip * 96 / 2540;
        if (number == (short)ScaleMode.User)
        {
            var own = DrawingScale.Of(component);
            return Math.Abs(across ? own.TwipsAcross : own.TwipsDown);
        }
        if (!Enum.IsDefined((ScaleMode)number))
            throw new FormErrorException(FormError.InvalidProcedureCall);
        var (width, height) = ((ScaleMode)number).TwipsPerUnit();
        return across ? width : height;
    }

    // A Single, or error 6 for a length past its range, as one is in a user scale over an inside of no size.
    private static FormValue LengthOf(double length) =>
        Math.Abs(length) <= float.MaxValue ? FormValue.FromSingle((float)length) : throw new FormErrorException(FormError.Overflow);

    private static void Refresh(ComponentInstance component, Control control)
    {
        (control as IFileSystemList)?.Refresh();
        control.InvalidateVisual();
        foreach (var visual in control.GetVisualDescendants())
            visual.InvalidateVisual();
        (DrawingSurfaces.Of(component) as RDFormsDrawingLayer)?.PaintNow();
    }

    // The focus as VB moves it between forms: the old form's control's LostFocus, the old form's Deactivate, the new form's Activate,
    // then the new form's control's GotFocus. A form with no control to take the focus raises its own GotFocus and LostFocus.
    // The form that is the program's active one already raises Activate alone, where it was hidden since its last one.
    public void TakeActivation()
    {
        if (!Root.Get(P.Enabled))
            return;
        if (ReferenceEquals(Program.Active, this))
        {
            if (activateOwed)
                RaiseActivate();
            return;
        }
        var previous = Program.Active;
        Program.Active = this;
        if (previous is not null)
        {
            previous.LoseFocus();
            RDFormsControl.Raise(previous.View, Events.Deactivate);
        }
        RaiseActivate();
        TakeFocus();
    }

    // Gives the active form its focus, where neither it nor a control of it has it yet.
    public void TakeFocusIfNoneHasIt()
    {
        if (ReferenceEquals(Program.Active, this) && focused is null && !rootFocused)
            TakeFocus();
    }

    // The form's ActiveControl takes the focus again, or else the first control of the tab order, or else the root. A window that is minimised,
    // or that a host disabled behind a modal form, takes it once it is restored or enabled.
    private void TakeFocus()
    {
        if (frame.State == FormState.Minimized || !frame.IsEnabled)
            return;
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
        // The window system's focus raises it, where it moves; where it already is on the control, the form raises it.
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
            MakeActive(control);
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
            // A combo that needs a match keeps the focus as a Validate handler that cancels does.
            if (from is RDFormsComboBox { NeedsAMatch: true } && Validates(moving, from))
                return MoveAnswer.Refused;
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

    // Whether a move asks the control it leaves: not where the other control's CausesValidation is False. A move to the control it leaves is
    // ValidateControls', which asks every one.
    private static bool Validates(FocusMove moving, Control from) => ReferenceEquals(moving.To, from)
        || RDFormsControl.GetInstance(moving.To) is { } next && next.Class.Has(P.CausesValidation) && next.Get(P.CausesValidation);

    // The next control to raise Validate as the focus leaves one for where its move goes now: the control, then, where it is inside
    // Frames the focus leaves, those Frames, the innermost first. A move to the control it leaves is ValidateControls', which asks every one.
    private Control? NextToValidate(FocusMove moving, Control from)
    {
        var leavesNone = ReferenceEquals(moving.To, from);
        if (RDFormsControl.GetInstance(from) is not { } instance || RDFormsControl.GetInstance(moving.To) is not { } next || !Validates(moving, from))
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
        if (e.Handled || !KeyIsTheRoots(e.Source) || KeyCodes.Of(View, e) is not { } code)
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

    // Enter clicks the focused CommandButton, with no key event, or else the form's default button, and Esc the form's cancel button.
    // The control that has the focus raises its KeyDown before the form's button is clicked, as measured in Excel, and a KeyCode of 0
    // clicks no button. On a VB6 form that is not ported, the control raises none, as measured with VB6. The click raises no KeyPress and no
    // KeyUp, and the root raises no event for the key, as measured with VB6. An open list keeps both keys, and raises no KeyUp for one where
    // the form has a button for it.
    private void OnDialogKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
            return;
        keyUpTaken = null;
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || !View.IsEffectivelyEnabled)
            return;
        var owner = ControlKeys.Owner(e.Source) ?? ControlKeys.Owner(FocusedElement);
        var property = e.Key == Key.Enter ? P.Default : P.Cancel;
        var button = ButtonFor(property);
        if (owner is RDFormsComboBox { IsDropDownOpen: true })
        {
            if (button is not null)
                keyUpTaken = (e.Key, false);
            return;
        }
        if (e.Key == Key.Enter && owner is RDFormsCommandButton focused)
            button = focused;
        else if (button is not null && owner is IRaisesKeyEvents && !ControlKeys.IsOnVB6Form(owner) && KeyCodes.Of(owner, e) is { } code)
        {
            // Handled here, so that the control does not raise its KeyDown again.
            e.Handled = true;
            keyUpTaken = (e.Key, true);
            if (ControlKeys.RaiseKeyDown(owner, e, code, preview: false) || closed)
                return;
            // The handler may have hidden, disabled or removed the button.
            button = ButtonFor(property);
        }
        if (button is null)
            return;
        e.Handled = true;
        keyUpTaken = (e.Key, false);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private void OnDialogKeyUp(object? sender, KeyEventArgs e)
    {
        if (keyUpTaken is not { } taken || taken.Key != e.Key)
            return;
        keyUpTaken = null;
        e.Handled = true;
        if (taken.Raised && (ControlKeys.Owner(e.Source) ?? ControlKeys.Owner(FocusedElement)) is { } owner and IRaisesKeyEvents
            && KeyCodes.Of(owner, e) is { } code)
            ControlKeys.RaiseKeyUp(owner, e, code, preview: false);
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
        if (!e.Handled && KeyIsTheRoots(e.Source) && KeyCodes.Of(View, e) is { } code)
            FormKeys.Raise(View, Events.KeyUp, code, ControlEvents.ShiftOf(e.KeyModifiers));
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (e.Handled || !ControlKeys.RaisesKeyPress(View, e.Text) || !KeyIsTheRoots(e.Source))
            return;
        foreach (var character in e.Text)
            FormKeys.Raise(View, Events.KeyPress, ControlKeys.CodeOf(View, character));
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
