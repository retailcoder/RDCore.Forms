using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// What a form shows while the program runs without DoEvents. Between two Values these tests run no job of the dispatcher, as such a program
// does: the forced tick stands for the drawing thread, and draws what it was sent alone. The clock is the test's.
[TestClass]
public sealed class ProgressDrawingTests
{
    // On the bar at a quarter and at three quarters of its 200 pixels, and on the form.
    private static readonly PixelPoint[] Points = [new(50, 10), new(150, 10), new(300, 200)];

    private static readonly Color Red = Color.FromRgb(255, 0, 0);

    private sealed record Shown(RDFormsFormWindow Window, ComponentInstance Root, ComponentInstance Bar, RecordingSink Sink, FakeTimeProvider Clock)
    {
        public Color[] Frame()
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = Window.GetLastRenderedFrame() ?? throw new InvalidOperationException("no frame was rendered");
            return PictureControlTests.PixelsOf(frame, Points);
        }
    }

    // A program's forms count on one clock.
    private static Shown Show(FakeTimeProvider? shared = null)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        var bar = new ComponentInstance(ComponentClasses.ProgressBar, "Bar1").Set(P.Width, 200d).Set(P.Height, 20d);
        bar.SetContainer(root);
        new ComponentInstance(ComponentClasses.Timer, "Timer1").Set(P.Interval, 100).Set(P.Enabled, true).SetContainer(root);
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        var sink = new RecordingSink();
        var clock = shared ?? new FakeTimeProvider();
        RDFormsControl.SetEventSink(window, sink);
        RDFormsControl.SetTimeProvider(window, clock);
        window.Closing += (_, _) => RDFormsControl.SetEventSink(window, null);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        sink.Raised.Clear();
        return new Shown(window, root, bar, sink, clock);
    }

    [TestMethod]
    public void SettingTheValue_DrawsWhatTheFormWaitsToDraw_AndHandlesNoInputNoPostAndNoTimer()
    {
        var (before, after, during, afterwards) = UI.Run(() =>
        {
            var shown = Show();
            var before = shown.Frame();
            Dispatcher.UIThread.Post(() => shown.Sink.Raised.Add("input"), DispatcherPriority.Input);
            Dispatcher.UIThread.Post(() => shown.Sink.Raised.Add("post"));
            shown.Clock.Advance(TimeSpan.FromMilliseconds(100));
            shown.Root.Set(P.BackColor, FormColor.FromRgb(255, 0, 0));
            shown.Bar.Set(P.ProgressBarValue, 50d);
            var during = shown.Sink.Raised.ToList();
            var after = shown.Frame();
            Dispatcher.UIThread.RunJobs();
            var afterwards = shown.Sink.Raised.ToList();
            shown.Window.Close();
            return (before, after, during, afterwards);
        });

        Assert.AreEqual(before[0], before[1], "the bar is empty");
        Assert.AreNotEqual(before[0], after[0], "the bar is filled to its half");
        // the form shows through the rest of the bar.
        Assert.AreNotEqual(after[0], after[1], "and no further");
        Assert.AreEqual(Red, after[2], "the form's new colour is drawn with it");
        Expect.Lines(["Bar1.Changed"], during);
        // They were waiting.
        CollectionAssert.AreEquivalent(new[] { "Bar1.Changed", "post", "input", "Timer1.Timer" }, afterwards);
    }

    [TestMethod]
    public void ValuesTooSoonAfterADraw_AreNotDrawn_AndTheHostDrawsTheLastOnceItIsDue()
    {
        var (early, last, first, due, done) = UI.Run(() =>
        {
            var shown = Show();
            shown.Bar.Set(P.ProgressBarValue, 10d);
            shown.Frame();
            shown.Bar.Set(P.ProgressBarValue, 50d);
            shown.Bar.Set(P.ProgressBarValue, 90d);
            shown.Clock.Advance(TimeSpan.FromMilliseconds(3));
            var first = RDFormsFormWindow.DrawProgress();
            var early = shown.Frame();
            shown.Clock.Advance(first ?? TimeSpan.Zero);
            var due = RDFormsFormWindow.DrawProgress();
            var last = shown.Frame();
            var done = RDFormsFormWindow.DrawProgress();
            shown.Window.Close();
            return (early, last, first, due, done);
        });

        Assert.AreEqual(ProgressDrawing.Interval - TimeSpan.FromMilliseconds(3), first);
        Assert.AreEqual(early[0], early[1], "neither 50 nor 90 is drawn");
        Assert.AreNotEqual(early[0], last[0], "90 is drawn");
        Assert.AreEqual(last[0], last[1], "90 is drawn");
        Assert.IsNotNull(due, "the drawing thread has not taken it yet");
        Assert.IsNull(done);
    }

    // The drawing thread takes one draw at a time: a Value set while it has one is not sent, and is not forgotten.
    [TestMethod]
    public void AValueSetWhileTheDrawingThreadIsBusy_IsDrawnOnceItIsFree()
    {
        var (busy, last) = UI.Run(() =>
        {
            var shown = Show();
            shown.Bar.Set(P.ProgressBarValue, 10d);
            shown.Clock.Advance(ProgressDrawing.Interval);
            shown.Bar.Set(P.ProgressBarValue, 90d);
            var busy = shown.Frame();
            shown.Clock.Advance(ProgressDrawing.Interval);
            RDFormsFormWindow.DrawProgress();
            var last = shown.Frame();
            shown.Window.Close();
            return (busy, last);
        });

        Assert.AreEqual(busy[0], busy[1], "10 is drawn, and 90 is not");
        Assert.AreNotEqual(busy[0], last[0], "90 is drawn");
    }

    // A draw draws every form, so two bars that change in turn draw no more often than one.
    [TestMethod]
    public void AValueTooSoonAfterADrawForAnotherForm_IsNotDrawnUntilItIsDue()
    {
        var (early, last) = UI.Run(() =>
        {
            var first = Show();
            var second = Show(first.Clock);
            first.Bar.Set(P.ProgressBarValue, 10d);
            first.Frame();
            second.Bar.Set(P.ProgressBarValue, 90d);
            var early = second.Frame();
            first.Clock.Advance(ProgressDrawing.Interval);
            RDFormsFormWindow.DrawProgress();
            var last = second.Frame();
            first.Window.Close();
            second.Window.Close();
            return (early, last);
        });

        Assert.AreEqual(early[0], early[1], "90 is not drawn");
        Assert.AreNotEqual(early[0], last[0], "90 is drawn");
    }

    [TestMethod]
    public void AHiddenOrClosedForm_AsksForNoDraw_AndTheValueOwedOnAnotherIsStillDrawn()
    {
        var (last, hidden, closed) = UI.Run(() =>
        {
            var form = Show();
            var other = Show(form.Clock);
            form.Bar.Set(P.ProgressBarValue, 10d);
            form.Frame();
            form.Bar.Set(P.ProgressBarValue, 90d);
            other.Bar.Set(P.ProgressBarValue, 20d);
            other.Window.Hide();
            form.Clock.Advance(ProgressDrawing.Interval);
            RDFormsFormWindow.DrawProgress();
            var last = form.Frame();
            other.Bar.Set(P.ProgressBarValue, 30d);
            var hidden = RDFormsFormWindow.DrawProgress();
            form.Bar.Set(P.ProgressBarValue, 50d);
            form.Window.Close();
            var closed = RDFormsFormWindow.DrawProgress();
            other.Window.Close();
            return (last, hidden, closed);
        });

        Assert.AreEqual(last[0], last[1], "90 is drawn: the bar is filled past both points");
        Assert.AreNotEqual(last[0], last[2], "the bar is not the form's colour");
        Assert.IsNull(hidden);
        Assert.IsNull(closed);
    }
}
