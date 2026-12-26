using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using DataObject = RDCore.Forms.Model.DataObject;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The drags a shown form's components start, by their DragMode or their StartDrag. The window system's drag is a delegate: no test starts one.
[TestClass]
public sealed class FormDragsTests
{
    private const DragDropEffects CopyOrMove = DragDropEffects.Copy | DragDropEffects.Move;

    // A shown form with Label1, a Label or another control, 100 by 40 at 8, 8, and Text1 under it, "Hello world", which takes drops. Its events are
    // "Name.Event", without the mouse's moves, and "drag" where the window system's drag starts.
    private sealed class Dragging
    {
        public Dragging(DragMode mode, ComponentClass type)
        {
            var form = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            Label = Add(form, type, "Label1", 8, mode);
            Text = Add(form, ComponentClasses.TextBox, "Text1", 60, mode).Set(P.TextValue, "Hello world").Set(P.AllowDrop, true);
            Window = new RDFormsFormWindow(new FormDefinition(form));
            RDFormsControl.SetEventSink(Window, new RecordingSink { Handler = Heard });
            Window.View.Drags.Run = (_, data, allowed) =>
            {
                Raised.Add("drag");
                return Task.FromResult(Drag(data, allowed));
            };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Raised.Clear();
        }

        public RDFormsFormWindow Window { get; }

        public ComponentInstance Label { get; }

        public ComponentInstance Text { get; }

        public List<string> Raised { get; } = [];

        // The handler of an event, given its name and arguments.
        public Action<string, FormValue[]>? Handler { get; set; }

        // The user's drag, from its start to its end, and what the drop did.
        public Func<IDataTransfer, DragDropEffects, DragDropEffects> Drag { get; set; } = (_, _) => DragDropEffects.None;

        public void Press(double x, double y) => Window.MouseDown(new Point(x, y), MouseButton.Left);

        public void Move(double x, double y)
        {
            Window.MouseMove(new Point(x, y), RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }

        public void Release(double x, double y) => Window.MouseUp(new Point(x, y), MouseButton.Left);

        public void StartDrag()
        {
            Window.Invoke(Label, Methods.StartDrag, []);
            Dispatcher.UIThread.RunJobs();
        }

        private static ComponentInstance Add(ComponentInstance form, ComponentClass type, string name, double top, DragMode mode)
        {
            var component = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 100d).Set(P.Height, 40d).Set(P.DragMode, mode);
            component.SetContainer(form);
            return component;
        }

        private void Heard(ComponentInstance source, EventDefinition definition, FormValue[] arguments)
        {
            if (definition.Name is not ("MouseMove" or "GotFocus" or "LostFocus"))
                Raised.Add($"{source.Name}.{definition.Name}");
            Handler?.Invoke(definition.Name, arguments);
        }
    }

    private static T Run<T>(DragMode mode, Func<Dragging, T> test, ComponentClass? type = null) => UI.Run(() =>
    {
        var dragging = new Dragging(mode, type ?? ComponentClasses.Label);
        var result = test(dragging);
        RDFormsControl.SetEventSink(dragging.Window, null);
        // A test that unloads the form closed it already.
        if (dragging.Window.IsVisible)
            dragging.Window.Close();
        return result;
    });

    private static List<string> RaisedBy(DragMode mode, Action<Dragging> test, ComponentClass? type = null) => Run(mode, dragging =>
    {
        test(dragging);
        return dragging.Raised.ToList();
    }, type);

    // 3 pixels across and 3 down is under the threshold, though the pointer is 4.2 pixels away.
    [TestMethod]
    public void AnAutomaticControl_MovedUnder4Pixels_IsClicked()
    {
        var raised = RaisedBy(DragMode.Automatic, dragging =>
        {
            dragging.Press(20, 20);
            dragging.Move(23, 23);
            dragging.Release(23, 23);
        });

        Expect.Lines(["Label1.MouseDown", "Label1.MouseUp", "Label1.Click"], raised);
    }

    [TestMethod]
    [DataRow(DragMode.Automatic, true)]
    [DataRow(DragMode.Manual, false)]
    public void AControlMoved4Pixels_IsDraggedOnce_WhereItsDragModeIsAutomatic(DragMode mode, bool dragged)
    {
        var raised = RaisedBy(mode, dragging =>
        {
            dragging.Press(20, 20);
            dragging.Move(24, 20);
            dragging.Move(40, 20);
        });

        Expect.Lines(dragged ? ["Label1.MouseDown", "Label1.DragStart", "drag", "Label1.DragEnd"] : ["Label1.MouseDown"], raised);
    }

    // The handler calls DoEvents after StartDrag: the drag still waits for its end.
    [TestMethod]
    public void AStartDragInAHandler_StartsOnceTheHandlerReturned()
    {
        var raised = RaisedBy(DragMode.Manual, dragging =>
        {
            dragging.Handler = (name, _) =>
            {
                if (name != "MouseDown")
                    return;
                dragging.StartDrag();
                dragging.Raised.Add("returned");
            };
            dragging.Press(20, 20);
            Dispatcher.UIThread.RunJobs();
        });

        Expect.Lines(["Label1.MouseDown", "returned", "Label1.DragStart", "drag", "Label1.DragEnd"], raised);
    }

    // The move that starts the drag is a MouseMove first, whose handler calls DoEvents.
    [TestMethod]
    public void AnAutomaticDrag_WaitsForTheMouseMovesHandler()
    {
        var raised = RaisedBy(DragMode.Automatic, dragging =>
        {
            dragging.Handler = (name, arguments) =>
            {
                if (name != "MouseMove" || arguments[0].AsInteger() != 1)
                    return;
                Dispatcher.UIThread.RunJobs();
                dragging.Raised.Add("returned");
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
        });

        Expect.Lines(["Label1.MouseDown", "returned", "Label1.DragStart", "drag", "Label1.DragEnd"], raised);
    }

    [TestMethod]
    public void AStartDrag_AfterTheButtonIsReleased_StartsNothing()
    {
        var raised = RaisedBy(DragMode.Manual, dragging =>
        {
            dragging.Press(20, 20);
            dragging.Release(20, 20);
            dragging.StartDrag();
        });

        Expect.Lines(["Label1.MouseDown", "Label1.MouseUp", "Label1.Click"], raised);
    }

    [TestMethod]
    public void ACancelledDragStart_StartsNothing_AndLeavesTheClick()
    {
        var raised = RaisedBy(DragMode.Automatic, dragging =>
        {
            dragging.Handler = (name, arguments) =>
            {
                if (name == "DragStart")
                    arguments[2] = FormValue.FromBoolean(true);
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
            dragging.Move(40, 20);
            dragging.Release(40, 20);
        });

        Expect.Lines(["Label1.MouseDown", "Label1.DragStart", "Label1.MouseUp", "Label1.Click"], raised);
    }

    // The drag is over with the button still down, as by Esc: its release is over the control, or over another one. A press of another button before it
    // has its own MouseUp, and the next press is a click.
    [TestMethod]
    [DataRow("RDForms.Label", 20)]
    [DataRow("RDForms.Label", 70)]
    [DataRow("RDForms.CommandButton", 20)]
    [DataRow("RDForms.CommandButton", 70)]
    public void TheReleaseAfterADragThatEscEnded_RaisesNothing_AndTheNextPressIsAClick(string type, int y)
    {
        var (other, released, next) = Run(DragMode.Automatic, dragging =>
        {
            dragging.Press(20, 20);
            dragging.Move(30, 20);
            dragging.Raised.Clear();
            dragging.Window.MouseDown(new Point(90, 20), MouseButton.Right);
            dragging.Window.MouseUp(new Point(90, 20), MouseButton.Right);
            var other = dragging.Raised.Count(name => name == "Label1.MouseUp");
            dragging.Raised.Clear();
            dragging.Release(30, y);
            var released = dragging.Raised.ToList();
            dragging.Press(60, 20);
            dragging.Release(60, 20);
            return (other, released, dragging.Raised.Where(name => name is "Label1.Click" or "Label1.MouseUp").Order().ToList());
        }, ComponentClasses.ByTypeName(type));

        Assert.AreEqual(1, other);
        Assert.IsEmpty(released);
        Expect.Lines(["Label1.Click", "Label1.MouseUp"], next);
    }

    // What the handler leaves is what other programs are given, and what the drop did is the DragEnd's Effect.
    [TestMethod]
    public void ADragStart_GivesItsTextAndEffects_AndTheDragEndSaysWhatTheDropDid()
    {
        var (text, allowed, ended) = Run(DragMode.Automatic, dragging =>
        {
            string? text = null;
            var (allowed, ended) = (DragDropEffects.None, DropEffect.None);
            dragging.Handler = (name, arguments) =>
            {
                if (name == "DragStart")
                {
                    ((DataObject)arguments[0].AsObject()!).SetText("label");
                    arguments[1] = FormValue.FromLong((int)DropEffect.Copy);
                }
                else if (name == "DragEnd")
                    ended = (DropEffect)arguments[0].AsLong();
            };
            dragging.Drag = (data, effects) =>
            {
                (text, allowed) = (data.TryGetText(), effects);
                return DragDropEffects.Copy;
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
            return (text, allowed, ended);
        });

        Assert.AreEqual("label", text);
        Assert.AreEqual(DragDropEffects.Copy, allowed);
        Assert.AreEqual(DropEffect.Copy, ended);
    }

    // The window system's drag goes on after the form unloaded or lost its sink, and still reports a drop.
    [TestMethod]
    [DataRow(true, DisplayName = "unloaded")]
    [DataRow(false, DisplayName = "lost its sink")]
    public void AFormThatClosesDuringItsDrag_HearsOneDragEnd_WithNoEffect(bool unloads)
    {
        var ended = Run(DragMode.Automatic, dragging =>
        {
            var ended = new List<DropEffect>();
            dragging.Handler = (name, arguments) =>
            {
                if (name == "DragEnd")
                    ended.Add((DropEffect)arguments[0].AsLong());
            };
            dragging.Drag = (_, _) =>
            {
                if (unloads)
                    dragging.Window.Unload();
                else
                    RDFormsControl.SetEventSink(dragging.Window, null);
                return DragDropEffects.Move;
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
            return ended;
        });

        CollectionAssert.AreEqual(new[] { DropEffect.None }, ended);
    }

    // The button is still down, and the form is not one the user can drag from any more.
    [TestMethod]
    [DataRow("hidden")]
    [DataRow("disabled")]
    [DataRow("unloaded")]
    public void ADragStart_ThatLeavesItsFormUnusable_StartsNoDrag_AndHasItsDragEnd(string left)
    {
        var raised = RaisedBy(DragMode.Automatic, dragging =>
        {
            dragging.Handler = (name, _) =>
            {
                if (name != "DragStart")
                    return;
                if (left == "hidden")
                    dragging.Window.Hide();
                else if (left == "disabled")
                    dragging.Window.Root.Set(P.Enabled, false);
                else
                    dragging.Window.Unload();
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
        });

        Expect.Lines(["Label1.DragStart", "Label1.DragEnd"], raised.Where(line => line is "drag" or "Label1.DragStart" or "Label1.DragEnd").ToList());
    }

    // Label1 dragged onto Text1.
    [TestMethod]
    [DataRow(RawInputModifiers.None, DropEffect.Move)]
    [DataRow(RawInputModifiers.Control, DropEffect.Copy)]
    public void ADragInsideTheProgram_NamesItsSource_AndMoves_OrCopiesWithCtrl(RawInputModifiers keys, DropEffect effect)
    {
        var (label, sources, data, effects) = Run(DragMode.Automatic, dragging =>
        {
            var (sources, data, effects) = (new List<object?>(), new List<object?>(), new List<DropEffect>());
            dragging.Handler = (name, arguments) =>
            {
                if (name == "DragStart")
                    data.Add(arguments[0].AsObject());
                if (name is not ("DragOver" or "DragDrop"))
                    return;
                sources.Add(arguments[0].AsObject());
                data.Add(arguments[1].AsObject());
                effects.Add((DropEffect)arguments[^2].AsLong());
            };
            dragging.Drag = (transfer, allowed) =>
            {
                dragging.Window.DragDrop(new Point(20, 70), RawDragEventType.DragEnter, transfer, allowed, keys);
                dragging.Window.DragDrop(new Point(20, 70), RawDragEventType.Drop, transfer, allowed, keys);
                return DragDropEffects.None;
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
            return (dragging.Label, sources, data, effects);
        });

        CollectionAssert.AreEqual(new object[] { label, label }, sources);
        Assert.HasCount(3, data);
        Assert.IsTrue(data.All(given => ReferenceEquals(given, data[0])));
        CollectionAssert.AreEqual(new[] { effect, effect }, effects);
    }

    // A drag event on Text1 as the window system's drag raises it: at once, with none of the dispatcher's jobs run before or after, as
    // HeadlessWindowExtensions.DragDrop runs them.
    private static void Tell(Dragging dragging, RoutedEvent<DragEventArgs> raised, IDataTransfer data)
    {
        var text = dragging.Window.View.ControlOf(dragging.Text)!;
        text.RaiseEvent(new DragEventArgs(raised, data, text, new Point(10, 10), KeyModifiers.None) { DragEffects = CopyOrMove });
    }

    // Esc, or a release where the drop is refused: Windows tells the target that the drag left, and its drag returns.
    [TestMethod]
    public void ADragThatEndsOverATarget_IsALeaveThere_BeforeTheDragEnd()
    {
        var raised = RaisedBy(DragMode.Automatic, dragging =>
        {
            dragging.Handler = (name, arguments) =>
            {
                if (name == "DragOver")
                    dragging.Raised.Add(((DragState)arguments[4].AsLong()).ToString());
            };
            dragging.Drag = (data, _) =>
            {
                Tell(dragging, DragDrop.DragEnterEvent, data);
                Tell(dragging, DragDrop.DragLeaveEvent, data);
                return DragDropEffects.None;
            };
            dragging.Press(20, 20);
            dragging.Move(30, 20);
        });

        Expect.Lines(["Label1.MouseDown", "Label1.DragStart", "drag", "Text1.DragOver", "Enter", "Text1.DragOver", "Leave", "Label1.DragEnd"], raised);
    }

    [TestMethod]
    public void ADragFromOneFormToAnother_LeavesTheOne_BeforeItEntersTheOther()
    {
        var raised = Run(DragMode.Manual, first =>
        {
            var second = new Dragging(DragMode.Manual, ComponentClasses.Label);
            var heard = new List<string>();
            foreach (var (form, name) in new[] { (first, "first"), (second, "second") })
                form.Handler = (happened, arguments) =>
                {
                    if (happened == "DragOver")
                        heard.Add($"{name} {(DragState)arguments[4].AsLong()}");
                };
            var data = new DataTransfer();
            Tell(first, DragDrop.DragEnterEvent, data);
            Tell(first, DragDrop.DragLeaveEvent, data);
            Tell(second, DragDrop.DragEnterEvent, data);
            RDFormsControl.SetEventSink(second.Window, null);
            second.Window.Close();
            return heard;
        });

        Expect.Lines(["first Enter", "first Leave", "second Enter"], raised);
    }

    // The middle of the first characters of Text1, in the window.
    private static Point OnTheText(Dragging dragging)
    {
        var presenter = dragging.Window.View.ControlOf(dragging.Text)!.GetVisualDescendants().OfType<TextPresenter>().Single();
        return presenter.TranslatePoint(presenter.TextLayout.HitTestTextRange(0, 2).First().Center, dragging.Window)!.Value;
    }

    [TestMethod]
    [DataRow(5, "Hello")]
    [DataRow(0, "not dragged", DisplayName = "nothing selected")]
    public void AnAutomaticTextBox_IsDraggedByItsSelectedText(int selected, string expected)
    {
        var text = Run(DragMode.Automatic, dragging =>
        {
            var text = "not dragged";
            dragging.Drag = (data, _) =>
            {
                text = data.TryGetText() ?? "no text";
                return DragDropEffects.None;
            };
            dragging.Text.Set(P.SelStart, 0).Set(P.SelLength, selected);
            var at = OnTheText(dragging);
            dragging.Press(at.X, at.Y);
            dragging.Move(at.X + 20, at.Y);
            return text;
        });

        Assert.AreEqual(expected, text);
    }

    [TestMethod]
    public void AClickOnTheSelectedTextOfAnAutomaticTextBox_KeepsTheSelection_UntilTheRelease()
    {
        var (pressed, released, raised) = Run(DragMode.Automatic, dragging =>
        {
            dragging.Text.Set(P.SelStart, 0).Set(P.SelLength, 5);
            var at = OnTheText(dragging);
            dragging.Press(at.X, at.Y);
            var pressed = dragging.Text.Get(P.SelLength);
            dragging.Release(at.X, at.Y);
            return (pressed, dragging.Text.Get(P.SelLength), dragging.Raised.ToList());
        });

        Assert.AreEqual(5, pressed);
        Assert.AreEqual(0, released);
        Expect.Lines(["Text1.MouseDown", "Text1.MouseUp", "Text1.Click"], raised);
    }
}
