using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace RDCore.Forms.Avalonia.Rendering;

// The work the controls of a form post to the UI thread, below the priority of a program's calls. A program that runs without DoEvents leaves it waiting,
// and it holds the control that posted it, so its form: a form that closes lets go of its own. What is left in the dispatcher's queue then is an empty job.
// It is not an operation that could be aborted there, which would keep the errors of the program's handlers to itself.
internal sealed class WaitingWork
{
    // What waits, of every form: a control can post before it is on one. A Timer posts from its clock's thread.
    private static readonly HashSet<WaitingWork> Waiting = [];

    private Control? poster;
    private Action? work;

    public static void Post(Control poster, Action work, DispatcherPriority priority = default)
    {
        if (FormsAround(poster).Any(form => form.IsClosed))
            return;
        var waiting = new WaitingWork { poster = poster, work = work };
        lock (Waiting)
            Waiting.Add(waiting);
        Dispatcher.UIThread.Post(waiting.Run, priority);
    }

    // The form has closed: the work that waits for it is not done.
    public static void LetGo(RDFormsFormInside closed)
    {
        lock (Waiting)
        {
            foreach (var waiting in Waiting.Where(waiting => FormsAround(waiting.poster!).Contains(closed)).ToList())
                waiting.Take();
        }
    }

    private void Run()
    {
        Action? taken;
        lock (Waiting)
            taken = Take();
        taken?.Invoke();
    }

    private Action? Take()
    {
        var taken = work;
        (poster, work) = (null, null);
        Waiting.Remove(this);
        return taken;
    }

    // A control whose parent's template is not applied yet, as on a form never shown, has a logical parent only.
    private static IEnumerable<RDFormsFormInside> FormsAround(Control poster)
    {
        for (StyledElement? at = poster; at is not null; at = ((ILogical)at).LogicalParent as StyledElement ?? (at as Visual)?.GetVisualParent() as StyledElement)
            if (at is RDFormsFormInside form)
                yield return form;
    }
}
