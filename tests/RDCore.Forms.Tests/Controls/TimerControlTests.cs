using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// The Timer counts on a clock the test moves, so no test waits for time to pass.
[TestClass]
public sealed class TimerControlTests
{
    private sealed record Shown(Window Window, Canvas Canvas, RDFormsTimer Timer, ComponentInstance Instance, RecordingSink Sink, FakeTimeProvider Clock)
    {
        // Moves the clock on, and raises the ticks it brings.
        public int Advance(int milliseconds)
        {
            var before = Sink.Raised.Count;
            Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Dispatcher.UIThread.RunJobs();
            return Sink.Raised.Count - before;
        }
    }

    private static Shown Show(int interval, bool enabled = true)
    {
        var instance = new ComponentInstance(ComponentClasses.Timer, "Timer1").Set(P.Interval, interval).Set(P.Enabled, enabled);
        var timer = new RDFormsTimer(instance);
        var canvas = new Canvas { Children = { timer } };
        var sink = new RecordingSink();
        var clock = new FakeTimeProvider();
        var window = new Window { Width = 200, Height = 100, Content = canvas };
        RDFormsControl.SetEventSink(window, sink);
        RDFormsControl.SetTimeProvider(window, clock);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return new Shown(window, canvas, timer, instance, sink, clock);
    }

    [TestMethod]
    public void ATimer_RaisesTimer_EachTimeItsIntervalPasses()
    {
        var (raised, ticks) = UI.Run(() =>
        {
            var shown = Show(1000);
            var ticks = new[] { shown.Advance(999), shown.Advance(1), shown.Advance(1000), shown.Advance(500) };
            shown.Window.Close();
            return (shown.Sink.Raised, ticks);
        });

        CollectionAssert.AreEqual(new[] { 0, 1, 1, 0 }, ticks);
        Expect.Lines(new[] { "Timer1.Timer", "Timer1.Timer" }, raised);
    }

    [TestMethod]
    public void TicksThatComeBeforeTheLastIsRaised_AreDropped()
    {
        var ticks = UI.Run(() =>
        {
            var shown = Show(100);
            var ticks = shown.Advance(1000);
            shown.Window.Close();
            return ticks;
        });

        Assert.AreEqual(1, ticks);
    }

    // Runs handler in the first event only.
    private static void OnFirstTick(Shown shown, Action handler)
    {
        var first = true;
        shown.Sink.Handler = (_, _, _) =>
        {
            if (!first)
                return;
            first = false;
            handler();
        };
    }

    // VB6, measured: a Timer never ticks inside its own event, even under DoEvents, and queues no tick. After an event that outlasted
    // its interval, it ticks next an interval after the event returns.
    [TestMethod]
    [DataRow(false, DisplayName = "the handler is only busy")]
    [DataRow(true, DisplayName = "the handler runs the waiting work, as DoEvents, a MsgBox or a modal form does")]
    public void ATickThatComesWhileTheTimerEventRuns_IsDropped_AndTheNextComesAWholeIntervalAfterItReturns(bool runsWaitingWork)
    {
        var (inside, atReturn, early, onTime) = UI.Run(() =>
        {
            var shown = Show(100);
            var inside = -1;
            OnFirstTick(shown, () =>
            {
                var before = shown.Sink.Raised.Count;
                shown.Clock.Advance(TimeSpan.FromMilliseconds(250));
                if (runsWaitingWork)
                    Dispatcher.UIThread.RunJobs();
                inside = shown.Sink.Raised.Count - before;
            });
            var atReturn = shown.Advance(100);
            var early = shown.Advance(99);
            var onTime = shown.Advance(1);
            shown.Window.Close();
            return (inside, atReturn, early, onTime);
        });

        Assert.AreEqual(0, inside);
        Assert.AreEqual(1, atReturn);
        Assert.AreEqual(0, early);
        Assert.AreEqual(1, onTime);
    }

    // The first row is as this library has always had it: VB6 is not measured for an event shorter than its interval.
    [TestMethod]
    [DataRow(50, 0, DisplayName = "an event that returns within the interval")]
    [DataRow(0, 250, DisplayName = "ticks that came before the event was raised")]
    public void ATimerWhoseEventDidNotOutlastItsInterval_KeepsItsPace(int busy, int waited)
    {
        var (early, onTime) = UI.Run(() =>
        {
            var shown = Show(100);
            OnFirstTick(shown, () => shown.Clock.Advance(TimeSpan.FromMilliseconds(busy)));
            shown.Advance(waited > 0 ? waited : 100);
            // The clock is at 250 or 150: the next tick is due at 300 or 200.
            var early = shown.Advance(49);
            var onTime = shown.Advance(1);
            shown.Window.Close();
            return (early, onTime);
        });

        Assert.AreEqual(0, early);
        Assert.AreEqual(1, onTime);
    }

    [TestMethod]
    public void AnotherTimer_TicksInsideATimerEventThatRunsTheWaitingWork()
    {
        var inside = UI.Run(() =>
        {
            var shown = Show(100);
            var other = new ComponentInstance(ComponentClasses.Timer, "Timer2").Set(P.Interval, 130).Set(P.Enabled, true);
            shown.Canvas.Children.Add(new RDFormsTimer(other));
            var inside = new List<string>();
            OnFirstTick(shown, () =>
            {
                var before = shown.Sink.Raised.Count;
                shown.Clock.Advance(TimeSpan.FromMilliseconds(100));
                Dispatcher.UIThread.RunJobs();
                inside.AddRange(shown.Sink.Raised.Skip(before));
            });
            shown.Advance(100);
            shown.Window.Close();
            return inside;
        });

        Expect.Lines(new[] { "Timer2.Timer" }, inside);
    }

    [TestMethod]
    [DataRow(300, false, DisplayName = "a new Interval")]
    [DataRow(100, true, DisplayName = "Enabled set to False, then True")]
    public void ATimerRestartedByItsOwnEvent_TicksAWholeIntervalAfterItReturns(int interval, bool offAndOn)
    {
        var (inside, atReturn, early, onTime) = UI.Run(() =>
        {
            var shown = Show(100);
            var inside = -1;
            OnFirstTick(shown, () =>
            {
                if (offAndOn)
                    shown.Instance.Set(P.Enabled, false).Set(P.Enabled, true);
                else
                    shown.Instance.Set(P.Interval, interval);
                var before = shown.Sink.Raised.Count;
                shown.Clock.Advance(TimeSpan.FromMilliseconds(500));
                Dispatcher.UIThread.RunJobs();
                inside = shown.Sink.Raised.Count - before;
            });
            var atReturn = shown.Advance(100);
            var early = shown.Advance(interval - 1);
            var onTime = shown.Advance(1);
            shown.Window.Close();
            return (inside, atReturn, early, onTime);
        });

        Assert.AreEqual(0, inside);
        Assert.AreEqual(1, atReturn);
        Assert.AreEqual(0, early);
        Assert.AreEqual(1, onTime);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "disabled")]
    [DataRow(true, DisplayName = "its form closed")]
    public void ATimerStoppedInAnEventThatOutlastedItsInterval_StaysStopped(bool closes)
    {
        var (raised, running) = UI.Run(() =>
        {
            var shown = Show(100);
            OnFirstTick(shown, () =>
            {
                shown.Clock.Advance(TimeSpan.FromMilliseconds(250));
                if (closes)
                    shown.Window.Close();
                else
                    shown.Instance.Set(P.Enabled, false);
            });
            shown.Advance(100);
            shown.Advance(1000);
            var result = (shown.Sink.Raised.Count, shown.Timer.IsRunning);
            if (!closes)
                shown.Window.Close();
            return result;
        });

        Assert.AreEqual(1, raised);
        Assert.IsFalse(running);
    }

    [TestMethod]
    public void ATimerWhoseEventThrows_TicksAgain()
    {
        var (early, onTime) = UI.Run(() =>
        {
            var shown = Show(100);
            OnFirstTick(shown, () =>
            {
                shown.Clock.Advance(TimeSpan.FromMilliseconds(250));
                throw new InvalidOperationException("from the handler");
            });
            try
            {
                shown.Advance(100);
            }
            catch (InvalidOperationException)
            {
            }
            var early = shown.Advance(99);
            var onTime = shown.Advance(1);
            shown.Window.Close();
            return (early, onTime);
        });

        Assert.AreEqual(0, early);
        Assert.AreEqual(1, onTime);
    }

    [TestMethod]
    public void ADisabledTimer_AndOneWhoseIntervalIs0_RaiseNothing()
    {
        var (disabled, zero) = UI.Run(() =>
        {
            var off = Show(100, enabled: false);
            var stopped = Show(0);
            var result = ((off.Advance(1000), off.Timer.IsRunning), (stopped.Advance(1000), stopped.Timer.IsRunning));
            off.Window.Close();
            stopped.Window.Close();
            return result;
        });

        Assert.AreEqual((0, false), disabled);
        Assert.AreEqual((0, false), zero);
    }

    [TestMethod]
    public void StoppingATimer_DropsATickNotYetRaised_AndStartingItAgain_CountsAWholeInterval()
    {
        var (pendingDropped, early, onTime) = UI.Run(() =>
        {
            var shown = Show(1000);
            shown.Clock.Advance(TimeSpan.FromMilliseconds(1000));
            shown.Instance.Set(P.Enabled, false);
            Dispatcher.UIThread.RunJobs();
            var pendingDropped = shown.Sink.Raised.Count;
            shown.Advance(500);
            shown.Instance.Set(P.Enabled, true);
            var early = shown.Advance(999);
            var onTime = shown.Advance(1);
            shown.Window.Close();
            return (pendingDropped, early, onTime);
        });

        Assert.AreEqual(0, pendingDropped);
        Assert.AreEqual(0, early);
        Assert.AreEqual(1, onTime);
    }

    [TestMethod]
    public void ANewInterval_StartsTheIntervalAgain()
    {
        var ticks = UI.Run(() =>
        {
            var shown = Show(1000);
            shown.Advance(600);
            shown.Instance.Set(P.Interval, 800);
            var ticks = new[] { shown.Advance(799), shown.Advance(1) };
            shown.Window.Close();
            return ticks;
        });

        CollectionAssert.AreEqual(new[] { 0, 1 }, ticks);
    }

    [TestMethod]
    public void ATimerTakenOffItsForm_Stops_AndPutBack_RunsAgain()
    {
        var (off, offRunning, back) = UI.Run(() =>
        {
            var shown = Show(100);
            shown.Canvas.Children.Remove(shown.Timer);
            var off = shown.Advance(1000);
            var offRunning = shown.Timer.IsRunning;
            shown.Canvas.Children.Add(shown.Timer);
            var back = shown.Advance(100);
            shown.Window.Close();
            return (off, offRunning, back);
        });

        Assert.AreEqual(0, off);
        Assert.IsFalse(offRunning);
        Assert.AreEqual(1, back);
    }

    [TestMethod]
    public void ATimer_DrawsNothing_AndTakesNoFocus()
    {
        var (visible, focusable, hit) = UI.Run(() =>
        {
            var shown = Show(100);
            var result = (shown.Timer.IsVisible, shown.Timer.Focusable, shown.Timer.IsHitTestVisible);
            shown.Window.Close();
            return result;
        });

        Assert.IsFalse(visible);
        Assert.IsFalse(focusable);
        Assert.IsFalse(hit);
    }
}
