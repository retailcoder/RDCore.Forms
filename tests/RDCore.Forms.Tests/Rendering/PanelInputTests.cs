using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// What the mouse, the keyboard and the option buttons make of a panel, and where a panel without a name cuts off what it holds.
[TestClass]
public sealed class PanelInputTests
{
    private sealed record Running(RDFormsFormWindow Window, FormDefinition Form, RecordingSink Sink)
    {
        public Control ControlOf(string name) => Window.View.ControlOf(Form.Find(name)!)!;

        public bool[] Selected(params string[] names) => [.. names.Select(name => Form.Find(name)!.Get(P.OptionButtonValue))];

        public bool[] Stops(params string[] names) => [.. names.Select(name => KeyboardNavigation.GetIsTabStop(ControlOf(name)))];

        // The events of a click at a place on the form.
        public List<string> Click(double x, double y)
        {
            Sink.Raised.Clear();
            var at = Window.View.TranslatePoint(new Point(x, y), Window)!.Value;
            Window.MouseDown(at, MouseButton.Left);
            Window.MouseUp(at, MouseButton.Left);
            Layout();
            return Sink.WithoutMoves;
        }
    }

    private static T Run<T>(string body, Func<Running, T> ask) => UI.Run(() =>
    {
        var form = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"480\" Height=\"320\">{body}</Form>").Form!;
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        var sink = new RecordingSink();
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Layout();
        try
        {
            return ask(new Running(window, form, sink));
        }
        finally
        {
            RDFormsControl.SetEventSink(window, null);
            window.Close();
        }
    });

    private static void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    private const string Button = "<CommandButton Name=\"cmd\" Left=\"10\" Top=\"10\" Width=\"50\" Height=\"20\" />";

    [TestMethod]
    [DataRow("<DockPanel Name=\"p\" Left=\"20\" Top=\"30\" Width=\"200\" Height=\"100\">" + Button + "</DockPanel>", "F", 150, 100, DisplayName = "transparent")]
    [DataRow("<DockPanel Name=\"p\" BackColor=\"#336699\" Left=\"20\" Top=\"30\" Width=\"200\" Height=\"100\">" + Button + "</DockPanel>", "F", 150, 100, DisplayName = "with a BackColor")]
    [DataRow("<Label Name=\"lbl\" Left=\"140\" Top=\"80\" Width=\"60\" Height=\"40\" /><GridPanel Name=\"p\" BackColor=\"#336699\" Left=\"20\" Top=\"30\" Width=\"200\" Height=\"100\">" + Button + "</GridPanel>", "lbl", 10, 20, DisplayName = "over a Label")]
    public void AnEmptyPlaceOfAPanel_IsThatOfWhatIsUnderIt(string body, string under, int x, int y)
    {
        var (empty, button) = Run(body, running => (running.Click(150, 100), running.Click(40, 45)));

        Expect.Lines([$"{under}.MouseDown(Integer 1, Integer 0, Single {x}, Single {y})", $"{under}.MouseUp(Integer 1, Integer 0, Single {x}, Single {y})", $"{under}.Click"], empty);
        CollectionAssert.Contains(button, "cmd.Click");
    }

    private const string Options = """
        <Frame Name="fra" Left="0" Top="0" Width="200" Height="200">
          <OptionButton Name="A" Value="True" TabIndex="1" Left="10" Top="20" Width="100" Height="20" />
          <StackPanel Name="stk1" Left="10" Top="50" Width="120" Height="40"><OptionButton Name="B" TabIndex="2" Width="100" Height="20" /></StackPanel>
          <StackPanel Name="stk2" Left="10" Top="100" Width="120" Height="40"><OptionButton Name="C" TabIndex="3" Width="100" Height="20" /></StackPanel>
        </Frame>
        <Frame Name="other" Left="220" Top="0" Width="200" Height="200"><OptionButton Name="D" Value="True" TabIndex="4" Left="10" Top="20" Width="100" Height="20" /></Frame>
        """;

    [TestMethod]
    [DataRow("", DisplayName = "with no GroupName")]
    [DataRow("Size", DisplayName = "with a GroupName")]
    public void TheOptionButtonsInTheStacksOfAFrame_AreOneGroup(string group)
    {
        var (clicked, stops, fromCode, raised) = Run(Options.Replace("<OptionButton ", $"<OptionButton GroupName=\"{group}\" "), running =>
        {
            running.Click(30, 110);
            var first = (running.Selected("A", "B", "C", "D"), running.Stops("A", "B", "C", "D"));
            running.Sink.Raised.Clear();
            running.Form.Find("B")!.Set(P.OptionButtonValue, true);
            return (first.Item1, first.Item2, running.Selected("A", "B", "C", "D"), running.Sink.Raised.ToList());
        });

        CollectionAssert.AreEqual(new[] { false, false, true, true }, clicked);
        CollectionAssert.AreEqual(new[] { false, false, true, true }, stops);
        CollectionAssert.AreEqual(new[] { false, true, false, true }, fromCode);
        Expect.Lines(["C.Changed", "B.Changed", "B.Click"], raised);
    }

    [TestMethod]
    public void AnArrowKey_GoesToTheNextOptionButtonOfTheFrame_InAnotherStack()
    {
        var selected = Run(Options, running =>
        {
            running.ControlOf("B").Focus(NavigationMethod.Tab);
            running.Window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            Layout();
            return running.Selected("A", "B", "C", "D");
        });

        CollectionAssert.AreEqual(new[] { false, false, true, true }, selected);
    }

    [TestMethod]
    public void TheSelectedOptionButton_LeavingWithItsPanel_LeavesTheOthersAsTabStops()
    {
        var (before, after) = Run(Options, running =>
        {
            running.Click(30, 110);
            var stops = running.Stops("A", "B");
            running.Form.SetContainer(running.Form.Find("stk2")!, running.Form.Find("other")!);
            Layout();
            return (stops, running.Stops("A", "B"));
        });

        CollectionAssert.AreEqual(new[] { false, false }, before);
        CollectionAssert.AreEqual(new[] { true, true }, after);
    }

    private const string Buttons = "<CommandButton Name=\"cmdA\" Width=\"80\" Height=\"32\" /><CommandButton Name=\"cmdB\" Width=\"80\" Height=\"32\" />";

    // The second button is drawn from 62 to 94, and the panel ends at 80, then at 180.
    [TestMethod]
    [DataRow("<StackPanel Left=\"20\" Top=\"30\" Width=\"100\" Height=\"50\" Anchor=\"Left, Top, Bottom\">" + Buttons + "</StackPanel>", DisplayName = "in a panel")]
    [DataRow("<DockPanel Left=\"20\" Top=\"30\" Width=\"100\" Height=\"50\" Anchor=\"Left, Top, Bottom\"><StackPanel Left=\"0\" Top=\"0\" Width=\"100\" Height=\"200\">" + Buttons + "</StackPanel></DockPanel>", DisplayName = "in a panel in a panel")]
    [DataRow("<GridPanel Left=\"20\" Top=\"30\" Width=\"100\" Height=\"50\" Anchor=\"Left, Top, Bottom\" RowHeights=\"*\"><StackPanel Left=\"0\" Top=\"0\" Width=\"100\" Height=\"200\">" + Buttons + "</StackPanel></GridPanel>", DisplayName = "in a panel in a cell")]
    public void APanelWithoutAName_CutsOffWhatDoesNotFit_AndFollowsItsSize(string body)
    {
        var (shown, cut, larger) = Run(body, running =>
        {
            var (inside, outside) = (running.Click(50, 70), running.Click(50, 90));
            running.Form.Root.Set(P.Height, 420d);
            Layout();
            return (inside, outside, running.Click(50, 90));
        });

        CollectionAssert.Contains(shown, "cmdB.Click");
        CollectionAssert.Contains(cut, "F.Click");
        CollectionAssert.Contains(larger, "cmdB.Click");
    }

    [TestMethod]
    public void APanelWithoutAName_CutsOffALine()
    {
        var clip = Run("<GridPanel Left=\"20\" Top=\"30\" Width=\"100\" Height=\"50\"><Line Name=\"lin\" X1=\"0\" Y1=\"10\" X2=\"300\" Y2=\"10\" /></GridPanel>", running =>
        {
            var line = running.ControlOf("lin");
            return line.Clip!.Bounds.Translate(new Vector(Canvas.GetLeft(line), Canvas.GetTop(line)));
        });

        Assert.AreEqual(new Rect(20, 30, 100, 50), clip);
    }
}
