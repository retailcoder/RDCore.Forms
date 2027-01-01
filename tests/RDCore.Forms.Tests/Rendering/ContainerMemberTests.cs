using Avalonia.Controls;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// MultiPage1.Pages and SelectedItem, a page's Index, and the Controls and ActiveControl of a Frame and of a page, as a program's code reaches them on
// the form's window: by name, on the component's class.
[TestClass]
public sealed class ContainerMemberTests
{
    // TextBox1; Frame1 holding TextBox2, and Frame2 holding TextBox3; MultiPage1 with PageA, PageB and PageC, the first one shown and holding TextBox4.
    private static FormDefinition Form()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 400d).Set(P.Height, 400d);
        Placed(root, ComponentClasses.TextBox, "TextBox1", 8, 21);
        var frame = Placed(root, ComponentClasses.Frame, "Frame1", 40, 140);
        Placed(frame, ComponentClasses.TextBox, "TextBox2", 20, 21);
        Placed(Placed(frame, ComponentClasses.Frame, "Frame2", 50, 70), ComponentClasses.TextBox, "TextBox3", 20, 21);
        var multiPage = Placed(root, ComponentClasses.MultiPage, "MultiPage1", 200, 150);
        foreach (var name in new[] { "PageA", "PageB", "PageC" })
        {
            var page = new ComponentInstance(ComponentClasses.Page, name).Set(P.Caption, name);
            page.SetContainer(multiPage);
        }
        Placed(multiPage.Contents[0], ComponentClasses.TextBox, "TextBox4", 8, 21);
        return new FormDefinition(root);
    }

    private static ComponentInstance Placed(ComponentInstance container, ComponentClass type, string name, double top, double height)
    {
        var control = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 200d).Set(P.Height, height);
        control.SetContainer(container);
        return control;
    }

    private static object? Read(RDFormsFormWindow window, string component, string member)
    {
        var instance = window.View.Form.Find(component)!;
        return window.Invoke(instance, instance.Class.Method(member)!, []).ClrValue;
    }

    private static void Assign(RDFormsFormWindow window, string component, string member, FormValue value)
    {
        var instance = window.View.Form.Find(component)!;
        window.Assign(instance, instance.Class.Method(member)!, [], value);
    }

    private static int ErrorOf(Action call) => Assert.ThrowsExactly<FormErrorException>(call).Error.Number;

    // On a form that is loaded and not shown.
    [TestMethod]
    public void AMultiPagesPagesAndSelectedItem_AndAPagesIndexAndControls_AreAnswered()
    {
        UI.Run(() =>
        {
            var form = Form();
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);

            Assert.AreSame(form.Find("MultiPage1"), ((Pages)Read(window, "MultiPage1", "Pages")!).MultiPage);
            Assert.AreSame(form.Find("PageA"), Read(window, "MultiPage1", "SelectedItem"));
            Assert.AreEqual(2, Read(window, "PageC", "Index"));
            Assert.AreSame(form.Find("PageA"), ((ContainerControls)Read(window, "PageA", "Controls")!).Container);
            Assert.AreSame(form.Find("Frame1"), ((ContainerControls)Read(window, "Frame1", "Controls")!).Container);
            form.Find("MultiPage1")!.Set(P.SelectedIndex, -1);
            Assert.IsNull(Read(window, "MultiPage1", "SelectedItem"));
        });
    }

    [TestMethod]
    public void TheyAreReadOnly_ButAPagesIndex()
    {
        UI.Run(() =>
        {
            var window = new RDFormsFormWindow(Form(), TestLetCoercion.Instance);

            foreach (var (component, member) in new[]
            {
                ("MultiPage1", "Pages"), ("MultiPage1", "SelectedItem"), ("Frame1", "Controls"), ("Frame1", "ActiveControl"), ("PageA", "Controls"),
                ("PageA", "ActiveControl"),
            })
                Assert.AreEqual(383, ErrorOf(() => Assign(window, component, member, FormValue.Nothing)), $"{component}.{member}");
            Assert.AreEqual(380, ErrorOf(() => Assign(window, "PageA", "Index", FormValue.FromLong(3))));
            Assert.AreEqual(13, ErrorOf(() => Assign(window, "PageA", "Index", FormValue.FromString("x"))));
        });
    }

    // PageA is shown, with the focus in its TextBox4.
    [TestMethod]
    public void AssigningAPagesIndex_MovesItsTab_AndTheSelectedPageStaysShown_WithTheFocusInIt()
    {
        var (others, moved, shown, active, raised) = UI.Run(() =>
        {
            var form = Form();
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = new RDFormsProgram() };
            var sink = new RecordingSink();
            RDFormsControl.SetEventSink(window, sink);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.View.ControlOf(form.Find("TextBox4")!)!.Focus();
            Dispatcher.UIThread.RunJobs();
            var view = (RDFormsMultiPage)window.View.ControlOf(form.Find("MultiPage1")!)!;
            sink.Raised.Clear();
            Assign(window, "PageC", "Index", FormValue.FromLong(1));
            var others = string.Join(" ", view.TabCaptions);
            Assign(window, "PageA", "Index", FormValue.FromLong(2));
            Dispatcher.UIThread.RunJobs();
            var focused = window.FocusManager!.GetFocusedElement() as Control;
            var result = (others, string.Join(" ", view.TabCaptions), RDFormsControl.GetInstance(view.ShownPage!)!.Name,
                focused is not null && ReferenceEquals(ControlKeys.Owner(focused), window.View.ControlOf(form.Find("TextBox4")!)),
                sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)).ToArray());
            window.Close();
            return result;
        });

        // PageC moved, which is not the selected page: SelectedIndex stayed 0.
        Assert.AreEqual("PageA PageC PageB", others);
        Assert.AreEqual("PageC PageB PageA", moved);
        Assert.AreEqual("PageA", shown);
        Assert.IsTrue(active);
        // The page moved from index 0 to 2, and SelectedIndex with it.
        Expect.Lines(["MultiPage1.Changed", "MultiPage1.SelectionChanged"], raised);
    }

    // PageA is shown, with the focus in its TextBox4, as a page is added before it and removed again.
    [TestMethod]
    public void AddingAndRemovingAPageBeforeTheSelectedOne_KeepsItShown_WithTheFocusInIt()
    {
        var states = UI.Run(() =>
        {
            var form = Form();
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = new RDFormsProgram() };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.View.ControlOf(form.Find("TextBox4")!)!.Focus();
            Dispatcher.UIThread.RunJobs();
            var view = (RDFormsMultiPage)window.View.ControlOf(form.Find("MultiPage1")!)!;
            string State() => $"{string.Join(" ", view.TabCaptions)}: {RDFormsControl.GetInstance(view.ShownPage!)!.Name}, "
                + (window.FocusManager!.GetFocusedElement() is { } element ? RDFormsControl.GetInstance(ControlKeys.Owner(element)!)!.Name : "no focus");
            var pages = Pages.Of(form, form.Find("MultiPage1")!);
            pages.Add("PageNew", index: 0);
            var added = State();
            pages.Remove("PageNew");
            var result = new[] { added, State() };
            window.Close();
            return result;
        });

        Expect.Lines(["PageNew PageA PageB PageC: PageA, TextBox4", "PageA PageB PageC: PageA, TextBox4"], states);
    }

    [TestMethod]
    [DataRow("TextBox1", "Nothing Nothing Nothing")]
    [DataRow("TextBox2", "TextBox2 Nothing Nothing")]
    [DataRow("TextBox3", "TextBox3 TextBox3 Nothing")]
    [DataRow("TextBox4", "Nothing Nothing TextBox4")]
    public void AContainersActiveControl_IsTheFormsWhereItIsInIt(string focused, string expected)
    {
        var active = UI.Run(() =>
        {
            var form = Form();
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = new RDFormsProgram() };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.Invoke(form.Find(focused)!, Methods.SetFocus, []);
            var result = string.Join(" ", new[] { "Frame1", "Frame2", "PageA" }
                .Select(name => (Read(window, name, "ActiveControl") as ComponentInstance)?.Name ?? "Nothing"));
            Dispatcher.UIThread.RunJobs();
            window.Close();
            return result;
        });

        Assert.AreEqual(expected, active);
    }

    // The default look follows a button added while the form shows, as it does the form's others.
    [TestMethod]
    public void ADefaultButtonAddedInAFrame_HasTheDefaultLook()
    {
        var looks = UI.Run(() =>
        {
            var form = Form();
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = new RDFormsProgram() };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var button = ContainerControls.Of(form, form.Find("Frame1")!).Add("RDForms.CommandButton", "cmdNew").Set(P.Visible, true);
            var before = window.View.ControlOf(button)!.Classes.Contains(":default");
            button.Set(P.Default, true);
            var after = window.View.ControlOf(button)!.Classes.Contains(":default");
            window.Close();
            return (before, after);
        });

        Assert.AreEqual((false, true), looks);
    }
}
