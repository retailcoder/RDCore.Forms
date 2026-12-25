using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using DataObject = RDCore.Forms.Model.DataObject;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// What another program drags over a shown form: DragOver and DragDrop on the innermost component with an AllowDrop, and the effect the
// program is told.
[TestClass]
public sealed class FormDropsTests
{
    private const DragDropEffects CopyOrMove = DragDropEffects.Copy | DragDropEffects.Move;

    private static ComponentInstance Form() => new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double left, double top, double width,
        double height, bool allowDrop)
    {
        var component = new ComponentInstance(type, name).Set(P.Left, left).Set(P.Top, top).Set(P.Width, width).Set(P.Height, height);
        if (allowDrop)
            component.Set(P.AllowDrop, true);
        component.SetContainer(container);
        return component;
    }

    // Text1 alone, 100 by 40 at 8, 8.
    private static ComponentInstance WithText(bool allowDrop = true)
    {
        var form = Form();
        Add(form, ComponentClasses.TextBox, "Text1", 8, 8, 100, 40, allowDrop);
        return form;
    }

    // A shown form, the drag over it, and its drag events as "Name State X,Y Shift", DragDrop's state being Drop.
    private sealed class Dragged
    {
        private readonly RDFormsFormWindow window;
        private readonly DragDropEffects allowed;
        private readonly DataTransfer data = new();

        public Dragged(ComponentInstance root, DragDropEffects allowed = CopyOrMove)
        {
            this.allowed = allowed;
            data.Add(DataTransferItem.CreateText("dragged"));
            window = new RDFormsFormWindow(new FormDefinition(root));
            var sink = new RecordingSink { Handler = Heard };
            RDFormsControl.SetEventSink(window, sink);
            // After the view, which the event reaches first.
            window.AddHandler(DragDrop.DragEnterEvent, Told, handledEventsToo: true);
            window.AddHandler(DragDrop.DragOverEvent, Told, handledEventsToo: true);
            window.AddHandler(DragDrop.DropEvent, Told, handledEventsToo: true);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        public List<string> Raised { get; } = [];

        // The handler of a drag event, given its name and arguments.
        public Action<string, FormValue[]>? Handler { get; set; }

        // The effect the other program was told last.
        public DragDropEffects Effect { get; private set; }

        public void Add(DataTransferItem item) => data.Add(item);

        public void Drag(RawDragEventType type, double x, double y, RawInputModifiers keys = RawInputModifiers.None) =>
            window.DragDrop(new Point(x, y), type, data, allowed, keys);

        public void Enter(double x, double y) => Drag(RawDragEventType.DragEnter, x, y);

        public void Over(double x, double y) => Drag(RawDragEventType.DragOver, x, y);

        public void Drop(double x, double y) => Drag(RawDragEventType.Drop, x, y);

        public void Close()
        {
            RDFormsControl.SetEventSink(window, null);
            window.Close();
        }

        private void Told(object? sender, DragEventArgs e) => Effect = e.DragEffects;

        private void Heard(ComponentInstance source, EventDefinition definition, FormValue[] arguments)
        {
            if (definition.Name is not ("DragOver" or "DragDrop"))
                return;
            Assert.AreEqual(FormValue.Nothing, arguments[0], "Source");
            var state = definition.Name == "DragDrop" ? "Drop" : ((DragState)arguments[4].AsLong()).ToString();
            Raised.Add($"{source.Name} {state} {arguments[2].AsSingle()},{arguments[3].AsSingle()} {arguments[^1].AsInteger()}");
            Handler?.Invoke(definition.Name, arguments);
        }
    }

    private static T Run<T>(ComponentInstance root, DragDropEffects allowed, Func<Dragged, T> test) => UI.Run(() =>
    {
        var dragged = new Dragged(root, allowed);
        var result = test(dragged);
        dragged.Close();
        return result;
    });

    private static List<string> RaisedOver(ComponentInstance root, Action<Dragged> test) => Run(root, CopyOrMove, dragged =>
    {
        test(dragged);
        return dragged.Raised;
    });

    [TestMethod]
    public void ADrag_IsEnter_ThenOverWhereThePointerOrShiftChanged_ThenLeave()
    {
        var raised = RaisedOver(WithText(), dragged =>
        {
            dragged.Enter(10, 12);
            dragged.Over(10, 12);
            dragged.Over(20, 12);
            dragged.Drag(RawDragEventType.DragOver, 20, 12, RawInputModifiers.Shift);
            dragged.Drag(RawDragEventType.DragLeave, 0, 0);
        });

        Expect.Lines(["Text1 Enter 30,60 0", "Text1 Over 180,60 0", "Text1 Over 180,60 1", "Text1 Leave 180,60 1"], raised);
    }

    // Frame1 and Text1 take drops, and Label1, in Frame1 too, does not.
    [TestMethod]
    public void TheInnermostControlThatTakesDrops_HearsTheDrag_InItsOwnCoordinates()
    {
        var form = Form().Set(P.AllowDrop, true);
        var frame = Add(form, ComponentClasses.Frame, "Frame1", 100, 20, 200, 200, allowDrop: true);
        Add(frame, ComponentClasses.Label, "Label1", 10, 30, 100, 40, allowDrop: false);
        Add(frame, ComponentClasses.TextBox, "Text1", 10, 100, 100, 40, allowDrop: true);

        var raised = RaisedOver(form, dragged =>
        {
            dragged.Enter(4, 6);
            dragged.Over(105, 40);
            dragged.Over(120, 60);
            dragged.Over(115, 125);
        });

        Expect.Lines(["Form1 Enter 60,90 0", "Form1 Leave 60,90 0", "Frame1 Enter 75,300 0", "Frame1 Over 300,600 0", "Frame1 Leave 300,600 0",
            "Text1 Enter 75,75 0"], raised);
    }

    // The view of a UserControl is inside its form's, which hears the drag for both: the form is not left and entered again between the two.
    [TestMethod]
    public void ADragOverAPlacedUserControl_StaysItsForms_WhereNothingInItTakesDrops()
    {
        var userControl = new ComponentInstance(ComponentClasses.UserControl, "UserControl1").Set(P.Width, 200d).Set(P.Height, 100d);
        Add(userControl, ComponentClasses.TextBox, "Text1", 10, 10, 100, 40, allowDrop: true);
        var form = Form().Set(P.AllowDrop, true);
        Add(form, UserControlClasses.Of(new FormDefinition(userControl), "Project1"), "UserControl11", 20, 20, 200, 100, allowDrop: false);

        var raised = RaisedOver(form, dragged =>
        {
            dragged.Enter(300, 200);
            dragged.Over(150, 100);
            dragged.Over(35, 40);
        });

        Expect.Lines(["Form1 Enter 4500,3000 0", "Form1 Over 2250,1500 0", "Form1 Leave 2250,1500 0", "Text1 Enter 75,150 0"], raised);
    }

    [TestMethod]
    public void WithNoAllowDrop_NothingIsRaised_AndTheProgramIsToldNone()
    {
        var (raised, told) = Run(WithText(allowDrop: false), CopyOrMove, dragged =>
        {
            dragged.Enter(10, 12);
            dragged.Drop(10, 12);
            return (dragged.Raised, dragged.Effect);
        });

        Expect.Lines([], raised);
        Assert.AreEqual(DragDropEffects.None, told);
    }

    // Effect arrives as the copy another program's drag proposes, or as the move where it allows that alone.
    [TestMethod]
    [DataRow(CopyOrMove, DropEffect.Copy, DropEffect.Copy, DragDropEffects.Copy)]
    [DataRow(DragDropEffects.Move, DropEffect.Move, DropEffect.Move, DragDropEffects.Move)]
    [DataRow(CopyOrMove, DropEffect.Copy, DropEffect.Move, DragDropEffects.Move)]
    [DataRow(CopyOrMove, DropEffect.Copy, DropEffect.CopyOrMove, DragDropEffects.Copy)]
    [DataRow(DragDropEffects.Copy, DropEffect.Copy, DropEffect.Move, DragDropEffects.None, DisplayName = "an effect the program does not allow")]
    public void TheEffectOfADragOver_ArrivesFilledIn_AndTheProgramIsToldTheOneTheHandlerLeaves(DragDropEffects allowed, DropEffect given, DropEffect left,
        DragDropEffects told)
    {
        var (arrived, answered) = Run(WithText(), allowed, dragged =>
        {
            var arrived = DropEffect.None;
            dragged.Handler = (_, arguments) =>
            {
                arrived = (DropEffect)arguments[5].AsLong();
                arguments[5] = FormValue.FromLong((int)left);
            };
            dragged.Enter(10, 12);
            return (arrived, dragged.Effect);
        });

        Assert.AreEqual(given, arrived);
        Assert.AreEqual(told, answered);
    }

    [TestMethod]
    public void ADropTheDragOverRefused_IsALeave_AndNoDragDrop()
    {
        var (raised, told) = Run(WithText(), CopyOrMove, dragged =>
        {
            dragged.Handler = (_, arguments) => arguments[5] = FormValue.FromLong((int)DropEffect.None);
            dragged.Enter(10, 12);
            dragged.Drop(10, 12);
            return (dragged.Raised, dragged.Effect);
        });

        Expect.Lines(["Text1 Enter 30,60 0", "Text1 Leave 30,60 0"], raised);
        Assert.AreEqual(DragDropEffects.None, told);
    }

    // DragDrop's Effect is what the last DragOver left, and what its own handler leaves is what the program is told.
    [TestMethod]
    public void ADragDrop_HasTheEffectOfTheLastDragOver_AndCanChangeIt()
    {
        var (arrived, told) = Run(WithText(), CopyOrMove, dragged =>
        {
            var arrived = DropEffect.None;
            dragged.Handler = (name, arguments) =>
            {
                if (name == "DragOver")
                {
                    arguments[5] = FormValue.FromLong((int)DropEffect.Move);
                    return;
                }
                arrived = (DropEffect)arguments[4].AsLong();
                arguments[4] = FormValue.FromLong((int)DropEffect.Copy);
            };
            dragged.Enter(10, 12);
            dragged.Drop(10, 12);
            return (arrived, dragged.Effect);
        });

        Assert.AreEqual(DropEffect.Move, arrived);
        Assert.AreEqual(DragDropEffects.Copy, told);
    }

    // Avalonia lets no other code implement IStorageFile at compile time: the proxy is made as the test runs, and no file is opened.
    public class DraggedFile : DispatchProxy
    {
        public static string FullPath => OperatingSystem.IsWindows() ? "C:\\data\\a.txt" : "/data/a.txt";

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_Path" ? new Uri(FullPath) : null;
    }

    [TestMethod]
    public void AHandler_IsGivenOneDataObject_WithTheTextAndTheFilesPaths_ThatItCanKeep()
    {
        var given = Run(WithText(), CopyOrMove, dragged =>
        {
            var given = new List<DataObject>();
            dragged.Add(DataTransferItem.CreateFile(DispatchProxy.Create<IStorageFile, DraggedFile>()));
            dragged.Handler = (_, arguments) => given.Add((DataObject)arguments[1].AsObject()!);
            dragged.Enter(10, 12);
            dragged.Drop(10, 12);
            return given;
        });

        Assert.HasCount(2, given);
        Assert.AreSame(given[0], given[1]);
        Assert.AreEqual("dragged", given[1].GetText());
        Expect.Lines([DraggedFile.FullPath], given[1].Files);
    }

    // The window system can go on with the drag while a handler waits, in a message box for example.
    [TestMethod]
    public void WhileADragOversHandlerRuns_NoOtherIsRaised_AndADropIsNotLost()
    {
        var raised = RaisedOver(WithText(), dragged =>
        {
            dragged.Handler = (name, _) =>
            {
                if (name != "DragOver")
                    return;
                dragged.Over(20, 12);
                dragged.Drop(20, 12);
            };
            dragged.Enter(10, 12);
        });

        Expect.Lines(["Text1 Enter 30,60 0", "Text1 Drop 180,60 0"], raised);
    }

    // A designer's preview has no sink: its host has its own drags over it.
    [TestMethod]
    public void AFormWithNoSink_TakesNoDrop()
    {
        var (listened, preview) = UI.Run(() =>
        {
            var view = new RDFormsFormView(new FormDefinition(Form()));
            RDFormsControl.SetEventSink(view, new RecordingSink());
            var listened = DragDrop.GetAllowDrop(view);
            RDFormsControl.SetEventSink(view, null);
            return (listened, DragDrop.GetAllowDrop(view));
        });

        Assert.IsTrue(listened);
        Assert.IsFalse(preview);
    }
}
