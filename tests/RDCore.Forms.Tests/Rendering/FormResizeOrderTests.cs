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

// The order of Resize on a form in the format 2026.1: every control is in its place, then the form's, then those of the PictureBoxes the layout sized.
[TestClass]
public sealed class FormResizeOrderTests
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

    // The Resizes raised, in order, and what else a handler adds.
    private static RecordingSink Logging(List<string> log, Action<ComponentInstance>? onFormResize = null) => new()
    {
        Handler = (source, raised, _) =>
        {
            if (raised.Name != "Resize")
                return;
            log.Add(source.Name);
            if (source.Class == ComponentClasses.Form)
                onFormResize?.Invoke(source);
        },
    };

    private static string Taken(List<string> log)
    {
        var taken = string.Join(", ", log);
        log.Clear();
        return taken;
    }

    // A handler written for VB6's order on a form that is not ported, and for the final places on one of RDForms.
    [TestMethod]
    [DataRow(FormFormat.V2026_1, 336d)]
    [DataRow(FormFormat.VB6, 256d)]
    public void TheFormsResize_ReadsTheStatusBarsFinalPlace_ButOnAFormThatIsNotPorted(FormFormat format, double expected)
    {
        var (top, resizes) = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 480d).Set(P.Height, 320d);
            root.Format = format;
            var bar = new ComponentInstance(ComponentClasses.StatusBar, "StatusBar1").Set(P.Height, 24d);
            bar.SetContainer(root);
            if (format == FormFormat.V2026_1)
                bar.Set(P.Dock, DockSide.Bottom);
            else
                bar.Set(P.Align, Align.Bottom);
            var command = new ComponentInstance(ComponentClasses.CommandButton, "cmdOK").Set(P.Left, 8d).Set(P.Top, 256d).Set(P.Width, 96d).Set(P.Height, 32d);
            command.SetContainer(root);
            var log = new List<string>();
            var window = Window(new FormDefinition(root), Logging(log, _ => command.Set(P.Top, bar.Get(P.Top) - command.Get(P.Height) - 8)));
            Show(window);
            log.Clear();
            root.Set(P.Height, 400d);
            var result = (command.Get(P.Top), Taken(log));
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, top);
        Assert.AreEqual("Form1", resizes);
    }

    private const string Boxes = """
        <PictureBox Name="picLeft" Dock="Left" Width="60" />
        <PictureBox Name="picTop" Dock="Top" Height="40" />
        <Frame Name="fra" Left="80" Top="60" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 8, 8">
          <PictureBox Name="picInside" Left="8" Top="20" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 8, 8" />
        </Frame>
        <PictureBox Name="picStill" Left="100" Top="100" Width="20" Height="20" />
        """;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheBoxesTheLayoutSizes_RaiseResizeAfterTheForms_OnceEach_InTheOrderOfTheDocument(bool isShown)
    {
        var steps = UI.Run(() =>
        {
            var form = Read(Boxes);
            var log = new List<string>();
            var window = Window(form, Logging(log));
            List<string> result = [$"made: {Taken(log)}"];
            if (isShown)
                Show(window);
            log.Clear();
            void Step(string name, Action change)
            {
                change();
                result.Add($"{name}: {Taken(log)}");
            }
            Step("width", () => form.Root.Set(P.Width, 600d));
            Step("height", () => form.Root.Set(P.Height, 400d));
            Step("both", () => window.Invoke(form.Root, M.Move, [.. new[] { 0f, 0f, 500f, 300f }.Select(FormValue.FromSingle)], CodeUnit.Pixel));
            Step("the same", () => form.Root.Set(P.Width, form.Root.Get(P.Width)));
            Step("a box", () => form.Find("picLeft")!.Set(P.Width, 70d));
            Step("a frame", () => window.Invoke(form.Find("fra")!, M.Move, [.. new[] { 90f, 60f, 200f, 100f }.Select(FormValue.FromSingle)], CodeUnit.Pixel));
            window.Close();
            return result;
        });

        Expect.Lines(
        [
            "made: ",
            "width: Form1, picTop, picInside",
            "height: Form1, picLeft, picInside",
            "both: Form1, picLeft, picTop, picInside",
            "the same: ",
            "a box: picTop, picLeft",
            "a frame: picInside",
        ], steps);
    }

    [TestMethod]
    public void ABoxTheFormsHandlerSizes_RaisesItsResizeThere_AndTheOthersWait()
    {
        var log = UI.Run(() =>
        {
            var form = Read(Boxes);
            var log = new List<string>();
            var window = Window(form, Logging(log, _ =>
            {
                // Laid out inside the handler: a box it sizes raises its own there, and the one the form sized still waits.
                form.Find("picStill")!.Set(P.Width, form.Find("picStill")!.Get(P.Width) + 1);
                form.Find("fra")!.Set(P.Left, 90d);
                log.Add("end");
            }));
            form.Root.Set(P.Width, 600d);
            window.Close();
            return log;
        });

        Expect.Lines(["Form1", "picStill", "end", "picTop", "picInside"], log);
    }

    [TestMethod]
    [DataRow(PlatformState.Normal)]
    [DataRow(PlatformState.Maximized)]
    public void TheFirstShowing_RaisesTheFormsResize_ThenEachDockedBoxs_OnceEach(PlatformState state)
    {
        var (shown, next) = UI.Run(() =>
        {
            var log = new List<string>();
            var window = Window(Read(Boxes), Logging(log));
            window.WindowState = state;
            Show(window);
            var first = Taken(log);
            Tell(window, new Size(700, 500), state == PlatformState.Normal ? PlatformState.Maximized : PlatformState.Normal);
            var result = (first, Taken(log));
            window.Close();
            return result;
        });

        Assert.AreEqual("Form1, picTop, picLeft", shown);
        Assert.AreEqual("Form1", next.Split(", ")[0]);
        Assert.AreEqual(1, next.Split(", ").Count(name => name == "Form1"));
    }

    // Maximised, then restored: each box is the size it takes when its Resize is raised, and none raises two.
    [TestMethod]
    public void AWindowMaximisedAndMinimised_RaisesOneResizeOfEach_AndNoneOfABoxWhileItIsMinimised()
    {
        var steps = UI.Run(() =>
        {
            var log = new List<string>();
            var window = Window(Read(Boxes), Logging(log));
            Show(window);
            log.Clear();
            List<string> result = [];
            void Step(string name, Size? client, PlatformState state)
            {
                Tell(window, client, state);
                result.Add($"{name}: {Taken(log)}");
            }
            Step("maximised", new Size(1024, 700), PlatformState.Maximized);
            Step("minimised", null, PlatformState.Minimized);
            Step("restored", new Size(480, 320), PlatformState.Normal);
            window.Close();
            return result;
        });

        Expect.Lines(["maximised: Form1, picLeft, picTop, picInside", "minimised: Form1", "restored: Form1, picLeft, picTop, picInside"], steps);
    }

    // The box is on the UserControl's own copy, which the placed control gives its size.
    [TestMethod]
    public void ABoxOfAPlacedUserControl_WaitsForTheFormsResizeToo()
    {
        var log = UI.Run(() =>
        {
            var gauge = FormXaml.Read($"""
                <UserControl xmlns="{FormXaml.Namespace2026_1}" Name="Gauge" Width="120" Height="80">
                  <PictureBox Name="picGauge" Dock="Top" Height="20" />
                </UserControl>
                """).Form!;
            var form = Read("");
            var placed = new ComponentInstance(UserControlClasses.Of(gauge, "Project1"), "Gauge1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 464d).Set(P.Height, 80d);
            placed.SetContainer(form.Root);
            placed.Set(P.Anchor, AnchorSides.Left | AnchorSides.Top | AnchorSides.Right);
            var log = new List<string>();
            var window = Window(form, Logging(log));
            Show(window);
            log.Clear();
            form.Root.Set(P.Width, 600d);
            log.Add(placed.Get(P.Width).ToString(System.Globalization.CultureInfo.InvariantCulture));
            placed.Set(P.Width, 300d);
            window.Close();
            return log;
        });

        Expect.Lines(["Form1", "picGauge", "584", "picGauge"], log);
    }

    [TestMethod]
    public void ThePictureABoxFits_SizesIt_InOneResize_AfterTheBoxesBesideIt()
    {
        var log = UI.Run(() =>
        {
            var form = Read("""
                <PictureBox Name="picOne" Dock="Left" Width="60" AutoSize="True" />
                <PictureBox Name="picTwo" Dock="Top" Height="40" />
                """);
            var log = new List<string>();
            var window = Window(form, Logging(log));
            form.Find("picOne")!.Set(P.Picture, PictureControlTests.Png(24, 20));
            window.Close();
            return log;
        });

        Expect.Lines(["picTwo", "picOne"], log);
    }

    [TestMethod]
    public void AClosedWindow_LeavesNothingOnTheLayoutOfItsForm()
    {
        var log = UI.Run(() =>
        {
            var form = Read(Boxes);
            var log = new List<string>();
            var window = Window(form, Logging(log, _ =>
            {
                if (form.Root.Get(P.Width) == 600)
                    log.Add("closing");
            }));
            Show(window);
            window.Close();
            log.Clear();
            form.Root.Set(P.Width, 600d);
            return log;
        });

        Assert.IsEmpty(log);
    }
}
