using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using DataObject = RDCore.Forms.Model.DataObject;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

// What the user drags over a form's view, from another program or from one of this program's forms (FormDrag), as the DragOver and DragDrop of its
// components. The outermost view hears the drags over the views of the UserControls placed on it too: a form that has the drag keeps it over a
// UserControl where nothing takes drops.
internal sealed class FormDrops
{
    private readonly RDFormsFormView view;

    // The control whose component has the drag, the coordinates and Shift of its last event, and what a drop on it would do.
    private Control? target;
    private (float X, float Y, short Shift) at;
    private DropEffect effect;

    // The drag's data: the one its DragStart had, or a copy of another program's, made as the first event needs it. One object for the whole drag.
    private DataObject? data;

    // The component dragged, or Nothing where another program started the drag.
    private FormValue source = FormValue.Nothing;

    // Set while a DragOver's handler runs, which no other DragOver interrupts.
    private bool raising;

    // Set as the drag leaves an element of the view, until it enters another.
    private bool leaving;

    // The one of the process that last had a control with the drag, until that drag left it or was dropped: there is one pointer. UI thread only.
    private static FormDrops? current;

    public FormDrops(RDFormsFormView view)
    {
        this.view = view;
        view.AddHandler(DragDrop.DragEnterEvent, OnDrag);
        view.AddHandler(DragDrop.DragOverEvent, OnDrag);
        view.AddHandler(DragDrop.DragLeaveEvent, OnLeave);
        view.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    // The elements of a view with a sink take drags. A preview's leave them to its host.
    public static void SinkChanged(RDFormsFormView view)
    {
        if (RDFormsControl.GetEventSink(view) is not null)
            DragDrop.SetAllowDrop(view, true);
        else
            view.ClearValue(DragDrop.AllowDropProperty);
    }

    // The drag is over, or over another view: the control that has it, if there is one, hears the Leave now. Windows says that the drag left, and at
    // once that it ended or entered another window, before the job that OnLeave posts runs.
    public static void LeaveNow()
    {
        if (current is not { } drops)
            return;
        drops.leaving = true;
        drops.Leave();
    }

    public void Forget()
    {
        if (ReferenceEquals(current, this))
            current = null;
        target = null;
        data = null;
        source = FormValue.Nothing;
        effect = DropEffect.None;
        leaving = false;
    }

    private bool Hears => RDFormsControl.GetEventSink(view) is not null && view.FindAncestorOfType<RDFormsFormView>() is null;

    private void OnDrag(object? sender, DragEventArgs e)
    {
        if (!Hears)
            return;
        leaving = false;
        Track(e);
        e.DragEffects = (DragDropEffects)effect;
        e.Handled = true;
    }

    // Avalonia raises DragLeave for each element the pointer leaves, and at once DragEnter for the one it goes to: the drag has left the view
    // where none follows.
    private void OnLeave(object? sender, DragEventArgs e)
    {
        if (!Hears)
            return;
        leaving = true;
        Dispatcher.UIThread.Post(Leave, DispatcherPriority.Send);
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (!Hears)
            return;
        leaving = false;
        var allowed = e.DragEffects;
        Track(e);
        e.DragEffects = DragDropEffects.None;
        e.Handled = true;
        if (target is not { } control || effect == DropEffect.None)
        {
            leaving = true;
            Leave();
            return;
        }

        // The drag is over: the control hears its DragDrop, and no Leave.
        var (answered, dropped, from) = (effect, data, source);
        at = Place(control, e);
        Forget();
        var after = RDFormsControl.Raise(control, Events.DragDrop, from, FormValue.FromObject(dropped), FormValue.FromSingle(at.X),
            FormValue.FromSingle(at.Y), FormValue.FromLong((int)answered), FormValue.FromInteger(at.Shift));
        e.DragEffects = (DragDropEffects)Answer(after?[4], answered, allowed);
    }

    // Raises the DragOver of the component under the pointer, and the Leave of the one it was over, where the pointer or Shift changed.
    private void Track(DragEventArgs e)
    {
        if (raising)
            return;
        if (!ReferenceEquals(current, this))
            LeaveNow();
        var allowed = e.DragEffects;
        var drag = FormDrag.Over(view);
        // The form a drag comes from can have unloaded under it: nothing takes that drag any more.
        var over = drag is { IsOver: true } ? null : TargetOf(e.Source);
        var entered = !ReferenceEquals(over, target);
        var (left, was) = (target, at);
        var proposed = DropEffect.None;
        if (over is not null)
        {
            current = this;
            if (data is null)
                (data, source) = drag is null ? (Copy(e.DataTransfer), FormValue.Nothing) : (drag.Data, FormValue.FromObject(drag.Source));
            at = Place(over, e);
            // A drag inside the program moves its data, or copies it with Ctrl, and another program's is copied: where the source allows it.
            var copies = drag is null || e.KeyModifiers.HasFlag(KeyModifiers.Control);
            proposed = (allowed.HasFlag(DragDropEffects.Copy), allowed.HasFlag(DragDropEffects.Move)) switch
            {
                (true, true) => copies ? DropEffect.Copy : DropEffect.Move,
                (true, false) => DropEffect.Copy,
                (false, true) => DropEffect.Move,
                _ => DropEffect.None,
            };
        }

        if (entered)
        {
            target = over;
            effect = proposed;
            if (left is not null)
                RaiseDragOver(left, was, DragState.Leave, DropEffect.None);
        }
        else if (at == was)
        {
            return;
        }

        // A handler of the Leave can have ended the drag, such as by closing the form.
        if (over is null || !ReferenceEquals(over, target))
            return;
        var after = RaiseDragOver(over, at, entered ? DragState.Enter : DragState.Over, proposed);
        if (ReferenceEquals(over, target))
            effect = Answer(after, proposed, allowed);
    }

    private void Leave()
    {
        if (!leaving || raising)
            return;
        var left = target;
        if (left is not null)
        {
            target = null;
            leaving = false;
            RaiseDragOver(left, at, DragState.Leave, DropEffect.None);
        }
        Forget();
    }

    // Where the pointer is on a control, as its MouseMove has it, and Shift.
    private static (float X, float Y, short Shift) Place(Control control, DragEventArgs e)
    {
        var (x, y) = ControlEvents.Coordinates(control, e.GetPosition(control), inScale: control is RDFormsFormView);
        return (x, y, ControlEvents.ShiftOf(e.KeyModifiers));
    }

    // The Effect the handler left, or null where nothing heard the event.
    private FormValue? RaiseDragOver(Control control, (float X, float Y, short Shift) place, DragState state, DropEffect proposed)
    {
        FormValue[]? after;
        raising = true;
        try
        {
            after = RDFormsControl.Raise(control, Events.DragOver, source, FormValue.FromObject(data), FormValue.FromSingle(place.X),
                FormValue.FromSingle(place.Y), FormValue.FromLong((int)state), FormValue.FromLong((int)proposed), FormValue.FromInteger(place.Shift));
        }
        finally
        {
            raising = false;
        }

        // The drag left the view while the handler ran.
        Leave();
        return after?[5];
    }

    // What a drop does by the Effect a handler left: nothing, where the drag's source does not allow it.
    private static DropEffect Answer(FormValue? left, DropEffect proposed, DragDropEffects allowed)
    {
        var answer = left is { } value ? (DropEffect)value.AsLong() : DropEffect.None;
        if (answer == DropEffect.CopyOrMove)
            answer = proposed;
        return answer is DropEffect.Copy or DropEffect.Move && allowed.HasFlag((DragDropEffects)answer) ? answer : DropEffect.None;
    }

    // The innermost control under the pointer whose component takes drops, or null for none.
    private static Control? TargetOf(object? source)
    {
        for (var control = ControlKeys.Owner(source); control is not null; control = ControlKeys.Owner(control.GetVisualParent()))
            if (RDFormsControl.GetInstance(control) is { } component && component.Class.Has(P.AllowDrop) && component.Get(P.AllowDrop))
                return control;
        return null;
    }

    private static DataObject Copy(IDataTransfer source)
    {
        var copy = new DataObject();
        if (source.TryGetText() is { } text)
            copy.SetText(text);
        foreach (var file in source.TryGetFiles() ?? [])
            if (file.TryGetLocalPath() is { } path)
                copy.Files.Add(path);
        return copy;
    }
}
