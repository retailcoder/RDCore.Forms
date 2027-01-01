using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using RDCore.Forms.Xaml;
using FormState = RDCore.Forms.Model.WindowState;
using M = RDCore.Forms.Model.Methods;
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

    private static RDFormsFormWindow Loaded(ComponentInstance root, RecordingSink sink)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        return window;
    }

    private static RDFormsFormWindow Open(ComponentInstance root, RecordingSink sink)
    {
        var window = Loaded(root, sink);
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

    private static int StateOf(RDFormsFormWindow window) =>
        Convert.ToInt32(window.Invoke(window.Root, M.WindowState, []).ClrValue, CultureInfo.InvariantCulture);

    private static void Assign(RDFormsFormWindow window, FormValue state) => window.Assign(window.Root, M.WindowState, [], state);

    // The states given to the window's platform implementation, in order: the window system changes the window for each.
    private static List<PlatformState> Asked(Window window)
    {
        var asked = new List<PlatformState>();
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty)
                asked.Add((PlatformState)e.NewValue!);
        };
        return asked;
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

    // Windows then restores the size it knows, the one before the program's.
    [TestMethod]
    public void MaximisedBeforeTheWindowHasTheSizeAProgramSet_TheFormIsRestoredToThatSize()
    {
        var (client, form) = UI.Run(() =>
        {
            var window = Open(Root(), new RecordingSink());
            window.SetExtent(P.Width, 500, CodeUnit.Pixel);
            Maximize(window);
            Restore(window);
            var result = (window.ClientSize.Width, window.ExtentOf(P.Width, CodeUnit.Pixel));
            window.Close();
            return result;
        });

        Assert.AreEqual(500d, client);
        Assert.AreEqual(500d, form);
    }

    [TestMethod]
    public void MadeSmallerByTheUser_ThenWiderByAProgram_TheWindowHasTheProgramsWidth()
    {
        var client = UI.Run(() =>
        {
            var window = Open(Root(), new RecordingSink());
            TellSize(window, new Size(200, 150), WindowResizeReason.User);
            Dispatcher.UIThread.RunJobs();
            window.SetExtent(P.Width, 500, CodeUnit.Pixel);
            Dispatcher.UIThread.RunJobs();
            var result = window.ClientSize;
            window.Close();
            return result;
        });

        Assert.AreEqual(new Size(500, 150), client);
    }

    // The headless window is given the handle of an X11 one, whose size for no stated reason is not the form's: the form stays as it was.
    [TestMethod]
    [DataRow(false, "400 300", DisplayName = "A border dragged")]
    [DataRow(true, "320 240", DisplayName = "A size X11 gave")]
    public void ASizeTheUserGaveTheWindow_IsTheWindowsStill_OnceMaximisedAndRestored(bool x11, string expected)
    {
        var (client, form, sized) = UI.Run(() =>
        {
            var root = Root();
            var window = Open(root, new RecordingSink());
            if (x11)
                window.PlatformImpl!.GetType().GetField("<Handle>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(window.PlatformImpl, new PlatformHandle(IntPtr.Zero, "XID"));
            TellSize(window, new Size(400, 300), x11 ? WindowResizeReason.Unspecified : WindowResizeReason.User);
            Dispatcher.UIThread.RunJobs();
            Maximize(window);
            Restore(window, new Size(400, 300));
            var result = (window.ClientSize, SizeOf(root), window.SizeToContent);
            window.Close();
            return result;
        });

        Assert.AreEqual(new Size(400, 300), client);
        Assert.AreEqual(expected, form);
        Assert.AreEqual(SizeToContent.Manual, sized);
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

    // A form of the format 2026.1 is laid out before its Resize: what that handler reads of an anchored and of a docked control is final, as the user sizes the
    // window, maximises it and restores it. While it is minimised they keep the places they had. Code moves a control held to the right where it says.
    [TestMethod]
    public void AFormOf2026_1_IsLaidOutBeforeItsResize_AndNotWhileItIsMinimised()
    {
        var log = UI.Run(() =>
        {
            var form = FormXaml.Read($"""
                <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Width="320" Height="240">
                  <CommandButton Name="cmd" Width="96" Height="32" Anchor="Right, Bottom" Margin="0, 0, 20, 20" />
                  <StatusBar Name="bar" Height="24" />
                </Form>
                """).Form!;
            var (command, bar) = (form.Find("cmd")!, form.Find("bar")!);
            string Places() => FormattableString.Invariant($"{command.Get(P.Left)},{command.Get(P.Top)} {bar.Get(P.Top)} {SizeOf(bar)}");
            var read = new List<string>();
            var sink = new RecordingSink
            {
                Handler = (source, raised, _) =>
                {
                    if (source == form.Root && raised.Name == "Resize")
                        read.Add(Places());
                },
            };
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(window, sink);
            Show(window);
            TellSize(window, new Size(400, 300), WindowResizeReason.User);
            Dispatcher.UIThread.RunJobs();
            Maximize(window);
            Minimize(window);
            Restore(window);
            window.Invoke(command, M.Move, [.. new[] { 10f, 20f, 50f, 30f }.Select(FormValue.FromSingle)], CodeUnit.Pixel);
            read.Add($"{Places()} {SizeOf(command)}");
            window.Close();
            return read;
        });

        Expect.Lines(["204,164 216 320 24", "284,224 276 400 24", "908,624 676 1024 24", "908,624 676 1024 24", "204,164 216 320 24", "10,20 216 320 24 50 30"], log);
    }

    [TestMethod]
    public void AFormOpenedMinimised_GetsItsFocusAsItIsRestored_AfterItsResize_AndNoneTheNextTime()
    {
        var (shown, restored, again) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Loaded(Root(), sink);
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

    // A form's file and its Load ask for a state, which is 0 to the program until the form is shown.
    [TestMethod]
    [DataRow(2, null, 2, DisplayName = "The file's 2")]
    [DataRow(0, 1, 1, DisplayName = "1 in Load")]
    [DataRow(2, 0, 0, DisplayName = "0 in Load of a form whose file has 2")]
    public void NotShown_AFormsStateReadsZero_AndTheFormOpensInTheOneAskedFor(int file, int? load, int expected)
    {
        var (before, after, inside, resizes) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Loaded(Root().Set(P.WindowState, (FormState)file), sink);
            if (load is { } asked)
                Assign(window, FormValue.FromInteger((short)asked));
            var read = StateOf(window);
            var seen = -1;
            sink.Handler = (_, raised, _) => seen = ReferenceEquals(raised, Events.Resize) ? StateOf(window) : seen;
            Show(window);
            var result = (read, StateOf(window), seen, sink.Raised.Count(e => e == "Form1.Resize"));
            window.Close();
            return result;
        });

        Assert.AreEqual(0, before);
        Assert.AreEqual(expected, after);
        Assert.AreEqual(expected, inside);
        Assert.AreEqual(1, resizes);
    }

    [TestMethod]
    [DataRow(new[] { 1 }, DisplayName = "0 to 1")]
    [DataRow(new[] { 2 }, DisplayName = "0 to 2")]
    [DataRow(new[] { 1, 0 }, DisplayName = "1 to 0")]
    [DataRow(new[] { 2, 1 }, DisplayName = "2 to 1")]
    [DataRow(new[] { 1, 2 }, DisplayName = "1 to 2")]
    [DataRow(new[] { 2, 1, 0 }, DisplayName = "2 to 1 to 0")]
    public void Assigned_AStateRaisesOneResize_InsideTheAssignment(int[] states)
    {
        var (inside, after, model) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            foreach (var state in states[..^1])
                Assign(window, FormValue.FromInteger((short)state));
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Assign(window, FormValue.FromInteger((short)states[^1]));
            var first = Raised(sink);
            Dispatcher.UIThread.RunJobs();
            var result = ((first, Raised(sink)), StateOf(window), window.Root.Get(P.WindowState));
            window.Close();
            return result;
        });

        Assert.AreEqual(("Form1.Resize", ""), inside);
        Assert.AreEqual(states[^1], after);
        Assert.AreEqual((FormState)states[^1], model);
    }

    // Windows restores a window minimised from maximised to maximised.
    [TestMethod]
    public void MinimisedFromMaximised_AFormAssignedNormal_GoesThroughMaximised()
    {
        var asked = UI.Run(() =>
        {
            var window = Open(Root(), new RecordingSink());
            Maximize(window);
            Minimize(window);
            var result = Asked(window);
            Assign(window, FormValue.FromInteger(0));
            window.Close();
            return result;
        });

        CollectionAssert.AreEqual(new[] { PlatformState.Maximized, PlatformState.Normal }, asked);
    }

    [TestMethod]
    public void TheUserMaximising_SetsTheStateAProgramReads()
    {
        var (read, model) = UI.Run(() =>
        {
            var window = Open(Root(), new RecordingSink());
            Maximize(window);
            var result = (StateOf(window), window.Root.Get(P.WindowState));
            window.Close();
            return result;
        });

        Assert.AreEqual(2, read);
        Assert.AreEqual(FormState.Maximized, model);
    }

    private static IEnumerable<object[]> Values =>
    [
        [FormValue.FromInteger(3), 380, 2], [FormValue.FromInteger(-1), 380, 2], [FormValue.FromBoolean(true), 380, 2],
        [FormValue.FromLong(32768), 6, 2], [FormValue.Null, 94, 2], [FormValue.FromString("x"), 13, 2],
        [FormValue.FromInteger(2), 0, 2], [FormValue.FromDouble(1.6), 0, 2], [FormValue.FromDouble(0.5), 0, 0],
        [FormValue.FromString("0"), 0, 0], [FormValue.Empty, 0, 0],
    ];

    [TestMethod]
    [DynamicData(nameof(Values))]
    public void AStateOfAnotherValue_IsCoercedOrRefused_AndARefusedOneChangesNothing(FormValue value, int error, int expected)
    {
        var (number, state, raised) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            Assign(window, FormValue.FromInteger(2));
            sink.Raised.Clear();
            var refused = 0;
            try
            {
                Assign(window, value);
            }
            catch (FormErrorException exception)
            {
                refused = exception.Error.Number;
            }
            Dispatcher.UIThread.RunJobs();
            var result = (refused, StateOf(window), Raised(sink));
            window.Close();
            return result;
        });

        Assert.AreEqual(error, number);
        Assert.AreEqual(expected, state);
        Assert.AreEqual(expected == 2 ? "" : "Form1.Resize", raised);
    }

    [TestMethod]
    public void Hidden_AFormKeepsTheStateItReads_AndIsShownInTheOneAskedForMeanwhile()
    {
        var (hidden, asked, shown, raised) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            Maximize(window);
            sink.Raised.Clear();
            window.Hide();
            // The platform implementation holds the state Windows shows the window in.
            var kept = (PlatformState)typeof(IWindowImpl).GetProperty("WindowState")!.GetValue(window.PlatformImpl)!;
            Assign(window, FormValue.FromInteger(0));
            var read = (StateOf(window), Raised(sink));
            Show(window);
            var result = (kept, read, StateOf(window), sink.Raised.Count(e => e == "Form1.Resize"));
            window.Close();
            return result;
        });

        Assert.AreEqual(PlatformState.Maximized, hidden);
        Assert.AreEqual((2, ""), asked);
        Assert.AreEqual(0, shown);
        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    [DataRow(1, DisplayName = "Minimised")]
    [DataRow(2, DisplayName = "Maximised")]
    public void APlaceOrASize_WhileNotNormal_IsError384_AndNothingChanges(int state)
    {
        var (errors, raised, during, after) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            string All() => string.Join(" ", new[] { P.Left, P.Top, P.Width, P.Height }.Select(p => window.ExtentOf(p, CodeUnit.Pixel)));
            var normal = All();
            Assign(window, FormValue.FromInteger((short)state));
            var before = All();
            sink.Raised.Clear();
            var refused = new List<int>();
            void Refused(Action call)
            {
                try
                {
                    call();
                    refused.Add(0);
                }
                catch (FormErrorException exception)
                {
                    refused.Add(exception.Error.Number);
                }
            }
            foreach (var property in new[] { P.Left, P.Top, P.Width, P.Height })
                Refused(() => window.SetExtent(property, 500, CodeUnit.Pixel));
            Refused(() => window.Invoke(root, M.Move, [FormValue.FromInteger(50)]));
            // The state is refused before a negative size is.
            Refused(() => window.Invoke(root, M.Move,
                [FormValue.FromInteger(50), FormValue.FromInteger(60), FormValue.FromInteger(-1), FormValue.FromInteger(500)]));
            var same = (before, All());
            var events = Raised(sink);
            Assign(window, FormValue.FromInteger(0));
            var result = (string.Join(" ", refused), events, same, (normal, All()));
            window.Close();
            return result;
        });

        Assert.AreEqual("384 384 384 384 384 384", errors);
        Assert.AreEqual("", raised);
        Assert.AreEqual(during.Item1, during.Item2);
        Assert.AreEqual(after.Item1, after.Item2);
    }

    // A scale is over the form's inside, and a minimised form has none. In a scale's own unit, there is nothing to measure.
    [TestMethod]
    public void Minimised_AFormTakesAScaleMode_AndRefusesAScaleOfItsOwn()
    {
        var (errors, mode, restored) = UI.Run(() =>
        {
            var root = Root().Set(P.ScaleMode, ScaleMode.Twip);
            var window = Open(root, new RecordingSink());
            Assign(window, FormValue.FromInteger(1));
            var refused = "";
            foreach (var property in new[] { P.ScaleWidth, P.ScaleHeight })
            {
                try
                {
                    RunTime.Assign(root, property, 100d, true);
                }
                catch (FormErrorException exception)
                {
                    refused += $"{exception.Error.Number} ";
                }
            }
            RunTime.Assign(root, P.ScaleMode, ScaleMode.Pixel, true);
            Assign(window, FormValue.FromInteger(0));
            var result = (refused, root.Get(P.ScaleMode), $"{root.Get(P.ScaleWidth)} {root.Get(P.ScaleHeight)}");
            window.Close();
            return result;
        });

        Assert.AreEqual("380 380 ", errors);
        Assert.AreEqual(ScaleMode.Pixel, mode);
        Assert.AreEqual("320 240", restored);
    }

    // The size is taken, with its own Resize, and is the one the form is restored to.
    [TestMethod]
    public void ASizeSetInLoadOfAFormThatOpensMaximised_IsTheRestoredOne()
    {
        var (loaded, restored) = UI.Run(() =>
        {
            var root = Root().Set(P.WindowState, FormState.Maximized);
            var sink = new RecordingSink();
            var window = Loaded(root, sink);
            window.SetExtent(P.Width, 400, CodeUnit.Pixel);
            var first = Raised(sink);
            Show(window);
            Assign(window, FormValue.FromInteger(0));
            var result = (first, window.ExtentOf(P.Width, CodeUnit.Pixel));
            window.Close();
            return result;
        });

        Assert.AreEqual("Form1.Resize", loaded);
        Assert.AreEqual(400d, restored);
    }
}
