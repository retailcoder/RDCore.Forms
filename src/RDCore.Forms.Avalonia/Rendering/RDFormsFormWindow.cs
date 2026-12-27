using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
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
using PlatformState = Avalonia.Controls.WindowState;

namespace RDCore.Forms.Avalonia.Rendering;

/// <summary>
/// A window that shows a VB form: its <see cref="RDFormsFormView"/>, titled with the form's caption.
/// </summary>
/// <remarks>
/// <para>
/// The window's client area is the form's: its size is the root's <c>Width</c> and <c>Height</c>, in pixels, and follows them. A user
/// who resizes the window sets them, and so does one who maximises or restores it, or on Windows snaps it; under X11 another size the user
/// gives the window does not set them. While the window is minimised, both are 0. A restored window has the size it had before, and so has the
/// root, or the size the root was set to meanwhile. A program's <c>Left</c>, <c>Top</c>, <c>Width</c> and <c>Height</c> of the form are the whole
/// window's, with its title bar, borders and menu bar, as measured with VB6: a host reads and sets them with <see cref="ExtentOf"/> and
/// <see cref="SetExtent"/>. The client area scrolls in its <see cref="Scroller"/>, by the root's <c>ScrollLeft</c> and
/// <c>ScrollTop</c>, over at least its <c>ScrollWidth</c> by <c>ScrollHeight</c>, and raises the root's Scroll. The form's menus are on its
/// <see cref="MenuBar"/>, above the client area, and a menu item's shortcut chooses it before a control or the root sees the key. Enter clicks the
/// focused CommandButton, or else the form's first CommandButton whose <c>Default</c> is True, and Esc the first whose <c>Cancel</c> is True, with
/// no key event, the root's included: a button that is hidden or disabled takes no key, and a combo's open list keeps both keys. The button Enter clicks has
/// the default look, and no other (see <see cref="RDFormsCommandButton"/>). While it is open, the window is its root's
/// <see cref="IMenuHost"/>, registered with <see cref="MenuHosts"/>, and a right release over a component whose <c>ContextMenu</c> names
/// one of the form's menus pops it up at the pointer, after the component's MouseUp, and its Click where it raises one. The window
/// follows the root's <c>Caption</c>, <c>Icon</c>, <c>MaxButton</c>, <c>MinButton</c> and <c>ShowInTaskbar</c>. Its
/// <c>StartUpPosition</c> chooses where it starts: CenterOwner and CenterScreen centre it, and Manual and Windows Default leave its
/// place to the window system, whatever <c>Left</c> and <c>Top</c> the root was made with. Setting one of the two afterwards moves the
/// window, shown or not, and a window that moves sets them. The window opens in the root's <c>WindowState</c>, and setting it afterwards
/// minimises, maximises or restores the window. A window whose state the user changes sets it.
/// </para>
/// <para>
/// The controls and the root raise their events to the sink set on the window with <see cref="RDFormsControl.SetEventSink"/>. A window
/// with no sink raises none. The root's own events, as VB6 raises them:
/// </para>
/// <list type="bullet">
/// <item><description>
/// Resize, once for each change of the root's <c>Width</c> or <c>Height</c>, whether or not the window is shown, once as the window is
/// minimised, maximised or restored, and inside <see cref="Window.Show()"/> the first time the window is shown, whatever its size. A size the
/// root already has raises none, and neither does showing the window again after it was hidden, in the state it had.
/// </description></item>
/// <item><description>
/// Activate, as the window becomes the active one of its <see cref="Program"/>'s form windows, after the Resize that shows it; Deactivate
/// on the window of that program that was, before it. Another application, or another program's window, taking the activation and giving
/// it back raises nothing. A window whose root is disabled is shown without being activated.
/// </description></item>
/// <item><description>
/// The focus, as the window is activated: after the Activate, the control that last had the focus on the form takes it again, or the
/// first control of the tab order that can take it, with a GotFocus. A form with none raises its own GotFocus. The control that has the
/// focus raises its LostFocus before the form's Deactivate, and a form with none its own. A form that is activated while it is minimised gives
/// the focus as it is restored, and one activated while its window is disabled, as the closing of a modal form can do, as the window is
/// enabled. Minimising and restoring the active form moves no focus.
/// </description></item>
/// <item><description>
/// DblClick, on a double click's second press on none of the form's controls, in place of its MouseDown.
/// </description></item>
/// <item><description>
/// QueryUnload, then Unload, as the user closes the window, with an <c>UnloadMode</c> of 0. A handler that sets <c>Cancel</c> to
/// another value keeps the window open. <see cref="Unload"/> raises them as VB's <c>Unload</c> statement does, and
/// <see cref="Window.Close()"/> closes the window and raises neither, as VB's <c>End</c> does. A window whose
/// <see cref="UnloadRequestHandler"/> is set raises neither as the user closes it: it stays open and hands the close to the handler.
/// </description></item>
/// <item><description>
/// KeyDown, KeyPress and KeyUp, for a key pressed while none of the form's controls has the focus, and for every key first where
/// the root's <c>KeyPreview</c> is True.
/// </description></item>
/// </list>
/// <para>
/// Initialize, Load and Terminate are the program's to raise: the window raises none of them.
/// </para>
/// </remarks>
public sealed class RDFormsFormWindow : Window, IMenuHost, IFormFocus
{
    // Whether the window has been shown, and its state and the root's size when Resize was last raised.
    private bool opened;
    private (PlatformState State, double Width, double Height) resizedAt;
    // The window's state as the form last followed it, Normal, Minimized or Maximized, and the one before it.
    private PlatformState state;
    private PlatformState stateBefore;
    // What the window goes back to as it is restored: null while its state is Normal.
    private NormalSize? normal;
    // What the window system told since the form last followed the window: a follow is posted, the user dragged a border, and the client size
    // before the first change. Avalonia clears SizeToContent before it tells a size, so sizedBefore keeps WidthAndHeight where the window had
    // the form's own size.
    private bool followPosted;
    private bool dragged;
    private Size? resizedFrom;
    private SizeToContent? sizedBefore;
    // The window system activated the window before it was shown: Activate follows the Resize that shows it.
    private bool activatePending;
    // Set while the window's size goes to the root, so that the two values raise one Resize.
    private bool following;
    // The client size the window system last reported.
    private Size clientAt;
    // Set while QueryUnload and Unload are raised, and once the form has unloaded.
    private bool unloading;
    // Where the pointer was last seen, in the client area's pixels: where a menu pops up when no point is given.
    private Point pointer;
    // Enter or Esc, while a button took it, or an open list kept it, and its KeyUp is to raise nothing.
    private Key? keyUpTaken;
    // The root's Icon the window's icon was made from, once it was made.
    private byte[]? iconFrom;
    private bool iconMade;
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

    // The root's four values that a program reads as the window's, and what each was last given as such.
    private static readonly PropertyDefinition<double>[] Extents = [P.Left, P.Top, P.Width, P.Height];
    private readonly Dictionary<PropertyDefinition, WindowExtent> extents = [];
    // Where code last asked for the window, in the screen's pixels, until the window is seen elsewhere: X11 moves it later.
    private PixelPoint? asked;
    // The platform has told the frame's size since the window was shown.
    private bool frameKnown;

    /// <summary>
    /// Creates a window that shows a form.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The root of <paramref name="form"/> is not a <see cref="ComponentClasses.Form"/>.</exception>
    /// <remarks>
    /// Its file lists show the machine's file system, from the process's current directory.
    /// </remarks>
    public RDFormsFormWindow(FormDefinition form)
        : this(form, new FileSystem())
    {
    }

    /// <summary>
    /// Creates a window that shows a form, with the file system its file lists show.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="fileSystem">The file system the form's file lists show, from its current directory.</param>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="fileSystem"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The root of <paramref name="form"/> is not a <see cref="ComponentClasses.Form"/>.</exception>
    public RDFormsFormWindow(FormDefinition form, IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (!ReferenceEquals(form.Root.Class, ComponentClasses.Form))
            throw new ArgumentException($"The form's root is a {form.Root.Class.TypeName}, not an RDForms.Form.", nameof(form));
        View = new RDFormsFormView(form, fileSystem);
        MenuBar = new RDFormsMenuBar(form.Root);
        DockPanel.SetDock(MenuBar, Dock.Top);
        // The client area scrolls by the form's ScrollLeft and ScrollTop, and keeps the form's size.
        Scroller = new RDFormsScroller(form.Root, View, View, followsSize: true);
        // A window of no pixels has no surface to draw: closing it fails as it renders a last frame. The window takes its content's size.
        Content = new DockPanel { MinWidth = 1, MinHeight = 1, Children = { MenuBar, Scroller } };
        // Light, whatever the application's theme, until the host keeps the system's.
        RequestedThemeVariant = ThemeVariant.Light;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = form.Root.Get(P.StartUpPosition) switch
        {
            StartUpPosition.CenterOwner => WindowStartupLocation.CenterOwner,
            StartUpPosition.CenterScreen => WindowStartupLocation.CenterScreen,
            _ => WindowStartupLocation.Manual,
        };
        Activated += (_, _) => OnWindowActivated();
        PositionChanged += (_, _) =>
        {
            if (opened)
                FollowPosition();
        };
        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnDialogKey, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnDialogKeyUp, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, (_, e) => pointer = e.GetPosition(View), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, e) => pointer = e.GetPosition(View), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnPointerReleasedOverForm, RoutingStrategies.Bubble, handledEventsToo: true);
        Apply();
        SetState(form.Root.Get(P.WindowState));
        // A form loaded and not shown raises Resize as its size changes, as VB6's does.
        resizedAt = StateAndSize();
        Root.PropertyChanged += OnRootChanged;
    }

    /// <summary>
    /// The form's client area.
    /// </summary>
    public RDFormsFormView View { get; }

    /// <summary>
    /// The program the form is one of, whose windows share one active form: Activate, Deactivate, and the GotFocus and LostFocus that come with them, follow
    /// the activation among that program's windows only.
    /// </summary>
    /// <remarks>
    /// <see cref="RDFormsProgram.Default"/> unless it is set as the window is made: every window given none is of the one program.
    /// </remarks>
    public RDFormsProgram Program { get; init; } = RDFormsProgram.Default;

    /// <summary>
    /// Draws the last <c>Value</c> of the program's ProgressBars that is not drawn yet, once it is due. A host that keeps the UI thread
    /// waiting while a program runs calls it, and calls it again after the time it gives.
    /// </summary>
    /// <returns>
    /// How long until the next draw is due, which is zero where one is due now; <see langword="null"/> where nothing waits to be drawn.
    /// </returns>
    /// <exception cref="InvalidOperationException">The caller is not on the UI thread.</exception>
    /// <remarks>
    /// <para>
    /// Setting a ProgressBar's <c>Value</c> draws, at once, everything that waits to be drawn on the program's windows: a program that runs
    /// without <c>DoEvents</c> shows how far it is. It handles no key, no click and no Timer. The windows are drawn so, all together, some 30
    /// times a second at most, on the clock <see cref="RDFormsControl.GetTimeProvider"/> gives, so the last <c>Value</c> of a loop can wait
    /// to be drawn. Items added to a TreeView meanwhile show once the program calls <c>DoEvents</c> or ends.
    /// </para>
    /// <para>
    /// A UI thread that handles its events draws that <c>Value</c> as it draws anything else, and needs no call. One that a host holds until
    /// the program ends, or until it calls the UI thread again, draws it here.
    /// </para>
    /// </remarks>
    public static TimeSpan? DrawProgress()
    {
        Dispatcher.UIThread.VerifyAccess();
        return ProgressDrawing.DrawDue();
    }

    /// <summary>
    /// The scroll viewer the client area is in: its size is the form's <c>Width</c> and <c>Height</c>, and its offset the form's
    /// <c>ScrollLeft</c> and <c>ScrollTop</c>.
    /// </summary>
    public ScrollViewer Scroller { get; }

    /// <summary>
    /// The form's menu bar, above its client area: hidden while none of the bar's items is visible.
    /// </summary>
    public RDFormsMenuBar MenuBar { get; }

    /// <summary>
    /// Whether the window keeps the system's theme: RD-VBA's <c>App.KeepSystemTheme</c>, which the host gives each window it makes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see langword="false"/>, the default, shows the form in the light theme variant whatever the application's theme, as VB6 shows a
    /// form in Windows' light colours. <see langword="true"/> shows it in the application's theme variant, and follows it as it changes.
    /// </para>
    /// <para>
    /// The form's system colours, its menu bar's included, are drawn in the window's variant, with <see cref="FormPalette"/>'s palette
    /// for it; a colour set as RGB is drawn as it is. The value can change while the window is shown: the form is drawn again in its new
    /// variant. Each window has its own value.
    /// </para>
    /// </remarks>
    public bool KeepSystemTheme
    {
        get => View.KeepSystemTheme;
        set
        {
            RequestedThemeVariant = value ? null : ThemeVariant.Light;
            View.KeepSystemTheme = value;
        }
    }

    /// <summary>
    /// The form's root.
    /// </summary>
    public ComponentInstance Root => View.Form.Root;

    /// <summary>
    /// Pops up the items of one of the form's menus, as VB's <c>PopupMenu</c> method does, at a point of the client area. The menu
    /// raises its Click as it opens, as it does on the bar, and an item chosen from it raises its own.
    /// </summary>
    /// <param name="menu">The menu whose items pop up: a hidden top-level menu is the usual one.</param>
    /// <param name="x">The point's horizontal coordinate in the root's scale, or <see langword="null"/> for the pointer's.</param>
    /// <param name="y">The point's vertical coordinate in the root's scale, or <see langword="null"/> for the pointer's.</param>
    /// <param name="alignment">Where the menu goes across from the point.</param>
    /// <param name="boldItem">
    /// An item of the menu, at any depth, to show in bold, as VB's <c>BoldCommand</c> argument, or <see langword="null"/>. An item
    /// that is not in the menu bolds none.
    /// </param>
    /// <returns>
    /// A task that completes when the menu closes, after the Click of an item chosen from it. A menu that holds no items shows nothing
    /// and raises nothing, and the task returned has already completed.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="menu"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="menu"/> is not one of the form's menus.</exception>
    public Task PopupMenu(FormMenuItem menu, double? x = null, double? y = null, PopupMenuAlignment alignment = PopupMenuAlignment.Left,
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

    /// <summary>
    /// The menu <see cref="PopupMenu"/> last popped up, while it is open: <see langword="null"/> once it has closed.
    /// </summary>
    public ContextMenu? PoppedUpMenu { get; private set; }

    /// <summary>
    /// What handles a close the user or the system asks for, in place of the window's own QueryUnload and Unload: <see langword="null"/>,
    /// the default, for a window that raises them itself.
    /// </summary>
    /// <remarks>
    /// A host whose program raises the form's QueryUnload and Unload itself, such as one whose program runs in another process, sets it.
    /// The window then refuses the close, raises neither event, and calls the handler with the close's <c>UnloadMode</c>: 0 for the
    /// close box or Alt+F4, 2 as the system shuts down, 5 as the window's owner closes. The handler is called on the UI thread after the
    /// close is refused, never inside it. Once the program has unloaded the form, the host closes the window with
    /// <see cref="Window.Close()"/>, which raises nothing; a program that cancelled leaves it open.
    /// </remarks>
    public Action<int>? UnloadRequestHandler { get; set; }

    /// <summary>
    /// Unloads the form as VB's <c>Unload</c> statement does: raises the root's QueryUnload, with an <c>UnloadMode</c> of 1, then its
    /// Unload, and closes the window unless a handler set <c>Cancel</c>.
    /// </summary>
    /// <returns>
    /// Whether the form unloaded: <see langword="false"/> where a handler cancelled, and where it is called from the root's own
    /// QueryUnload or Unload, which does nothing.
    /// </returns>
    public bool Unload()
    {
        if (unloading || !Unloads(1))
            return false;
        unloading = true;
        Close();
        return true;
    }

    /// <summary>
    /// The form's <c>Left</c>, <c>Top</c>, <c>Width</c> or <c>Height</c> as a program's code reads it: the whole window's, with its title
    /// bar, borders and menu bar. Call it on the UI thread.
    /// </summary>
    /// <param name="property">The property: <c>Left</c>, <c>Top</c>, <c>Width</c> or <c>Height</c>.</param>
    /// <param name="unit">The code's unit.</param>
    /// <returns>The value, in the code's unit: the value set, as it was written, while the window still has it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="property"/> is not one of the four.</exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <remarks>
    /// The root holds the client area's position and size. The window's differ from them by its frame and its menu bar, while the bar is
    /// shown. A platform can leave the frame's size unknown until the window is shown, as X11 does: the frame then counts for none. A
    /// minimised window reads 160 by 28 pixels, at -32000 across and down, on every platform: VB6's values.
    /// </remarks>
    public double ExtentOf(PropertyDefinition<double> property, CodeUnit unit)
    {
        CheckExtent(property);
        if (state == PlatformState.Minimized)
            return CodeUnits.ToCode(Root, property, ReferenceEquals(property, P.Width) ? 160 : ReferenceEquals(property, P.Height) ? 28 : -32000, unit);
        var stored = Root.Get(property);
        var around = Around(property);
        // A menu bar that appears moves the client area down, not the window.
        var outer = extents.TryGetValue(property, out var last) && last.Stored == stored && (!IsSize(property) || last.Around == around)
            ? last.Outer
            : IsSize(property) ? stored + around : stored - around;
        return CodeUnits.ToCode(Root, property, outer, unit);
    }

    /// <summary>
    /// Sets the form's <c>Left</c>, <c>Top</c>, <c>Width</c> or <c>Height</c> as a program's code does: moves or sizes the whole window,
    /// shown or not. Call it on the UI thread.
    /// </summary>
    /// <param name="property">The property: <c>Left</c>, <c>Top</c>, <c>Width</c> or <c>Height</c>.</param>
    /// <param name="value">The value, in the code's unit.</param>
    /// <param name="unit">The code's unit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="property"/> is not one of the four.</exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <exception cref="FormErrorException">The window is minimised or maximised: 384. Nothing changes.</exception>
    /// <remarks>
    /// The root takes the client area's value. A size is rounded to a whole number of pixels, and the client area has what the frame and the
    /// menu bar leave of it, as measured with VB6; a change of it raises the root's Resize inside the call. The window system has the last
    /// word on the place: under X11, the window manager can put the window elsewhere, and <see cref="ExtentOf"/> then reads where it is.
    /// </remarks>
    public void SetExtent(PropertyDefinition<double> property, double value, CodeUnit unit)
    {
        CheckExtent(property);
        CheckCanMove();
        SetOuter(property, CodeUnits.FromCode(Root, property, value, unit));
    }

    /// <summary>
    /// The component whose control has the focus on the form, or had it last: VB's <c>ActiveControl</c>. <see langword="null"/> where
    /// none of the form's controls has had the focus, or the one that had it is no longer on the form.
    /// </summary>
    /// <remarks>
    /// A <c>SetFocus</c> call names its control here at once, before the focus moves. For a control inside a Frame it is the control, not
    /// the Frame that holds it: a Frame's <c>Validate</c> handler reads the field the focus is leaving. For a control of a placed
    /// UserControl, it is the UserControl.
    /// </remarks>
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

    /// <summary>
    /// Runs one of the methods of the root or of a control of the form, or reads one of the properties the window answers, as a
    /// program's code calls it. Call it on the UI thread.
    /// </summary>
    /// <param name="component">The root, or a component the form shows.</param>
    /// <param name="method">
    /// The method, or the property (<see cref="MethodDefinition.IsProperty"/>): one of <paramref name="component"/>'s class's
    /// <see cref="ComponentClass.Methods"/>.
    /// </param>
    /// <param name="arguments">
    /// The call's arguments, in the order of the method's parameters: <see langword="null"/> for an argument left out, and none past the
    /// last one given. A <c>Variant</c> parameter takes any value and the method coerces it; a parameter of another type takes a value of
    /// that type.
    /// </param>
    /// <param name="unit">The unit the code reads and writes positions and sizes in, which <c>Move</c> takes.</param>
    /// <returns>The method's result, <see cref="FormValue.Empty"/> for a method that returns none; or the property's value.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/>, <paramref name="method"/> or <paramref name="arguments"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="component"/> is neither the root nor shown on the form, or <paramref name="method"/> is not a method of its class. A
    /// CommonDialog's methods that show a dialog are <see cref="ShowCommonDialogAsync"/>'s.
    /// </exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <exception cref="FormErrorException">
    /// The call is refused with VB's error, and changes nothing:
    /// <list type="bullet">
    /// <item><description>450 for too many arguments, 449 for a required one left out, 448 for one left out before one given, but for <c>ScaleX</c>
    /// and <c>ScaleY</c>;</description></item>
    /// <item><description>13 for a value that is not a number, 94 for Null where <c>Move</c> takes a number, and 6 for a number out of range;</description></item>
    /// <item><description>5 for a value the method refuses, and for <c>SetFocus</c> where nothing can take the focus;</description></item>
    /// <item><description>380 for a <c>ValidateControls</c> that a handler cancels;</description></item>
    /// <item><description>384 for a <c>Move</c> of the root while its window is minimised or maximised, whatever the values;</description></item>
    /// <item><description>438 for a method of the class that the window does not run.</description></item>
    /// </list>
    /// </exception>
    /// <remarks>
    /// <para>
    /// <c>Move</c> sets <c>Left</c>, then <c>Top</c>, <c>Width</c> and <c>Height</c>, as many as it is given, in <paramref name="unit"/>
    /// (see <see cref="CodeUnits"/>). It checks every value before it sets one: a negative size is error 5, and a value past a Long in
    /// twips is error 6. In <see cref="CodeUnit.VB6"/>, a value is rounded to a whole twip, half to even. On the root, the values are the
    /// whole window's, as <see cref="SetExtent"/> takes them, and a <c>Move</c> that changes the size raises one Resize, where setting
    /// <c>Width</c> and then <c>Height</c> raises two.
    /// </para>
    /// <para>
    /// <c>SetFocus</c> is error 5 while the window is not shown, and on a control that is hidden or disabled. Otherwise the control that
    /// has the focus raises its Validate in the call, then each Frame it is in that the focus leaves, and its Validated where its value
    /// changed (see the Form events page): a handler that sets its <c>Cancel</c> to True refuses
    /// the move with error -2147467259, "Unspecified error", and the focus stays, and one that calls <c>SetFocus</c> sends the move to that
    /// control. Then <see cref="ActiveControl"/> names the control at once, and the focus moves after the call
    /// returns, with the LostFocus of the control that had it, then the GotFocus of this one. A second <c>SetFocus</c> before the
    /// focus has moved finishes the first move, then starts its own. Where another of the program's forms is the active one, this window is
    /// activated. A control that has the focus already raises nothing, and so does the root's <c>SetFocus</c>
    /// on the active form. A disabled or hidden container makes its controls refuse the focus, and the root's <c>SetFocus</c> activates a
    /// shown form that is not the active one: these two rules were not measured, and RDForms sets them.
    /// </para>
    /// <para>
    /// <c>ZOrder</c> brings a control to the front of its plane in its container, for a <c>Position</c> of 0 or none, and sends it to the
    /// back for 1. A windowless control stays under every windowed one, and a container takes its controls with it. The position is an
    /// Integer, rounded half to even: another number is error 5, and a string that is not a number, or Null, is error 13.
    /// </para>
    /// <para>
    /// The root's <c>ZOrder</c> takes the same positions, and moves the window in front of the program's other shown forms or behind them. It
    /// activates no form and raises nothing, and does nothing to a form that is not shown.
    /// </para>
    /// <para>
    /// <c>ActiveControl</c> and <c>Parent</c> are objects (<see cref="FormValue.FromObject"/>): a <see cref="ComponentInstance"/>, or
    /// <c>Nothing</c> where <see cref="ActiveControl"/> is <see langword="null"/>. <c>Parent</c> is what holds the component directly, its
    /// <see cref="ComponentInstance.Container"/>; in <see cref="CodeUnit.VB6"/>, the unit of a VB6 form's code, it is the root, whatever holds
    /// the component. A component the window does not show, such as a Timer or a menu item, has it too. <c>Count</c> is the number of
    /// components in <see cref="FormDefinition.Controls"/>, an Integer. A CommonDialog's <c>FileTitle</c> is a String, the name in its
    /// <c>FileName</c>.
    /// </para>
    /// <para>
    /// <c>ValidateControls</c> asks <see cref="ActiveControl"/>, then each Frame it is in, as if the focus left the form: each raises its
    /// Validate, whatever the control's <c>CausesValidation</c>, and a control whose value changed then raises its Validated. A handler that
    /// sets <c>Cancel</c> to True makes it error 380. The focus stays, unless a handler calls <c>SetFocus</c>. It does nothing where there is no
    /// <see cref="ActiveControl"/>, and in a call from a Validate handler.
    /// </para>
    /// <para>
    /// The root's <c>WindowState</c> is an Integer, a <see cref="RDCore.Forms.Model.WindowState"/>'s number: 0 until the window is shown, whatever was
    /// asked for, and while it is hidden, the state it was hidden in (measured with VB6). Assigned a value outside 0 to 2, it is error 380. Assigned
    /// while the window shows, it minimises, maximises or restores the window, with the form's Resize inside the call. The state assigned before
    /// the window is shown, or while it is hidden, is the one it is shown in. X11 answers later: the form
    /// reads its new state, and raises its Resize, once the window manager has changed it.
    /// </para>
    /// <para>
    /// <c>Refresh</c> draws the component and its contents again. On the root or a PictureBox whose <c>AutoRedraw</c> is False, it raises
    /// Paint inside the call. VB6's <c>Refresh</c> was not measured: RDForms sets this rule. A DriveListBox, a DirListBox and a FileListBox
    /// read the file system again first.
    /// </para>
    /// <para>
    /// <c>TextWidth</c> and <c>TextHeight</c> of the root and of a PictureBox are as <see cref="IDrawingSurface.TextWidth"/> and
    /// <see cref="IDrawingSurface.TextHeight"/>, in the component's scale, and <c>ScaleX</c> and <c>ScaleY</c> convert a length from one scale to
    /// another. Each returns a Single, which <paramref name="unit"/> does not change, and is error 6 past a Single's range. A scale is an Integer,
    /// rounded half to even: 0 is the component's own scale, 1 to 7 are a <see cref="ScaleMode"/>'s units, 8 is himetric, 0.01 mm, and another number is error 5.
    /// The scale to convert from is himetric where it is left out, and the one to convert to is the component's own. A length has no place in a scale:
    /// <c>ScaleLeft</c> and <c>ScaleTop</c> do not count, and a scale that runs backwards does not change its sign.
    /// </para>
    /// <para>
    /// A Data control's <c>UpdateRecord</c> and <c>UpdateControls</c> are as <see cref="RDFormsData.UpdateRecord"/> and
    /// <see cref="RDFormsData.UpdateControls"/>: error 91, as the control opens no recordset.
    /// </para>
    /// <para>
    /// A ListBox's and a ComboBox's list members are as <see cref="RDFormsListBox"/> and <see cref="RDFormsComboBox"/> run them: <c>AddItem</c>,
    /// <c>RemoveItem</c> and <c>Clear</c> return none, and a property that <see cref="MethodDefinition.IsProperty"/> returns its value
    /// (<see cref="Assign"/> assigns it). An index is an Integer, rounded half to even, and Null is error 94. <c>AddItem</c> is error 5
    /// for an index outside 0 to <c>ItemCount</c>, and <c>RemoveItem</c> for one outside the items; <c>ItemData</c>, <c>ItemIcon</c> and
    /// <c>Selected</c> are error 381 for an index outside the items, and <c>List</c> is "" there; <c>SelectedIndex</c> is error 380 for a
    /// value outside -1 to <c>ItemCount</c> - 1, and <c>TopIndex</c> for one outside 0 to <c>ItemCount</c> - 1 (see
    /// <see cref="RDFormsListBox.TopIndex"/> and <see cref="RDFormsComboBox.TopIndex"/>). <c>ItemIcon</c>, an RD-VBA addition, is an
    /// object (<see cref="FormValue.FromObject"/>): the bytes of the item's picture file, or <c>Nothing</c>. It is assigned one too:
    /// anything else is error 13, and a picture
    /// <see cref="FormPictures.Inspect"/> refuses is error 481. <c>ItemData</c> is error 13 for an item whose value is not a number, and
    /// error 94 for one whose value is <c>Null</c>. <c>Items</c>, an RD-VBA addition, is an object, the component's
    /// <see cref="ListItems"/>, and so is <c>SelectedItem</c>: the <see cref="ListItem"/> at <c>SelectedIndex</c>, or <c>Nothing</c> where
    /// that is -1. <c>SelectedValue</c>, an RD-VBA addition, is that item's <see cref="TextItem.Value"/>, or <c>Null</c> for none, and is
    /// assigned the value of the item to select: error 380 for a value no item has, and error 13 for an object or an array (see
    /// <see cref="RDFormsListBox.SelectedValue"/> and <see cref="RDFormsComboBox.SelectedValue"/>).
    /// <c>SelectedIndex</c> and <c>ItemCount</c> are Longs. <c>NewIndex</c>, <c>SelCount</c> and <c>TopIndex</c> are Integers,
    /// and past 32767 each is a Long: RDForms sets this rule.
    /// </para>
    /// <para>
    /// A DataGrid's members are as <see cref="RDFormsDataGrid"/> has them. <c>ItemsSource</c> is <see cref="FormValue.Empty"/> or an object
    /// (<see cref="FormValue.FromObject"/>), a <see cref="string"/> array of two dimensions; <c>SelectedIndex</c> and <c>ItemCount</c> are Longs.
    /// Assigned, <c>ItemsSource</c> takes <c>Nothing</c> as well as <c>Empty</c> for no rows, and is error 380 for any other value;
    /// <c>SelectedIndex</c> is error 380 outside -1 to <c>ItemCount</c> - 1.
    /// </para>
    /// <para>
    /// A StatusBar's <c>Items</c> is an object (<see cref="FormValue.FromObject"/>), its <see cref="StatusBarItems"/>, and so are an ImageList's
    /// <c>ListImages</c>, its <see cref="ListImages"/>, and a TabStrip's <c>Tabs</c>, its <see cref="Tabs"/>. A TabStrip's <c>SelectedItem</c> is
    /// the <see cref="Tab"/> at its <c>SelectedIndex</c>, or <c>Nothing</c> where that is -1.
    /// </para>
    /// <para>
    /// A TreeView's members are as <see cref="RDFormsTreeView"/> and <see cref="TreeItems"/> have them. <c>Items</c>, <c>SelectedItem</c> and what
    /// <c>FindItem</c> returns are objects (<see cref="FormValue.FromObject"/>): its <see cref="TreeItems"/>, and a <see cref="TreeItem"/>. Assigned,
    /// <c>SelectedItem</c> takes <c>Nothing</c> to select none, and is error 13 for anything but an item, and 380 for an item the tree does not have.
    /// </para>
    /// <para>
    /// A DriveListBox's, a DirListBox's and a FileListBox's members are as <see cref="RDFormsDriveListBox"/>, <see cref="RDFormsDirListBox"/> and
    /// <see cref="RDFormsFileListBox"/> have them. <c>SelectedIndex</c> and <c>ItemCount</c> are Longs, and <c>SelectedIndex</c> is error 381 for no
    /// item of the list. <c>List</c> is read-only, and "" for no item of the list. <c>Drive</c> is error 380 for "" and 68 for no drive of the list,
    /// <c>Path</c> error 76 for a folder that does not exist, and <c>FileName</c> error 53 for a file that does not.
    /// </para>
    /// </remarks>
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
                : FormValue.FromObject(ItemsOf(component, method) is { } items ? items
                    : ReferenceEquals(method, Methods.SelectedTab) ? Tabs.Of(component).SelectedItem
                    : ReferenceEquals(method, Methods.ActiveControl) ? ActiveControl
                    : unit == CodeUnit.VB6 ? Root : component.Container);
        }
        var control = ReferenceEquals(component, Root) ? View : View.ControlOf(component)
            ?? throw new ArgumentException($"'{component.Name}' is not shown on the form.", nameof(component));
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
            else if (IsVisible)
                Program.ZOrder(this, toFront);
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
            return Integer((int)state);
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

    // The items of a component, where the property is the one that gives them: Items, Tabs or ListImages.
    private static ItemCollection? ItemsOf(ComponentInstance component, MethodDefinition property) =>
        ItemClass.ItemsOf(component) is { } items && property.Value?.TypeName == items.Class.CollectionName ? items : null;

    // Whether the form itself answers a property of a component of it, one with no control among them: a Timer's Parent, an ImageList's
    // ListImages. All are read-only.
    private bool IsAnsweredByTheForm(ComponentInstance component, MethodDefinition method) =>
        (ReferenceEquals(method, Methods.Parent) || ReferenceEquals(method, Methods.ActiveControl) || ReferenceEquals(method, Methods.Count)
            || ReferenceEquals(method, Methods.SelectedTab) || ReferenceEquals(method, Methods.FileTitle) || ItemsOf(component, method) is not null)
        && ReferenceEquals(component.Class.Method(method.Name), method) && IsOfTheForm(component);

    private bool IsOfTheForm(ComponentInstance component)
    {
        var outermost = component;
        while (outermost.Container is { } container)
            outermost = container;
        return ReferenceEquals(outermost, Root);
    }

    /// <summary>
    /// Runs a method of one of a component's items, as a program's code calls it: a TreeView's item's <c>EnsureVisible</c>. An item's properties
    /// need no window (<see cref="ItemMember.Read"/>, <see cref="ItemMember.Assign"/>). Call it on the UI thread.
    /// </summary>
    /// <param name="component">The component that has the item.</param>
    /// <param name="item">The item, as it is or as it was before it was changed or moved.</param>
    /// <param name="member">The method: a member of the item's class (<see cref="ItemClass.Member"/>) with no <see cref="ItemMember.Value"/>.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="component"/>, <paramref name="item"/> or <paramref name="member"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> is not shown on the form.</exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <exception cref="FormErrorException">
    /// The component has the item no more: 381, Invalid property array index. The item has no such method: 438, Object doesn't support this
    /// property or method.
    /// </exception>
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

    /// <summary>
    /// Runs one of the methods of a CommonDialog of the form that show a dialog, as a program's code calls it: <c>ShowOpen</c>,
    /// <c>ShowSave</c> or <c>ShowPrinter</c>. Call it on the UI thread, which stays free while the dialog is open.
    /// </summary>
    /// <param name="dialog">The CommonDialog, a component of the form.</param>
    /// <param name="method">The method: <see cref="Methods.ShowOpen"/>, <see cref="Methods.ShowSave"/> or <see cref="Methods.ShowPrinter"/>.</param>
    /// <param name="arguments">The call's arguments, as <see cref="Invoke"/> takes them. None of these methods has a parameter.</param>
    /// <returns>
    /// A task that completes when the user closes the dialog: <see langword="true"/> once the CommonDialog's <c>FileName</c> is the file
    /// chosen, or <see langword="false"/> where the user cancelled, which changes nothing.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dialog"/>, <paramref name="method"/> or <paramref name="arguments"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="dialog"/> is not a CommonDialog of the form, or <paramref name="method"/> is not one of the three.
    /// </exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <exception cref="FormErrorException">
    /// The task fails with VB's error, and the CommonDialog keeps its values:
    /// <list type="bullet">
    /// <item><description>32755 for a dialog the user cancelled, where <c>CancelError</c> is True;</description></item>
    /// <item><description>76 for a file with no local path, such as one of a phone or of a cloud service;</description></item>
    /// <item><description>445 where the system has no such dialog;</description></item>
    /// <item><description>450 for an argument, and 482 for <c>ShowPrinter</c>.</description></item>
    /// </list>
    /// </exception>
    /// <remarks>
    /// <para>
    /// The dialog is the system's, over this window. It starts with the type of file at <c>FilterIndex</c>, in the folder of <c>FileName</c>, or
    /// in <c>InitDir</c> where that has none. A folder that is not a full path, or that does not exist, is ignored.
    /// </para>
    /// <para>
    /// After a <c>ShowSave</c>, <c>FilterIndex</c> is the position of the type the user chose, where the system tells it. A <c>ShowOpen</c> does
    /// not change it.
    /// </para>
    /// <para>
    /// The caller waits for the task, and disables the program's other forms while the dialog is open. The dialog cannot be closed from code.
    /// </para>
    /// </remarks>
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
        return CommonDialogs.ShowAsync(dialog, method, arguments, PickFile ?? (request => CommonDialogs.PickAsync(StorageProvider, request)));
    }

    // Stands for the system's file dialog in the tests.
    internal Func<FileRequest, Task<FileAnswer?>>? PickFile { get; set; }

    /// <summary>
    /// Assigns one of the properties that the window answers for the root or a control of the form, as a program's code assigns it. Call it
    /// on the UI thread.
    /// </summary>
    /// <param name="component">The root, or a component the form shows.</param>
    /// <param name="property">
    /// The property: one of <paramref name="component"/>'s class's <see cref="ComponentClass.Methods"/> that
    /// <see cref="MethodDefinition.IsProperty"/>.
    /// </param>
    /// <param name="arguments">The property's arguments, as <see cref="Invoke"/> takes a method's, such as the index of <c>List(Index)</c>.</param>
    /// <param name="value">
    /// The value assigned, of the property's type (<see cref="MethodDefinition.Value"/>): a number for a number, which the window rounds
    /// and checks as it does an argument, for <c>SelectedValue</c> a value of any type but an object or an array,
    /// and for <c>ItemIcon</c>, <c>ItemsSource</c> and a TreeView's <c>SelectedItem</c> an object, as <see cref="Invoke"/> gives it.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="component"/>, <paramref name="property"/> or <paramref name="arguments"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="component"/> is not shown on the form, or <paramref name="property"/> is not a property of its class.
    /// </exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <exception cref="FormErrorException">
    /// The assignment is refused with VB's error, and changes nothing: the errors of <see cref="Invoke"/> for the arguments and for the
    /// value, 380 for a <c>WindowState</c> outside 0 to 2, then 383 for a read-only property, and those of the list members,
    /// a DataGrid's, a TreeView's and a file system list's (see <see cref="Invoke"/>). <c>Items</c>, <c>ListImages</c>, <c>Tabs</c>, a list's or a
    /// TabStrip's <c>SelectedItem</c>, <c>ActiveControl</c>, <c>Parent</c> and <c>FileTitle</c> are 383 whatever the value.
    /// </exception>
    public void Assign(ComponentInstance component, MethodDefinition property, IReadOnlyList<FormValue?> arguments, FormValue value)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(arguments);
        Dispatcher.UIThread.VerifyAccess();
        if (IsAnsweredByTheForm(component, property))
        {
            MethodArguments.Of(property, arguments);
            if (ReferenceEquals(property, Methods.Count))
                MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull);
            throw new FormErrorException(FormError.PropertyIsReadOnly(property.Name));
        }
        var control = ReferenceEquals(component, Root) ? View : View.ControlOf(component)
            ?? throw new ArgumentException($"'{component.Name}' is not shown on the form.", nameof(component));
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
        if (control is not (IRDFormsList or IFileSystemList or RDFormsTreeView))
            throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
        if (property.IsReadOnly)
        {
            // The value is coerced first, to the property's type: a value of the wrong type is 13, as measured with VB6. No value is coerced to
            // an object.
            if (property.Value!.TypeName == "Long")
                MethodArguments.Long(value);
            else if (property.Value.TypeName == "Integer")
                MethodArguments.Integer(value, ofNull: FormError.InvalidUseOfNull);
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
        following = root;
        void SetAll()
        {
            foreach (var (property, pixels) in moves)
            {
                if (root)
                    SetOuter(property, pixels);
                else
                    component.Set(property, pixels);
            }
        }
        try
        {
            if (control is RDFormsPictureBox box)
                box.Resizing(SetAll);
            else
                SetAll();
        }
        finally
        {
            following = false;
        }
        if (root && moves.Count > 2)
        {
            SizeToContent = SizeToContent.WidthAndHeight;
            RaiseResize();
        }
    }

    // The focus moves after the call, as Windows posts its focus messages; ActiveControl names the control at once.
    private void SetFocus(Control control)
    {
        if (!IsVisible)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        if (ReferenceEquals(control, View))
        {
            if (!ReferenceEquals(Program.Active, this))
                Dispatcher.UIThread.Post(Activate);
            return;
        }
        if (!CanTakeTheFocus(control))
            throw new FormErrorException(FormError.InvalidProcedureCall);
        if (!ReferenceEquals(Program.Active, this))
        {
            activeControl = control;
            Dispatcher.UIThread.Post(Activate);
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

    // It follows its root from its creation until it is closed, so that a closed window holds no handler of its root's.
    /// <inheritdoc/>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        MenuHosts.Register(this);
        Root.PropertyChanged -= OnRootChanged;
        Root.PropertyChanged += OnRootChanged;
        foreach (var component in Controls)
        {
            component.PropertyChanged -= OnControlChanged;
            component.PropertyChanged += OnControlChanged;
        }
        Apply();
        ShowTheDefault();
        // While it is open, the window lays out the aligned boxes after it raises the form's Resize.
        Aligned.FollowsTheForm = false;
        frameKnown = FrameSize is not null;
        clientAt = ClientSize;
        Settle();
        FollowPosition();
        Program.IsInFront(this);
        if (opened)
        {
            // Its state can have been set while it was hidden.
            FollowWindow();
            return;
        }
        TakeState();
        opened = true;
        resizedAt = StateAndSize();
        RDFormsControl.Raise(View, Events.Resize);
        // The first Show raises each aligned box's Resize after the form's, the top and bottom ones first: each box whose class has VB's
        // Resize. A placed UserControl's class has only the events its code declares, and the platform raises none of them, Resize included.
        var docked = Aligned.Docked.Where(box => box.Get(P.Visible) && box.Class.Events.Any(e => ReferenceEquals(e, Events.Resize))).ToArray();
        foreach (var box in docked.Where(box => box.Get(P.Align) is Align.Top or Align.Bottom)
                     .Concat(docked.Where(box => box.Get(P.Align) is Align.Left or Align.Right)))
        {
            if (View.ControlOf(box) is { } control)
                RDFormsControl.Raise(control, Events.Resize);
        }
        if (activatePending)
        {
            activatePending = false;
            TakeActivation();
        }
    }

    /// <inheritdoc/>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // Close from code raises nothing. The user's close is refused while QueryUnload and Unload run, and goes to the handler, outside
        // the close, where one is set.
        if (unloading)
            e.Cancel |= !e.IsProgrammatic;
        else if (!e.IsProgrammatic && UnloadModeOf(e.CloseReason) is { } mode)
        {
            if (UnloadRequestHandler is { } handler)
            {
                e.Cancel = true;
                Dispatcher.UIThread.Post(() => handler(mode));
            }
            else if (!Unloads(mode))
                e.Cancel = true;
        }
        base.OnClosing(e);
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        Root.PropertyChanged -= OnRootChanged;
        foreach (var component in Controls)
            component.PropertyChanged -= OnControlChanged;
        Aligned.FollowsTheForm = true;
        MenuHosts.Unregister(this);
        ProgressDrawing.Forget(this);
        if (ReferenceEquals(Program.Active, this))
            Program.Active = null;
        Program.IsClosed(this);
        focused = null;
        rootFocused = false;
        enteredFrames = [];
        closed = true;
        move = null;
        base.OnClosed(e);
    }

    /// <inheritdoc/>
    protected override void OnResized(WindowResizedEventArgs e)
    {
        var before = clientAt;
        clientAt = e.ClientSize;
        base.OnResized(e);
        if (opened && !frameKnown && FrameSize is not null)
        {
            frameKnown = true;
            Settle();
        }
        if (!opened)
            return;
        if (!IsFollowed(e.Reason))
        {
            // The user gave it under X11: the window has not the form's own size any more.
            if (e.Reason == WindowResizeReason.Unspecified)
                sizedBefore = null;
            return;
        }
        dragged |= e.Reason == WindowResizeReason.User;
        resizedFrom ??= before;
        PostFollow();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SizeToContentProperty && change.GetOldValue<SizeToContent>() == SizeToContent.WidthAndHeight)
            sizedBefore = SizeToContent.WidthAndHeight;
        // Avalonia lays nothing out for the change alone, and content wider than the window wants no more than the window's width: it would
        // never ask for its own.
        if (change.Property == SizeToContentProperty && SizeToContent == SizeToContent.WidthAndHeight)
            InvalidateMeasure();
        // Avalonia clears the process's focus as a window closes that was activated and in which nothing took the focus, though another form has it
        // by then, and that form gets no key. Cleared now, where there is none, it is not cleared again as the window closes.
        if (change.Property == IsActiveProperty && IsActive && FocusManager.GetFocusedElement() is null)
            FocusManager.Focus(null);
        // Activated while a host had it disabled, behind a modal form that closed. Posted: the host enables its other windows first, and the
        // GotFocus handler is the program's code. Where another application is active by then, the activation gives the focus.
        if (change.Property == IsEnabledProperty)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (IsActive)
                    TakeFocusIfNoneHasIt();
            }, DispatcherPriority.Send);
        }
        if (change.Property == WindowStateProperty)
            PostFollow();
        // Windows shows a window again in the state code last set, and not the one the user gave it since.
        else if (change.Property == IsVisibleProperty && opened && !IsVisible)
            WindowState = StateNow();
    }

    // The window's state, and the root's size with it.
    //
    // The window system tells a new state and a new size one after the other, in an order of its own. The form follows both at once, in
    // FollowWindow: one Resize is raised, and its handler reads the new state and the new size.

    // The state of the window now. Full screen, which macOS has, is the form's Maximized.
    private PlatformState StateNow() => WindowState == PlatformState.FullScreen ? PlatformState.Maximized : WindowState;

    private bool IsOnX11 => TryGetPlatformHandle()?.HandleDescriptor == "XID";

    // A program can't move or size a window that is minimised or maximised, as measured with VB6. Before the window is shown, it is neither,
    // whatever state was asked for.
    private void CheckCanMove()
    {
        if (state != PlatformState.Normal)
            throw new FormErrorException(FormError.FormCantBeMovedOrSized);
    }

    // Asks the window for a state. A window that is not shown keeps it until it is.
    private void SetState(FormState wanted)
    {
        // Windows restores a window minimised from maximised to maximised, where VB6's goes back to the form's own size.
        if (wanted == FormState.Normal && state == PlatformState.Minimized && stateBefore == PlatformState.Maximized)
            WindowState = PlatformState.Maximized;
        WindowState = (PlatformState)(int)wanted;
        // Windows has changed the window by now, and the form's Resize is raised inside the assignment. X11 tells it later.
        if (opened && IsVisible)
            FollowWindow();
    }

    // Whether a size the window system tells is one the root takes. A drag is the User's. Restored or snapped, the window says Unspecified, and
    // so does X11 as it confirms a size code set: X11's are not followed. A maximised window's size is never the form's own, whatever the
    // reason. A window that has the form's own size keeps it through a change of scaling, by its layout, and another window's follows it. The
    // other reasons answer the form's own layout.
    private bool IsFollowed(WindowResizeReason reason) =>
        reason == WindowResizeReason.User
        || state == PlatformState.Maximized || StateNow() == PlatformState.Maximized
        || reason == WindowResizeReason.Unspecified && !IsOnX11
        || reason == WindowResizeReason.DpiChange && SizeToContent != SizeToContent.WidthAndHeight;

    // Follows the window once the window system has told all of a change. A hidden window is followed as it is shown again.
    private void PostFollow()
    {
        if (!opened || !IsVisible || followPosted)
            return;
        followPosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            var follows = followPosted && IsVisible;
            followPosted = false;
            if (follows)
                FollowWindow();
        }, DispatcherPriority.Send);
    }

    // The form follows the window, whose state or size may have changed, and raises one Resize if either did.
    private void FollowWindow()
    {
        followPosted = false;
        var from = state;
        TakeState();
        RaiseResize();
        // A form activated while it was minimised gives the focus now, as measured with VB6.
        if (from == PlatformState.Minimized)
            TakeFocusIfNoneHasIt();
    }

    // The root takes the window's state and size, and raises nothing.
    private void TakeState()
    {
        var (last, whole, sized) = (resizedFrom ?? clientAt, dragged, sizedBefore ?? SizeToContent);
        (resizedFrom, dragged, sizedBefore) = (null, false, null);
        var now = StateNow();
        if (now != state)
        {
            (stateBefore, state) = (state, now);
            FollowPosition();
        }
        if (Root.Get(P.WindowState) != (FormState)(int)state)
            SetFollowing(P.WindowState, (FormState)(int)state);
        if (state != PlatformState.Normal)
        {
            if (normal is null)
            {
                normal = new NormalSize(Root.Get(P.Width), Root.Get(P.Height), opened ? last : null, sized);
                // The root's size is not one to give the window meanwhile.
                SizeToContent = SizeToContent.Manual;
            }
            if (state == PlatformState.Maximized)
            {
                FollowSize(null, whole);
                return;
            }
            SetFollowing(P.Width, 0);
            SetFollowing(P.Height, 0);
            return;
        }
        if (normal is not { } kept)
        {
            FollowSize(last, whole);
            return;
        }
        normal = null;
        SetFollowing(P.Width, kept.Width);
        SetFollowing(P.Height, kept.Height);
        // The window can come back at another size, as one snapped from maximised does. X11 can tell its size after its state: the root's is right.
        if (kept.Client is { } client && !IsOnX11)
            FollowSize(client, whole: false);
        if (Root.Get(P.Width) == kept.Width && Root.Get(P.Height) == kept.Height)
            SizeToContent = kept.SizeToContent;
        // A maximised window's frame can be another one.
        Settle();
    }

    // The root takes the client area's size. Unless it is taken whole, as from a drag, a side that is the last one's keeps the root's value, and
    // so does one within a screen pixel of it: the root can hold a fraction, and the window has whole screen pixels.
    private void FollowSize(Size? last, bool whole)
    {
        Follow(P.Width, last?.Width, clientAt.Width, 0);
        Follow(P.Height, last?.Height, clientAt.Height, BarHeight());

        void Follow(PropertyDefinition<double> property, double? before, double client, double bar)
        {
            var inside = client - bar;
            if (whole || client != before && Math.Abs(inside - Root.Get(property)) >= 1 / RenderScaling)
                SetFollowing(property, Math.Max(0, Math.Round(inside)));
        }
    }

    // The form's components other than its root.
    private IEnumerable<ComponentInstance> Controls => View.Form.Components.Where(component => !ReferenceEquals(component, Root));

    // A Default, an Enabled or a Visible can move the default look.
    private void OnControlChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        if (e.Property.Name is nameof(P.Default) or nameof(P.Enabled) or nameof(P.Visible))
            ShowTheDefault();
    }

    // The button Enter clicks has the default look: the focused CommandButton, or else the form's default button.
    private void ShowTheDefault()
    {
        var wearer = ControlKeys.Owner(FocusManager?.GetFocusedElement()) as RDFormsCommandButton ?? ButtonFor(P.Default);
        foreach (var component in Controls.Where(component => ReferenceEquals(component.Class, ComponentClasses.CommandButton)))
        {
            if (View.ControlOf(component) is RDFormsCommandButton button)
                button.ShowAsDefault(ReferenceEquals(button, wearer));
        }
    }

    private void OnRootChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        Apply();
        if (e.Property.Name is nameof(P.Enabled) or nameof(P.Visible))
            ShowTheDefault();
        if (following)
            return;
        if (ReferenceEquals(e.Property, P.Left) || ReferenceEquals(e.Property, P.Top))
        {
            var place = (PropertyDefinition<double>)e.Property;
            Place(place, Root.Get(place) - Around(place));
        }
        if (ReferenceEquals(e.Property, P.WindowState))
            SetState((FormState)e.After!);
        if (e.Property.Name is not (nameof(P.Width) or nameof(P.Height)))
            return;
        if (normal is { } kept)
        {
            // The window takes it as it is restored, and the root has the window's size until then.
            var later = kept with { Client = null, SizeToContent = SizeToContent.WidthAndHeight };
            normal = ReferenceEquals(e.Property, P.Width) ? later with { Width = (double)e.After! } : later with { Height = (double)e.After! };
            SetFollowing((PropertyDefinition<double>)e.Property, (double)e.Before!);
            return;
        }
        // A size set from code is the window's again, after the user resized it.
        SizeToContent = SizeToContent.WidthAndHeight;
        RaiseResize();
    }

    private (PlatformState State, double Width, double Height) StateAndSize() => (state, Root.Get(P.Width), Root.Get(P.Height));

    private static bool IsSize(PropertyDefinition property) => ReferenceEquals(property, P.Width) || ReferenceEquals(property, P.Height);

    private static void CheckExtent(PropertyDefinition<double> property)
    {
        ArgumentNullException.ThrowIfNull(property);
        Dispatcher.UIThread.VerifyAccess();
        if (!CodeUnits.IsExtent(property))
            throw new ArgumentException($"{property.Name} is not a position or a size of the window.", nameof(property));
    }

    // What the window has around the root's client area, in pixels: all of it for a size, and what is left of the area or above it for a
    // place. The left, right and bottom borders are the same width, and the menu bar is above the area. A platform that can't tell the
    // frame has none: X11 before the window is shown, and headless windows. Rounded, so that one frame gives one value at any scaling.
    private double Around(PropertyDefinition property)
    {
        var frame = FrameSize is { } whole ? whole - ClientSize : default;
        double width = Math.Max(0, frame.Width), height = Math.Max(0, frame.Height);
        var around = ReferenceEquals(property, P.Left) ? width / 2
            : ReferenceEquals(property, P.Width) ? width
            : BarHeight() + (ReferenceEquals(property, P.Top) ? Math.Max(0, height - width / 2) : height);
        return Math.Round(around, 4);
    }

    // A bar not laid out since it was shown or changed, as in a window not shown yet, is measured here. Its captions are in the window's font,
    // which the theme gives the window as it is styled: Show does it, and a bar measured before that would be measured in another font.
    private double BarHeight()
    {
        if (!MenuBar.IsVisible)
            return 0;
        if (!MenuBar.IsMeasureValid)
        {
            ApplyStyling();
            MenuBar.Measure(Size.Infinity);
        }
        return MenuBar.DesiredSize.Height;
    }

    // Sets one of the four as the window's, in pixels. It is kept first: the Resize a size raises can read it.
    private void SetOuter(PropertyDefinition<double> property, double outer)
    {
        var stored = Keep(property, outer, Around(property));
        if (IsSize(property))
        {
            Root.Set(property, stored);
            return;
        }
        SetFollowing(property, stored);
        Place(property, outer);
    }

    // Keeps what the window was given, and returns what the root holds for it.
    private double Keep(PropertyDefinition<double> property, double outer, double around)
    {
        var stored = IsSize(property) ? Math.Max(0, Math.Round(outer, MidpointRounding.AwayFromZero) - around) : outer + around;
        extents[property] = new WindowExtent(outer, stored, around, BarHeight());
        return stored;
    }

    // Sets a value of the root's that follows the window, and neither moves nor sizes it.
    private void SetFollowing<T>(PropertyDefinition<T> property, T value)
    {
        var before = following;
        following = true;
        try
        {
            Root.Set(property, value);
        }
        finally
        {
            following = before;
        }
    }

    // Moves the window. Left and then Top are one place, even where the window system has not moved the window for the first yet.
    private void Place(PropertyDefinition property, double outer)
    {
        var at = asked ?? Position;
        var pixels = (int)Math.Round(Math.Clamp(outer * DesktopScaling, short.MinValue, short.MaxValue));
        asked = ReferenceEquals(property, P.Left) ? at.WithX(pixels) : at.WithY(pixels);
        Position = asked.Value;
    }

    // The window moved: the root's Left and Top follow it. A place code asked for stays as it was written.
    private void FollowPosition()
    {
        // Windows puts a minimised window at -32000, and says that it moved before it says that it is minimised.
        var at = Position;
        if (StateNow() == PlatformState.Minimized || at is { X: <= -32000, Y: <= -32000 } || asked == at)
            return;
        asked = null;
        SetFollowing(P.Left, Keep(P.Left, at.X / DesktopScaling, Around(P.Left)));
        SetFollowing(P.Top, Keep(P.Top, at.Y / DesktopScaling, Around(P.Top)));
    }

    // The frame's size, or the menu bar's, can be known only as the window is shown: the client area is worked out again from what the
    // window was given. A bar shown or hidden since then leaves the client area its size, and the window grows or shrinks. A window that is
    // minimised or maximised has none of this until it is restored.
    private void Settle()
    {
        if (normal is not null || StateNow() != PlatformState.Normal)
            return;
        var size = StateAndSize();
        foreach (var property in Extents)
        {
            var around = Around(property);
            if (!extents.TryGetValue(property, out var last) || last.Stored != Root.Get(property) || last.Around == around)
                continue;
            var bar = BarHeight();
            var toggled = ReferenceEquals(property, P.Height) && (last.Bar == 0) != (bar == 0);
            SetFollowing(property, Keep(property, toggled ? last.Outer + bar - last.Bar : last.Outer, around));
        }
        if (StateAndSize() == size)
            return;
        SizeToContent = SizeToContent.WidthAndHeight;
        // The first Show raises its own Resize.
        if (opened)
            RaiseResize();
    }

    private AlignLayout Aligned => AlignLayout.Of(View.Form);

    // The aligned boxes follow the form's size after its Resize, and raise theirs after it. They keep their places while the form is minimised.
    private void RaiseResize()
    {
        if (StateAndSize() != resizedAt)
        {
            resizedAt = StateAndSize();
            RDFormsControl.Raise(View, Events.Resize);
        }
        if (state != PlatformState.Minimized)
            Aligned.LayOut();
    }

    private void OnWindowActivated()
    {
        Program.IsInFront(this);
        if (opened)
            TakeActivation();
        else
            activatePending = true;
    }

    // The focus as VB moves it between forms: the old form's control's LostFocus, the old form's Deactivate, the new form's Activate,
    // then the new form's control's GotFocus. A form with no control to take the focus raises its own GotFocus and LostFocus.
    private void TakeActivation()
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
        TakeFocus();
    }

    // Gives the active form its focus, where neither it nor a control of it has it yet.
    private void TakeFocusIfNoneHasIt()
    {
        if (ReferenceEquals(Program.Active, this) && focused is null && !rootFocused)
            TakeFocus();
    }

    // The form's ActiveControl takes the focus again, or else the first control of the tab order, or else the root. A window that is minimised,
    // or that a host disabled behind a modal form, takes it once it is restored or enabled.
    private void TakeFocus()
    {
        if (state == PlatformState.Minimized || !IsEnabled)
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
        // The window system's focus raises it, where it moves; where it already is on the control, the window raises it.
        focused = null;
        control.Focus();
        if (focused is null)
            ((IFormFocus)this).FocusMoved(control, got: true, toNone: false);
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
    void IFormFocus.FocusMoved(Control control, bool got, bool toNone, Control? to)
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
        else if (ReferenceEquals(control, focused) && !toNone && IsActive
                 && !(to is not null && TopLevel.GetTopLevel(to) is RDFormsFormWindow other && !ReferenceEquals(other, this)))
        {
            if (to is not null && !(move is { Stage: MoveStage.Arriving } arriving && ReferenceEquals(to, arriving.To)) && !Leaves(control, to))
                return;
            focused = null;
            RDFormsControl.Raise(control, Events.LostFocus);
        }
    }

    void IFormFocus.Edited(Control control)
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
                ((IFormFocus)this).FocusMoved(to, got: true, toNone: false);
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

    // VB's UnloadMode for a close the user or the system asks for: none for a close VB has no mode for.
    private static int? UnloadModeOf(WindowCloseReason reason) => reason switch
    {
        WindowCloseReason.WindowClosing => 0,
        WindowCloseReason.OSShutdown => 2,
        WindowCloseReason.OwnerWindowClosing => 5,
        _ => null,
    };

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

    // Whether a key is the root's: none of the form's controls has the focus, or, where the root's KeyPreview is True, one that
    // raises no key events of its own does. A control that raises its own gives the root the key first itself.
    private bool KeyIsTheRoots(object? source)
    {
        if (!View.IsEffectivelyEnabled)
            return false;
        // The key's own element first: a combo's open list is in a popup, whose focus is not the window's, and whose element is the
        // combo's.
        var owner = ControlKeys.Owner(source) ?? ControlKeys.Owner(FocusManager?.GetFocusedElement());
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
        _ = PopupMenu(menu);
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
        var owner = ControlKeys.Owner(e.Source) ?? ControlKeys.Owner(FocusManager?.GetFocusedElement());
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

    private void Apply()
    {
        Title = Root.Get(P.Caption);
        CanMaximize = Root.Get(P.MaxButton);
        CanMinimize = Root.Get(P.MinButton);
        ShowInTaskbar = Root.Get(P.ShowInTaskbar);
        ShowActivated = Root.Get(P.Enabled);
        MenuBar.IsEnabled = Root.Get(P.Enabled);
        ApplyIcon();
    }

    // The window shows the root's Icon, made once for each value it takes. With none, or one the window system cannot read, it
    // shows the window system's own.
    private void ApplyIcon()
    {
        var bytes = Root.Class.Has(P.Icon) ? Root.Get(P.Icon) : null;
        if (iconMade && ReferenceEquals(bytes, iconFrom))
            return;
        iconMade = true;
        iconFrom = bytes;
        Icon = IconOf(bytes);
    }

    private static WindowIcon? IconOf(byte[]? bytes)
    {
        if (bytes is null || FormPictures.Inspect(bytes, out _) is not null)
            return null;
        try
        {
            return new WindowIcon(new MemoryStream(bytes, writable: false));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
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

    // One of the window's four values, in pixels: as it was given, what the root held for it, and what was then around the client area on
    // that side, with the menu bar's height in it.
    private readonly record struct WindowExtent(double Outer, double Stored, double Around, double Bar);

    // The root's size as the window left Normal, or as it was set since, the client size the window had with it, null where the window never had
    // it, and whether the window took the size of its content.
    private readonly record struct NormalSize(double Width, double Height, Size? Client, SizeToContent SizeToContent);
}
