using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace RDCore.Forms.Avalonia.Rendering;

/// <summary>
/// The text of the system's clipboard, for a program that reads and writes it with plain calls.
/// </summary>
/// <remarks>
/// <para>
/// Every member is called on the UI thread, from an event's handler or not, and returns once the platform has answered. It waits two seconds at most.
/// </para>
/// <para>
/// On Windows and macOS, no other work of the UI thread is done during the wait. On Linux the answer is a message of the X server, so the thread
/// dispatches its messages until the answer is there, the user's among them: a host keeps the events its forms raise meanwhile, and raises them after the call.
/// </para>
/// <para>
/// On the headless platform, the clipboard is one in memory, which no other program sees.
/// </para>
/// </remarks>
public static class RDFormsClipboard
{
    // Avalonia waits up to five seconds for each answer on X11, and with no limit for the desktop's clipboard manager.
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Whether the clipboard holds a text, an empty one included.
    /// </summary>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread, or the platform has no clipboard.</exception>
    /// <exception cref="TimeoutException">Another program holds the clipboard, or did not answer in time.</exception>
    public static bool HasText() => Use(calls => calls.HasText());

    /// <summary>
    /// Gets the clipboard's text.
    /// </summary>
    /// <returns>The text, or <see langword="null"/> when the clipboard holds none.</returns>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread, or the platform has no clipboard.</exception>
    /// <exception cref="TimeoutException">Another program holds the clipboard, or did not answer in time.</exception>
    public static string? GetText() => Use(calls => calls.GetText());

    /// <summary>
    /// Puts a text on the clipboard, in place of all it holds.
    /// </summary>
    /// <remarks>
    /// On Windows, the text stays once this program has ended. On Linux, it stays when the desktop has a clipboard manager that keeps it.
    /// </remarks>
    /// <param name="text">The text, which can be empty.</param>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread, or the platform has no clipboard.</exception>
    /// <exception cref="TimeoutException">Another program holds the clipboard, or it did not take the text in time.</exception>
    public static void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _ = Use(calls =>
        {
            calls.SetText(text);
            return true;
        });
    }

    /// <summary>
    /// Empties the clipboard.
    /// </summary>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread, or the platform has no clipboard.</exception>
    /// <exception cref="TimeoutException">Another program holds the clipboard.</exception>
    public static void Clear() => _ = Use(calls =>
    {
        calls.Clear();
        return true;
    });

    private static T Use<T>(Func<ClipboardCalls, T> use)
    {
        Dispatcher.UIThread.VerifyAccess();

        // Avalonia gives the clipboard through a window only: this one is never shown.
        var window = new Window();
        try
        {
            var clipboard = window.Clipboard ?? throw new InvalidOperationException("The platform has no clipboard.");
            using var limit = new CancellationTokenSource(Longest);
            return use(new ClipboardCalls(clipboard, dispatchesMessages: OperatingSystem.IsLinux(), limit.Token));
        }
        finally
        {
            window.Close();
        }
    }
}

// Plain calls of Avalonia's clipboard, whose own answers are tasks that go on on the UI thread. That thread is the one that waits, so it never blocks on a
// task: it does the task's work until the task ends, or the limit is reached.
internal sealed class ClipboardCalls(IClipboard clipboard, bool dispatchesMessages, CancellationToken limit)
{
    public bool HasText() => Read(data => Task.FromResult(data.Contains(DataFormat.Text)));

    public string? GetText() => Read(data => data.TryGetTextAsync());

    public void SetText(string text)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(text));

        // On X11 the text is there at once, and the task then waits for the desktop's clipboard manager to take a copy: a write that only waits for that is done.
        if (!Completes(() => clipboard.SetDataAsync(data)) && !(dispatchesMessages && IsOurs(data)))
            throw Busy();

        // Windows keeps the text of a program that ended only when it is flushed. The text is on the clipboard already, so a flush that fails loses nothing yet.
        try
        {
            _ = Completes(clipboard.FlushAsync);
        }
        catch (TimeoutException)
        {
        }
    }

    public void Clear()
    {
        if (!Completes(clipboard.ClearAsync))
            throw Busy();
    }

    // The clipboard's data is this program's while no other program has written to it since.
    private bool IsOurs(DataTransfer data)
    {
        IAsyncDataTransfer? held = null;
        return Completes(async () => held = await clipboard.TryGetInProcessDataAsync()) && ReferenceEquals(held, data);
    }

    // The data is read and disposed of on the UI thread: each await comes back to it. A read given up on goes on by itself on X11, and disposes of its data there.
    private T? Read<T>(Func<IAsyncDataTransfer, Task<T>> read)
    {
        T? result = default;
        return Completes(async () =>
        {
            using var data = await clipboard.TryGetDataAsync();
            if (data is not null)
                result = await read(data);
        }) ? result : throw Busy();
    }

    // Whether the work ended before the limit. What it threw because the clipboard is another program's is thrown as a TimeoutException.
    private bool Completes(Func<Task> start)
    {
        try
        {
            var work = dispatchesMessages ? DispatchUntilEnd(start) : ServeUntilEnd(start);
            if (!work.IsCompleted)
                return false;

            // the work has ended: nothing is waited for.
#pragma warning disable VSTHRD002
            work.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
            return true;
        }
        catch (COMException failure)
        {
            throw new TimeoutException(BusyMessage, failure);
        }
    }

    // These two return once the work is over or given up on, so there is nothing to await.
#pragma warning disable VSTHRD200

    // Runs what the work posts and nothing else, so no click, key or paint comes in the middle of the program's call. What a work given up on posts later is
    // never run: a write the program was told had failed does not come after it.
    private Task ServeUntilEnd(Func<Task> start)
    {
        var before = SynchronizationContext.Current;
        var posts = new PostedWork();
        SynchronizationContext.SetSynchronizationContext(posts);
        try
        {
            var work = start();
            _ = work.ContinueWith(_ => posts.Wake(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            while (!work.IsCompleted && posts.TryRunNext(limit))
            {
            }

            return work;
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    // Dispatches the thread's messages, which is how an answer of the X server comes. The work goes on at the highest priority, so that no input the thread
    // has yet to handle delays it.
    private Task DispatchUntilEnd(Func<Task> start)
    {
        Task work;
        using (AvaloniaSynchronizationContext.Ensure(DispatcherPriority.Send))
            work = start();
        if (work.IsCompleted)
            return work;

        var frame = new DispatcherFrame();
        void End() => Dispatcher.UIThread.Post(() => frame.Continue = false, DispatcherPriority.Send);
        _ = work.ContinueWith(_ => End(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        using (limit.Register(End))
            Dispatcher.UIThread.PushFrame(frame);
        return work;
    }

#pragma warning restore VSTHRD200

    private const string BusyMessage = "Another program holds the clipboard, or did not answer in time.";

    private static TimeoutException Busy() => new(BusyMessage);

    // The work that a task posts back to the thread that started it, which that thread takes from here.
    private sealed class PostedWork : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Work, object? State)> posted = [];

        public override void Post(SendOrPostCallback d, object? state) => posted.Add((d, state));

        public override SynchronizationContext CreateCopy() => this;

        // Ends a wait for the next one.
        public void Wake() => posted.Add((static _ => { }, null));

        // Runs the next one, waiting for it until the limit, where it is false.
        public bool TryRunNext(CancellationToken limit)
        {
            try
            {
                var (work, state) = posted.Take(limit);
                work(state);
                return true;
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested)
            {
                return false;
            }
        }
    }
}
