using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using SelectionMode = RDCore.Forms.Model.SelectionMode;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The drags of a list, and IndexAt, as a program's code calls it on the form's window. The window system's drag is a delegate: no test starts one.
[TestClass]
public sealed class FormDragListsTests
{
    private static readonly string[] Files = ["a.txt", "b.txt", "c.txt", "d.txt", "e.txt"];

    // A shown form with List1, a ListBox or a FileListBox, 160 by 260 at 8, 8, which shows the files a.txt to e.txt. Its events are kept without
    // their arguments, and without the mouse's and the focus's, with "drag" and the text dragged where the window system's drag starts.
    private sealed class Listed
    {
        public Listed(string type, SelectionMode mode, DragMode drag)
        {
            var form = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 320d);
            List = new ComponentInstance(ComponentClasses.ByTypeName(type)!, "List1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 160d).Set(P.Height, 260d)
                .Set(P.SelectionMode, mode).Set(P.DragMode, drag);
            if (type == "RDForms.ListBox")
                List.SetItems(Files);
            List.SetContainer(form);
            var root = OperatingSystem.IsWindows() ? @"C:\five" : "/five";
            var files = new MockFileSystem(Files.ToDictionary(name => Path.Combine(root, name), _ => new MockFileData("")), root);
            IFileSystem shown = OperatingSystem.IsWindows() ? files : new RootDrives(files);
            Window = new RDFormsFormWindow(new FormDefinition(form), shown);
            RDFormsControl.SetEventSink(Window, new RecordingSink { Handler = Heard });
            Window.View.Drags.Run = (_, data, _) =>
            {
                Raised.Add($"drag {data.TryGetText()}");
                return Task.FromResult(DragDropEffects.None);
            };
            Window.Show();
            Settle();
            Raised.Clear();
        }

        public RDFormsFormWindow Window { get; }

        public ComponentInstance List { get; }

        public ListBox Control => (ListBox)Window.View.ControlOf(List)!;

        public List<string> Raised { get; } = [];

        // Whether a DragStart is cancelled.
        public bool Cancels { get; set; }

        // The X and Y of the last MouseMove.
        public (float X, float Y) Moved { get; private set; }

        public string Selected => string.Join(",", Enumerable.Range(0, Control.ItemCount)
            .Where(index => Window.Invoke(List, M.Selected, [FormValue.FromInteger((short)index)]).AsBoolean()));

        public void Select(params int[] indexes)
        {
            foreach (var index in indexes)
                Window.Assign(List, M.Selected, [FormValue.FromInteger((short)index)], FormValue.FromBoolean(true));
            Raised.Clear();
        }

        // The middle of an item, in the window.
        public Point At(int index)
        {
            var item = Control.ContainerFromIndex(index)!;
            return item.TranslatePoint(new Point(20, item.Bounds.Height / 2), Window)!.Value;
        }

        public void Press(int index, RawInputModifiers modifiers = RawInputModifiers.None) => Window.MouseDown(At(index), MouseButton.Left, modifiers);

        public void Release(int index, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            Window.MouseUp(At(index), MouseButton.Left, modifiers);
            Dispatcher.UIThread.RunJobs();
        }

        public void Move(int index, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            Window.MouseMove(At(index), modifiers | RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }

        public int IndexAt(float x, float y) => Window.Invoke(List, M.IndexAt, [FormValue.FromSingle(x), FormValue.FromSingle(y)]).AsLong();

        private void Heard(ComponentInstance source, EventDefinition definition, FormValue[] arguments)
        {
            if (definition.Name == "MouseMove")
                Moved = (arguments[2].AsSingle(), arguments[3].AsSingle());
            else if (definition.Name is not ("MouseDown" or "MouseUp" or "GotFocus" or "LostFocus"))
                Raised.Add(definition.Name);
            if (definition.Name == "DragStart" && Cancels)
                arguments[2] = FormValue.FromBoolean(true);
        }
    }

    private static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static T Run<T>(string type, SelectionMode mode, DragMode drag, Func<Listed, T> test) => UI.Run(() =>
    {
        var listed = new Listed(type, mode, drag);
        var result = test(listed);
        RDFormsControl.SetEventSink(listed.Window, null);
        listed.Window.Close();
        return result;
    });

    // The pointer goes from b.txt to d.txt: the items selected at the press are dragged, and stay selected.
    [TestMethod]
    [DataRow("RDForms.ListBox", SelectionMode.Extended, RawInputModifiers.None)]
    [DataRow("RDForms.ListBox", SelectionMode.Extended, RawInputModifiers.Control)]
    [DataRow("RDForms.ListBox", SelectionMode.Extended, RawInputModifiers.Shift)]
    [DataRow("RDForms.ListBox", SelectionMode.Multiple, RawInputModifiers.None)]
    [DataRow("RDForms.FileListBox", SelectionMode.Extended, RawInputModifiers.None)]
    public void ADragFromASelectedItem_CarriesEachSelectedItem_AndChangesNoSelection(string type, SelectionMode mode, RawInputModifiers modifiers)
    {
        var (raised, selected) = Run(type, mode, DragMode.Automatic, listed =>
        {
            listed.Select(4, 1);
            listed.Press(1, modifiers);
            listed.Move(3, modifiers);
            return (listed.Raised.ToList(), listed.Selected);
        });

        Expect.Lines(["DragStart", "drag b.txt\r\ne.txt", "DragEnd"], raised);
        Assert.AreEqual("1,4", selected);
    }

    // Ctrl copies what is dragged, and Avalonia's list would clear its item at the press. The second press is
    // away from the first, so that it is no double click's.
    [TestMethod]
    public void ADragOfASingleSelectList_CarriesTheItemPressed_WhateverThePointerCrosses_AndWithCtrl()
    {
        var raised = Run("RDForms.ListBox", SelectionMode.Single, DragMode.Automatic, listed =>
        {
            listed.Press(1);
            listed.Move(3);
            listed.Release(3);
            listed.Window.MouseDown(listed.At(1) + new Point(40, 0), MouseButton.Left, RawInputModifiers.Control);
            listed.Move(3, RawInputModifiers.Control);
            return listed.Raised.Where(name => name is not ("Changed" or "SelectionChanged")).Append(listed.Selected).ToList();
        });

        Expect.Lines(["DragStart", "drag b.txt", "DragEnd", "DragStart", "drag b.txt", "DragEnd", "1"], raised);
    }

    // The user pressed Esc, and then lets go of the button. The next press is a click like any other.
    [TestMethod]
    [DataRow("RDForms.ListBox")]
    [DataRow("RDForms.FileListBox")]
    public void TheReleaseAfterADragThatEscEnded_LeavesTheSelection_AndRaisesNothing(string type)
    {
        var (released, kept, clicked, selected) = Run(type, SelectionMode.Extended, DragMode.Automatic, listed =>
        {
            listed.Select(4, 1);
            listed.Press(1);
            listed.Move(3);
            listed.Raised.Clear();
            listed.Release(3);
            var (released, kept) = (listed.Raised.ToList(), listed.Selected);
            listed.Press(4);
            listed.Release(4);
            return (released, kept, listed.Raised.Count(name => name == "Click"), listed.Selected);
        });

        Assert.IsEmpty(released);
        Assert.AreEqual("1,4", kept);
        Assert.AreEqual((1, "4"), (clicked, selected));
    }

    // Code called StartDrag: the pointer, still held after Esc, selects no more items on its way.
    [TestMethod]
    public void AManualList_SelectsNothingUnderThePointer_AfterADragThatEscEnded()
    {
        var selected = Run("RDForms.ListBox", SelectionMode.Extended, DragMode.Manual, listed =>
        {
            listed.Press(1);
            listed.Window.Invoke(listed.List, M.StartDrag, []);
            Dispatcher.UIThread.RunJobs();
            CollectionAssert.Contains(listed.Raised, "DragEnd");
            listed.Move(3);
            listed.Release(3);
            return listed.Selected;
        });

        Assert.AreEqual("1", selected);
    }

    [TestMethod]
    public void ACancelledDragStart_LeavesAClick_ThatSelectsTheItemAlone()
    {
        var (raised, selected) = Run("RDForms.ListBox", SelectionMode.Extended, DragMode.Automatic, listed =>
        {
            listed.Cancels = true;
            listed.Select(4, 1);
            listed.Press(1);
            listed.Move(3);
            listed.Release(1);
            return (listed.Raised.Where(name => name is not ("Changed" or "SelectionChanged")).ToList(), listed.Selected);
        });

        Expect.Lines(["DragStart", "Click"], raised);
        Assert.AreEqual("1", selected);
    }

    // The range comes at the release of a click, which a drag does not have.
    [TestMethod]
    public void AShiftPressOnAnItemNotSelected_DragsTheRange()
    {
        var raised = Run("RDForms.ListBox", SelectionMode.Extended, DragMode.Automatic, listed =>
        {
            listed.Press(0);
            listed.Release(0);
            listed.Press(2, RawInputModifiers.Shift);
            listed.Move(4, RawInputModifiers.Shift);
            return listed.Raised.Where(line => line.StartsWith("drag", StringComparison.Ordinal)).Append(listed.Selected).ToList();
        });

        Expect.Lines(["drag a.txt\r\nb.txt\r\nc.txt", "0,1,2"], raised);
    }

    // The same events as a list that is not dragged raises, and the same items selected after them.
    [TestMethod]
    [DataRow("RDForms.ListBox", SelectionMode.Extended, RawInputModifiers.None, "1")]
    [DataRow("RDForms.ListBox", SelectionMode.Extended, RawInputModifiers.Control, "4")]
    [DataRow("RDForms.ListBox", SelectionMode.Extended, RawInputModifiers.Shift, "1")]
    [DataRow("RDForms.ListBox", SelectionMode.Multiple, RawInputModifiers.None, "4")]
    [DataRow("RDForms.ListBox", SelectionMode.Single, RawInputModifiers.Control, "")]
    [DataRow("RDForms.FileListBox", SelectionMode.Extended, RawInputModifiers.None, "1")]
    public void AClickOnASelectedItem_ChangesTheSelectionAtTheRelease_AsAPressDoesOnAnotherList(string type, SelectionMode mode,
        RawInputModifiers modifiers, string after)
    {
        (string Before, string Held, string After, List<string> Raised) Click(DragMode drag) => Run(type, mode, drag, listed =>
        {
            listed.Select(4, 1);
            var before = listed.Selected;
            listed.Press(1, modifiers);
            var held = listed.Selected;
            listed.Release(1, modifiers);
            return (before, held, listed.Selected, listed.Raised.ToList());
        });

        var (manual, automatic) = (Click(DragMode.Manual), Click(DragMode.Automatic));

        Assert.AreNotEqual(manual.Before, manual.Held);
        Assert.AreEqual(automatic.Before, automatic.Held);
        Assert.AreEqual(after, manual.After);
        Assert.AreEqual(after, automatic.After);
        Assert.AreEqual(1, automatic.Raised.Count(name => name == "Click"));
        Expect.Lines(manual.Raised, automatic.Raised);
    }

    // The form's code selects items while the button is held: the release leaves them.
    [TestMethod]
    public void AClickOnASelectedItem_KeepsASelectionThatCodeChangedMeanwhile()
    {
        var selected = Run("RDForms.ListBox", SelectionMode.Extended, DragMode.Automatic, listed =>
        {
            listed.Select(1);
            listed.Press(1);
            listed.Select(3);
            listed.Release(1);
            return listed.Selected;
        });

        Assert.AreEqual("1,3", selected);
    }

    [TestMethod]
    public void APressBelowTheItems_DragsNothing()
    {
        var raised = Run("RDForms.ListBox", SelectionMode.Single, DragMode.Automatic, listed =>
        {
            listed.Select(1);
            var below = listed.At(4) + new Point(0, 30);
            listed.Window.MouseDown(below, MouseButton.Left);
            listed.Window.MouseMove(below + new Point(10, 0), RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
            return listed.Raised.ToList();
        });

        Assert.IsEmpty(raised);
    }

    // The point is the MouseMove's. A disabled list answers too: a program can ask at any time.
    [TestMethod]
    [DataRow("RDForms.ListBox")]
    [DataRow("RDForms.FileListBox")]
    public void IndexAt_IsTheItemAtAMouseMovesPoint_OrMinusOne(string type)
    {
        var (found, below, left, disabled) = Run(type, SelectionMode.Single, DragMode.Manual, listed =>
        {
            var found = new List<int>();
            for (var index = 0; index < Files.Length; index++)
            {
                listed.Window.MouseMove(listed.At(index));
                found.Add(listed.IndexAt(listed.Moved.X, listed.Moved.Y));
            }
            var (x, y) = listed.Moved;
            var (below, left) = (listed.IndexAt(x, y + 30 * 15), listed.IndexAt(-15, y));
            listed.List.Set(P.Enabled, false);
            return (found, below, left, listed.IndexAt(x, y));
        });

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, found);
        Assert.AreEqual((-1, -1, 4), (below, left, disabled));
    }

    // Each call is in the handler that made the change, before the window lays the list out again.
    [TestMethod]
    public void IndexAt_IsTheItemShownThere_AsSoonAsCodeScrolledOrFilledTheList()
    {
        var found = Run("RDForms.ListBox", SelectionMode.Single, DragMode.Manual, listed =>
        {
            listed.List.SetItems([.. Enumerable.Range(0, 60).Select(number => $"item{number}")]);
            Settle();
            listed.Window.MouseMove(listed.At(2));
            var (x, y) = listed.Moved;
            var found = new List<int> { listed.IndexAt(x, y) };
            listed.Window.Assign(listed.List, M.TopIndex, [], FormValue.FromInteger(20));
            found.Add(listed.IndexAt(x, y));
            listed.Window.Invoke(listed.List, M.Clear, []);
            found.Add(listed.IndexAt(x, y));
            foreach (var item in Files)
                listed.Window.Invoke(listed.List, M.AddItem, [FormValue.FromString(item)]);
            found.Add(listed.IndexAt(x, y));
            return found;
        });

        CollectionAssert.AreEqual(new[] { 2, 22, -1, 2 }, found);
    }

    [TestMethod]
    [DataRow("RDForms.TabStrip")]
    [DataRow("RDForms.MultiPage")]
    public void IndexAt_IsTheTabAtAPoint_OrMinusOneUnderTheTabs(string type)
    {
        var (tab, under) = UI.Run(() =>
        {
            var form = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var tabs = new ComponentInstance(ComponentClasses.ByTypeName(type)!, "Tabs1").Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 200d).Set(P.Height, 120d);
            tabs.SetContainer(form);
            if (type == "RDForms.MultiPage")
                foreach (var name in new[] { "Page1", "Page2" })
                    new ComponentInstance(ComponentClasses.Page, name).Set(P.Caption, name).SetContainer(tabs);
            var window = new RDFormsFormWindow(new FormDefinition(form));
            window.Show();
            Settle();
            var control = window.View.ControlOf(tabs)!;
            var second = control.GetVisualDescendants().OfType<Border>().Single(header => header.Tag is 1);
            var at = second.TranslatePoint(new Point(5, 5), control)!.Value;
            int IndexAt(double y) => window.Invoke(tabs, M.IndexAt, [FormValue.FromSingle((float)at.X * 15), FormValue.FromSingle((float)y * 15)]).AsLong();
            var result = (IndexAt(at.Y), IndexAt(100));
            window.Close();
            return result;
        });

        Assert.AreEqual((1, -1), (tab, under));
    }
}
