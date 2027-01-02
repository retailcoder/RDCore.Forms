using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Drawing;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A closed form is forgotten: its program's lists and the model's events hold no window and no control of it, whatever comes after the close and whatever the
// program still holds of the form. The tests follow the references themselves, so none waits for the garbage collector.
[TestClass]
public sealed class ClosedFormTests
{
    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name)
    {
        var component = new ComponentInstance(type, name);
        foreach (var (property, value) in new[] { (P.Left, 8d), (P.Top, 8d), (P.Width, 60d), (P.Height, 40d) })
            if (type.Has(property))
                component.Set(property, value);
        component.SetContainer(container);
        return component;
    }

    // A form with a control of each class that follows its component, its container or its form in a way of its own.
    private static FormDefinition Form(string name = "Form1")
    {
        var root = new ComponentInstance(ComponentClasses.Form, name).Set(P.Width, 320d).Set(P.Height, 240d);
        Add(root, ComponentClasses.TextBox, "Text1");
        Add(root, ComponentClasses.ComboBox, "Combo1");
        Add(root, ComponentClasses.ListBox, "List1");
        Add(root, ComponentClasses.TreeView, "Tree1");
        Add(root, ComponentClasses.Line, "Line1");
        Add(root, ComponentClasses.Timer, "Timer1").Set(P.Interval, 1000);
        Add(Add(root, ComponentClasses.Frame, "Frame1"), ComponentClasses.OptionButton, "Option1");
        Add(Add(root, ComponentClasses.PictureBox, "Picture1"), ComponentClasses.Line, "Line2");
        var pages = Add(root, ComponentClasses.MultiPage, "MultiPage1");
        Add(Add(pages, ComponentClasses.Page, "Page1"), ComponentClasses.TextBox, "Text2");
        Add(pages, ComponentClasses.Page, "Page2");
        var gauge = new ComponentInstance(ComponentClasses.UserControl, "Gauge").Set(P.Width, 60d).Set(P.Height, 40d);
        Add(gauge, ComponentClasses.PictureBox, "Picture2");
        Add(root, UserControlClasses.Of(new FormDefinition(gauge), "Project1"), "Gauge1");
        var menu = Add(root, ComponentClasses.Menu, "mnuEdit").Set(P.Caption, "Edit");
        Add(menu, ComponentClasses.Menu, "mnuCut").Set(P.Caption, "Cut");
        return new FormDefinition(root);
    }

    private static RDFormsFormWindow Window(FormDefinition form, RDFormsProgram program, RecordingSink? sink = null)
    {
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = program };
        RDFormsControl.SetEventSink(window, sink ?? new RecordingSink());
        return window;
    }

    private static void RunAll()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    // What a program does with one form, from its making until after its close.
    private static readonly Dictionary<string, Action<FormDefinition, RDFormsProgram>> Lives = new()
    {
        ["shown, then closed"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            RunAll();
            window.Close();
        },
        ["closed before its activation comes"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            window.Close();
        },
        ["unloaded before its activation comes"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            window.Unload();
        },
        ["never shown"] = (form, program) => Window(form, program).Close(),
        ["SetFocus, then closed"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            window.Invoke(form.Find("Text1")!, Methods.SetFocus, []);
            window.Close();
        },
        ["closed by a handler of Opened"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Opened += (_, _) => window.Close();
            window.Show();
        },
        ["closed by its first Resize"] = (form, program) => ClosedBy("Resize", form, program),
        ["closed by its Activate"] = (form, program) => ClosedBy("Activate", form, program),
        ["closed by its first GotFocus"] = (form, program) => ClosedBy("GotFocus", form, program),
        ["closed by the Deactivate of the form before"] = (form, program) =>
        {
            var window = Window(form, program);
            var sink = new RecordingSink { Handler = (_, raised, _) => { if (raised.Name == "Deactivate") window.Close(); } };
            var before = Window(Form("Form2"), program, sink);
            before.Show();
            RunAll();
            window.Show();
            RunAll();
            before.Close();
        },
        ["closed with a menu popped up"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            RunAll();
            _ = window.PopupMenu(window.MenuBar.Menu.Items[0]);
            RunAll();
            window.Close();
        },
        ["a new theme after the close"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            RunAll();
            window.Close();
            Rethemed(window);
        },
        ["controls and pages added after the close"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            RunAll();
            window.Close();
            form.AddControl(ComponentClasses.PictureBox, "Picture9");
            form.Find("MultiPage1")!.Set(P.SelectedIndex, 1);
        },
    };

    public static IEnumerable<object[]> LifeNames => Lives.Keys.Select(name => new object[] { name });

    private static void ClosedBy(string name, FormDefinition form, RDFormsProgram program)
    {
        RDFormsFormWindow? window = null;
        window = Window(form, program, new RecordingSink { Handler = (_, raised, _) => { if (raised.Name == name) window!.Close(); } });
        window.Show();
        RunAll();
    }

    // Every colour is taken again in a dark variant.
    private static void Rethemed(RDFormsFormWindow window)
    {
        window.KeepSystemTheme = true;
        window.RequestedThemeVariant = global::Avalonia.Styling.ThemeVariant.Dark;
    }

    [TestMethod]
    [DynamicData(nameof(LifeNames))]
    public void AClosedForm_IsInNoneOfItsProgramsLists_AndItsModelHoldsNoControl(string life)
    {
        var (inProgram, inModel) = UI.Run(() =>
        {
            var (form, program) = (Form(), new RDFormsProgram());
            Lives[life](form, program);
            RunAll();
            return (References.PathToAControl(program), References.PathToAControl(form));
        });

        Assert.IsNull(inProgram, $"the program holds the closed form: {inProgram}");
        Assert.IsNull(inModel, $"the closed form's model holds a control: {inModel}");
    }

    // What leaves work of a form waiting on the UI thread, after the form is shown and all that waited is done.
    private static readonly Dictionary<string, Action<RDFormsFormWindow, FormDefinition, FakeTimeProvider>> Causes = new()
    {
        ["a Paint"] = (_, form, _) => form.Find("Picture1")!.Set(P.Width, 100d),
        ["a Timer's tick"] = (_, _, clock) => clock.Advance(TimeSpan.FromSeconds(1)),
        ["an activation"] = (window, _, _) =>
        {
            window.Hide();
            RunAll();
            window.Show();
        },
        ["a TreeView's rows"] = (_, form, _) => form.Find("Tree1")!.Set(P.TreeItems, [new TreeItem("a")]),
        ["a ListBox's top, after a layout"] = (window, form, _) =>
        {
            form.Find("List1")!.Set(P.Items, [.. Enumerable.Range(0, 20).Select(item => new ListItem($"item{item}"))]);
            window.UpdateLayout();
        },
        ["a Frame's Scroll"] = (window, form, _) => ((RDFormsFrame)window.View.ControlOf(form.Find("Frame1")!)!).Scroller.Offset = new Vector(0, 30),
        ["a ComboBox's list to close"] = (window, form, _) =>
        {
            form.Find("Combo1")!.Set(P.Items, [new("Oak")]);
            window.View.ControlOf(form.Find("Combo1")!)!.Focus();
            RunAll();
            window.KeyTextInput("o");
            RunAll();
            // Not by KeyTextInput, which does all the work that waits.
            window.FocusManager!.GetFocusedElement()!.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "z" });
        },
        ["SetFocus"] = (window, form, _) => window.Invoke(form.Find("Option1")!, Methods.SetFocus, []),
        ["SetFocus, another form active"] = (window, form, _) =>
        {
            var other = Window(Form("Form2"), window.Program);
            other.Show();
            RunAll();
            window.Invoke(form.Find("Option1")!, Methods.SetFocus, []);
            other.Close();
        },
        ["an unload its host is asked for"] = (window, _, _) =>
        {
            window.UnloadRequestHandler = _ => window.Unload();
            // Off Avalonia's public API: reached as the window system reaches it.
            ((Func<WindowCloseReason, bool>)typeof(IWindowImpl).GetProperty("Closing")!.GetValue(window.PlatformImpl)!)(WindowCloseReason.WindowClosing);
        },
    };

    public static IEnumerable<object[]> CauseNames => Causes.Keys.Select(name => new object[] { name });

    // A program that runs without DoEvents has only its calls made on the UI thread, at the priority Send: whatever else its forms left there waits for as
    // long as it runs, after they are closed too.
    [TestMethod]
    [DynamicData(nameof(CauseNames))]
    public void WorkThatWaits_HoldsNoForm(string cause)
    {
        var (waiting, path) = UI.Run(() =>
        {
            var form = Form();
            form.Find("Frame1")!.Set(P.ContainerScrollBars, ScrollBars.Vertical).Set(P.ScrollHeight, 400d);
            var (window, clock) = (Window(form, new RDFormsProgram()), new FakeTimeProvider());
            RDFormsControl.SetTimeProvider(window, clock);
            window.Show();
            RunAll();
            Causes[cause](window, form, clock);
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Send);
            var targets = TargetsOfWaitingWork();
            var path = targets.Select(target => References.PathTo(target, held => ReferenceEquals(held, window.View))).FirstOrDefault(each => each is not null);
            window.Close();
            RunAll();
            return (targets.Count, path);
        });

        Assert.AreNotEqual(0, waiting, "premise: nothing of RDForms waits");
        Assert.IsNull(path, $"what waits holds the form: {path}");
    }

    // What the jobs of RDForms in the dispatcher's queue are called on. Avalonia's own jobs are the host's to let through as it closes a form.
    private static List<object> TargetsOfWaitingWork()
    {
        const BindingFlags NotPublic = BindingFlags.Instance | BindingFlags.NonPublic;
        var jobs = (IEnumerable<DispatcherOperation>)typeof(Dispatcher).GetMethod("GetJobs", NotPublic)!.Invoke(Dispatcher.UIThread, null)!;
        return [.. jobs.Select(job => (typeof(DispatcherOperation).GetField("Callback", NotPublic)!.GetValue(job) as Delegate)?.Target).OfType<object>()
            .Where(target => target.GetType().Assembly == typeof(RDFormsFormWindow).Assembly)];
    }

    // The walk finds what is held: without this, a walk that reaches nothing would pass every test here.
    [TestMethod]
    public void AShownForm_IsHeldByItsProgram_AndByItsModel()
    {
        var (inProgram, inModel) = UI.Run(() =>
        {
            var (form, program) = (Form(), new RDFormsProgram());
            var window = Window(form, program);
            window.Show();
            RunAll();
            var result = (References.PathToAControl(program), References.PathToAControl(form));
            window.Close();
            return result;
        });

        Assert.IsNotNull(inProgram);
        Assert.IsNotNull(inModel);
    }

    [TestMethod]
    [DataRow("PictureBox", false)]
    [DataRow("Gauge", true)]
    public void AControlRemovedFromAForm_HoldsNoControl(string type, bool shown)
    {
        var path = UI.Run(() =>
        {
            var form = Form();
            var window = Window(form, new RDFormsProgram());
            if (shown)
                window.Show();
            RunAll();
            var added = form.AddControl(type == "Gauge" ? form.Find("Gauge1")!.Class : ComponentClasses.PictureBox, "Added1");
            RunAll();
            Assert.IsNotNull(window.View.ControlOf(added));
            form.RemoveControl(added);
            RunAll();
            var result = References.PathToAControl(added);
            window.Close();
            return result;
        });

        Assert.IsNull(path, $"the removed control holds a control: {path}");
    }

    [TestMethod]
    public void APictureBoxMovedOnAFormNotShownYet_KeepsItsDrawingSurface()
    {
        var kept = UI.Run(() =>
        {
            var form = Form();
            var window = Window(form, new RDFormsProgram());
            var box = form.Find("Picture1")!;
            form.SetContainer(box, form.Find("Frame1"));
            var result = ReferenceEquals(DrawingSurfaces.Of(box), ((RDFormsPictureBox)window.View.ControlOf(box)!).Drawing);
            window.Close();
            return result;
        });

        Assert.IsTrue(kept);
    }
}
