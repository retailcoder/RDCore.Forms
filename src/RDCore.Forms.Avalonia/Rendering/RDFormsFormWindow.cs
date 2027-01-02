using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Dialogs;
using RDCore.Forms.Drawing;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using RDCore.SDK.Runtime;
using FormState = RDCore.Forms.Model.WindowState;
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
/// focused CommandButton, or else the button the root's <c>DefaultButtonName</c> names, and Esc the one its <c>CancelButtonName</c> names.
/// The control that has the focus raises its KeyDown first, unless it is the CommandButton Enter clicks, and a <c>KeyCode</c> of 0 clicks no
/// button; the root raises no key event. A button that is hidden or disabled takes no key, and a combo's open list keeps both keys. The button
/// Enter clicks has the default look, and no other (see <see cref="RDFormsCommandButton"/>). While it is open, the window is its root's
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
/// on the window of that program that was, before it. A window shown again after it was hidden raises Activate again, alone where no
/// other window of the program became active meanwhile. Another application, or another program's window, taking the activation and
/// giving it back raises nothing. A window whose root is disabled is shown without being activated.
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
public sealed class RDFormsFormWindow : Window, IMenuHost, IFormFrame
{
    // The form itself: what it shows, its focus, its keys and its unload. The window gives it a place, a size and a state.
    private readonly RDFormsFormInside inside;

    // Whether the window has ever been shown, and its state and the root's size when Resize was last raised.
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
    // Set from Opened until the window is hidden or closed. Windows and macOS activate a window inside its show, before Avalonia can end a
    // modal one: a handler of Activate that hides it there would leave ShowDialog waiting. Activate waits for Opened, at every show.
    private bool shown;
    // The window system told the activation inside the show, before Opened.
    private bool activatedInShow;
    private WaitingPost? waitingActivation;
    // Set while the window's size goes to the root, so that the two values raise one Resize.
    private bool following;
    // The client size the window system last reported, within the window's limits.
    private Size clientAt;
    // The root's Icon the window's icon was made from, once it was made.
    private byte[]? iconFrom;
    private bool iconMade;

    // What each of the values that a program reads as the window's was last given as such.
    private readonly Dictionary<PropertyDefinition, WindowExtent> extents = [];
    // The frame it last had as neither minimised nor maximised: the one its limits are measured with.
    private Size? normalFrame;
    // Where code last asked for the window, in the screen's pixels, until the window is seen elsewhere: X11 moves it later.
    private PixelPoint? asked;
    // The platform has told the frame's size since the window was shown.
    private bool frameKnown;

    /// <summary>
    /// Creates a window that shows a form.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="letCoercion">
    /// Converts the values the program gives the form's members, such as the argument of a method or a list's cell, by the rules and the regional settings of the
    /// program: a form has none of its own.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="letCoercion"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The root of <paramref name="form"/> is not a <see cref="ComponentClasses.Form"/>.</exception>
    /// <remarks>
    /// Its file lists show the machine's file system, from the process's current directory.
    /// </remarks>
    public RDFormsFormWindow(FormDefinition form, ILetCoercion letCoercion)
        : this(form, letCoercion, new FileSystem())
    {
    }

    /// <summary>
    /// Creates a window that shows a form, with the file system its file lists show.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="letCoercion">
    /// Converts the values the program gives the form's members, such as the argument of a method or a list's cell, by the rules and the regional settings of the
    /// program: a form has none of its own.
    /// </param>
    /// <param name="fileSystem">The file system the form's file lists show, from its current directory.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="form"/>, <paramref name="letCoercion"/> or <paramref name="fileSystem"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">The root of <paramref name="form"/> is not a <see cref="ComponentClasses.Form"/>.</exception>
    public RDFormsFormWindow(FormDefinition form, ILetCoercion letCoercion, IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(letCoercion);
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (!ReferenceEquals(form.Root.Class, ComponentClasses.Form))
            throw new ArgumentException($"The form's root is a {form.Root.Class.TypeName}, not an RDForms.Form.", nameof(form));
        form.Root.LetCoercion = letCoercion;
        inside = new RDFormsFormInside(this, form, fileSystem);
        Content = inside;
        RequestedThemeVariant = View.Variant;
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
        inside.ListenTo(this);
        // A document's size is read as it is written.
        foreach (var size in Sizes.Where(size => Limited(size) != Root.Get(size)))
            Root.Set(size, Limited(size));
        Apply();
        SetState(form.Root.Get(P.WindowState));
        // A form loaded and not shown raises Resize as its size changes, as VB6's does.
        resizedAt = StateAndSize();
        Root.PropertyChanged += OnRootChanged;
        if (Layout is null)
            return;
        View.IsResizeDue = () => StateAndSize() != resizedAt;
        LimitTheWindow();
        // Its limits are the client area's, and the bar is over that.
        MenuBar.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty || e.Property == BoundsProperty)
                LimitTheWindow();
        };
    }

    /// <summary>
    /// The form's client area.
    /// </summary>
    public RDFormsFormView View => inside.View;

    /// <summary>
    /// The program the form is one of, whose windows share one active form: Activate, Deactivate, and the GotFocus and LostFocus that come with them, follow
    /// the activation among that program's windows only.
    /// </summary>
    /// <remarks>
    /// <see cref="RDFormsProgram.Default"/> unless it is set as the window is made: every window given none is of the one program.
    /// </remarks>
    public RDFormsProgram Program
    {
        get => inside.Program;
        init => inside.Program = value;
    }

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
    public ScrollViewer Scroller => inside.Scroller;

    /// <summary>
    /// The form's menu bar, above its client area: hidden while none of the bar's items is visible.
    /// </summary>
    public RDFormsMenuBar MenuBar => inside.MenuBar;

    /// <summary>
    /// Whether the window keeps the system's theme: RD-VBA's <c>App.KeepSystemTheme</c>, which the host gives each window it makes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A form that has a <c>Theme</c> ignores it: every form in the format 2026.1, and any other form whose <c>Theme</c> is set. Its window is in
    /// the variant its <c>Theme</c> names, and for <see cref="FormTheme.System"/> in the application's, which it follows as it changes.
    /// </para>
    /// <para>
    /// For any other form, <see langword="false"/>, the default, shows it in the light theme variant whatever the application's theme, as VB6 shows a
    /// form in Windows' light colours, and <see langword="true"/> in the application's theme variant.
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
            View.KeepSystemTheme = value;
            RequestedThemeVariant = View.Variant;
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
        FormMenuItem? boldItem = null) =>
        inside.PopupMenuAsync(menu, x, y, alignment, boldItem);

    /// <summary>
    /// The menu <see cref="PopupMenu"/> last popped up, while it is open: <see langword="null"/> once it has closed.
    /// </summary>
    public ContextMenu? PoppedUpMenu => inside.PoppedUpMenu;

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
    public Action<int>? UnloadRequestHandler
    {
        get => inside.UnloadRequestHandler;
        set => inside.UnloadRequestHandler = value;
    }

    /// <summary>
    /// Unloads the form as VB's <c>Unload</c> statement does: raises the root's QueryUnload, with an <c>UnloadMode</c> of 1, then its
    /// Unload, and closes the window unless a handler set <c>Cancel</c>.
    /// </summary>
    /// <returns>
    /// Whether the form unloaded: <see langword="false"/> where a handler cancelled, and where it is called from the root's own
    /// QueryUnload or Unload, which does nothing.
    /// </returns>
    public bool Unload() => inside.Unload();

    /// <summary>
    /// The form's <c>Left</c>, <c>Top</c>, <c>Width</c> or <c>Height</c>, or one of its limits, as a program's code reads it: the whole
    /// window's, with its title bar, borders and menu bar. Call it on the UI thread.
    /// </summary>
    /// <param name="property">The property: one that <see cref="CodeUnits.IsExtent"/> names.</param>
    /// <param name="unit">The code's unit.</param>
    /// <returns>The value, in the code's unit: the value set, as it was written, while the window still has it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="property"/> is none of them.</exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <remarks>
    /// The root holds the client area's position and size. The window's differ from them by its frame and its menu bar, while the bar is
    /// shown. A platform can leave the frame's size unknown until the window is shown, as X11 does: the frame then counts for none. A
    /// minimised window reads 160 by 28 pixels, at -32000 across and down, on every platform: VB6's values. A limit reads the same while the
    /// window is minimised or maximised, and 0 where there is none.
    /// </remarks>
    public double ExtentOf(PropertyDefinition<double> property, CodeUnit unit) => inside.ExtentOf(property, unit);

    /// <summary>
    /// Sets the form's <c>Left</c>, <c>Top</c>, <c>Width</c> or <c>Height</c>, or one of its limits, as a program's code does: moves or sizes
    /// the whole window, shown or not. Call it on the UI thread.
    /// </summary>
    /// <param name="property">The property: one that <see cref="CodeUnits.IsExtent"/> names.</param>
    /// <param name="value">The value, in the code's unit.</param>
    /// <param name="unit">The code's unit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="property"/> is none of them.</exception>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread.</exception>
    /// <exception cref="FormErrorException">
    /// The window is minimised or maximised, and <paramref name="property"/> is not a limit: 384. A limit is negative: 380. Nothing changes.
    /// </exception>
    /// <remarks>
    /// The root takes the client area's value. A size is rounded to a whole number of pixels, and the client area has what the frame and the
    /// menu bar leave of it, as measured with VB6; a change of it raises the root's Resize inside the call. A size past one of the form's limits
    /// is the limit, and a limit that the form's size is past gives the form that size. The window system has the last
    /// word on the place: under X11, the window manager can put the window elsewhere, and <see cref="ExtentOf"/> then reads where it is.
    /// </remarks>
    public void SetExtent(PropertyDefinition<double> property, double value, CodeUnit unit) =>
        inside.SetExtent(property, value, unit);

    /// <summary>
    /// The component whose control has the focus on the form, or had it last: VB's <c>ActiveControl</c>. <see langword="null"/> where
    /// none of the form's controls has had the focus, or the one that had it is no longer on the form.
    /// </summary>
    /// <remarks>
    /// A <c>SetFocus</c> call names its control here at once, before the focus moves. For a control inside a Frame it is the control, not
    /// the Frame that holds it: a Frame's <c>Validate</c> handler reads the field the focus is leaving. For a control of a placed
    /// UserControl, it is the UserControl.
    /// </remarks>
    public ComponentInstance? ActiveControl => inside.ActiveControl;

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
    /// <c>ZOrder</c> brings a control to the front of its container's controls, for a <c>Position</c> of 0 or none, and sends it to the
    /// back for 1. A container takes its controls with it. On a form in a format before 2026.1, a windowless control stays under every windowed
    /// one. The position is an
    /// Integer, rounded half to even: another number is error 5, and a string that is not a number, or Null, is error 13.
    /// </para>
    /// <para>
    /// The root's <c>ZOrder</c> takes the same positions, and moves the window in front of the program's other shown forms or behind them. It
    /// activates no form and raises nothing, and does nothing to a form that is not shown.
    /// </para>
    /// <para>
    /// <c>ActiveControl</c> and <c>Parent</c> are objects (<see cref="FormValue.FromObject"/>): a <see cref="ComponentInstance"/>, or
    /// <c>Nothing</c> where <see cref="ActiveControl"/> is <see langword="null"/>. A Frame's and a page's <c>ActiveControl</c> is the form's where
    /// it is in them, or else <c>Nothing</c>. <c>Parent</c> is what holds the component directly, its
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
    /// <see cref="RDFormsListBox.SelectedValue"/> and <see cref="RDFormsComboBox.SelectedValue"/>). <c>ItemsSource</c>, an RD-VBA addition, is an
    /// object too: an array of <see cref="FormValue"/> of two dimensions, its rows, then the cells of each, or <c>Empty</c> for no rows. Assigned, it
    /// replaces every item: <c>Nothing</c> and <c>Empty</c> leave none, any other value is error 380, and a cell that is an object or an array is error 13.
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
    /// A MultiPage's <c>Pages</c> is an object, its <see cref="Pages"/>, and its <c>SelectedItem</c> the page at its <c>SelectedIndex</c>, a
    /// <see cref="ComponentInstance"/>, or <c>Nothing</c>. A page's <c>Index</c> is a Long, and an assignment moves the page: error 380 for an index no
    /// page has. A Frame's and a page's <c>Controls</c> is an object, their <see cref="ContainerControls"/>.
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
    public FormValue Invoke(ComponentInstance component, MethodDefinition method, IReadOnlyList<FormValue?> arguments, CodeUnit unit = CodeUnit.Pixel) =>
        inside.Invoke(component, method, arguments, unit);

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
    public void InvokeItem(ComponentInstance component, ComponentItem item, ItemMember member) =>
        inside.InvokeItem(component, item, member);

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
    public Task<bool> ShowCommonDialogAsync(ComponentInstance dialog, MethodDefinition method, IReadOnlyList<FormValue?> arguments) =>
        inside.ShowCommonDialogAsync(dialog, method, arguments);

    // Stands for the system's file dialog in the tests.
    internal Func<FileRequest, Task<FileAnswer?>>? PickFile
    {
        get => inside.PickFile;
        set => inside.PickFile = value;
    }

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
    /// TabStrip's <c>SelectedItem</c>, a MultiPage's <c>Pages</c> and <c>SelectedItem</c>, <c>Controls</c>, <c>ActiveControl</c>, <c>Parent</c> and <c>FileTitle</c> are 383 whatever the value.
    /// </exception>
    public void Assign(ComponentInstance component, MethodDefinition property, IReadOnlyList<FormValue?> arguments, FormValue value) =>
        inside.Assign(component, property, arguments, value);

    // It follows its root from its creation until it is closed, so that a closed window holds no handler of its root's.
    /// <inheritdoc/>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        // A host's own handler of Opened can have closed it, or hidden it.
        if (IsClosed)
            return;
        shown = IsVisible;
        MenuHosts.Register(this);
        FocusFrame.Follow(this, inside);
        Root.PropertyChanged -= OnRootChanged;
        Root.PropertyChanged += OnRootChanged;
        inside.FollowControls();
        Apply();
        inside.ShowTheDefault();
        // While it is open, the window lays out the aligned boxes after it raises the form's Resize.
        Aligned.FollowsTheForm = false;
        frameKnown = FrameSize is not null;
        clientAt = ClientSize;
        Settle();
        FollowPosition();
        Program.IsInFront(this);
        // Its state can have been set while it was hidden.
        if (opened)
            FollowWindow();
        else
            RaiseFirstResize();
        var activated = activatedInShow;
        activatedInShow = false;
        if (activated)
            TakeActivationWhileActive();
        // X11 tells the activation later, or not at all for a window hidden and shown again at once, which it had active all along. What is on
        // its way comes first, and a form that has raised its Activate by then raises no other.
        else
            waitingActivation = WaitingPost.Background(TakeActivationWhileActive);
    }

    // A handler called since the window was activated can have hidden it, or activated another one.
    private void TakeActivationWhileActive()
    {
        if (shown && IsActive)
            inside.TakeActivation();
    }

    private void RaiseFirstResize()
    {
        TakeState();
        opened = true;
        resizedAt = StateAndSize();
        View.RaiseResize();
        // The first Show raises each aligned box's Resize after the form's, the top and bottom ones first: each box whose class has VB's
        // Resize. A placed UserControl's class has only the events its code declares, and the platform raises none of them, Resize included.
        var docked = (Layout is null ? Aligned.Docked : Root.Contents.Where(control => FormLayout.EdgeOf(control) != DockSide.None))
            .Where(box => box.Get(P.Visible) && box.Class.Events.Any(e => ReferenceEquals(e, Events.Resize))).ToArray();
        foreach (var box in docked.Where(box => FormLayout.EdgeOf(box) is DockSide.Top or DockSide.Bottom)
                     .Concat(docked.Where(box => FormLayout.EdgeOf(box) is DockSide.Left or DockSide.Right)))
        {
            if (View.ControlOf(box) is RDFormsPictureBox picture)
                picture.RaiseResize();
            else if (View.ControlOf(box) is { } control)
                RDFormsControl.Raise(control, Events.Resize);
        }
        View.RaiseHeldResizes();
    }

    /// <inheritdoc/>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // Close from code raises nothing. The user's close is refused while QueryUnload and Unload run.
        if (inside.IsUnloading)
            e.Cancel |= !e.IsProgrammatic;
        else if (!e.IsProgrammatic && UnloadModeOf(e.CloseReason) is { } mode && !inside.UnloadsAsAsked(mode))
            e.Cancel = true;
        base.OnClosing(e);
    }

    // Whether it has closed, for good: nothing that comes later puts it in a list or an event again.
    internal bool IsClosed => inside.IsClosed;

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        inside.Closed();
        waitingActivation?.LetGo();
        Root.PropertyChanged -= OnRootChanged;
        Aligned.FollowsTheForm = true;
        MenuHosts.Unregister(this);
        ProgressDrawing.Forget(this);
        Program.IsClosed(this);
        base.OnClosed(e);
    }

    /// <inheritdoc/>
    protected override void OnResized(WindowResizedEventArgs e)
    {
        var before = clientAt;
        // A window system can give a window more than its largest size. Avalonia lays it out within its limits and tells that size later: the form takes it
        // now, and raises one Resize.
        clientAt = new Size(Math.Max(MinWidth, Math.Min(MaxWidth, e.ClientSize.Width)), Math.Max(MinHeight, Math.Min(MaxHeight, e.ClientSize.Height)));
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
        if (change.Property == IsVisibleProperty && !IsVisible)
            shown = false;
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
                    inside.TakeFocusIfNoneHasIt();
            }, DispatcherPriority.Send);
        }
        if (change.Property == WindowStateProperty)
            PostFollow();
        // Windows shows a window again in the state code last set, and not the one the user gave it since.
        else if (change.Property == IsVisibleProperty && opened && !IsVisible)
        {
            inside.Hidden();
            WindowState = StateNow();
        }
    }

    // The window's state, and the root's size with it.
    //
    // The window system tells a new state and a new size one after the other, in an order of its own. The form follows both at once, in
    // FollowWindow: one Resize is raised, and its handler reads the new state and the new size.

    // The state of the window now. Full screen, which macOS has, is the form's Maximized.
    private PlatformState StateNow() => WindowState == PlatformState.FullScreen ? PlatformState.Maximized : WindowState;

    private bool IsOnX11 => TryGetPlatformHandle()?.HandleDescriptor == "XID";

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
            inside.TakeFocusIfNoneHasIt();
    }

    // The root takes the window's state and size, and raises nothing.
    private void TakeState() => Together(TakeStateAndSize);

    private void TakeStateAndSize()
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
        // Its limits can have changed meanwhile.
        double width = FormLimits.Within(Root, P.Width, kept.Width), height = FormLimits.Within(Root, P.Height, kept.Height);
        if ((width, height) != (kept.Width, kept.Height))
            kept = new NormalSize(width, height, null, SizeToContent.WidthAndHeight);
        SetFollowing(P.Width, kept.Width);
        SetFollowing(P.Height, kept.Height);
        // The window can come back at another size, as one snapped from maximised does. X11 can tell its size after its state: the root's is right.
        if (kept.Client is { } client && !IsOnX11)
            FollowSize(client, whole: false);
        if (Root.Get(P.Width) == kept.Width && Root.Get(P.Height) == kept.Height)
            SizeToContent = kept.SizeToContent;
        // A maximised window's frame can be another one. The Resize that follows reads the size that comes of it.
        SettleExtents();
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

    private void OnRootChanged(object? sender, ComponentPropertyChangedEventArgs e)
    {
        Apply();
        if (e.Property.Name is nameof(P.Enabled) or nameof(P.Visible))
            inside.ShowTheDefault();
        // Reached by a window that was never shown, whose view does not follow the root yet.
        if (e.Property.Name is nameof(P.Theme))
        {
            View.ShowTheme();
            RequestedThemeVariant = View.Variant;
        }
        if (following)
            return;
        if (ReferenceEquals(e.Property, P.Left) || ReferenceEquals(e.Property, P.Top))
        {
            var place = (PropertyDefinition<double>)e.Property;
            Place(place, Root.Get(place) - Around(place));
        }
        if (ReferenceEquals(e.Property, P.WindowState))
            SetState((FormState)e.After!);
        if (FormLimits.IsLimit(e.Property))
            TakeLimits();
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

    private static readonly PropertyDefinition<double>[] Sizes = [P.Width, P.Height];

    // A size, or the limit of one: the window's is the root's with what is around it.
    private static bool IsLength(PropertyDefinition property) => IsSize(property) || FormLimits.IsLimit(property);

    private static bool IsAcross(PropertyDefinition length) =>
        ReferenceEquals(length, P.Width) || FormLimits.IsLimit(length) && ReferenceEquals(FormLimits.SizeOf(length), P.Width);

    // The root's size within its limits.
    private double Limited(PropertyDefinition<double> size) => FormLimits.Within(Root, size, Root.Get(size));

    // A limit of the root's changed: the form takes a size within it, and raises Resize if that is another one. One that is minimised or maximised does as it
    // is restored.
    private void TakeLimits()
    {
        if (normal is not null)
            return;
        foreach (var size in Sizes.Where(size => Limited(size) != Root.Get(size)))
            SetOuter(size, Limited(size) + Around(size));
        LimitTheWindow();
    }

    // The window system stops the user at the root's limits, and maximises the window no further. A minimised or maximised window takes new ones as it is
    // restored: Avalonia would resize it at once, and on Windows that changes the size it is restored to.
    private void LimitTheWindow()
    {
        if (normal is not null)
            return;
        var (across, down) = (FormLimits.Of(Root, P.Width), FormLimits.Of(Root, P.Height));
        (MinWidth, MaxWidth) = (across.Min, across.Max);
        var bar = down == (0, double.PositiveInfinity) ? 0 : BarHeight();
        (MinHeight, MaxHeight) = (down.Min == 0 ? 0 : down.Min + bar, down.Max + bar);
    }

    private static bool IsSize(PropertyDefinition property) => ReferenceEquals(property, P.Width) || ReferenceEquals(property, P.Height);

    // What the window has around the root's client area, in pixels: all of it for a size, and what is left of the area or above it for a
    // place. The left, right and bottom borders are the same width, and the menu bar is above the area. A platform that can't tell the
    // frame has none: X11 before the window is shown, and headless windows. Rounded, so that one frame gives one value at any scaling.
    private double Around(PropertyDefinition property)
    {
        var frame = FrameSize is { } whole ? whole - ClientSize : default;
        if (normal is null && StateNow() == PlatformState.Normal)
            normalFrame = frame;
        if (FormLimits.IsLimit(property))
        {
            property = FormLimits.SizeOf(property);
            frame = normalFrame ?? frame;
        }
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
        // The height a program reads is in whole pixels.
        return Layout is null ? MenuBar.DesiredSize.Height : Math.Round(MenuBar.DesiredSize.Height);
    }

    double IFormFrame.ExtentOf(PropertyDefinition<double> property)
    {
        var isLimit = FormLimits.IsLimit(property);
        if (state == PlatformState.Minimized && !isLimit)
            return ReferenceEquals(property, P.Width) ? 160 : ReferenceEquals(property, P.Height) ? 28 : -32000;
        var stored = Root.Get(property);
        // No limit.
        if (isLimit && stored == 0)
            return 0;
        var around = Around(property);
        // A menu bar that appears moves the client area down, not the window.
        return extents.TryGetValue(property, out var last) && last.Stored == stored && (!IsLength(property) || last.Around == around)
            ? last.Outer
            : IsLength(property) ? stored + around : stored - around;
    }

    void IFormFrame.SetExtent(PropertyDefinition<double> property, double outer) => SetOuter(property, outer);

    void IFormFrame.Move(IReadOnlyList<(PropertyDefinition<double> Property, double Outer)> moves)
    {
        following = true;
        try
        {
            Together(() =>
            {
                foreach (var (property, outer) in moves)
                    SetOuter(property, outer);
            });
        }
        finally
        {
            following = false;
        }
        if (moves.Count > 2)
        {
            SizeToContent = SizeToContent.WidthAndHeight;
            RaiseResize();
        }
    }

    void IFormFrame.ZOrder(bool toFront) => Program.ZOrder(this, toFront);

    // Sets one of them as the window's, in pixels. It is kept first: the Resize a size raises can read it.
    private void SetOuter(PropertyDefinition<double> property, double outer)
    {
        if (FormLimits.IsLimit(property) && !(outer >= 0 && double.IsFinite(outer)))
            throw new FormErrorException(FormError.InvalidPropertyValue);
        var around = Around(property);
        var stored = Keep(property, outer, around);
        if (IsLength(property))
        {
            var given = extents[property];
            Root.Set(property, stored);
            // A limit gave the form another size: that is the one the window was given, unless a handler gave it one since.
            if (IsSize(property) && normal is null && extents[property] == given && Root.Get(property) is var taken && taken != stored)
                extents[property] = given with { Outer = taken + around, Stored = taken };
            return;
        }
        SetFollowing(property, stored);
        Place(property, outer);
    }

    // Keeps what the window was given, and returns what the root holds for it.
    private double Keep(PropertyDefinition<double> property, double outer, double around)
    {
        var stored = !IsLength(property) ? outer + around
            : FormLimits.IsLimit(property) && outer == 0 ? 0
            // A limit smaller than the frame is one all the same.
            : Math.Max(IsSize(property) ? 0 : 1, Math.Round(outer, MidpointRounding.AwayFromZero) - around);
        extents[property] = new WindowExtent(outer, stored, around, BarHeight());
        return stored;
    }

    // Sets a value of the root's that follows the window, and neither moves nor sizes it. A size the window has is the root's, past its limits too.
    private void SetFollowing<T>(PropertyDefinition<T> property, T value)
    {
        var before = following;
        following = true;
        try
        {
            if (IsSize(property))
                Root.Place(property, value);
            else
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
        // The first Show raises its own Resize.
        if (SettleExtents() && opened)
            RaiseResize();
    }

    // Whether the root has another size now. It raises nothing: the layout can be waiting for the rest of a change.
    private bool SettleExtents()
    {
        if (normal is not null || StateNow() != PlatformState.Normal)
            return false;
        var size = StateAndSize();
        Together(() =>
        {
            // The limits first: the sizes are kept within them.
            foreach (var property in FormLimits.All.Concat(RDFormsFormInside.Extents))
            {
                var around = Around(property);
                if (!extents.TryGetValue(property, out var last) || last.Stored != Root.Get(property) || last.Around == around)
                    continue;
                var bar = BarHeight();
                var toggled = IsLength(property) && !IsAcross(property) && (last.Bar == 0) != (bar == 0);
                // No limit is none, whatever the frame.
                if (FormLimits.IsLimit(property) && last.Outer == 0)
                    continue;
                var stored = Keep(property, toggled ? last.Outer + bar - last.Bar : last.Outer, around);
                SetFollowing(property, IsSize(property) ? FormLimits.Within(Root, property, stored) : stored);
            }
        });
        if (Layout is not null)
            LimitTheWindow();
        if (StateAndSize() == size)
            return false;
        SizeToContent = SizeToContent.WidthAndHeight;
        return true;
    }

    private AlignLayout Aligned => AlignLayout.Of(View.Form);

    private FormLayout? Layout => FormLayout.Of(View.Form);

    // Changes the root's state and size, and lays the form out once.
    private void Together(Action change)
    {
        if (Layout is { } layout)
            layout.Together(change);
        else
            change();
    }

    // The aligned boxes follow the form's size after its Resize, and raise theirs after it. They keep their places while the form is minimised. A form that has
    // a FormLayout is laid out by now.
    private void RaiseResize()
    {
        if (StateAndSize() != resizedAt)
        {
            resizedAt = StateAndSize();
            View.RaiseResize();
        }
        View.RaiseHeldResizes();
        if (state != PlatformState.Minimized)
            Aligned.LayOut();
    }

    RDFormsFormInside IFormFrame.Inside => inside;

    FormState IFormFrame.State => (FormState)(int)state;

    private void OnWindowActivated()
    {
        Program.IsInFront(this);
        if (shown)
            inside.TakeActivation();
        else
            activatedInShow = IsVisible;
    }

    // VB's UnloadMode for a close the user or the system asks for: none for a close VB has no mode for.
    private static int? UnloadModeOf(WindowCloseReason reason) => reason switch
    {
        WindowCloseReason.WindowClosing => 0,
        WindowCloseReason.OSShutdown => 2,
        WindowCloseReason.OwnerWindowClosing => 5,
        _ => null,
    };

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

    // One of the window's values, in pixels: as it was given, what the root held for it, and what was then around the client area on
    // that side, with the menu bar's height in it.
    private readonly record struct WindowExtent(double Outer, double Stored, double Around, double Bar);

    // The root's size as the window left Normal, or as it was set since, the client size the window had with it, null where the window never had
    // it, and whether the window took the size of its content.
    private readonly record struct NormalSize(double Width, double Height, Size? Client, SizeToContent SizeToContent);
}
