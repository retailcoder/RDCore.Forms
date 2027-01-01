using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The stack of a form in the format 2026.1: in each container a later control is on top, whatever its class. A former document keeps VB6's two
// planes, with the first control of each on top. ControlsOrder turns round what a program lists, and no picture.
[TestClass]
public sealed class OneStackTests
{
    private const string LabelL = "<Label Name=\"L\" BackColor=\"#FF0000\" Left=\"8\" Top=\"8\" Width=\"60\" Height=\"40\" />";
    private const string BoxB = "<PictureBox Name=\"B\" BackColor=\"#0000FF\" Left=\"8\" Top=\"8\" Width=\"60\" Height=\"40\" />";

    private static FormDefinition New(string body, string attributes = "") =>
        FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\" Width=\"320\" Height=\"240\"{attributes}>{body}</Form>").Form!;

    private static FormDefinition Former(string body, string attributes = "") =>
        FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"Form1\" Width=\"320\" Height=\"240\"{attributes}>{body}</Form>").Form!;

    private static (RDFormsFormWindow Window, RecordingSink Sink) Show(FormDefinition form)
    {
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        var sink = new RecordingSink();
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Render();
        return (window, sink);
    }

    // A hit test reads the rendered scene, which takes the stacking at a render.
    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    // Which of L, red, and B, blue, is drawn where both are, and which one hears a press there.
    private static string OnTop(RDFormsFormWindow window, RecordingSink sink)
    {
        Render();
        var at = window.View.ControlOf(window.View.Form.Find("L")!)!.TranslatePoint(new Point(30, 20), window)!.Value;
        var colour = PictureControlTests.PixelsAt(window, new PixelPoint((int)at.X, (int)at.Y)).Single();
        sink.Raised.Clear();
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        var pressed = sink.Raised.First(e => e.Contains(".MouseDown", StringComparison.Ordinal)).Split('.')[0];
        var drawn = colour == Colors.Red ? "L" : colour == Colors.Blue ? "B" : colour.ToString();
        return drawn == pressed ? drawn : $"{drawn} is drawn and {pressed} is pressed";
    }

    private static string Names(IEnumerable<ComponentInstance> components) => string.Join(" ", components);

    // The controls of a container, the one on top first.
    private static string Stack(RDFormsFormWindow window, ComponentInstance container) =>
        Names(container.Contents.OrderByDescending(c => window.View.ControlOf(c)!.ZIndex));

    [TestMethod]
    [DataRow(true, false, "B")]
    [DataRow(true, true, "L")]
    [DataRow(false, false, "B")]
    [DataRow(false, true, "B")]
    public void InEveryContainer_TheControlOnTop_IsTheOneDrawn_AndTheOnePressed(bool isNew, bool labelIsLast, string expected)
    {
        var both = labelIsLast ? BoxB + LabelL : LabelL + BoxB;
        string[] bodies =
        [
            both,
            $"<Frame Name=\"F\" Width=\"200\" Height=\"150\">{both}</Frame>",
            $"<PictureBox Name=\"F\" Width=\"200\" Height=\"150\">{both}</PictureBox>",
            $"<MultiPage Name=\"F\" Width=\"200\" Height=\"150\"><Page Name=\"P1\">{both}</Page></MultiPage>",
        ];

        var onTop = UI.Run(() => bodies.Select(body =>
        {
            var (window, sink) = Show(isNew ? New(body) : Former(body));
            var result = OnTop(window, sink);
            window.Close();
            return result;
        }).ToList());

        Expect.Lines(Enumerable.Repeat(expected, bodies.Length), onTop);
    }

    // ControlsOrder is about what a program lists: the picture is the document's.
    [TestMethod]
    public void WithControlsOrder_TheLaterControlIsOnTopAllTheSame()
    {
        var onTop = UI.Run(() =>
        {
            var (window, sink) = Show(New(BoxB + LabelL, " ControlsOrder=\"FrontToBack\""));
            var result = OnTop(window, sink);
            window.Close();
            return result;
        });

        Assert.AreEqual("L", onTop);
    }

    [TestMethod]
    public void ZOrder_MovesAControlOverOrUnderAllTheOthers_AndLeavesControls()
    {
        var (steps, pressed, controls) = UI.Run(() =>
        {
            var form = New(LabelL + BoxB + "<Shape Name=\"S\" Left=\"200\" /><CommandButton Name=\"C\" Left=\"200\" />");
            var (window, sink) = Show(form);
            var steps = new List<string> { Stack(window, form.Root) };
            void ZOrder(string name, short position)
            {
                window.Invoke(form.Find(name)!, Methods.ZOrder, [FormValue.FromInteger(position)]);
                steps.Add(Stack(window, form.Root));
            }
            ZOrder("L", 0);
            ZOrder("C", 1);
            ZOrder("S", 1);
            ZOrder("L", 1);
            ZOrder("L", 0);
            var pressed = OnTop(window, sink);
            var controls = Names(form.Controls);
            window.Close();
            return (steps, pressed, controls);
        });

        Expect.Lines(["C S B L", "L C S B", "L S B C", "L B C S", "B C S L", "L B C S"], steps);
        Assert.AreEqual("L", pressed);
        Assert.AreEqual("L B S C", controls);
    }

    [TestMethod]
    public void AControlAddedLoadedOrPlaced_IsOnTopInItsContainer()
    {
        var steps = UI.Run(() =>
        {
            var form = New(LabelL + BoxB + "<Frame Name=\"F\" Left=\"100\"><CommandButton Name=\"C\" Index=\"0\" /><TextBox Name=\"T\" /></Frame>");
            var (window, _) = Show(form);
            var frame = form.Find("F")!;
            window.Invoke(form.Find("L")!, Methods.ZOrder, []);
            var steps = new List<string>();
            form.AddControl("RDForms.Label", "A");
            steps.Add(Stack(window, form.Root));
            form.AddControl("RDForms.Label", "A2", frame);
            form.ArrayOf("C")!.Load(1);
            steps.Add(Stack(window, frame));
            form.SetContainer(form.Find("L")!, frame);
            steps.Add(Stack(window, frame));
            form.SetContainer(form.Find("T")!, frame);
            steps.Add(Stack(window, frame));
            form.RemoveControl("A2");
            form.AddControl("RDForms.CommandButton", "A3", frame);
            steps.Add(Stack(window, frame));
            window.Close();
            return steps;
        });

        Expect.Lines(["A L F B", "C(1) A2 T C(0)", "L C(1) A2 T C(0)", "T L C(1) A2 C(0)", "A3 T L C(1) C(0)"], steps);
    }

    private const string Everything = "<Menu Name=\"m\" /><Label Name=\"L\" />"
        + "<Frame Name=\"F\"><TextBox Name=\"T1\" /><TextBox Name=\"T2\" /></Frame>"
        + "<MultiPage Name=\"M\"><Page Name=\"P1\"><Label Name=\"a\" /><Label Name=\"b\" /></Page><Page Name=\"P2\" /></MultiPage>"
        + "<Menu Name=\"n\"><Menu Name=\"n1\" /><Menu Name=\"n2\" /></Menu>";

    [TestMethod]
    public void Controls_IsTheDocumentsOrder_OrFromTheLastControlToTheFirst()
    {
        var inOrder = New(Everything);
        var frontToBack = New(Everything, " ControlsOrder=\"FrontToBack\"");

        Assert.AreEqual("m L F T1 T2 M P1 a b P2 n n1 n2", Names(inOrder.Controls));
        Assert.AreEqual("M P1 b a P2 F T2 T1 L m n n1 n2", Names(frontToBack.Controls));
        Assert.AreEqual("T2 T1", Names(ContainerControls.Of(frontToBack, frontToBack.Find("F")!)));
        Assert.AreEqual(Names(frontToBack.Controls), Names(frontToBack.Copy().Controls));
    }

    // The form a port or an upgrade makes of a former one has its elements the other way round: whatever its code does, its Controls stay the former
    // form's.
    [TestMethod]
    public void WithControlsOrder_AProgramFindsTheControlsAsTheFormerFormListsThem()
    {
        const string frame = "<Frame Name=\"F\">{0}</Frame>";
        const string c = "<CommandButton Name=\"C\" Index=\"0\" />", t = "<TextBox Name=\"T\" />", l = "<Label Name=\"L\" />", x = "<TextBox Name=\"X\" />";
        var former = Former(string.Format(CultureInfo.InvariantCulture, frame, c + t) + x + l);
        var upgraded = New(l + x + string.Format(CultureInfo.InvariantCulture, frame, t + c), " ControlsOrder=\"FrontToBack\"");

        var expected = Steps(former);

        Assert.AreEqual("F C(0) T X L", expected[0]);
        Expect.Lines(expected, Steps(upgraded));

        static List<string> Steps(FormDefinition form)
        {
            List<string> steps = [Names(form.Controls)];
            void Step(Action act)
            {
                act();
                steps.Add(Names(form.Controls));
            }
            Step(() => form.AddControl("RDForms.Label", "A1"));
            Step(() => form.AddControl("RDForms.MultiPage", "A2", form.Find("F")));
            Step(() => form.ArrayOf("C")!.Load(1));
            Step(() => form.SetContainer(form.Find("X")!, form.Find("F")));
            Step(() => form.SetContainer(form.Find("C", 0)!, form.Find("F")));
            Step(() => form.SetContainer(form.Find("A1")!, form.Find("F")));
            Step(() => form.SetContainer(form.Find("T")!, form.Root));
            Step(() => form.RemoveControl("A2"));
            return steps;
        }
    }

    [TestMethod]
    public void ControlsOrder_IsWrittenBack_AndIsOfTheFormat2026Only()
    {
        const string document = $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\" Caption=\"Orders\" ControlsOrder=\"FrontToBack\">\n  <Label Name=\"L\" />\n</Form>";
        var read = FormXaml.Read(document);

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual(document, FormXaml.Write(read.Form!));

        Assert.AreEqual(K.InvalidValue, Said(document.Replace("FrontToBack", "Backwards")));
        Assert.AreEqual(K.UnknownProperty, Said(document.Replace(FormXaml.Namespace2026_1, FormXaml.Namespace).Replace(" Name=\"Form1\"", " FormatVersion=\"2\" Name=\"Form1\"")));
        Assert.AreEqual(K.UnknownProperty, Said(document.Replace(" ControlsOrder=\"FrontToBack\"", "").Replace("Name=\"L\"", "Name=\"L\" ControlsOrder=\"FrontToBack\"")));

        // Each is reported, and changes no order.
        static K Said(string text)
        {
            var other = FormXaml.Read(text);
            Assert.IsFalse(other.Form!.ListsFrontToBack);
            return other.Diagnostics.Single().Kind;
        }
    }

    // Tab, an arrow key and the designer's numbers, where every TabIndex is the same.
    [TestMethod]
    [DataRow("", "a b c", "b")]
    [DataRow(" ControlsOrder=\"FrontToBack\"", "c b a", "c")]
    public void ATieOfTabIndex_IsSettledByTheOrderOfControls(string attributes, string expected, string afterAnArrow)
    {
        const string body = "<CommandButton Name=\"a\" /><CommandButton Name=\"b\" /><CommandButton Name=\"c\" />";
        var document = $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\" Width=\"320\" Height=\"240\"{attributes}>{body}</Form>";

        var (order, focused) = UI.Run(() =>
        {
            var form = FormXaml.Read(document).Form!;
            var (window, _) = Show(form);
            window.Invoke(form.Find("c")!, Methods.ZOrder, [FormValue.FromInteger(1)]);
            var order = Names(window.View.TabOrder.Select(control => RDFormsControl.GetInstance(control)!));
            window.View.ControlOf(form.Find("a")!)!.Focus();
            Render();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            Render();
            var focused = window.ActiveControl!.Name;
            window.Close();
            return (order, focused);
        });
        var designed = FormDesign.Elements(document).Where(e => e.TabIndex is not null).OrderBy(e => e.TabIndex).Select(e => e.Control!.Name);

        Assert.AreEqual(expected, order);
        Assert.AreEqual(expected, string.Join(" ", designed));
        Assert.AreEqual(afterAnArrow, focused);
    }

    // A program that places a control again lists it last, and a tie follows, on a former form too.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ATieOfTabIndex_FollowsAControlPlacedAgain(bool isNew)
    {
        const string body = "<CommandButton Name=\"a\" /><CommandButton Name=\"b\" /><CommandButton Name=\"c\" />";

        var order = UI.Run(() =>
        {
            var form = isNew ? New(body) : Former(body);
            var (window, _) = Show(form);
            form.SetContainer(form.Find("a")!, form.Root);
            var order = Names(window.View.TabOrder.Select(control => RDFormsControl.GetInstance(control)!));
            window.Close();
            return order;
        });

        Assert.AreEqual("b c a", order);
    }
}
