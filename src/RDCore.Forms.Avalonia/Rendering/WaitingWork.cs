using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Threading;

namespace RDCore.Forms.Avalonia.Rendering;

// The work a control posts to the UI thread, below the priority of a program's calls. A program that runs without DoEvents leaves it waiting, for as long as
// it runs, and the dispatcher's queue would hold the control meanwhile, and its form, closed or not. So the control holds its work, and the queue only looks
// for it: what is waiting for a control that nothing else holds goes with it, and the rest is done in its turn.
internal sealed class WaitingWork
{
    // Each control's work that waits. A Timer posts from its clock's thread.
    private static readonly ConditionalWeakTable<Control, HashSet<WaitingWork>> Left = [];

    private readonly Action work;
    private readonly HashSet<WaitingWork> left;

    private WaitingWork(Action work, HashSet<WaitingWork> left) => (this.work, this.left) = (work, left);

    public static void Post(Control poster, Action work, DispatcherPriority priority = default)
    {
        var left = Left.GetOrCreateValue(poster);
        var waiting = new WaitingWork(work, left);
        lock (left)
            left.Add(waiting);
        Dispatcher.UIThread.Post(Finder(new WeakReference<WaitingWork>(waiting)), priority);
    }

    // Of its own, so that it captures the weak reference alone.
    private static Action Finder(WeakReference<WaitingWork> waiting) => () =>
    {
        if (waiting.TryGetTarget(out var found))
            found.Run();
    };

    private void Run()
    {
        lock (left)
            left.Remove(this);
        work();
    }
}
