using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;

namespace RDCore.Forms.Avalonia.Rendering;

// The draws a ProgressBar's Value asks for while the program runs. A program that computes handles no input and its windows draw nothing, until
// DoEvents or its end. Setting a bar's Value draws what waits to be drawn on every window of the program, and handles no key, no click and no
// Timer: the dispatcher runs its jobs of the render priority and above, which are the layout and the drawing of all windows, and the calls a
// host sends at once. Input, posts and Timers wait at lower priorities.
//
// The program draws at most once each Interval, whichever window asks, so a loop costs its draws and not its Values. A Value set sooner is
// owed: DrawDue draws it. Only the UI thread uses the state.
internal static class ProgressDrawing
{
    // Some 30 draws a second.
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(33);

    // The window that asked last: any window reaches the clock and the drawing of all.
    private static RDFormsFormWindow? last;
    private static bool owed;

    // The last draw, and the clock it was counted on.
    private static TimeProvider? clock;
    private static long drawnAt;

    // Complete once the drawing thread took the last draw. It takes one at a time: a draw asked for while it is busy is not sent.
    private static Task sent = Task.CompletedTask;

    private static bool IsWaiting => owed || !sent.IsCompleted;

    // The Value of a ProgressBar on the window changed.
    public static void Changed(RDFormsFormWindow window)
    {
        if (!window.IsVisible)
            return;
        last = window;
        owed = true;
        DrawDue();
    }

    // The window closed: it is not kept.
    public static void Forget(RDFormsFormWindow window)
    {
        if (ReferenceEquals(last, window))
            last = null;
    }

    // Draws where a draw is due, and answers how long until the next one is, or null where nothing waits. The window that asked last may be
    // hidden since: another one's Value can be owed too.
    public static TimeSpan? DrawDue()
    {
        if (last is not { } window || !IsWaiting)
            return null;
        var now = RDFormsControl.GetTimeProvider(window);
        if (Remaining(now) <= TimeSpan.Zero)
            Draw(window, now);
        if (!IsWaiting)
            return null;
        var remaining = Remaining(now);
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    // A draw counted on another clock says nothing of this one.
    private static TimeSpan Remaining(TimeProvider now) => ReferenceEquals(now, clock) ? Interval - now.GetElapsedTime(drawnAt) : TimeSpan.Zero;

    private static void Draw(RDFormsFormWindow window, TimeProvider now)
    {
        // First, so that a Value set by a handler the draw runs, such as a PictureBox's Paint, is owed and does not draw inside it.
        clock = now;
        drawnAt = now.GetTimestamp();
        if (owed)
        {
            owed = false;
            var compositor = ElementComposition.GetElementVisual(window.View)?.Compositor;
            sent = compositor is null ? Task.CompletedTask : compositor.RequestCommitAsync();
        }
        // Avalonia draws after the input where no input was handled for a second, which would be never here. A layout is not put off.
        window.View.InvalidateArrange();
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
    }
}
