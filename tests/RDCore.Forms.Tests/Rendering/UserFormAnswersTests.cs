using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// What a UserForm that is not ported answers its code, each row as measured with MS-VBA, where an RDForms form answers otherwise.
[TestClass]
public sealed class UserFormAnswersTests
{
    private const int InvalidArgument = unchecked((int)0x80070057);

    // TB1 and TB2; Frame1 holding Inner, and Frame2 holding Deep; MP with Page1, which holds PText, Page2 and Page3; TS with three tabs.
    private static FormDefinition Form()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "UserForm1") { IsOnUserForm = true }.Set(P.Width, 400d).Set(P.Height, 500d);
        Placed(root, ComponentClasses.TextBox, "TB1", 8, 40);
        Placed(root, ComponentClasses.TextBox, "TB2", 60, 21);
        var frame = Placed(root, ComponentClasses.Frame, "Frame1", 90, 140);
        Placed(frame, ComponentClasses.TextBox, "Inner", 20, 21);
        Placed(Placed(frame, ComponentClasses.Frame, "Frame2", 50, 70), ComponentClasses.TextBox, "Deep", 20, 21);
        var multiPage = Placed(root, ComponentClasses.MultiPage, "MP", 240, 100);
        foreach (var name in new[] { "Page1", "Page2", "Page3" })
            new ComponentInstance(ComponentClasses.Page, name).SetContainer(multiPage);
        Placed(multiPage.Contents[0], ComponentClasses.TextBox, "PText", 8, 21);
        Placed(root, ComponentClasses.TabStrip, "TS", 350, 60).Set(P.Tabs, [new Tab("Tab1", "Tab1"), new Tab("Tab2", "Tab2"), new Tab("Tab3", "Tab3")]);
        return new FormDefinition(root);
    }

    private static ComponentInstance Placed(ComponentInstance container, ComponentClass type, string name, double top, double height)
    {
        var control = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 200d).Set(P.Height, height);
        control.SetContainer(container);
        return control;
    }

    private static T Shown<T>(Func<RDFormsFormWindow, FormDefinition, RecordingSink, T> act) => UI.Run(() =>
    {
        var form = Form();
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance) { Program = new RDFormsProgram() };
        var sink = new RecordingSink();
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var result = act(window, form, sink);
        Dispatcher.UIThread.RunJobs();
        window.Close();
        return result;
    });

    private static int ErrorOf(Action call) => Assert.ThrowsExactly<FormErrorException>(call).Error.Number;

    private static Pages PagesOf(FormDefinition form) => Pages.Of(form, form.Find("MP")!);

    private static Tabs TabsOf(FormDefinition form) => Tabs.Of(form.Find("TS")!);

    // The value after the change, and how many times it raised a Change.
    [TestMethod]
    [DataRow(0, "move 0 2", 2, 0)]
    [DataRow(1, "move 0 2", 1, 1)]
    [DataRow(1, "move 2 0", 2, 0)]
    [DataRow(2, "move 0 1", 2, 0)]
    [DataRow(0, "move 2 1", -1, 1)]
    [DataRow(1, "move 1 1", 1, 0)]
    [DataRow(1, "add 0", 2, 0)]
    [DataRow(1, "add 3", 1, 0)]
    [DataRow(1, "remove 0", 0, 0)]
    [DataRow(1, "remove 1", 1, 1)]
    [DataRow(1, "remove 2", 1, 0)]
    [DataRow(2, "remove 2", 1, 1)]
    [DataRow(1, "clear", -1, 1)]
    [DataRow(2, "clear", -1, 1)]
    [DataRow(1, "clear add", 0, 2)]
    public void AMultiPage_RaisesAChange_WhereAnotherPageIsSelected_NotWhereOnlyItsIndexMoves(int selected, string change, int value, int changes)
    {
        var result = Shown((_, form, sink) =>
        {
            var pages = PagesOf(form);
            form.Find("MP")!.Set(P.SelectedIndex, selected);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Apply(change, (from, to) => pages.Move(pages[from], to), at => pages.Add(null, null, at), pages.Remove, pages.Clear);
            Dispatcher.UIThread.RunJobs();
            return (form.Find("MP")!.Get(P.SelectedIndex), sink.Raised.Count(line => line == "MP.Changed"));
        });

        Assert.AreEqual((value, changes), result);
    }

    [TestMethod]
    [DataRow(1, "move 0 2", 1, 0)]
    [DataRow(1, "move 2 0", 2, 0)]
    [DataRow(0, "move 2 1", -1, 0)]
    [DataRow(1, "remove 1", 1, 0)]
    [DataRow(2, "remove 2", 1, 1)]
    [DataRow(1, "clear", -1, 0)]
    [DataRow(1, "clear add", 0, 1)]
    public void ATabStrip_RaisesAChange_WhereItsLastTabIsRemovedWhileSelected_AndWhereItsFirstIsAdded(int selected, string change, int value, int changes)
    {
        var result = Shown((_, form, sink) =>
        {
            var tabs = TabsOf(form);
            form.Find("TS")!.Set(P.SelectedIndex, selected);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            Apply(change, (from, to) => tabs.Move(tabs[from], to), at => tabs.Add(null, null, at), tabs.Remove, tabs.Clear);
            Dispatcher.UIThread.RunJobs();
            return (form.Find("TS")!.Get(P.SelectedIndex), sink.Raised.Count(line => line == "TS.Changed"));
        });

        Assert.AreEqual((value, changes), result);
    }

    private static void Apply(string change, Action<int, int> move, Action<int?> add, Action<int> remove, Action clear)
    {
        var words = change.Split(' ');
        switch (words[0])
        {
            case "move":
                move(int.Parse(words[1]), int.Parse(words[2]));
                break;
            case "add":
                add(int.Parse(words[1]));
                break;
            case "remove":
                remove(int.Parse(words[1]));
                break;
            default:
                clear();
                if (words.Length > 1)
                    add(null);
                break;
        }
    }

    // A handler that assigns Value as its page is removed gets the Change of its own assignment.
    [TestMethod]
    public void AnAssignmentInAChangeHandler_RaisesItsOwnChange()
    {
        var changes = Shown((_, form, sink) =>
        {
            var multiPage = form.Find("MP")!;
            multiPage.Set(P.SelectedIndex, 1);
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            sink.Handler = (source, definition, _) =>
            {
                if (source == multiPage && definition.Name == "Changed" && multiPage.Get(P.SelectedIndex) == 1)
                    multiPage.Set(P.SelectedIndex, 0);
            };
            PagesOf(form).Remove(1);
            Dispatcher.UIThread.RunJobs();
            return sink.Raised.Count(line => line == "MP.Changed");
        });

        Assert.AreEqual(2, changes);
    }

    [TestMethod]
    [DataRow("TB1")]
    [DataRow("")]
    [DataRow("1 bad")]
    public void AnyName_IsAccepted_AndFindsTheFirstThatHasIt(string name)
    {
        var form = Form();
        var frame = ContainerControls.Of(form, form.Find("Frame1")!);

        Assert.AreEqual(name, form.AddControl(ComponentClasses.TextBox, name).Name);
        Assert.AreEqual(name, frame.Add("RDForms.TextBox", name).Name);
        Assert.AreEqual(name, PagesOf(form).Add(name).Name);
        TabsOf(form).Add(name);
        Assert.AreEqual(name, TabsOf(form).Add(name).Name);
        if (name == "TB1")
            Assert.AreSame(form.Root.Contents[0], form.Find("TB1"));
    }

    [TestMethod]
    public void TheErrors_AreMicrosoftFormsOwn()
    {
        var form = Form();
        var frame = ContainerControls.Of(form, form.Find("Frame1")!);
        var (pages, tabs) = (PagesOf(form), TabsOf(form));
        var added = frame.Add("RDForms.TextBox", "Added");

        Assert.AreEqual(InvalidArgument, ErrorOf(() => _ = frame[99]));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => _ = frame["nope"]));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => frame.Remove("nope")));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => form.RemoveControl("nope")));
        Assert.AreEqual(444, ErrorOf(() => frame.Remove("Inner")));
        Assert.AreEqual(444, ErrorOf(frame.Clear));
        Assert.AreSame(added, frame["added"]);
        Assert.AreEqual(5, ErrorOf(() => pages.Add(null, null, 99)));
        Assert.AreEqual(5, ErrorOf(() => pages.Remove(9)));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => pages.Remove("nope")));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => tabs.Add(null, null, 99)));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => tabs.Remove(9)));
        Assert.AreEqual(InvalidArgument, ErrorOf(() => _ = tabs[9]));
        Assert.AreEqual(380, ErrorOf(() => pages.Move(pages[0], 3)));
    }

    // Frame1's, Frame2's and Page1's, after each control in turn had the focus.
    [TestMethod]
    [DataRow("TB1", "Nothing Nothing Nothing")]
    [DataRow("Inner", "Inner Nothing Nothing")]
    [DataRow("Inner TB2", "Inner Nothing Nothing")]
    [DataRow("Deep", "Frame2 Deep Nothing")]
    [DataRow("Deep TB2", "Frame2 Deep Nothing")]
    [DataRow("PText TB2", "Nothing Nothing PText")]
    public void AContainersActiveControl_IsTheOnePlacedInIt_AndStaysOnceTheFocusHasLeft(string focused, string expected)
    {
        var active = Shown((window, form, _) =>
        {
            foreach (var name in focused.Split(' '))
            {
                window.Invoke(form.Find(name)!, Methods.SetFocus, []);
                Dispatcher.UIThread.RunJobs();
            }
            return string.Join(" ", new[] { "Frame1", "Frame2", "Page1" }.Select(name => Active(window, form.Find(name)!)));
        });

        Assert.AreEqual(expected, active);
    }

    [TestMethod]
    public void AContainersActiveControl_IsNothing_OnceItIsRemoved()
    {
        var active = Shown((window, form, _) =>
        {
            var frame = form.Find("Frame1")!;
            var added = ContainerControls.Of(form, frame).Add("RDForms.TextBox", "Added").Set(P.Visible, true);
            window.Invoke(added, Methods.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            window.Invoke(form.Find("TB2")!, Methods.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var before = Active(window, frame);
            form.RemoveControl(added);
            return (before, Active(window, frame));
        });

        Assert.AreEqual(("Added", "Nothing"), active);
    }

    private static string Active(RDFormsFormWindow window, ComponentInstance container) =>
        (window.Invoke(container, container.Class.Method("ActiveControl")!, []).ClrValue as ComponentInstance)?.Name ?? "Nothing";

    [TestMethod]
    [DataRow("", 1)]
    [DataRow("a\r\n", 2)]
    [DataRow("a\r\nb", 2)]
    public void LineCount_NeedsTheFocus(string text, int lines)
    {
        var (error, count) = Shown((window, form, _) =>
        {
            var box = form.Find("TB1")!.Set(P.MultiLine, true).Set(P.TextValue, text);
            window.Invoke(form.Find("TB2")!, Methods.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            var error = ErrorOf(() => window.Invoke(box, Methods.LineCount, []));
            window.Invoke(box, Methods.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            return (error, window.Invoke(box, Methods.LineCount, []).AsLong());
        });

        Assert.AreEqual(2185, error);
        Assert.AreEqual(lines, count);
    }

    // WordWrap alone decides, whatever the ScrollBars.
    [TestMethod]
    [DataRow(true, ScrollBars.None, true)]
    [DataRow(true, ScrollBars.Horizontal, true)]
    [DataRow(true, ScrollBars.Vertical, true)]
    [DataRow(true, ScrollBars.Both, true)]
    [DataRow(false, ScrollBars.None, false)]
    [DataRow(false, ScrollBars.Both, false)]
    public void AMultiLineBox_WrapsByItsWordWrap(bool wordWrap, ScrollBars bars, bool wraps)
    {
        var lines = Shown((window, form, _) =>
        {
            var box = form.Find("TB1")!.Set(P.MultiLine, true).Set(P.WordWrap, wordWrap).Set(P.ScrollBars, bars)
                .Set(P.TextValue, "the quick brown fox jumps over the lazy dog and runs away again");
            window.Invoke(box, Methods.SetFocus, []);
            Dispatcher.UIThread.RunJobs();
            return window.Invoke(box, Methods.LineCount, []).AsLong();
        });

        Assert.AreEqual(wraps, lines > 1);
    }

    [TestMethod]
    public void ACopyOfAUserForm_IsAUserForm() => Assert.IsTrue(Form().Copy().Root.IsOnUserForm);
}
