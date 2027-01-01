using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using FormState = RDCore.Forms.Model.WindowState;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

[TestClass]
public sealed class FormEventTests
{
    private static ComponentInstance Root(string name = "Form1", ScaleMode scaleMode = ScaleMode.Twip) =>
        new ComponentInstance(ComponentClasses.Form, name).Set(P.Width, 320d).Set(P.Height, 240d).Set(P.ScaleMode, scaleMode);

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double left, double top,
        double width, double height)
    {
        var component = new ComponentInstance(type, name).Set(P.Left, left).Set(P.Top, top).Set(P.Width, width).Set(P.Height, height);
        component.SetContainer(container);
        return component;
    }

    // A window with its sink, shown, with what it raised as it was shown kept.
    private static RDFormsFormWindow Open(ComponentInstance root, RecordingSink sink)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        return window;
    }

    // What the window system tells a window as the user clicks its close box, or resizes it. Avalonia keeps these off its public
    // API, so they are reached as the window system reaches them, on the window's platform implementation.
    private static void CloseBox(Window window)
    {
        var closing = (Func<WindowCloseReason, bool>)typeof(IWindowImpl).GetProperty("Closing")!.GetValue(window.PlatformImpl)!;
        closing(WindowCloseReason.WindowClosing);
    }

    private static void Resize(Window window, Size clientSize, WindowResizeReason reason)
    {
        typeof(IWindowImpl).GetMethod("Resize")!.Invoke(window.PlatformImpl, [clientSize, reason]);
        Dispatcher.UIThread.RunJobs();
    }

    private static int Resizes(RecordingSink sink) => sink.Raised.Count(e => e == "Form1.Resize");

    private static void Answer(RecordingSink sink, EventDefinition definition, Action<FormValue[]> handler) =>
        sink.Handler += (_, raised, arguments) =>
        {
            if (ReferenceEquals(raised, definition))
                handler(arguments);
        };

    [TestMethod]
    public void Shown_TheFormRaisesResizeThenActivate_ThenItsGotFocus_WithNoControlToTakeIt_ThenPaint()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            var result = sink.Raised.ToList();
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Activate", "Form1.GotFocus", "Form1.Paint"], raised);
    }

    [TestMethod]
    public void ASizeSetFromCode_RaisesOneResize_PaintAsItGrows_AndNoneForTheSameSize()
    {
        var raised = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            root.Set(P.Width, 400d);
            Dispatcher.UIThread.RunJobs();
            root.Set(P.Width, 400d);
            root.Set(P.Height, 200d);
            Dispatcher.UIThread.RunJobs();
            var result = (sink.Raised.ToList(), window.View.Bounds.Width);
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Paint", "Form1.Resize"], raised.Item1);
        Assert.AreEqual(400, raised.Width);
    }

    [TestMethod]
    [DataRow(WindowResizeReason.User, DisplayName = "A border dragged")]
    [DataRow(WindowResizeReason.Unspecified, DisplayName = "Maximised or snapped")]
    public void TheUserResizingTheWindow_SetsTheRootsSize_AndRaisesOneResize(WindowResizeReason reason)
    {
        var (raised, width, height) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            Resize(window, new Size(400, 300), reason);
            var result = (sink.Raised.ToList(), root.Get(P.Width), root.Get(P.Height));
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Paint"], raised);
        Assert.AreEqual(400d, width);
        Assert.AreEqual(300d, height);
    }

    [TestMethod]
    public void TheUserRestoringTheWindow_GivesTheRootItsSizeBack_AndRaisesOneResize()
    {
        var (resizes, width, height) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            Resize(window, new Size(400, 300), WindowResizeReason.Unspecified);
            sink.Raised.Clear();
            Resize(window, new Size(320, 240), WindowResizeReason.Unspecified);
            var result = (Resizes(sink), root.Get(P.Width), root.Get(P.Height));
            window.Close();
            return result;
        });

        Assert.AreEqual(1, resizes);
        Assert.AreEqual(320d, width);
        Assert.AreEqual(240d, height);
    }

    // The answers to a size the form asked for, and to a change of scaling.
    [TestMethod]
    [DataRow(WindowResizeReason.Layout)]
    [DataRow(WindowResizeReason.Application)]
    [DataRow(WindowResizeReason.DpiChange)]
    public void AResizeThatIsNotTheUsers_LeavesTheRootsSize_AndRaisesNoResize(WindowResizeReason reason)
    {
        var (resizes, width, height) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            Resize(window, new Size(400, 300), reason);
            var result = (Resizes(sink), root.Get(P.Width), root.Get(P.Height));
            window.Close();
            return result;
        });

        Assert.AreEqual(0, resizes);
        Assert.AreEqual(320d, width);
        Assert.AreEqual(240d, height);
    }

    // A frame at 125% or 150% leaves the root a fraction, and the window has whole screen pixels.
    [TestMethod]
    [DataRow(240d, 0, DisplayName = "Neither side changed")]
    [DataRow(300d, 1, DisplayName = "Only the height changed")]
    public void AWidthWithinAPixelOfTheWindows_StaysAsItIs(double height, int expected)
    {
        var (resizes, width, inside) = UI.Run(() =>
        {
            var root = Root().Set(P.Width, 389.33);
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            Resize(window, new Size(389, height), WindowResizeReason.Unspecified);
            var result = (Resizes(sink), root.Get(P.Width), root.Get(P.Height));
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, resizes);
        Assert.AreEqual(389.33, width);
        Assert.AreEqual(height, inside);
    }

    [TestMethod]
    public void ABorderDraggedByOnePixel_SetsTheWidth_WhereTheRootHeldAFraction()
    {
        var (resizes, width) = UI.Run(() =>
        {
            var root = Root().Set(P.Width, 389.6);
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            Resize(window, new Size(389, 240), WindowResizeReason.User);
            var result = (Resizes(sink), root.Get(P.Width));
            window.Close();
            return result;
        });

        Assert.AreEqual(1, resizes);
        Assert.AreEqual(389d, width);
    }

    [TestMethod]
    public void AResizeHandlerThatSetsTheWidth_IsCalledOnceMore_AndKeepsItsWidth()
    {
        var (resizes, width, height) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            Answer(sink, Events.Resize, _ => root.Set(P.Width, 500d));
            Resize(window, new Size(400, 300), WindowResizeReason.Unspecified);
            var result = (Resizes(sink), root.Get(P.Width), root.Get(P.Height));
            window.Close();
            return result;
        });

        Assert.AreEqual(2, resizes);
        Assert.AreEqual(500d, width);
        Assert.AreEqual(300d, height);
    }

    // X11 gives the same reason as it confirms a size that code set. The headless window is given the handle of an X11 one.
    [TestMethod]
    public void AnX11Window_ResizedForNoStatedReason_LeavesTheRootsSize()
    {
        var (resizes, width, height) = UI.Run(() =>
        {
            var root = Root();
            var sink = new RecordingSink();
            var window = Open(root, sink);
            window.PlatformImpl!.GetType().GetField("<Handle>k__BackingField",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(window.PlatformImpl, new PlatformHandle(IntPtr.Zero, "XID"));
            sink.Raised.Clear();
            Resize(window, new Size(400, 300), WindowResizeReason.Unspecified);
            var result = (Resizes(sink), root.Get(P.Width), root.Get(P.Height));
            window.Close();
            return result;
        });

        Assert.AreEqual(0, resizes);
        Assert.AreEqual(320d, width);
        Assert.AreEqual(240d, height);
    }

    [TestMethod]
    public void AFormShownAgainAfterHide_RaisesNoResize()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            window.Hide();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var result = sink.Raised.ToList();
            window.Close();
            return result;
        });

        Assert.DoesNotContain("Form1.Resize", raised);
    }

    private static List<string> WithoutPaint(RecordingSink sink) => sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)).ToList();

    [TestMethod]
    public void AFormShownAgainAfterHide_WithNoOtherFormActivated_RaisesActivateAlone_AtEachShow()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            for (var again = 0; again < 2; again++)
            {
                window.Hide();
                Dispatcher.UIThread.RunJobs();
                window.Show();
                Dispatcher.UIThread.RunJobs();
            }
            var result = WithoutPaint(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Activate", "Form1.GotFocus", "Form1.Activate", "Form1.Activate"], raised);
    }

    [TestMethod]
    public void ADisabledFormShownAgainAfterHide_RaisesActivateOnceItIsEnabledAndActivated()
    {
        var (disabled, enabled) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var root = Root();
            var window = Open(root, sink);
            sink.Raised.Clear();
            window.Hide();
            root.Set(P.Enabled, false);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var whileDisabled = TakeRaised(sink);
            root.Set(P.Enabled, true);
            window.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = (whileDisabled, TakeRaised(sink));
            window.Close();
            return result;
        });

        Assert.IsEmpty(disabled);
        Expect.Lines(["Form1.Activate"], enabled);
    }

    // As X11 can: the window is active before it is hidden and after it is shown again, and no change is told.
    [TestMethod]
    public void AFormShownAgainAfterHide_WithNoActivationTold_RaisesActivateAlone()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            window.PlatformImpl!.GetType().GetProperty("Deactivated")!.SetValue(window.PlatformImpl, null);
            window.Hide();
            window.ShowActivated = false;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var result = WithoutPaint(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Activate"], raised);
    }

    // The owner's activation, told after the call that hides the dialog, comes after the next show has begun.
    [TestMethod]
    public void AModalFormShownInALoopUntilItIsValid_RaisesOneActivateAtEachShow()
    {
        var activated = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var owner = Open(Root("Form1"), sink);
            var dialog = new RDFormsFormWindow(new FormDefinition(Root("Form2")), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(dialog, sink);
            sink.Raised.Clear();
            for (var show = 1; show <= 3; show++)
            {
                _ = dialog.ShowDialog(owner);
                Dispatcher.UIThread.RunJobs();
                if (show < 3)
                    dialog.Hide();
            }
            var result = sink.Raised.Where(e => e.EndsWith(".Activate", StringComparison.Ordinal)).ToList();
            dialog.Close();
            owner.Close();
            return result;
        });

        Expect.Lines(["Form2.Activate", "Form1.Activate", "Form2.Activate", "Form1.Activate", "Form2.Activate"], activated);
    }

    [TestMethod]
    public void AModalFormHiddenOverItsOwner_ThenShownAgain_RaisesTheSwitchOnceEachWay()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var owner = Open(Root("Form1"), sink);
            var dialog = new RDFormsFormWindow(new FormDefinition(Root("Form2")), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(dialog, sink);
            sink.Raised.Clear();
            _ = dialog.ShowDialog(owner);
            Dispatcher.UIThread.RunJobs();
            dialog.Hide();
            // The window system activates the owner of a dialog that hides.
            owner.Activate();
            Dispatcher.UIThread.RunJobs();
            _ = dialog.ShowDialog(owner);
            Dispatcher.UIThread.RunJobs();
            var result = WithoutPaint(sink);
            dialog.Close();
            owner.Close();
            return result;
        });

        Expect.Lines(["Form2.Resize", "Form1.LostFocus", "Form1.Deactivate", "Form2.Activate", "Form2.GotFocus",
            "Form2.LostFocus", "Form2.Deactivate", "Form1.Activate", "Form1.GotFocus",
            "Form1.LostFocus", "Form1.Deactivate", "Form2.Activate", "Form2.GotFocus"], raised);
    }

    [TestMethod]
    public void AFormActivatedInsideTheShowThatShowsItAgain_RaisesOneActivate()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Root("Form1"), sink);
            var second = Open(Root("Form2"), sink);
            second.Hide();
            first.Activate();
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            ShowActivatedInside(second, () =>
            {
                second.Show();
                sink.Raised.Add("Show returns");
            });
            var result = WithoutPaint(sink);
            second.Close();
            first.Close();
            return result;
        });

        Expect.Lines(["Form1.LostFocus", "Form1.Deactivate", "Form2.Activate", "Form2.GotFocus", "Show returns"], raised);
    }

    [TestMethod]
    public void AFormItsActivateHidesInsideTheShow_RaisesNoSecondActivate()
    {
        var activations = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Root("Form1"), sink);
            var second = Open(Root("Form2"), sink);
            second.Hide();
            first.Activate();
            Dispatcher.UIThread.RunJobs();
            Answer(sink, Events.Activate, _ => second.Hide());
            sink.Raised.Clear();
            ShowActivatedInside(second, second.Show);
            var result = sink.Raised.Count(e => e == "Form2.Activate");
            second.Close();
            first.Close();
            return result;
        });

        Assert.AreEqual(1, activations);
    }

    [TestMethod]
    public void AnotherFormActivated_RaisesLostFocusAndDeactivateOnTheActiveOne_ThenActivateAndGotFocus()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Root("Form1"), sink);
            var second = Open(Root("Form2"), sink);
            first.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)).ToList();
            second.Close();
            first.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Activate", "Form1.GotFocus",
            "Form2.Resize", "Form1.LostFocus", "Form1.Deactivate", "Form2.Activate", "Form2.GotFocus",
            "Form2.LostFocus", "Form2.Deactivate", "Form1.Activate", "Form1.GotFocus"], raised);
    }

    [TestMethod]
    public void AnotherApplicationTakingTheActivationAndGivingItBack_RaisesNothing()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var form = Open(Root(), sink);
            sink.Raised.Clear();
            var other = new Window();
            other.Show();
            Dispatcher.UIThread.RunJobs();
            form.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = sink.Raised.ToList();
            other.Close();
            form.Close();
            return result;
        });

        Assert.IsEmpty(raised);
    }

    [TestMethod]
    public void AFormWhoseRootIsDisabled_IsShownWithoutBeingActivated()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root().Set(P.Enabled, false), sink);
            window.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = sink.Raised.ToList();
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize", "Form1.Paint"], raised);
    }

    // Windows and macOS activate a window inside its show, before Avalonia raises Opened: the headless platform posts the activation instead.
    private static void ShowActivatedInside(RDFormsFormWindow window, Action show)
    {
        void OnShown(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.IsVisibleProperty && window.IsVisible)
                ((Action)window.PlatformImpl!.GetType().GetProperty("Activated")!.GetValue(window.PlatformImpl)!)();
        }
        window.PropertyChanged += OnShown;
        show();
        window.PropertyChanged -= OnShown;
        Dispatcher.UIThread.RunJobs();
    }

    private static List<string> TakeRaised(RecordingSink sink)
    {
        var raised = WithoutPaint(sink);
        sink.Raised.Clear();
        return raised;
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Hidden each time")]
    [DataRow(true, DisplayName = "Hidden, then unloaded")]
    public void AModalFormItsActivateHidesOrUnloads_ShownTwice_EndsEachTime(bool unloads)
    {
        var (first, second, activated) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var owner = Open(Root("Form1"), sink);
            var dialog = new RDFormsFormWindow(new FormDefinition(Root("Form2")), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(dialog, sink);
            var activations = 0;
            sink.Handler = (source, raised, _) =>
            {
                if (!ReferenceEquals(source, dialog.Root) || !ReferenceEquals(raised, Events.Activate))
                    return;
                if (++activations == 2 && unloads)
                    dialog.Unload();
                else
                    dialog.Hide();
            };
            sink.Raised.Clear();
            Task? modal = null;
            // A task that has not completed by now never does: nothing is left to run.
            ShowActivatedInside(dialog, () => modal = dialog.ShowDialog(owner));
            var firstEnded = modal!.IsCompleted;
            ShowActivatedInside(dialog, () => modal = dialog.ShowDialog(owner));
            var result = (firstEnded, modal.IsCompleted, TakeRaised(sink).Where(e => e.EndsWith(".Activate", StringComparison.Ordinal)).ToList());
            if (dialog.PlatformImpl is not null)
                dialog.Close();
            owner.Close();
            return result;
        });

        Assert.IsTrue(first, "The first show has not ended.");
        Assert.IsTrue(second, "The second show has not ended.");
        Expect.Lines(["Form2.Activate", "Form1.Activate", "Form2.Activate", "Form1.Activate"], activated);
    }

    [TestMethod]
    public void AFormShownAgain_ActivatedInsideItsShow_RaisesResizeForItsNewState_ThenTheSwitch_ThenItsControlsGotFocus()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var first = Open(Root("Form1"), sink);
            var root = Root("Form2");
            Add(root, ComponentClasses.TextBox, "Text1", 0, 0, 80, 19);
            var second = Open(root, sink);
            second.Hide();
            root.Set(P.WindowState, FormState.Maximized);
            first.Activate();
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            ShowActivatedInside(second, second.Show);
            var result = TakeRaised(sink);
            second.Close();
            first.Close();
            return result;
        });

        Expect.Lines(["Form2.Resize", "Form1.LostFocus", "Form1.Deactivate", "Form2.Activate", "Text1.GotFocus"], raised);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "By its first Resize")]
    [DataRow(true, DisplayName = "By a host's handler of Opened")]
    public void AFormHiddenAsItIsFirstShown_RaisesNoActivate_UntilItIsShownAgain(bool byTheHost)
    {
        var (hidden, shown) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = new RDFormsFormWindow(new FormDefinition(Root()), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(window, sink);
            void HideIt(object? sender, EventArgs e) => window.Hide();
            if (byTheHost)
                window.Opened += HideIt;
            else
                Answer(sink, Events.Resize, _ => window.Hide());
            ShowActivatedInside(window, window.Show);
            window.Opened -= HideIt;
            var whileHidden = TakeRaised(sink);
            ShowActivatedInside(window, window.Show);
            var result = (whileHidden, TakeRaised(sink));
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize"], hidden);
        Expect.Lines(["Form1.Activate", "Form1.GotFocus"], shown);
    }

    [TestMethod]
    public void AFormTheWindowSystemShowsWithoutActivatingIt_RaisesActivateOnceItIsActivated()
    {
        var (shown, activated) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = new RDFormsFormWindow(new FormDefinition(Root()), TestLetCoercion.Instance) { ShowActivated = false };
            RDFormsControl.SetEventSink(window, sink);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var notActivated = TakeRaised(sink);
            window.Activate();
            Dispatcher.UIThread.RunJobs();
            var result = (notActivated, TakeRaised(sink));
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.Resize"], shown);
        Expect.Lines(["Form1.Activate", "Form1.GotFocus"], activated);
    }

    [TestMethod]
    public void TheCloseBox_RaisesQueryUnloadWithMode0_ThenUnload_AndCloses()
    {
        var (raised, open) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            CloseBox(window);
            Dispatcher.UIThread.RunJobs();
            return (sink.Raised.ToList(), window.IsVisible);
        });

        Expect.Lines(["Form1.QueryUnload(Integer 0, Integer 0)", "Form1.Unload(Integer 0)"], raised);
        Assert.IsFalse(open);
    }

    [TestMethod]
    [DataRow("QueryUnload")]
    [DataRow("Unload")]
    public void ACancelSet_KeepsTheWindowOpen(string cancelledIn)
    {
        var (raised, open) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            Answer(sink, cancelledIn == "Unload" ? Events.Unload : Events.QueryUnload, arguments => arguments[0] = FormValue.FromInteger(-1));
            CloseBox(window);
            Dispatcher.UIThread.RunJobs();
            var result = (sink.Raised.ToList(), window.IsVisible);
            window.Close();
            return result;
        });

        Expect.Lines(cancelledIn == "Unload"
            ? ["Form1.QueryUnload(Integer 0, Integer 0)", "Form1.Unload(Integer 0)"]
            : ["Form1.QueryUnload(Integer 0, Integer 0)"], raised);
        Assert.IsTrue(open);
    }

    [TestMethod]
    public void TheCloseBox_OfAWindowWithAnUnloadRequestHandler_RaisesNothing_KeepsItOpen_AndHandsTheHandlerMode0()
    {
        var (raised, modes, open, closed) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            var requested = new List<int>();
            window.UnloadRequestHandler = requested.Add;
            CloseBox(window);
            Dispatcher.UIThread.RunJobs();
            var stillOpen = window.IsVisible;
            // The host closes the window once its program has unloaded the form.
            window.Close();
            Dispatcher.UIThread.RunJobs();
            return (sink.Raised.ToList(), requested, stillOpen, !window.IsVisible);
        });

        Assert.IsEmpty(raised);
        CollectionAssert.AreEqual(new[] { 0 }, modes);
        Assert.IsTrue(open);
        Assert.IsTrue(closed);
    }

    [TestMethod]
    public void Unload_RaisesQueryUnloadWithMode1_ThenUnload_AndAnUnloadInsideThemDoesNothing()
    {
        var (raised, unloaded, inner, open) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            bool? nested = null;
            Answer(sink, Events.QueryUnload, _ => nested = window.Unload());
            var result = window.Unload();
            Dispatcher.UIThread.RunJobs();
            return (sink.Raised.ToList(), result, nested, window.IsVisible);
        });

        Expect.Lines(["Form1.QueryUnload(Integer 0, Integer 1)", "Form1.Unload(Integer 0)"], raised);
        Assert.IsTrue(unloaded);
        Assert.IsFalse(inner);
        Assert.IsFalse(open);
    }

    [TestMethod]
    public void CloseFromCode_RaisesNeitherQueryUnloadNorUnload()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            window.Close();
            return sink.Raised.ToList();
        });

        Assert.IsEmpty(raised);
    }

    // A left press and release on the view at a point, as the press's click count says: 2 for a double click's second. The count is
    // given, so that no double-click time decides it.
    private static void Click(RDFormsFormWindow window, Point at, int clickCount)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
        var point = window.View.TranslatePoint(at, window) ?? at;
        window.View.RaiseEvent(new PointerPressedEventArgs(window.View, pointer, window, point, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, clickCount));
        window.View.RaiseEvent(new PointerReleasedEventArgs(window.View, pointer, window, point, 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
        Dispatcher.UIThread.RunJobs();
    }

    [TestMethod]
    public void ADoubleClickOnNoControl_RaisesTheFormsDblClick_InPlaceOfTheSecondMouseDown_AndNoSecondClick()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            Click(window, new Point(300, 10), 1);
            Click(window, new Point(300, 10), 2);
            var result = sink.WithoutMoves;
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.MouseDown(Integer 1, Integer 0, Single 4500, Single 150)", "Form1.MouseUp(Integer 1, Integer 0, Single 4500, Single 150)",
            "Form1.Click", "Form1.DblClick(Boolean False)", "Form1.MouseUp(Integer 1, Integer 0, Single 4500, Single 150)"], raised);
    }

    [TestMethod]
    [DataRow(ScaleMode.Twip, "Single 4500, Single 150")]
    [DataRow(ScaleMode.Pixel, "Single 300, Single 10")]
    public void APressOnNoControl_IsTheForms_InItsScale_WithClickAfterMouseUp(ScaleMode scaleMode, string at)
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(scaleMode: scaleMode), sink);
            sink.Raised.Clear();
            window.MouseDown(new Point(300, 10), MouseButton.Left);
            window.MouseUp(new Point(300, 10), MouseButton.Left);
            var result = sink.WithoutMoves;
            window.Close();
            return result;
        });

        Expect.Lines([$"Form1.MouseDown(Integer 1, Integer 0, {at})", $"Form1.MouseUp(Integer 1, Integer 0, {at})", "Form1.Click"], raised);
    }

    [TestMethod]
    [DataRow(MouseButton.Right, 2)]
    [DataRow(MouseButton.Middle, 4)]
    public void TheForm_RaisesClick_ForEveryButton(MouseButton button, int vbButton)
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            window.MouseDown(new Point(300, 10), button);
            window.MouseUp(new Point(250, 150), button);
            var result = sink.WithoutMoves;
            window.Close();
            return result;
        });

        Expect.Lines([$"Form1.MouseDown(Integer {vbButton}, Integer 0, Single 4500, Single 150)",
            $"Form1.MouseUp(Integer {vbButton}, Integer 0, Single 3750, Single 2250)", "Form1.Click"], raised);
    }

    [TestMethod]
    public void AReleaseOverAControl_GivesTheFormItsMouseUp_AndNoClick()
    {
        var raised = UI.Run(() =>
        {
            var root = Root();
            Add(root, ComponentClasses.Label, "Label1", 10, 80, 80, 17);
            var sink = new RecordingSink();
            var window = Open(root, sink);
            sink.Raised.Clear();
            window.MouseDown(new Point(300, 10), MouseButton.Left);
            window.MouseUp(new Point(21, 83), MouseButton.Left);
            var result = sink.WithoutMoves;
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.MouseDown(Integer 1, Integer 0, Single 4500, Single 150)",
            "Form1.MouseUp(Integer 1, Integer 0, Single 315, Single 1245)"], raised);
    }

    [TestMethod]
    public void AKeyWithNoControlFocused_IsTheForms()
    {
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Open(Root(), sink);
            sink.Raised.Clear();
            window.KeyPress(Key.K, RawInputModifiers.None, PhysicalKey.K, "k");
            window.KeyTextInput("k");
            window.KeyRelease(Key.K, RawInputModifiers.None, PhysicalKey.K, "k");
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyTextInput("é");
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            var result = sink.Raised.Where(e => e.Contains(".Key", StringComparison.Ordinal)).ToList();
            window.Close();
            return result;
        });

        Expect.Lines(["Form1.KeyDown(Integer 75, Integer 0)", "Form1.KeyPress(Integer 107)", "Form1.KeyUp(Integer 75, Integer 0)",
            "Form1.KeyDown(Integer 8, Integer 0)", "Form1.KeyPress(Integer 8)", "Form1.KeyPress(Integer 233)",
            "Form1.KeyDown(Integer 9, Integer 0)"], raised);
    }

    // The KeyPreview cases measured with VB6 for a TextBox: the form's KeyDown sets 88 (x) to 0, and its KeyPress sets 122 (z) to 0 and
    // 101 (e) to 69.
    [TestMethod]
    [DataRow(false, "k", "k", "D75,P107,C,U75")]
    [DataRow(true, "k", "k", "FD75,D75,FP107,P107,C,FU75,U75")]
    [DataRow(true, "x", "x", "FD88,FP120,P120,C,FU88,U88")]
    [DataRow(true, "z", "", "FD90,D90,FP122,FU90,U90")]
    [DataRow(true, "e", "E", "FD69,D69,FP101,P69,C,FU69,U69")]
    public void WithKeyPreview_TheFormRaisesEachKeyEventBeforeTheTextBox(bool preview, string typed, string text, string events)
    {
        var (raised, after) = UI.Run(() =>
        {
            var root = Root().Set(P.KeyPreview, preview);
            var text1 = Add(root, ComponentClasses.TextBox, "Text1", 8, 8, 120, 21);
            var sink = new RecordingSink();
            var window = Open(root, sink);
            var box = (RDFormsTextBox)window.View.ControlOf(text1)!;
            box.Focus();
            Dispatcher.UIThread.RunJobs();
            var log = new List<string>();
            sink.Handler = (source, definition, arguments) =>
            {
                var form = ReferenceEquals(source, root);
                var code = arguments.Length > 0 ? arguments[0].AsInteger() : (short)0;
                var tag = definition.Name switch { "KeyDown" => "D", "KeyPress" => "P", "KeyUp" => "U", "Changed" => "C", _ => null };
                if (tag is null)
                    return;
                log.Add((form ? "F" : "") + tag + (tag == "C" ? "" : code.ToString()));
                if (form && tag == "D" && code == 88 || form && tag == "P" && code == 122)
                    arguments[0] = FormValue.FromInteger(0);
                if (form && tag == "P" && code == 101)
                    arguments[0] = FormValue.FromInteger(69);
            };
            var key = Key.A + (typed[0] - 'a');
            var physical = PhysicalKey.A + (typed[0] - 'a');
            window.KeyPress(key, RawInputModifiers.None, physical, typed);
            window.KeyTextInput(typed);
            window.KeyRelease(key, RawInputModifiers.None, physical, typed);
            var result = (string.Join(",", log), box.Text ?? "");
            window.Close();
            return result;
        });

        Assert.AreEqual(events, raised);
        Assert.AreEqual(text, after);
    }
}
