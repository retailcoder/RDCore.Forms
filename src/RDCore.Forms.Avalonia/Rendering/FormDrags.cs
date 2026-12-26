using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using DataObject = RDCore.Forms.Model.DataObject;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

// The drags the components of a form's view start, by their DragMode or their StartDrag. The outermost view starts those of the views of the
// UserControls placed on it too: the press is anywhere in it.
internal sealed class FormDrags
{
    // How far, in pixels across or down, the pointer moves from the press before an automatic drag starts. A shorter move is a click.
    private const double Threshold = 4;

    private readonly RDFormsFormView view;

    // The last press on the view, until a drag starts from it: a press starts one at most.
    private PointerPressedEventArgs? press;

    // The control whose DragMode makes a drag of the press, once the pointer has moved far enough.
    private Control? automatic;

    // The control to drag once no handler of the form runs.
    private Control? requested;

    // The button whose press became a drag of a form of the process, until it is pressed again. UI thread only.
    private static MouseButton? dragged;

    // On the way down from any window, before every other handler. A release goes to what is under the pointer once a drag took the pointer from the
    // control pressed, so to another form's control too. Handled, Avalonia's own controls do nothing with it.
    static FormDrags()
    {
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (e.Properties.PointerUpdateKind.GetMouseButton() == dragged)
                dragged = null;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.PointerReleasedEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (IsDragged(e))
                e.Handled = true;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    // Whether a release, or a move with the button held, belongs to a press that became a drag: it is no MouseUp and no click, and selects nothing. The
    // drag took the release of a drop, but one that Esc ended leaves the button down. Every handler that takes handled releases asks this.
    public static bool IsDragged(PointerEventArgs e) => dragged is { } button
        && (e.Properties.PointerUpdateKind.GetMouseButton() == button || e.Properties.PointerUpdateKind == PointerUpdateKind.Other);

    public FormDrags(RDFormsFormView view)
    {
        this.view = view;
        view.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        view.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    // What drags in the window system, and answers what the drop did: Avalonia's, which on Windows returns once the drag is over.
    internal Func<PointerPressedEventArgs, IDataTransfer, DragDropEffects, Task<DragDropEffects>> Run { get; set; } = DragDrop.DoDragDropAsync;

    // StartDrag. The drag never starts in the call: a handler would be left half done under it, for as long as it lasts on Windows.
    public void Request(Control control)
    {
        requested = control;
        Schedule();
    }

    // The form unloaded, or lost its sink: its drag is over for the program, whatever the user does with the pointer after that.
    public void End()
    {
        if (FormDrag.Current is { } drag && ReferenceEquals(drag.View, view))
            drag.End(DropEffect.None);
    }

    // The window closed. Where its form was not unloaded, as by VB's End, the component dragged hears nothing.
    public void Forget()
    {
        press = null;
        automatic = null;
        requested = null;
        if (FormDrag.Current is { } drag && ReferenceEquals(drag.View, view))
            drag.IsOver = true;
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (view.FindAncestorOfType<RDFormsFormView>() is not null)
            return;
        FormDrag.ForgetOver();
        press = e;
        requested = null;
        automatic = Draggable(e);
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (automatic is not { } control || press is not { } held)
            return;
        if (!e.GetCurrentPoint(view).Properties.IsLeftButtonPressed)
        {
            automatic = null;
            return;
        }
        var moved = e.GetPosition(view) - held.GetPosition(view);
        if (Math.Abs(moved.X) < Threshold && Math.Abs(moved.Y) < Threshold)
            return;
        automatic = null;
        Request(control);
    }

    // The innermost control under a press of the left button, where its DragMode is Automatic: none for a press in a combo's open list or on a
    // scroll bar of the control, for a press on a TextBox that is not on its selected text, and for one on a list that is not on an item.
    private Control? Draggable(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(view).Properties.IsLeftButtonPressed || e.Source is not Visual source || !Shows(source)
            || ControlKeys.Owner(source) is not { } control || !IsAutomatic(control))
            return null;
        if (source.FindAncestorOfType<ScrollBar>(includeSelf: true) is { } bar && control.IsVisualAncestorOf(bar))
            return null;
        return control switch
        {
            RDFormsTextBox box when !box.IsPressOnDraggedText(e) => null,
            ListBox list when ListClicks.IndexAt(list, source) < 0 => null,
            _ => control,
        };
    }

    // The text a control's drag carries before its DragStart: a TextBox's selected text and a list's selected items, where the DragMode is Automatic.
    private static string TextOf(Control control) => control switch
    {
        RDFormsTextBox box => box.DraggedText,
        ListBox list when IsAutomatic(list) => ListClicks.SelectedText(list),
        _ => "",
    };

    // Whether the view has the visual in it: a popup's is in its own window, and one removed is in none.
    private bool Shows(Visual visual) => ReferenceEquals(visual, view) || view.IsVisualAncestorOf(visual);

    // A placed UserControl's DragMode is its extender's, and starts nothing.
    public static bool IsAutomatic(Control control) => RDFormsControl.GetInstance(control) is { } component
        && component.Class.Methods.Contains(Methods.StartDrag) && component.Get(P.DragMode) == DragMode.Automatic;

    // Starts the drag asked for once the form's handlers have returned, the outermost included, and the window system's event with them.
    private void Schedule()
    {
        if (RDFormsControl.GetEventSink(view) is { } sink)
            RDFormsControl.AfterHandlers(sink, () => Dispatcher.UIThread.Post(Start));
    }

    private void Start()
    {
        if (requested is not { } control)
            return;
        // A handler that calls DoEvents runs this job inside it.
        if (RDFormsControl.GetEventSink(view) is { } running && RDFormsControl.IsInHandler(running))
        {
            Schedule();
            return;
        }
        requested = null;
        // A Shift press on a multi-select list selects its range at the release, which a drag does not have.
        (control as IMultiSelectList)?.Multi?.Release();
        if (press is not { } held || !IsHeld(held) || FormDrag.Current is not null || !Shows(control)
            || RDFormsControl.GetInstance(control) is not { } source || RDFormsControl.GetEventSink(control) is not { } sink)
            return;
        press = null;
        automatic = null;
        Drag(control, held, new FormDrag(view, source, sink));
    }

    // It returns nothing to wait for, so that an exception of a handler reaches the dispatcher, as from any other event.
#pragma warning disable VSTHRD100
    private async void Drag(Control control, PointerPressedEventArgs held, FormDrag drag)
#pragma warning restore VSTHRD100
    {
        FormDrag.Current = drag;
        try
        {
            if (TextOf(control) is { Length: > 0 } text)
                drag.Data.SetText(text);
            FormValue[] arguments = [FormValue.FromObject(drag.Data), FormValue.FromLong((int)DropEffect.CopyOrMove), FormValue.FromBoolean(false)];
            RDFormsControl.RaiseTo(drag.Sink, drag.Source, Events.DragStart, arguments);
            if (ControlEvents.Cancelled(arguments, 2))
                return;

            // The handler can have unloaded, hidden or disabled the form, or the user released the button while it ran.
            var starts = !drag.IsOver && IsHeld(held) && IsUsable;
            // The press is a drag from here, also where the window system's does not start. The window system's takes the pointer from the control too.
            dragged = held.Properties.PointerUpdateKind.GetMouseButton();
            held.Pointer.Capture(null);
            var effect = DropEffect.None;
            try
            {
                if (starts)
                    effect = (DropEffect)await Run(held, Carried(drag.Data), (DragDropEffects)arguments[1].AsLong() & CopyOrMove) & DropEffect.CopyOrMove;
            }
            finally
            {
                drag.End(effect);
            }
        }
        finally
        {
            if (ReferenceEquals(FormDrag.Current, drag))
                FormDrag.Current = null;
        }
    }

    private const DragDropEffects CopyOrMove = DragDropEffects.Copy | DragDropEffects.Move;

    // The form is one the user can drag from. Hiding or disabling a window leaves it the pointer it has.
    private bool IsUsable => view is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true };

    // The button is still down: Avalonia gives a press the pointer, and takes it back as the button is released.
    private static bool IsHeld(PointerPressedEventArgs press) =>
        press.Pointer.Captured is not null && press.Source is Visual pressed && TopLevel.GetTopLevel(pressed) is not null;

    // A format of its own, for a drag that carries no text: one inside the program, whose DragOver has the DataObject itself.
    private static readonly DataFormat<DataObject> InProcess = DataFormat.CreateInProcessFormat<DataObject>("RDCore.Forms.DataObject");

    // What other programs are given: the text.
    private static DataTransfer Carried(DataObject data)
    {
        var item = DataTransferItem.Create(InProcess, data);
        if (data.GetText() is { } text)
            item.SetText(text);
        var carried = new DataTransfer();
        carried.Add(item);
        return carried;
    }
}

// A drag of a component of one of the process's forms: there is one pointer, so there is one at a time.
internal sealed class FormDrag(RDFormsFormView view, ComponentInstance source, IComponentEventSink sink)
{
    private readonly RDFormsProgram? program = ProgramOf(view);

    // The drag the window system has now, over or not for the program. UI thread only.
    public static FormDrag? Current { get; set; }

    public RDFormsFormView View { get; } = view;

    public ComponentInstance Source { get; } = source;

    // The sink as the drag started: the component hears its DragEnd where it was removed from its form meanwhile.
    public IComponentEventSink Sink { get; } = sink;

    public DataObject Data { get; } = new();

    // Whether the component heard its DragEnd, or never is to: nothing takes the drag any more.
    public bool IsOver { get; set; }

    // The drag over a view, where a form of the view's own program started it: another program's forms take it as any other program's.
    public static FormDrag? Over(RDFormsFormView view) => Current is { } drag && ReferenceEquals(drag.program, ProgramOf(view)) ? drag : null;

    // A window that closes under its drag can leave the window system's without an end. A new press says there is none.
    public static void ForgetOver()
    {
        if (Current is { IsOver: true })
            Current = null;
    }

    public void End(DropEffect effect)
    {
        if (IsOver)
            return;
        IsOver = true;
        FormDrops.LeaveNow();
        RDFormsControl.RaiseTo(Sink, Source, Events.DragEnd, FormValue.FromLong((int)effect));
    }

    private static RDFormsProgram? ProgramOf(RDFormsFormView view) => (TopLevel.GetTopLevel(view) as RDFormsFormWindow)?.Program;
}
