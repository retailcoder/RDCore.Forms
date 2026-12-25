using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using PlatformState = Avalonia.Controls.WindowState;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A form whose window is minimised, maximised and restored. The values in twips and the order of the events are VB6's.
[TestClass]
public sealed class FormWindowStateTests
{
    private static readonly Size Screen = new(1024, 700);

    private static ComponentInstance Root(double width = 320) =>
        new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, width).Set(P.Height, 240d);

    private static RDFormsFormWindow Window(ComponentInstance root, RecordingSink sink)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root));
        RDFormsControl.SetEventSink(window, sink);
        return window;
    }

    private static RDFormsFormWindow Open(ComponentInstance root, RecordingSink sink)
    {
        var window = Window(root, sink);
        Show(window);
        sink.Raised.Clear();
        return window;
    }

    private static void Show(Window window)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    // What the window system tells a window of its size and of its state, one after the other within one message. Avalonia keeps these off its
    // public API, so they are reached as the window system reaches them, on the window's platform implementation.
    private static void TellSize(Window window, Size client, WindowResizeReason reason = WindowResizeReason.Unspecified) =>
        ((Action<Size, WindowResizeReason>)typeof(ITopLevelImpl).GetProperty("Resized")!.GetValue(window.PlatformImpl)!)(client, reason);

    private static void TellState(Window window, PlatformState state) =>
        ((Action<PlatformState>)typeof(IWindowImpl).GetProperty("WindowStateChanged")!.GetValue(window.PlatformImpl)!)(state);

    private static void Minimize(Window window)
    {
        TellState(window, PlatformState.Minimized);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Maximize(Window window)
    {
        TellSize(window, Screen);
        TellState(window, PlatformState.Maximized);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Restore(Window window, Size? client = null)
    {
        TellSize(window, client ?? new Size(320, 240));
        TellState(window, PlatformState.Normal);
        Dispatcher.UIThread.RunJobs();
    }

    private static string SizeOf(ComponentInstance component) =>
        FormattableString.Invariant($"{component.Get(P.Width)} {component.Get(P.Height)}");

    // What the form raised since it was last asked, without the Paint a new size brings.
    private static string Raised(RecordingSink sink)
    {
        var raised = string.Join(", ", sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)));
        sink.Raised.Clear();
        return raised;
    }

    [TestMethod]
    public void TheUserMinimising_RaisesOneResize_WithNothingInside()
    {
        var (inside, raised, extents) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            var seen = "";
            sink.Handler = (_, _, _) => seen += $"{root.Get(P.ScaleWidth)} {root.Get(P.ScaleHeight)};";
            Minimize(window);
            var read = new[] { P.Left, P.Top, P.Width, P.Height }.Select(property => Math.Round(window.ExtentOf(property, CodeUnit.VB6), 6));
            var result = (seen, Raised(sink), string.Join(" ", read));
            window.Close();
            return result;
        });

        Assert.AreEqual("0 0;", inside);
        Assert.AreEqual("Form1.Resize", raised);
        Assert.AreEqual("-480000 -480000 2400 420", extents);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "The size, then the state, as Windows tells them")]
    [DataRow(false, DisplayName = "The state, then the size, as X11 does")]
    public void TheUserMaximising_RaisesOneResize_WithTheNewSize_WhicheverIsToldFirst(bool sizeFirst)
    {
        var (raised, size) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            if (sizeFirst)
                TellSize(window, Screen);
            TellState(window, PlatformState.Maximized);
            if (!sizeFirst)
                TellSize(window, Screen);
            Dispatcher.UIThread.RunJobs();
            var result = (Raised(sink), SizeOf(root));
            window.Close();
            return result;
        });

        Assert.AreEqual("Form1.Resize", raised);
        Assert.AreEqual("1024 700", size);
    }

    // Windows gives a window whole screen pixels: a form of 320.4 pixels comes back in a client area of 320.
    [TestMethod]
    [DataRow("min", DisplayName = "From minimised")]
    [DataRow("max", DisplayName = "From maximised")]
    [DataRow("max min", DisplayName = "From minimised, maximised before")]
    public void Restored_TheFormHasTheSizeItWasWritten_WithOneResize(string states)
    {
        var (raised, size, sized) = UI.Run(() =>
        {
            var root = Root(320.4);
            var sink = new RecordingSink();
            var window = Open(root, sink);
            foreach (var state in states.Split(' '))
            {
                if (state == "min")
                    Minimize(window);
                else
                    Maximize(window);
            }
            sink.Raised.Clear();
            Restore(window);
            var result = (Raised(sink), SizeOf(root), window.SizeToContent);
            window.Close();
            return result;
        });

        Assert.AreEqual("Form1.Resize", raised);
        Assert.AreEqual("320.4 240", size);
        Assert.AreEqual(SizeToContent.WidthAndHeight, sized);
    }

    [TestMethod]
    public void RestoredAtAnotherSize_AsOneSnappedFromMaximisedIs_TheFormTakesIt()
    {
        var (raised, size) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            Maximize(window);
            sink.Raised.Clear();
            Restore(window, new Size(512, 700));
            var result = (Raised(sink), SizeOf(root));
            window.Close();
            return result;
        });

        Assert.AreEqual("Form1.Resize", raised);
        Assert.AreEqual("512 700", size);
    }

    [TestMethod]
    public void AHostSettingTheRootsSizeWhileMaximised_SetsTheRestoredOne()
    {
        var (maximised, raised, restored) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            Maximize(window);
            sink.Raised.Clear();
            root.Set(P.Width, 500d);
            Dispatcher.UIThread.RunJobs();
            var before = (SizeOf(root), Raised(sink));
            Restore(window);
            var result = (before.Item1, before.Item2, SizeOf(root));
            window.Close();
            return result;
        });

        Assert.AreEqual("1024 700", maximised);
        Assert.AreEqual("", raised);
        Assert.AreEqual("500 240", restored);
    }

    // Moved to a screen of another scale, a window can have another size in pixels of the form's.
    [TestMethod]
    [DataRow("max", "900 600", DisplayName = "Maximised")]
    [DataRow("user", "900 600", DisplayName = "Resized by the user")]
    [DataRow("", "320 240", DisplayName = "Of the form's own size, which its layout gives back")]
    public void AChangeOfScale_IsFollowed_WhereTheWindowHasNotTheFormsOwnSize(string before, string expected)
    {
        var size = UI.Run(() =>
        {
            var root = Root();
            var window = Open(root, new RecordingSink());
            if (before == "max")
                Maximize(window);
            else if (before == "user")
                TellSize(window, new Size(400, 300), WindowResizeReason.User);
            Dispatcher.UIThread.RunJobs();
            TellSize(window, new Size(900, 600), WindowResizeReason.DpiChange);
            Dispatcher.UIThread.RunJobs();
            var result = SizeOf(root);
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, size);
    }

    [TestMethod]
    public void Minimised_AnAlignedBoxKeepsItsSize()
    {
        var (maximised, minimised) = UI.Run(() =>
        {
            var root = Root();
            var box = new ComponentInstance(ComponentClasses.PictureBox, "Picture1").Set(P.Height, 30d).Set(P.Align, Align.Top);
            box.SetContainer(root);
            var window = Open(root, new RecordingSink());
            Maximize(window);
            var before = SizeOf(box);
            Minimize(window);
            var result = (before, SizeOf(box));
            window.Close();
            return result;
        });

        Assert.AreEqual("1024 30", maximised);
        Assert.AreEqual("1024 30", minimised);
    }

    [TestMethod]
    public void AFormOpenedMinimised_GetsItsFocusAsItIsRestored_AfterItsResize_AndNoneTheNextTime()
    {
        var (shown, restored, again) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Root(), sink);
            window.WindowState = PlatformState.Minimized;
            Show(window);
            var first = Raised(sink);
            Restore(window);
            var second = Raised(sink);
            Minimize(window);
            Restore(window);
            var result = (first, second, Raised(sink));
            window.Close();
            return result;
        });

        Assert.AreEqual("Form1.Resize, Form1.Activate", shown);
        Assert.AreEqual("Form1.Resize, Form1.GotFocus", restored);
        Assert.AreEqual("Form1.Resize, Form1.Resize", again);
    }
}
