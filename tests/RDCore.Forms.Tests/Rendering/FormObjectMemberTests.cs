using Avalonia.Headless;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// ActiveControl, Parent, Count, ZOrder and ValidateControls of a form, as a program's code reaches them on the form's window: by name, on the
// component's class. A name the class does not have is error 438, as the host answers it.
[TestClass]
public sealed class FormObjectMemberTests
{
    // TextBox1, TextBox2, and Frame1 holding TextBox3, in that tab order.
    private static ComponentInstance Form(string name = "Form1")
    {
        var root = new ComponentInstance(ComponentClasses.Form, name).Set(P.Width, 320d).Set(P.Height, 240d);
        Add(root, ComponentClasses.TextBox, "TextBox1", 8);
        Add(root, ComponentClasses.TextBox, "TextBox2", 40);
        Add(Add(root, ComponentClasses.Frame, "Frame1", 72, 100), ComponentClasses.TextBox, "TextBox3", 20);
        return root;
    }

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double top, double height = 21)
    {
        var control = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 120d).Set(P.Height, height);
        control.SetContainer(container);
        return control;
    }

    private static ComponentInstance Named(RDFormsFormWindow window, string name) => window.Root.Descendants().Single(c => c.Name == name);

    private static (RDFormsFormWindow Window, RecordingSink Sink) Open(ComponentInstance root, RDFormsProgram? program = null)
    {
        var sink = new RecordingSink();
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance) { Program = program ?? new RDFormsProgram() };
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        sink.Raised.Clear();
        return (window, sink);
    }

    private static MethodDefinition Member(ComponentInstance component, string member) =>
        component.Class.Method(member) ?? throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);

    private static FormValue Call(RDFormsFormWindow window, string member, params FormValue?[] arguments) =>
        window.Invoke(window.Root, Member(window.Root, member), arguments);

    // The name of the object Me.ActiveControl gives.
    private static string Active(RDFormsFormWindow window) => NameOf(Call(window, "ActiveControl"));

    private static string NameOf(FormValue value) => value == FormValue.Nothing ? "Nothing" : ((ComponentInstance)value.AsObject()!).Name;

    private static void SetFocus(RDFormsFormWindow window, string name) => window.Invoke(Named(window, name), Methods.SetFocus, []);

    // The error a call answers with, or 0.
    private static int ErrorOf(Action call)
    {
        try
        {
            call();
            return 0;
        }
        catch (FormErrorException e)
        {
            return e.Error.Number;
        }
    }

    private static List<string> Raised(RecordingSink sink) =>
        [.. sink.Raised.Where(e => !e.EndsWith(".Paint", StringComparison.Ordinal)).Select(e => e.Replace("(Boolean False)", ""))];

    // Me.ActiveControl.Name
    [TestMethod]
    public void ActiveControl_IsNothingInAFormNotShownYet_ThenTheControlThatHasTheFocus_AndTheOneThatHadItOnAHiddenForm()
    {
        var names = UI.Run(() =>
        {
            var loaded = new RDFormsFormWindow(new FormDefinition(Form()), TestLetCoercion.Instance);
            List<string> result = [Active(loaded)];
            var (window, _) = Open(Form());
            result.Add(Active(window));
            SetFocus(window, "TextBox3");
            result.Add(Active(window));
            Dispatcher.UIThread.RunJobs();
            window.Hide();
            Dispatcher.UIThread.RunJobs();
            result.Add(Active(window));
            window.Close();
            return result;
        });

        Expect.Lines(["Nothing", "TextBox1", "TextBox3", "TextBox3"], names);
    }

    [TestMethod]
    public void ActiveControl_IsTheOneTheFocusLeaves_InItsValidate_AndTheOneItGoesTo_InItsGotFocus()
    {
        var names = UI.Run(() =>
        {
            var (window, sink) = Open(Form());
            List<string> result = [];
            sink.Handler = (source, definition, _) =>
            {
                if (definition.Name is "Validate" or "GotFocus")
                    result.Add($"{source.Name}.{definition.Name}: {Active(window)}");
            };
            SetFocus(window, "TextBox2");
            Dispatcher.UIThread.RunJobs();
            sink.Handler = null;
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate: TextBox1", "TextBox2.GotFocus: TextBox2"], names);
    }

    [TestMethod]
    public void ActiveControl_IsNothing_OnceTheOnlyControlThatTookTheFocusIsRemoved()
    {
        var (before, after) = UI.Run(() =>
        {
            var form = new FormDefinition(new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d));
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = new RDFormsProgram() };
            window.Show();
            var added = form.AddControl("RDForms.TextBox", "txtNew");
            added.Set(P.Visible, true);
            Dispatcher.UIThread.RunJobs();
            SetFocus(window, "txtNew");
            Dispatcher.UIThread.RunJobs();
            var before = Active(window);
            form.RemoveControl(added);
            Dispatcher.UIThread.RunJobs();
            var result = (before, Active(window));
            window.Close();
            return result;
        });

        Assert.AreEqual(("txtNew", "Nothing"), (before, after));
    }

    [TestMethod]
    public void ActiveControl_IsAPlacedUserControl_WhereTheFocusIsInOneOfItsOwnControls()
    {
        var name = UI.Run(() =>
        {
            var gauge = new ComponentInstance(ComponentClasses.UserControl, "Gauge").Set(P.Width, 160d).Set(P.Height, 80d);
            Add(gauge, ComponentClasses.CommandButton, "Command1", 10);
            var root = Form();
            var placed = Add(root, UserControlClasses.Of(new FormDefinition(gauge), "Project1"), "Gauge1", 180, 50);
            var (window, _) = Open(root);
            var shown = (RDFormsUserControl)window.View.ControlOf(placed)!;
            shown.View!.ControlOf(shown.UserControl.Find("Command1")!)!.Focus();
            Dispatcher.UIThread.RunJobs();
            var result = Active(window);
            window.Close();
            return result;
        });

        Assert.AreEqual("Gauge1", name);
    }

    // TextBox3.Parent.Name, Timer1.Parent.Name and the others, on a form that is not shown.
    [TestMethod]
    [DataRow(CodeUnit.Pixel, "TextBox1: Form1, TextBox3: Frame1, Page1: MultiPage1, TextBox4: Page1, Timer1: Form1, ImageList1: Form1, mnuFile: Form1, mnuOpen: mnuFile")]
    [DataRow(CodeUnit.VB6, "TextBox1: Form1, TextBox3: Form1, Page1: Form1, TextBox4: Form1, Timer1: Form1, ImageList1: Form1, mnuFile: Form1, mnuOpen: Form1")]
    public void Parent_IsWhatHoldsTheControl_AndTheFormInAVB6FormsCode(CodeUnit unit, string expected)
    {
        var parents = UI.Run(() =>
        {
            var root = Form();
            var page = new ComponentInstance(ComponentClasses.Page, "Page1");
            page.SetContainer(Add(root, ComponentClasses.MultiPage, "MultiPage1", 180, 50));
            Add(page, ComponentClasses.TextBox, "TextBox4", 8);
            new ComponentInstance(ComponentClasses.Timer, "Timer1").SetContainer(root);
            new ComponentInstance(ComponentClasses.ImageList, "ImageList1").SetContainer(root);
            var menu = new ComponentInstance(ComponentClasses.Menu, "mnuFile").Set(P.Caption, "File");
            menu.SetContainer(root);
            new ComponentInstance(ComponentClasses.Menu, "mnuOpen").Set(P.Caption, "Open").SetContainer(menu);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            return new[] { "TextBox1", "TextBox3", "Page1", "TextBox4", "Timer1", "ImageList1", "mnuFile", "mnuOpen" }.Select(name =>
            {
                var component = Named(window, name);
                return $"{name}: {NameOf(window.Invoke(component, Member(component, "Parent"), [], unit))}";
            }).ToList();
        });

        Assert.AreEqual(expected, string.Join(", ", parents));
    }

    // Me.Count, with a control in a Frame and a menu item.
    [TestMethod]
    public void Count_IsAnInteger_OfEveryControlAndMenuItem()
    {
        var count = UI.Run(() =>
        {
            var root = Form();
            new ComponentInstance(ComponentClasses.Menu, "mnuFile").Set(P.Caption, "File").SetContainer(root);
            return Call(new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance), "Count");
        });

        Assert.AreEqual(FormValue.FromInteger(5), count);
    }

    [TestMethod]
    public void TheThreeProperties_AreReadOnly_AndTakeNoArgument()
    {
        var errors = UI.Run(() =>
        {
            var root = Form();
            var grid = Add(root, ComponentClasses.DataGrid, "DataGrid1", 180, 50);
            var timer = new ComponentInstance(ComponentClasses.Timer, "Timer1");
            timer.SetContainer(root);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            string Assigned(ComponentInstance component, string member, FormValue value) =>
                $"{component.Name}.{member}: {ErrorOf(() => window.Assign(component, Member(component, member), [], value))}";
            var form = FormValue.FromObject(root);
            return new[]
            {
                Assigned(root, "ActiveControl", form), Assigned(root, "Count", FormValue.FromInteger(1)), Assigned(root, "Count", FormValue.FromString("x")),
                Assigned(grid, "Parent", form), Assigned(timer, "Parent", form),
                $"Count(1): {ErrorOf(() => Call(window, "Count", FormValue.FromInteger(1)))}",
            };
        });

        Assert.AreEqual("Form1.ActiveControl: 383, Form1.Count: 383, Form1.Count: 13, DataGrid1.Parent: 383, Timer1.Parent: 383, Count(1): 450",
            string.Join(", ", errors));
    }

    [TestMethod]
    public void Parent_OfAComponentOfAnotherForm_IsRefused()
    {
        UI.Run(() =>
        {
            var window = new RDFormsFormWindow(new FormDefinition(Form()), TestLetCoercion.Instance);
            var other = Add(Form("Form2"), ComponentClasses.TextBox, "TextBox9", 8);
            Assert.ThrowsExactly<ArgumentException>(() => window.Invoke(other, Member(other, "Parent"), []));
        });
    }

    // Me.ValidateControls, twice, with the focus in a field of a Frame whose text changed. The field's own CausesValidation is False.
    [TestMethod]
    public void ValidateControls_AsksTheFieldThenItsFrame_ThenAcceptsAChangedValueOnce_AndTheFocusStays()
    {
        var (first, second, active) = UI.Run(() =>
        {
            var (window, sink) = Open(Form());
            SetFocus(window, "TextBox3");
            Dispatcher.UIThread.RunJobs();
            Named(window, "TextBox3").Set(P.CausesValidation, false).Set(P.TextValue, "x");
            sink.Raised.Clear();
            Call(window, "ValidateControls");
            Dispatcher.UIThread.RunJobs();
            var once = Raised(sink);
            sink.Raised.Clear();
            Call(window, "ValidateControls");
            Dispatcher.UIThread.RunJobs();
            var result = (once, Raised(sink), Active(window));
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox3.Validate", "Frame1.Validate", "TextBox3.Validated"], first);
        Expect.Lines(["TextBox3.Validate", "Frame1.Validate"], second);
        Assert.AreEqual("TextBox3", active);
    }

    [TestMethod]
    public void AValidateThatCancels_MakesValidateControlsError380_AndTheNextMoveIsAskedAgain()
    {
        var (error, active, then, after) = UI.Run(() =>
        {
            var (window, sink) = Open(Form());
            sink.Handler = (_, definition, arguments) =>
            {
                if (definition.Name == "Validate")
                    arguments[0] = FormValue.FromBoolean(true);
            };
            var error = ErrorOf(() => Call(window, "ValidateControls"));
            var active = Active(window);
            sink.Handler = null;
            sink.Raised.Clear();
            SetFocus(window, "TextBox2");
            Dispatcher.UIThread.RunJobs();
            var result = (error, active, Raised(sink), Active(window));
            window.Close();
            return result;
        });

        Assert.AreEqual((380, "TextBox1"), (error, active));
        Expect.Lines(["TextBox1.Validate", "TextBox1.LostFocus", "TextBox2.GotFocus"], then);
        Assert.AreEqual("TextBox2", after);
    }

    [TestMethod]
    public void AValidateThatCallsSetFocus_InValidateControls_SendsTheFocusThereAfterTheCall()
    {
        var (during, after) = UI.Run(() =>
        {
            var (window, sink) = Open(Form());
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name == "Validate")
                    SetFocus(window, "TextBox2");
            };
            Call(window, "ValidateControls");
            var during = Raised(sink);
            sink.Raised.Clear();
            Dispatcher.UIThread.RunJobs();
            sink.Handler = null;
            var result = (during, Raised(sink));
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate"], during);
        Expect.Lines(["TextBox1.LostFocus", "TextBox2.GotFocus"], after);
    }

    // The focus is on its way from TextBox1 to TextBox2, which is the control asked.
    [TestMethod]
    public void ValidateControls_AfterASetFocus_FinishesItsMoveFirst()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = Open(Form());
            SetFocus(window, "TextBox2");
            Call(window, "ValidateControls");
            Dispatcher.UIThread.RunJobs();
            var result = Raised(sink);
            window.Close();
            return result;
        });

        Expect.Lines(["TextBox1.Validate", "TextBox1.LostFocus", "TextBox2.GotFocus", "TextBox2.Validate"], raised);
    }

    // The handler stops calling after the third time, so that a call that asks it again fails the test and ends.
    [TestMethod]
    public void ValidateControls_CalledInAValidate_AsksNothingAgain_AndBeforeTheFormIsShownAsksNothing()
    {
        var (raised, loaded) = UI.Run(() =>
        {
            var (window, sink) = Open(Form());
            var calls = 0;
            sink.Handler = (_, definition, _) =>
            {
                if (definition.Name == "Validate" && calls++ < 3)
                    Call(window, "ValidateControls");
            };
            Call(window, "ValidateControls");
            sink.Handler = null;
            var inside = Raised(sink);
            window.Close();
            var early = new RecordingSink();
            var notShown = new RDFormsFormWindow(new FormDefinition(Form()), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(notShown, early);
            Call(notShown, "ValidateControls");
            return (inside, Raised(early));
        });

        Expect.Lines(["TextBox1.Validate"], raised);
        Expect.Lines([], loaded);
    }

    // Three forms of one program, opened in order, then the first activated. A window goes over the others as it is made topmost for a moment.
    [TestMethod]
    public void AFormsZOrder_RaisesIt_OrTheProgramsOtherShownFormsOverIt_InTheirOrder_AndRaisesNoEvent()
    {
        var (steps, events, topmost) = UI.Run(() =>
        {
            var program = new RDFormsProgram();
            var forms = new[] { "Form1", "Form2", "Form3" }.Select(name => Open(Form(name), program)).ToList();
            var windows = forms.Select(form => form.Window).ToList();
            List<string> raised = [];
            foreach (var window in windows)
            {
                window.PropertyChanged += (_, e) =>
                {
                    if (e.Property.Name == "Topmost" && window.Topmost)
                        raised.Add(window.Root.Name);
                };
            }
            List<string> result = [];
            void Step(int form, int? position)
            {
                raised.Clear();
                Call(windows[form - 1], "ZOrder", position is { } given ? [FormValue.FromLong(given)] : []);
                result.Add($"{form}, {position?.ToString() ?? "none"}: {string.Join(" ", raised)}");
            }
            windows[0].Activate();
            Dispatcher.UIThread.RunJobs();
            foreach (var (_, sink) in forms)
                sink.Raised.Clear();
            Step(2, 1);
            Step(3, null);
            Step(2, 1);
            Step(2, 0);
            Dispatcher.UIThread.RunJobs();
            var heard = forms.SelectMany(form => Raised(form.Sink)).ToList();
            windows[2].Hide();
            Dispatcher.UIThread.RunJobs();
            Step(3, 0);
            Step(1, 1);
            var left = windows.Any(window => window.Topmost);
            foreach (var window in windows)
                window.Close();
            return (result, heard, left);
        });

        Expect.Lines(["2, 1: Form3 Form1", "3, none: Form3", "2, 1: Form1 Form3", "2, 0: Form2", "3, 0: ", "1, 1: Form2"], steps);
        Expect.Lines([], events);
        Assert.IsFalse(topmost);
    }

    [TestMethod]
    public void AFormsZOrder_RefusesThePositionsAControlsDoes()
    {
        var errors = UI.Run(() =>
        {
            var (window, _) = Open(Form());
            int Error(FormValue position) => ErrorOf(() => Call(window, "ZOrder", position));
            var result = (Error(FormValue.FromInteger(2)), Error(FormValue.FromString("x")), Error(FormValue.FromLong(32768)));
            window.Close();
            return result;
        });

        Assert.AreEqual((5, 13, 6), errors);
    }
}
