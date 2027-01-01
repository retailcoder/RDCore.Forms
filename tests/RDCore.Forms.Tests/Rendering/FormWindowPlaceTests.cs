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
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A form's Left, Top, Width and Height as code reads and sets them: the whole window's. The values in twips are VB6's, native and p-code
// agreeing, at 96 DPI, where a window's frame is 16 x 39 pixels: 8 on the left, the right and the bottom, and 31 on top.
[TestClass]
public sealed class FormWindowPlaceTests
{
    // The form VB6 was measured with: ClientLeft 60, ClientTop 345, ClientWidth 4680 and ClientHeight 3195.
    private static ComponentInstance Form() => new ComponentInstance(ComponentClasses.Form, "Form1")
        .Set(P.Left, 4d).Set(P.Top, 23d).Set(P.Width, 312d).Set(P.Height, 213d).Set(P.StartUpPosition, StartUpPosition.Manual)
        .Set(P.ScaleMode, ScaleMode.Twip);

    private static ComponentInstance WithMenu(ComponentInstance root)
    {
        var menu = new ComponentInstance(ComponentClasses.Menu, "mnuFile").Set(P.Caption, "&File");
        menu.SetContainer(root);
        return root;
    }

    private static RDFormsFormWindow Window(ComponentInstance root, RecordingSink? sink = null)
    {
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink ?? new RecordingSink());
        return window;
    }

    // A window that is not shown, with the frame Windows gives one. A headless window has none, and loses this one as it is shown or
    // resized.
    private static RDFormsFormWindow Framed(ComponentInstance root, RecordingSink? sink = null)
    {
        var window = Window(root, sink);
        typeof(TopLevel).GetProperty(nameof(TopLevel.FrameSize))!
            .SetValue(window, new Size(window.ClientSize.Width + 16, window.ClientSize.Height + 39));
        return window;
    }

    private static void Show(RDFormsFormWindow window)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    // What the window system does as the user moves the window, then tells it.
    private static void Drag(RDFormsFormWindow window, int x, int y)
    {
        var place = new PixelPoint(x, y);
        typeof(IWindowImpl).GetMethod("Move")!.Invoke(window.PlatformImpl, [place]);
        ((Action<PixelPoint>)typeof(IWindowBaseImpl).GetProperty("PositionChanged")!.GetValue(window.PlatformImpl)!)(place);
    }

    private static double Read(RDFormsFormWindow window, PropertyDefinition<double> property, CodeUnit unit = CodeUnit.VB6) =>
        Math.Round(window.ExtentOf(property, unit), 6);

    private static string Place(RDFormsFormWindow window, CodeUnit unit = CodeUnit.VB6) =>
        $"{Read(window, P.Left, unit)} {Read(window, P.Top, unit)}";

    private static string All(RDFormsFormWindow window, CodeUnit unit = CodeUnit.VB6) =>
        $"{Place(window, unit)} {Read(window, P.Width, unit)} {Read(window, P.Height, unit)}";

    private static string Inside(RDFormsFormWindow window) =>
        $"{Math.Round(window.Root.Get(P.ScaleWidth), 6)} {Math.Round(window.Root.Get(P.ScaleHeight), 6)}";

    private static FormValue S(double value) => FormValue.FromSingle((float)value);

    [TestMethod]
    [DataRow(false, DisplayName = "Left, then Top")]
    [DataRow(true, DisplayName = "Move")]
    public void LeftAndTopSetByCode_MoveTheWindow(bool move)
    {
        var (position, read) = UI.Run(() =>
        {
            var window = Window(Form());
            Show(window);
            if (move)
                window.Invoke(window.Root, M.Move, [S(600), S(900)], CodeUnit.VB6);
            else
            {
                window.SetExtent(P.Left, 600, CodeUnit.VB6);
                window.SetExtent(P.Top, 900, CodeUnit.VB6);
            }
            var result = (window.Position, Place(window));
            window.Close();
            return result;
        });

        Assert.AreEqual(new PixelPoint(40, 60), position);
        Assert.AreEqual("600 900", read);
    }

    [TestMethod]
    public void AFormNotShown_ReadsAndSetsItsWholeWindow_AsVB6Does()
    {
        var steps = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Framed(Form(), sink);
            List<string> result = [$"Load: {All(window)} | {Inside(window)}"];
            void Step(string name, Action change)
            {
                sink.Raised.Clear();
                change();
                result.Add($"{name}: {All(window)} | {Inside(window)} | {sink.Raised.Count(e => e == "Form1.Resize")}");
            }
            Step("Move", () => window.Invoke(window.Root, M.Move, [S(1200), S(1200), S(6000), S(4500)], CodeUnit.VB6));
            Step("the same Move", () => window.Invoke(window.Root, M.Move, [S(1200), S(1200), S(6000), S(4500)], CodeUnit.VB6));
            Step("Width", () => window.SetExtent(P.Width, 7000, CodeUnit.VB6));
            Step("Height", () => window.SetExtent(P.Height, 5000, CodeUnit.VB6));
            Step("Left and Top", () => window.Invoke(window.Root, M.Move, [S(600), S(600)], CodeUnit.VB6));
            window.Close();
            return result;
        });

        Expect.Lines(
        [
            "Load: -60 -120 4920 3780 | 4680 3195",
            "Move: 1200 1200 6000 4500 | 5760 3915 | 1",
            "the same Move: 1200 1200 6000 4500 | 5760 3915 | 0",
            "Width: 1200 1200 7000 4500 | 6765 3915 | 1",
            "Height: 1200 1200 7000 5000 | 6765 4410 | 1",
            "Left and Top: 600 600 7000 5000 | 6765 4410 | 0",
        ], steps);
    }

    [TestMethod]
    public void AResizeHandler_ReadsTheWidthThatWasSet()
    {
        var read = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Framed(Form(), sink);
            List<double> result = [];
            sink.Handler += (_, raised, _) =>
            {
                if (ReferenceEquals(raised, Events.Resize))
                    result.Add(Read(window, P.Width));
            };
            window.SetExtent(P.Width, 7000, CodeUnit.VB6);
            window.Close();
            return result;
        });

        CollectionAssert.AreEqual(new[] { 7000d }, read);
    }

    [TestMethod]
    public void InPixels_TheWidthIsTheWindows_AndTheRootHoldsTheInside()
    {
        var (read, held) = UI.Run(() =>
        {
            var window = Framed(Form());
            window.SetExtent(P.Width, 400, CodeUnit.Pixel);
            var result = (Read(window, P.Width, CodeUnit.Pixel), window.Root.Get(P.Width));
            window.Close();
            return result;
        });

        Assert.AreEqual(400d, read);
        Assert.AreEqual(384d, held);
    }

    [TestMethod]
    [DataRow(CodeUnit.Pixel, ScaleMode.Pixel, 500d, 300d)]
    [DataRow(CodeUnit.VB6, ScaleMode.Twip, 7500d, 4500d)]
    public void TheInsideWanted_PlusTheWindowLessItsInside_GivesThatInside(CodeUnit unit, ScaleMode scale, double width, double height)
    {
        var inside = UI.Run(() =>
        {
            var window = Framed(WithMenu(Form().Set(P.ScaleMode, scale)));
            var root = window.Root;
            // Me.Width = x + (Me.Width - Me.ScaleWidth), and the same down.
            window.SetExtent(P.Width, width + (window.ExtentOf(P.Width, unit) - root.Get(P.ScaleWidth)), unit);
            window.SetExtent(P.Height, height + (window.ExtentOf(P.Height, unit) - root.Get(P.ScaleHeight)), unit);
            var result = Inside(window);
            window.Close();
            return result;
        });

        Assert.AreEqual($"{width} {height}", inside);
    }

    [TestMethod]
    public void AMenuBar_IsInTheHeight_AndHidingIt_KeepsTheInsideAndThePlace()
    {
        var (bar, shown, hidden, back) = UI.Run(() =>
        {
            var window = Framed(WithMenu(Form()));
            window.SetExtent(P.Top, 900, CodeUnit.VB6);
            string State() => $"{Read(window, P.Top)} {Read(window, P.Height, CodeUnit.Pixel)} {window.Root.Get(P.ScaleHeight)}";
            var before = State();
            var height = window.MenuBar.DesiredSize.Height;
            var menu = window.Root.Contents[0];
            menu.Set(P.Visible, false);
            var without = State();
            menu.Set(P.Visible, true);
            var result = (height, before, without, State());
            window.Close();
            return result;
        });

        Assert.IsGreaterThan(0, bar);
        Assert.AreEqual($"900 {Math.Round(213 + 39 + bar, 4)} 3195", shown);
        Assert.AreEqual("900 252 3195", hidden);
        Assert.AreEqual(shown, back);
    }

    // The bar has the height it is given on the screen before its window is shown: Form_Load reads the Height that Form_Activate does.
    [TestMethod]
    public void AMenuBar_MeasuredBeforeTheWindowIsShown_HasItsHeightOnTheScreen()
    {
        var (before, after, bar) = UI.Run(() =>
        {
            var window = Window(WithMenu(Form()));
            var loaded = window.ExtentOf(P.Height, CodeUnit.Pixel);
            Show(window);
            var result = (loaded, window.ExtentOf(P.Height, CodeUnit.Pixel), window.MenuBar.Bounds.Height);
            window.Close();
            return result;
        });

        Assert.IsGreaterThan(0, bar);
        Assert.AreEqual(213 + bar, after, 0.001);
        Assert.AreEqual(after, before, 0.001);
    }

    [TestMethod]
    public void AMenuBarHidden_BetweenASetHeightAndShow_LeavesTheInsideItsSize()
    {
        var (before, after) = UI.Run(() =>
        {
            var window = Window(WithMenu(Form()));
            window.SetExtent(P.Height, 300, CodeUnit.Pixel);
            var inside = window.Root.Get(P.Height);
            window.Root.Contents[0].Set(P.Visible, false);
            Show(window);
            var result = (inside, window.Root.Get(P.Height));
            window.Close();
            return result;
        });

        Assert.IsLessThan(300, before);
        Assert.AreEqual(before, after);
    }

    // As on X11, where the frame a window was thought to have is another one once it is shown.
    [TestMethod]
    public void AFrameThatIsAnotherOneAsTheWindowIsShown_KeepsTheSizeThatWasSet_WithOneResize()
    {
        var (width, inside, resizes) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Framed(Form(), sink);
            window.SetExtent(P.Width, 400, CodeUnit.Pixel);
            sink.Raised.Clear();
            Show(window);
            var result = (Read(window, P.Width, CodeUnit.Pixel), window.Root.Get(P.Width), sink.Raised.Count(e => e == "Form1.Resize"));
            window.Close();
            return result;
        });

        Assert.AreEqual(400d, width);
        Assert.AreEqual(400d, inside);
        Assert.AreEqual(1, resizes);
    }

    // The frame is told with the client size the window already has: the root takes what the frame leaves, and keeps it.
    [TestMethod]
    public void AFrameToldAfterTheWindowIsShown_KeepsTheWidthThatWasSet_WithOneResize()
    {
        var (width, inside, resizes) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Form(), sink);
            window.SetExtent(P.Width, 400, CodeUnit.Pixel);
            Show(window);
            sink.Raised.Clear();
            typeof(TopLevel).GetProperty(nameof(TopLevel.FrameSize))!
                .SetValue(window, new Size(window.ClientSize.Width + 16, window.ClientSize.Height + 39));
            var told = Activator.CreateInstance(typeof(WindowResizedEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null,
                [window.ClientSize, WindowResizeReason.Unspecified], null);
            typeof(RDFormsFormWindow).GetMethod("OnResized", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [told]);
            var result = (Read(window, P.Width, CodeUnit.Pixel), window.Root.Get(P.Width), sink.Raised.Count(e => e == "Form1.Resize"));
            window.Close();
            return result;
        });

        Assert.AreEqual(400d, width);
        Assert.AreEqual(384d, inside);
        Assert.AreEqual(1, resizes);
    }

    [TestMethod]
    public void AWindowNotShownYet_ResizedByTheWindowSystem_LeavesTheRootsSize()
    {
        var (width, height, resizes) = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = Window(Form(), sink);
            typeof(IWindowImpl).GetMethod("Resize")!.Invoke(window.PlatformImpl, [new Size(400, 300), WindowResizeReason.Unspecified]);
            Dispatcher.UIThread.RunJobs();
            var result = (window.Root.Get(P.Width), window.Root.Get(P.Height), sink.Raised.Count(e => e == "Form1.Resize"));
            window.Close();
            return result;
        });

        Assert.AreEqual(312d, width);
        Assert.AreEqual(213d, height);
        Assert.AreEqual(0, resizes);
    }

    [TestMethod]
    public void TheUserMovingTheWindow_ChangesLeftAndTop_AndMinimisingItDoesNot()
    {
        var (moved, minimised, next) = UI.Run(() =>
        {
            var window = Window(Form());
            Show(window);
            window.SetExtent(P.Left, 600, CodeUnit.VB6);
            Drag(window, 100, 200);
            var there = Place(window);
            Drag(window, -32000, -32000);
            var away = Place(window);
            Drag(window, 100, 200);
            // Left set after it leaves the window where the user put it, down.
            window.SetExtent(P.Left, 750, CodeUnit.VB6);
            var result = (there, away, window.Position);
            window.Close();
            return result;
        });

        Assert.AreEqual("1500 3000", moved);
        Assert.AreEqual("1500 3000", minimised);
        Assert.AreEqual(new PixelPoint(50, 200), next);
    }

    [TestMethod]
    public void LeftSetBeforeAManualFormIsShown_IsWhereItOpens()
    {
        var (x, left) = UI.Run(() =>
        {
            var window = Window(Form());
            window.SetExtent(P.Left, 600, CodeUnit.VB6);
            Show(window);
            var result = (window.Position.X, Read(window, P.Left));
            window.Close();
            return result;
        });

        Assert.AreEqual(40, x);
        Assert.AreEqual(600d, left);
    }

    [TestMethod]
    public void ALeftSetOnTheModel_MovesTheWindow_LessItsFrame()
    {
        var x = UI.Run(() =>
        {
            var window = Framed(Form());
            window.Root.Set(P.Left, 100d);
            var result = window.Position.X;
            window.Close();
            return result;
        });

        Assert.AreEqual(92, x);
    }

    [TestMethod]
    [DataRow(WindowResizeReason.User, DisplayName = "A border dragged")]
    [DataRow(WindowResizeReason.Unspecified, DisplayName = "Maximised or snapped")]
    public void TheUserResizingAFormWithAMenu_GivesTheRootTheInside_WithoutTheBar(WindowResizeReason reason)
    {
        var (height, bar, read) = UI.Run(() =>
        {
            var window = Window(WithMenu(Form()));
            Show(window);
            typeof(IWindowImpl).GetMethod("Resize")!.Invoke(window.PlatformImpl, [new Size(400, 300), reason]);
            Dispatcher.UIThread.RunJobs();
            var result = (window.Root.Get(P.Height), window.MenuBar.Bounds.Height, window.ExtentOf(P.Height, CodeUnit.Pixel));
            window.Close();
            return result;
        });

        Assert.IsGreaterThan(0, bar);
        Assert.AreEqual(Math.Round(300 - bar), height);
        Assert.AreEqual(300, read, 0.5);
    }

    [TestMethod]
    public void AManualFormsFile_DoesNotMoveItsWindow_AndKeepsItsInsideWhenItIsWrittenBack()
    {
        var (position, written) = UI.Run(() =>
        {
            var form = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"Form1\" Left=\"100\" Top=\"50\" "
                                     + "Width=\"312\" Height=\"213\" />").Form!;
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            Show(window);
            var result = (window.Position, FormXaml.Write(form));
            window.Close();
            return result;
        });

        Assert.AreEqual(new PixelPoint(0, 0), position);
        Assert.Contains("Width=\"312\"", written);
        Assert.Contains("Height=\"213\"", written);
    }

    [TestMethod]
    public void AnyOtherProperty_IsRefused()
    {
        UI.Run(() =>
        {
            var window = Window(Form());
            Assert.ThrowsExactly<ArgumentException>(() => window.ExtentOf(P.ScaleWidth, CodeUnit.Pixel));
            Assert.ThrowsExactly<ArgumentException>(() => window.SetExtent(P.ScaleWidth, 1, CodeUnit.Pixel));
            window.Close();
        });
    }
}
