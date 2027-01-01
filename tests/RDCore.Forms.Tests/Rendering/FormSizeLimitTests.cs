using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using RDCore.Forms.Xaml;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using PlatformState = Avalonia.Controls.WindowState;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// MinWidth, MinHeight, MaxWidth and MaxHeight of a form in the format 2026.1: the inside's in the document, the whole window's in code.
[TestClass]
public sealed class FormSizeLimitTests
{
    private static FormDefinition Read(string body, string attributes = "Width=\"480\" Height=\"320\"")
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\" {attributes}>{body}</Form>");
        Assert.IsEmpty(read.Diagnostics);
        return read.Form!;
    }

    private static RDFormsFormWindow Window(FormDefinition form, RecordingSink sink)
    {
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        return window;
    }

    private static void Show(Window window)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    // What the window system tells a window: a size and a state, one after the other.
    private static void Tell(Window window, Size? client, PlatformState? state, WindowResizeReason reason = WindowResizeReason.Unspecified)
    {
        if (client is { } size)
            ((Action<Size, WindowResizeReason>)typeof(ITopLevelImpl).GetProperty("Resized")!.GetValue(window.PlatformImpl)!)(size, reason);
        if (state is { } now)
            ((Action<PlatformState>)typeof(IWindowImpl).GetProperty("WindowStateChanged")!.GetValue(window.PlatformImpl)!)(now);
        Dispatcher.UIThread.RunJobs();
    }

    // The frame Windows gives a window. A headless window has none, and loses this one as it is shown or resized.
    private static RDFormsFormWindow Framed(FormDefinition form, RecordingSink sink)
    {
        var window = Window(form, sink);
        typeof(TopLevel).GetProperty(nameof(TopLevel.FrameSize))!.SetValue(window, new Size(window.ClientSize.Width + 16, window.ClientSize.Height + 39));
        return window;
    }

    private static double Code(RDFormsFormWindow window, PropertyDefinition<double> property) => window.ExtentOf(property, CodeUnit.Pixel);

    private static void Code(RDFormsFormWindow window, PropertyDefinition<double> property, double value) => window.SetExtent(property, value, CodeUnit.Pixel);

    private static string Inside(RDFormsFormWindow window) =>
        string.Create(CultureInfo.InvariantCulture, $"{window.Root.Get(P.Width)}x{window.Root.Get(P.Height)}");

    private static int Resizes(RecordingSink sink)
    {
        var resizes = sink.Raised.Count(raised => raised == "Form1.Resize");
        sink.Raised.Clear();
        return resizes;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWidthPastALimit_IsTheLimit_WithOneResize_AndNoneTheNextTime(bool isShown)
    {
        var steps = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var form = Read("");
            var window = isShown ? Window(form, sink) : Framed(form, sink);
            if (isShown)
                Show(window);
            sink.Raised.Clear();
            Code(window, P.MinWidth, 320);
            Code(window, P.MaxWidth, 600);
            List<string> result = [$"{Resizes(sink)}"];
            foreach (var width in new double[] { 240, 200, 700, 400 })
            {
                Code(window, P.Width, width);
                result.Add(string.Create(CultureInfo.InvariantCulture, $"{width}: {Code(window, P.Width)} {Resizes(sink)}"));
            }
            window.Close();
            return result;
        });

        Expect.Lines(["0", "240: 320 1", "200: 320 0", "700: 600 1", "400: 400 1"], steps);
    }

    [TestMethod]
    [DataRow("MinWidth=\"320\"", 240, 100, "320x100")]
    [DataRow("MaxHeight=\"200\"", 240, 300, "240x200")]
    [DataRow("MinWidth=\"320\" MaxWidth=\"300\"", 240, 100, "320x100", DisplayName = "a smallest size above the largest one wins")]
    [DataRow("MinWidth=\"480\" MaxWidth=\"480\"", 900, 100, "480x100", DisplayName = "equal limits")]
    [DataRow("MinWidth=\"0\" MaxWidth=\"0\"", 1, 900, "1x900", DisplayName = "0 is no limit")]
    public void TheLimitsOfADocument_AreItsInsides(string limits, double width, double height, string expected)
    {
        var inside = UI.Run(() =>
        {
            var window = Window(Read("", $"Width=\"480\" Height=\"200\" {limits}"), new RecordingSink());
            window.Root.Set(P.Width, width).Set(P.Height, height);
            var result = Inside(window);
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, inside);
    }

    // The distances of a control are the document's, and its place the window's.
    [TestMethod]
    public void ADocumentSmallerThanItsSmallestSize_OpensAtIt_WithItsControlsThere()
    {
        var (read, inside, left, resizes) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var form = Read("<CommandButton Name=\"cmd\" Left=\"96\" Width=\"96\" Anchor=\"Right\" />", "Width=\"200\" Height=\"100\" MinWidth=\"320\"");
            var read = form.Root.Get(P.Width);
            var window = Window(form, sink);
            var result = (read, Inside(window), form.Find("cmd")!.Get(P.Left), Resizes(sink));
            window.Close();
            return result;
        });

        Assert.AreEqual((200d, "320x100", 216d, 0), (read, inside, left, resizes));
    }

    [TestMethod]
    public void ALimitSetPastTheFormsSize_GivesItThatSize_WithOneResize()
    {
        var steps = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Framed(Read(""), sink);
            List<string> result = [];
            void Step(PropertyDefinition<double> property, double value)
            {
                Code(window, property, value);
                result.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{property.Name} {Code(window, property)}: {Code(window, P.Width)}x{Code(window, P.Height)} inside {Inside(window)}, {Resizes(sink)}"));
                // A headless window loses its frame as it is resized.
                typeof(TopLevel).GetProperty(nameof(TopLevel.FrameSize))!.SetValue(window, new Size(window.ClientSize.Width + 16, window.ClientSize.Height + 39));
            }
            Step(P.MinWidth, Code(window, P.Width));
            Step(P.MinWidth, 616);
            Step(P.MaxHeight, 239);
            Step(P.MinWidth, 0);
            Step(P.MinWidth, 10);
            window.Close();
            return result;
        });

        Expect.Lines(
        [
            "MinWidth 496: 496x359 inside 480x320, 0",
            "MinWidth 616: 616x359 inside 600x320, 1",
            "MaxHeight 239: 616x239 inside 600x200, 1",
            "MinWidth 0: 616x239 inside 600x200, 0",
            "MinWidth 10: 616x239 inside 600x200, 0",
        ], steps);
    }

    [TestMethod]
    public void AMove_PastBothLimits_RaisesOneResize()
    {
        var (inside, resizes) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Read("", "Width=\"480\" Height=\"320\" MinWidth=\"300\" MinHeight=\"200\""), sink);
            window.Invoke(window.Root, M.Move, [.. new[] { 0f, 0f, 100f, 100f }.Select(FormValue.FromSingle)], CodeUnit.Pixel);
            var result = (Inside(window), Resizes(sink));
            window.Close();
            return result;
        });

        Assert.AreEqual(("300x200", 1), (inside, resizes));
    }

    [TestMethod]
    public void ANegativeLimit_IsAnInvalidPropertyValue_AndChangesNothing()
    {
        var (number, limit) = UI.Run(() =>
        {
            var window = Window(Read(""), new RecordingSink());
            Code(window, P.MinWidth, 300);
            var error = Assert.ThrowsExactly<FormErrorException>(() => Code(window, P.MinWidth, -1));
            var result = (error.Error, Code(window, P.MinWidth));
            window.Close();
            return result;
        });

        Assert.AreEqual((FormError.InvalidPropertyValue, 300d), (number, limit));
    }

    // A minimised form has no size, and a maximised one gets no larger than its limits, with one Resize though the window system gives it more. A limit set
    // meanwhile waits for the restore.
    [TestMethod]
    public void AMinimisedFormIgnoresItsLimits_AndAMaximisedOneStopsAtThem()
    {
        var steps = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Read("", "Width=\"480\" Height=\"320\" MinWidth=\"300\" MinHeight=\"200\" MaxWidth=\"500\""), sink);
            Show(window);
            List<string> result = [];
            void Step(string name)
            {
                result.Add($"{name}: {Inside(window)}, {Code(window, P.MinWidth)}, {Resizes(sink)}");
            }
            Step("shown");
            Tell(window, null, PlatformState.Minimized);
            Step("minimised");
            Tell(window, new Size(480, 320), PlatformState.Normal);
            Step("restored");
            Tell(window, new Size(1024, 700), PlatformState.Maximized);
            Step("maximised");
            Code(window, P.MaxWidth, 400);
            Step("limited");
            Tell(window, new Size(480, 320), PlatformState.Normal);
            Step("restored");
            result.Add($"no wider than {window.MaxWidth}");
            window.Close();
            return result;
        });

        Expect.Lines(
        [
            "shown: 480x320, 300, 1", "minimised: 0x0, 300, 1", "restored: 480x320, 300, 1", "maximised: 500x700, 300, 1", "limited: 500x700, 300, 0",
            "restored: 400x320, 300, 1", "no wider than 400",
        ], steps);
    }

    // The size a form is restored to is its own, within the limits set while it was maximised or not.
    [TestMethod]
    public void AFormWhoseLimitsChangedWhileItWasMaximised_IsRestoredToItsOwnSize()
    {
        var steps = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Read("", "Width=\"480\" Height=\"320\" MaxWidth=\"600\""), sink);
            Show(window);
            Resizes(sink);
            Tell(window, new Size(1024, 700), PlatformState.Maximized);
            List<string> result = [$"{Inside(window)}, {Resizes(sink)}"];
            Code(window, P.MaxWidth, 550);
            Code(window, P.MaxHeight, 400);
            Dispatcher.UIThread.RunJobs();
            result.Add($"{Inside(window)}, {Resizes(sink)}");
            Tell(window, new Size(480, 320), PlatformState.Normal);
            result.Add($"{Inside(window)}, {Resizes(sink)}, no larger than {window.MaxWidth}x{window.MaxHeight}");
            window.Close();
            return result;
        });

        Expect.Lines(["600x700, 1", "600x700, 0", "480x320, 1, no larger than 550x400"], steps);
    }

    // A window system that gives the window more than its limits, as a tiling one can: the form takes what the window shows, once.
    [TestMethod]
    public void AWindowGivenMoreThanItsLimits_HasThem_AndRaisesOneResize()
    {
        var steps = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Read("", "Width=\"480\" Height=\"320\" MinHeight=\"200\" MaxWidth=\"500\""), sink);
            Show(window);
            Resizes(sink);
            Tell(window, new Size(1024, 100), null);
            var result = new[] { $"{Inside(window)}, {Resizes(sink)}" };
            window.Close();
            return result;
        });

        Expect.Lines(["500x200, 1"], steps);
    }

    // What stops the user: the window system has the limits of the client area, the menu bar over the form's included.
    [TestMethod]
    public void TheWindow_HasTheLimitsOfTheForm_WithItsMenuBar()
    {
        var (none, limited, bar, hidden) = UI.Run(() =>
        {
            var form = Read("<Menu Name=\"mnuFile\" Caption=\"File\" />");
            var window = Window(form, new RecordingSink());
            (double, double, double, double) Limits() => (window.MinWidth, window.MaxWidth, window.MinHeight, window.MaxHeight);
            Show(window);
            var none = Limits();
            form.Root.Set(P.MinWidth, 300d).Set(P.MaxWidth, 500d).Set(P.MinHeight, 200d).Set(P.MaxHeight, 400d);
            var limited = Limits();
            var bar = window.ClientSize.Height - 320;
            form.Find("mnuFile")!.Set(P.Visible, false);
            Dispatcher.UIThread.RunJobs();
            var result = (none, limited, bar, Limits());
            window.Close();
            return result;
        });

        Assert.AreEqual((0d, double.PositiveInfinity, 0d, double.PositiveInfinity), none);
        Assert.IsGreaterThan(0d, bar);
        Assert.AreEqual((300d, 500d, 200 + bar, 400 + bar), limited);
        Assert.AreEqual((300d, 500d, 200d, 400d), hidden);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AMenuBarWiderThanTheForm_WidensTheWindowOfAnotherFormatAlone(bool is2026)
    {
        var width = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 60d).Set(P.Height, 100d);
            root.Format = is2026 ? FormFormat.V2026_1 : FormFormat.Former;
            for (var i = 0; i < 6; i++)
                new ComponentInstance(ComponentClasses.Menu, $"mnu{i}").Set(P.Caption, "A long caption").SetContainer(root);
            var window = Window(new FormDefinition(root), new RecordingSink());
            Show(window);
            var result = window.ClientSize.Width;
            window.Close();
            return result;
        });

        Assert.AreEqual(is2026, width == 60);
    }

    [TestMethod]
    public void AFormOfAnotherFormat_HasNoLimits()
    {
        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"F\" Width=\"100\" MinWidth=\"320\" />");
        var root = read.Form!.Root;
        root.Set(P.Width, 90d);

        Assert.AreEqual((1, "MinWidth", 90d), (read.Diagnostics.Count, root.UnmodelledProperties.Single().Name, root.Get(P.Width)));
        Assert.IsFalse(root.TrySet(P.MinWidth, 320d));
        foreach (var type in new[] { ComponentClasses.MDIForm, ComponentClasses.UserControl, ComponentClasses.PropertyPage, ComponentClasses.PictureBox })
            Assert.IsFalse(type.Has(P.MinWidth), type.TypeName);
    }

    [TestMethod]
    public void ALimit_IsWrittenToTheDocument_AsItWasRead()
    {
        var form = Read("", "Width=\"480\" Height=\"320\" MinWidth=\"300\"");

        StringAssert.Contains(FormXaml.Write(form), "MinWidth=\"300\"");
    }
}
