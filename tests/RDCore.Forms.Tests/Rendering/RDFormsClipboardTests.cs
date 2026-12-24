using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The clipboard's plain calls, over the headless platform's clipboard, which is one in memory, and over one that answers late, never, or that another program
// holds. No test touches the system's.
[TestClass]
public sealed class RDFormsClipboardTests
{
    // What a test that never ends waits before it fails. No test that passes waits for it.
    private const int Bound = 30_000;

    [TestMethod]
    public void AText_IsReadBackAsItWasWritten_AndAnEmptyOne_IsAText()
    {
        var (cleared, nothing, unicode, empty, none) = UI.Run(() =>
        {
            RDFormsClipboard.Clear();
            var cleared = RDFormsClipboard.HasText();
            var nothing = RDFormsClipboard.GetText();
            RDFormsClipboard.SetText("first");
            RDFormsClipboard.SetText("é 漢 🦆\nb\r\n");
            var unicode = (RDFormsClipboard.HasText(), RDFormsClipboard.GetText());
            RDFormsClipboard.SetText(string.Empty);
            var empty = (RDFormsClipboard.HasText(), RDFormsClipboard.GetText());
            RDFormsClipboard.Clear();
            return (cleared, nothing, unicode, empty, RDFormsClipboard.GetText());
        });

        Assert.IsFalse(cleared);
        Assert.IsNull(nothing);
        Assert.AreEqual((true, "é 漢 🦆\nb\r\n"), unicode);
        Assert.AreEqual((true, string.Empty), empty);
        Assert.IsNull(none);
    }

    // The answer comes from another thread once the call waits, and the text is read on the UI thread. A handler of a form's event is a job of that thread.
    [TestMethod]
    [Timeout(Bound)]
    [DataRow(false, false, DisplayName = "from a call")]
    [DataRow(false, true, DisplayName = "in a handler")]
    [DataRow(true, false, DisplayName = "from a call, dispatching messages")]
    [DataRow(true, true, DisplayName = "in a handler, dispatching messages")]
    public void AnAnswerThatComesLater_IsWaitedFor(bool dispatchesMessages, bool inAHandler)
    {
        var (text, onThread, restored) = UI.Run(() =>
        {
            var ui = Environment.CurrentManagedThreadId;
            var readOn = 0;
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Read = () =>
            {
                var answer = new TaskCompletionSource<IAsyncDataTransfer?>(TaskCreationOptions.RunContinuationsAsynchronously);
                _ = ThreadPool.QueueUserWorkItem(_ => answer.SetResult(Holding(() =>
                {
                    readOn = Environment.CurrentManagedThreadId;
                    return "late";
                })));
                return answer.Task;
            };
            string? text = null;
            var restored = false;
            void Read()
            {
                var before = SynchronizationContext.Current;
                text = new ClipboardCalls(clipboard, dispatchesMessages, CancellationToken.None).GetText();
                restored = ReferenceEquals(before, SynchronizationContext.Current);
            }

            if (inAHandler)
            {
                Dispatcher.UIThread.Post(Read, DispatcherPriority.Input);
                Dispatcher.UIThread.RunJobs();
            }
            else
            {
                Read();
            }

            return (text, readOn == ui, restored);
        });

        Assert.AreEqual("late", text);
        Assert.IsTrue(onThread, "the clipboard's data is read on the UI thread");
        Assert.IsTrue(restored, "the thread's own context is back after the call");
    }

    // X11's answer is a message, which only a thread that dispatches its messages gets: a job of the thread's stands for it.
    [TestMethod]
    [Timeout(Bound)]
    public void AnAnswerThatIsAMessage_IsDispatched()
    {
        var text = UI.Run(() =>
        {
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Read = () =>
            {
                var answer = new TaskCompletionSource<IAsyncDataTransfer?>(TaskCreationOptions.RunContinuationsAsynchronously);
                Dispatcher.UIThread.Post(() => answer.SetResult(Holding(() => "message")), DispatcherPriority.Normal);
                return answer.Task;
            };
            return new ClipboardCalls(clipboard, dispatchesMessages: true, CancellationToken.None).GetText();
        });

        Assert.AreEqual("message", text);
    }

    // A job that waited before the call stands for the user's clicks: it is done after the clipboard's work, and not during the call where no message is needed.
    [TestMethod]
    [Timeout(Bound)]
    [DataRow(false, DisplayName = "serving the call only")]
    [DataRow(true, DisplayName = "dispatching messages")]
    public void TheWorkThatWaits_ComesAfterTheClipboards(bool dispatchesMessages)
    {
        var (during, after) = UI.Run(() =>
        {
            var done = new List<string>();
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Read = async () =>
            {
                await Task.Yield();
                return Holding(() =>
                {
                    done.Add("read");
                    return "text";
                });
            };
            Dispatcher.UIThread.Post(() => done.Add("job"), DispatcherPriority.Normal);
            _ = new ClipboardCalls(clipboard, dispatchesMessages, CancellationToken.None).GetText();
            var during = string.Join(" ", done);
            Dispatcher.UIThread.RunJobs();
            return (during, string.Join(" ", done));
        });

        Assert.AreEqual("read job", after);
        if (!dispatchesMessages)
            Assert.AreEqual("read", during, "no other work is done in the middle of the call");
    }

    // the limit is reached here and now, in the middle of the call to the clipboard.
    private static void Reach(CancellationTokenSource limit) => limit.Cancel();

    [TestMethod]
    [Timeout(Bound)]
    [DataRow(false, DisplayName = "serving the call only")]
    [DataRow(true, DisplayName = "dispatching messages")]
    public void ACallThatNeverEnds_IsGivenUpOn_AtTheLimit(bool dispatchesMessages)
    {
        UI.Run(() =>
        {
            using var limit = new CancellationTokenSource();
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Read = () =>
            {
                Reach(limit);
                return new TaskCompletionSource<IAsyncDataTransfer?>().Task;
            };
            fake.Clear = () => new TaskCompletionSource().Task;
            var calls = new ClipboardCalls(clipboard, dispatchesMessages, limit.Token);

            Assert.ThrowsExactly<TimeoutException>(() => calls.GetText());
            Assert.ThrowsExactly<TimeoutException>(() => calls.HasText());
            Assert.ThrowsExactly<TimeoutException>(calls.Clear);
        });
    }

    [TestMethod]
    [Timeout(Bound)]
    public void AWriteGivenUpOn_NeverComesLater()
    {
        var written = UI.Run(() =>
        {
            using var limit = new CancellationTokenSource();
            var written = false;
            var clipboard = FakeClipboard.Create(out var fake);
            async Task WriteLater()
            {
                await Task.Yield();
                written = true;
            }

            fake.Write = _ =>
            {
                Reach(limit);
                return WriteLater();
            };

            Assert.ThrowsExactly<TimeoutException>(() => new ClipboardCalls(clipboard, dispatchesMessages: false, limit.Token).SetText("text"));
            Dispatcher.UIThread.RunJobs();
            return written;
        });

        Assert.IsFalse(written, "the program was told that its text is not on the clipboard");
    }

    // On X11 the text is on the clipboard at once, and the task waits for the desktop's clipboard manager.
    [TestMethod]
    [Timeout(Bound)]
    [DataRow(true, true, false, DisplayName = "the text is there: written")]
    [DataRow(true, false, true, DisplayName = "another program wrote since: not written")]
    [DataRow(false, true, true, DisplayName = "a platform with no manager to wait for: not written")]
    public void AWriteThatWaitsForTheClipboardManagerOnly_IsDone(bool dispatchesMessages, bool isStillOurs, bool refused)
    {
        var thrown = UI.Run(() =>
        {
            using var limit = new CancellationTokenSource();
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Write = data =>
            {
                fake.Ours = isStillOurs ? data : null;
                Reach(limit);
                return new TaskCompletionSource().Task;
            };

            try
            {
                new ClipboardCalls(clipboard, dispatchesMessages, limit.Token).SetText("text");
                return false;
            }
            catch (TimeoutException)
            {
                return true;
            }
        });

        Assert.AreEqual(refused, thrown);
    }

    // What Avalonia throws on Windows after its tries: at once, or once the task has gone on.
    [TestMethod]
    [Timeout(Bound)]
    public void AClipboardAnotherProgramHolds_IsATimeout()
    {
        UI.Run(() =>
        {
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Read = async () =>
            {
                await Task.Yield();
                throw new COMException("CLIPBRD_E_CANT_OPEN");
            };
            fake.Write = _ => throw new COMException("CLIPBRD_E_CANT_OPEN");
            var calls = new ClipboardCalls(clipboard, dispatchesMessages: false, CancellationToken.None);

            Assert.IsInstanceOfType<COMException>(Assert.ThrowsExactly<TimeoutException>(() => calls.GetText()).InnerException);
            Assert.ThrowsExactly<TimeoutException>(() => calls.SetText("text"));
        });
    }

    // Windows takes a copy of the text for when the program has ended: the text is on the clipboard whether or not it can.
    [TestMethod]
    [Timeout(Bound)]
    public void AText_IsFlushed_AndAFlushThatFails_LosesNothing()
    {
        var done = UI.Run(() =>
        {
            var done = new List<string>();
            var clipboard = FakeClipboard.Create(out var fake);
            fake.Write = _ =>
            {
                done.Add("write");
                return Task.CompletedTask;
            };
            fake.Flush = () =>
            {
                done.Add("flush");
                throw new COMException("CLIPBRD_E_CANT_OPEN");
            };
            new ClipboardCalls(clipboard, dispatchesMessages: false, CancellationToken.None).SetText("text");
            return string.Join(" ", done);
        });

        Assert.AreEqual("write flush", done);
    }

    private static DataTransfer Holding(Func<string> text)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(DataFormat.Text, text));
        return data;
    }

    // Avalonia lets no other code implement IClipboard at compile time: the proxy is made as the test runs.
    public class FakeClipboard : DispatchProxy
    {
        public Func<Task<IAsyncDataTransfer?>> Read { get; set; } = () => Task.FromResult<IAsyncDataTransfer?>(null);

        public Func<IAsyncDataTransfer?, Task> Write { get; set; } = _ => Task.CompletedTask;

        public Func<Task> Clear { get; set; } = () => Task.CompletedTask;

        public Func<Task> Flush { get; set; } = () => Task.CompletedTask;

        public IAsyncDataTransfer? Ours { get; set; }

        public static IClipboard Create(out FakeClipboard fake)
        {
            var clipboard = Create<IClipboard, FakeClipboard>();
            fake = (FakeClipboard)(object)clipboard;
            return clipboard;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            nameof(IClipboard.TryGetDataAsync) => Read(),
            nameof(IClipboard.SetDataAsync) => Write((IAsyncDataTransfer?)args![0]),
            nameof(IClipboard.ClearAsync) => Clear(),
            nameof(IClipboard.FlushAsync) => Flush(),
            nameof(IClipboard.TryGetInProcessDataAsync) => Task.FromResult(Ours),
            var other => throw new NotSupportedException(other),
        };
    }
}
