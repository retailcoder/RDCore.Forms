using System.Globalization;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using FormState = RDCore.Forms.Model.WindowState;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// Every event of a form that holds one control of each class, from its load to its unload, in order, with their arguments: compared with
// FormEventRecording.txt, beside this file. Each step's name is a line of its own. A change that moves the form's code and not its behaviour
// leaves the text as it is; one that changes the events changes the text too, and its diff shows which.
//
// Nothing here waits for a clock. The Timer's is the test's. No arrow of a ScrollBar or a SpinButton is pressed with the pointer, since one
// held down repeats, and no two presses in a row are at one place, since they could be a double click.
[TestClass]
public sealed class FormEventRecordingTests
{
    [TestMethod]
    [TestCategory("Slow")]
    public void AFormWithEveryControl_RaisesTheRecordedEvents_FromItsLoadToItsUnload()
    {
        var recorded = UI.Run(() => new Recording().Run());
        var expected = Expected();

        var different = Enumerable.Range(0, Math.Max(expected.Count, recorded.Count))
            .FirstOrDefault(line => expected.ElementAtOrDefault(line) != recorded.ElementAtOrDefault(line), -1);
        if (different >= 0)
            Assert.Fail($"""
                FormEventRecording.txt, line {different + 1}: expected <{expected.ElementAtOrDefault(different) ?? "no more lines"}>, 
                recorded <{recorded.ElementAtOrDefault(different) ?? "no more lines"}>.
                The whole recording:
                {string.Join(Environment.NewLine, recorded)}
                (the end of the recording)
                """);
    }

    private static List<string> Expected()
    {
        using var stream = typeof(FormEventRecordingTests).Assembly.GetManifestResourceStream("FormEventRecording.txt")!;
        using var reader = new StreamReader(stream);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
            lines.Add(line);
        return lines;
    }

    private sealed class Recording
    {
        private static readonly string Folder = OperatingSystem.IsWindows() ? @"C:\tree" : "/tree";

        private readonly RecordingSink sink = new();
        private readonly FakeTimeProvider clock = new();
        private readonly RDFormsProgram program = new();
        private readonly ComponentInstance root;
        private readonly FormDefinition form;
        private readonly RDFormsFormWindow window;
        private int placed;

        public Recording()
        {
            root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 640d).Set(P.Height, 560d);
            var file = Menu(root, "mnuFile", "&File");
            Menu(file, "mnuOpen", "&Open", "^Q");
            Menu(file, "mnuTick", "&Tick").Set(P.CheckOnClick, true);
            var popup = Menu(root, "mnuPopup", "&Popup").Set(P.Visible, false);
            Menu(popup, "mnuCut", "Cu&t");

            Place(ComponentClasses.PictureBox, "Toolbar1", root).Set(P.Align, Align.Top).Set(P.Height, 30d);
            Place(ComponentClasses.StatusBar, "StatusBar1", root).Set(P.Height, 24d)
                .Set(P.StatusBarItems, new StatusBarItem[] { new() { Name = "a", Caption = "Ready" } });

            Place(ComponentClasses.TextBox, "TextBox1", root);
            Place(ComponentClasses.CommandButton, "OK", root).Set(P.Default, true);
            Place(ComponentClasses.CommandButton, "Close", root).Set(P.Cancel, true);
            Place(ComponentClasses.Label, "Label1", root).Set(P.ContextMenu, "mnuPopup");
            Place(ComponentClasses.CheckBox, "CheckBox1", root);
            Place(ComponentClasses.OptionButton, "OptionButton1", root);
            Place(ComponentClasses.OptionButton, "OptionButton2", root);
            Place(ComponentClasses.ListBox, "ListBox1", root).SetItems(["apple", "bread"]);
            Place(ComponentClasses.ComboBox, "ComboBox1", root).SetItems(["apple", "bread"]);
            Place(ComponentClasses.ComboBox, "ComboBox2", root).SetItems(["apple", "bread"]).Set(P.DropDownStyle, DropDownStyle.DropdownList);
            Place(ComponentClasses.DriveListBox, "DriveListBox1", root);
            Place(ComponentClasses.DirListBox, "DirListBox1", root);
            Place(ComponentClasses.FileListBox, "FileListBox1", root);
            Inside(ComponentClasses.TextBox, "TextBox2", Place(ComponentClasses.Frame, "Frame1", root));
            Inside(ComponentClasses.CheckBox, "CheckBox2", Place(ComponentClasses.PictureBox, "PictureBox1", root));
            Place(ComponentClasses.Image, "Image1", root);
            Place(ComponentClasses.ScrollBar, "ScrollBar1", root).Set(P.Max, (short)100);
            Place(ComponentClasses.ProgressBar, "ProgressBar1", root);
            Place(ComponentClasses.Shape, "Shape1", root);
            Place(ComponentClasses.Data, "Data1", root);
            Place(ComponentClasses.ToggleButton, "ToggleButton1", root);
            Place(ComponentClasses.SpinButton, "SpinButton1", root);
            var pages = Place(ComponentClasses.MultiPage, "MultiPage1", root);
            foreach (var name in new[] { "Page1", "Page2" })
            {
                var page = new ComponentInstance(ComponentClasses.Page, name).Set(P.Caption, name);
                page.SetContainer(pages);
                Inside(ComponentClasses.TextBox, $"{name}Text", page);
            }
            Place(ComponentClasses.TabStrip, "TabStrip1", root);
            Place(ComponentClasses.TreeView, "TreeView1", root)
                .Set(P.TreeItems, new TreeItem[] { new("apple") { Name = "a" }, new("bread") { Name = "b" } });
            Place(ComponentClasses.DataGrid, "DataGrid1", root);
            Place(UserControl(), "Gauge1", root);
            new ComponentInstance(ComponentClasses.Line, "Line1").Set(P.X2, 20d).Set(P.Y2, 20d).SetContainer(root);
            new ComponentInstance(ComponentClasses.Timer, "Timer1").Set(P.Interval, 100).Set(P.Enabled, true).SetContainer(root);
            new ComponentInstance(ComponentClasses.ImageList, "ImageList1").SetContainer(root);
            new ComponentInstance(ComponentClasses.CommonDialog, "CommonDialog1").SetContainer(root);

            form = new FormDefinition(root);
            var files = new MockFileSystem(new Dictionary<string, MockFileData>
            {
                [Path.Combine(Folder, "a.txt")] = new(""),
                [Path.Combine(Folder, "b.txt")] = new(""),
                [Path.Combine(Folder, "Sub", "c.txt")] = new(""),
            }, Folder);
            IFileSystem shown = OperatingSystem.IsWindows() ? files : new RootDrives(files);
            window = Window(form, shown);
        }

        // A UserControl that holds a TextBox, placed on the form: its view is inside the form's.
        private static ComponentClass UserControl()
        {
            var gauge = new ComponentInstance(ComponentClasses.UserControl, "Gauge").Set(P.Width, 130d).Set(P.Height, 50d);
            Inside(ComponentClasses.TextBox, "GaugeText", gauge);
            return UserControlClasses.Of(new FormDefinition(gauge), "Project1");
        }

        private RDFormsFormWindow Window(FormDefinition definition, IFileSystem files)
        {
            var made = new RDFormsFormWindow(definition, files) { Program = program };
            RDFormsControl.SetEventSink(made, sink);
            RDFormsControl.SetTimeProvider(made, clock);
            return made;
        }

        // Four to a row, under the box aligned to the top.
        private ComponentInstance Place(ComponentClass type, string name, ComponentInstance container)
        {
            var component = new ComponentInstance(type, name).Set(P.Left, 8d + placed % 4 * 156).Set(P.Top, 40d + placed / 4 * 56)
                .Set(P.Width, 140d).Set(P.Height, 50d);
            component.SetContainer(container);
            placed++;
            return component;
        }

        private static void Inside(ComponentClass type, string name, ComponentInstance container) =>
            new ComponentInstance(type, name).Set(P.Left, 60d).Set(P.Top, 6d).Set(P.Width, 60d).Set(P.Height, 19d).SetContainer(container);

        private static ComponentInstance Menu(ComponentInstance container, string name, string caption, string? shortcut = null)
        {
            var menu = new ComponentInstance(ComponentClasses.Menu, name).Set(P.Caption, caption);
            if (shortcut is not null && MenuShortcut.TryParse(shortcut, out var key))
                menu.Set(P.Shortcut, key);
            menu.SetContainer(container);
            return menu;
        }

        public List<string> Run()
        {
            LoadAndShow();
            MoveTheFocus();
            PressThePointer();
            ChangeValues();
            PressKeys();
            UseTheMenus();
            ShowAnotherForm();
            MoveSizeAndChangeTheState();
            Unload();
            return sink.Raised;
        }

        private void LoadAndShow()
        {
            Step("load: Width set before the form is shown", () => root.Set(P.Width, 648d));
            Step("show", window.Show);
            Step("the Timer's interval", () => clock.Advance(TimeSpan.FromMilliseconds(100)));
        }

        private void MoveTheFocus()
        {
            foreach (var place in Enumerable.Range(1, window.View.TabOrder.Count + 1))
                Step($"Tab {place}", () => Press(window, Key.Tab, PhysicalKey.Tab));
            Step("Shift+Tab", () => Press(window, Key.Tab, PhysicalKey.Tab, modifiers: RawInputModifiers.Shift));

            Step("SetFocus TextBox2", () => SetFocus("TextBox2"));
            Step("SetFocus TextBox1, then OK before the focus has moved", () =>
            {
                SetFocus("TextBox1");
                SetFocus("OK");
            });
            Step("SetFocus TextBox1", () => SetFocus("TextBox1"));
            Step("SetFocus OK, which TextBox1's Validate cancels", () => SetFocus("OK"), CancelsValidate("TextBox1"));
            Step("Tab, which TextBox1's Validate cancels", () => Press(window, Key.Tab, PhysicalKey.Tab), CancelsValidate("TextBox1"));
            Step("ValidateControls", () => window.Invoke(root, M.ValidateControls, []));
            Step("ValidateControls, cancelled", () => window.Invoke(root, M.ValidateControls, []), CancelsValidate("TextBox1"));
            Step("SetFocus Form1, the active form", () => window.Invoke(root, M.SetFocus, []));
        }

        private void PressThePointer()
        {
            foreach (var component in root.Descendants().Where(c => c.Class.HasExtent
                         && !ReferenceEquals(c.Class, ComponentClasses.ScrollBar) && !ReferenceEquals(c.Class, ComponentClasses.SpinButton)))
            {
                if (window.View.ControlOf(component) is not { IsEffectivelyVisible: true } control)
                    continue;
                Step($"click {component.Name}", () => Click(control, new Point(12, 8)));
                if (control is not ComboBox { IsDropDownOpen: true } combo)
                    continue;
                Step("Enter, with its list open", () => Press(window, Key.Enter, PhysicalKey.Enter));
                combo.IsDropDownOpen = false;
                Settle();
            }
            Step("click GaugeText, inside Gauge1", () => Click(ControlOf("Gauge1"), new Point(80, 14)));
            Step("click the form", () => Click(window.View, new Point(642, 200)));
            Step("click OK, which TextBox1's Validate cancels", () =>
            {
                SetFocus("TextBox1");
                Settle();
                Click(ControlOf("OK"), new Point(30, 20));
            }, CancelsValidate("TextBox1"));
            Step("right click Label1, whose ContextMenu pops up", () => Click(ControlOf("Label1"), new Point(30, 20), MouseButton.Right));
            Step("choose mnuCut", () =>
            {
                if (window.PoppedUpMenu is not { } popup)
                {
                    sink.Raised.Add("no menu popped up");
                    return;
                }
                popup.GetLogicalDescendants().OfType<MenuItem>().Single(item => RDFormsControl.GetInstance(item)?.Name == "mnuCut")
                    .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                popup.Close();
            });
        }

        private void ChangeValues()
        {
            Step("ProgressBar1.Value", () => Named("ProgressBar1").Set(P.ProgressBarValue, 5d));
            Step("ScrollBar1.Value", () => Named("ScrollBar1").Set(P.ScrollBarValue, (short)5));
            Step("ListBox1.SelectedIndex", () => window.Assign(Named("ListBox1"), M.SelectedIndex, [], FormValue.FromLong(1)));
            Step("MultiPage1.SelectedIndex", () => Named("MultiPage1").Set(P.SelectedIndex, 1));
            Step("TextBox1 changed while it has the focus, then left", () =>
            {
                SetFocus("TextBox1");
                Settle();
                Named("TextBox1").Set(P.TextValue, "new");
                sink.Raised.Add($"Modified: {window.Invoke(Named("TextBox1"), M.Modified, [])}");
                SetFocus("CheckBox1");
            });
            Step("a control added, given the focus and removed", () =>
            {
                var added = form.AddControl(ComponentClasses.TextBox, "Added1").Set(P.Width, 60d).Set(P.Height, 19d).Set(P.Visible, true);
                Settle();
                window.Invoke(added, M.SetFocus, []);
                Settle();
                form.RemoveControl(added);
            });
            Step("the control that has the focus hidden, then shown", () =>
            {
                SetFocus("CheckBox1");
                Settle();
                Named("CheckBox1").Set(P.Visible, false);
                Settle();
                Named("CheckBox1").Set(P.Visible, true);
            });
        }

        private void PressKeys()
        {
            foreach (var preview in new[] { false, true })
            {
                root.Set(P.KeyPreview, preview);
                foreach (var name in window.View.TabOrder.Select(control => RDFormsControl.GetInstance(control)!)
                             .Where(component => component.Class.Method("SetFocus") is not null).Select(component => component.Name).ToList())
                    Step($"KeyPreview {preview}: a, then Space, in {name}", () =>
                    {
                        SetFocus(name);
                        Settle();
                        Press(window, Key.A, PhysicalKey.A, "a");
                        Press(window, Key.Space, PhysicalKey.Space, " ");
                    });
                foreach (var name in new[] { "TextBox1", "OK", "ListBox1" })
                    Step($"KeyPreview {preview}: Backspace, Down, Enter, then Esc, in {name}", () =>
                    {
                        SetFocus(name);
                        Settle();
                        Press(window, Key.Back, PhysicalKey.Backspace);
                        Press(window, Key.Down, PhysicalKey.ArrowDown);
                        Press(window, Key.Enter, PhysicalKey.Enter);
                        Press(window, Key.Escape, PhysicalKey.Escape);
                    });
            }
            Step("Down in ScrollBar1, then in SpinButton1", () =>
            {
                SetFocus("ScrollBar1");
                Settle();
                Press(window, Key.Down, PhysicalKey.ArrowDown);
                SetFocus("SpinButton1");
                Settle();
                Press(window, Key.Down, PhysicalKey.ArrowDown);
            });
        }

        private void UseTheMenus()
        {
            Step("Ctrl+Q, mnuOpen's shortcut", () => Press(window, Key.Q, PhysicalKey.Q, modifiers: RawInputModifiers.Control));
            Step("click mnuFile", () => Click(window.MenuBar.GetLogicalDescendants().OfType<MenuItem>()
                .Single(item => RDFormsControl.GetInstance(item)?.Name == "mnuFile"), new Point(6, 6)));
            Step("Down, then Enter, with the menu open", () =>
            {
                Press(window, Key.Down, PhysicalKey.ArrowDown);
                Press(window, Key.Enter, PhysicalKey.Enter);
            });
            Step("the menus closed", window.MenuBar.Close);
            Step("mnuTick chosen", () => window.MenuBar.GetLogicalDescendants().OfType<MenuItem>()
                .Single(item => RDFormsControl.GetInstance(item)?.Name == "mnuTick").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        }

        // Form2 has no control: a key goes to its window itself.
        private void ShowAnotherForm()
        {
            var other = Window(new FormDefinition(new ComponentInstance(ComponentClasses.Form, "Form2").Set(P.Width, 200d).Set(P.Height, 100d)),
                new MockFileSystem());
            Step("show Form2", other.Show);
            Step("a, Enter, then Esc, in Form2", () =>
            {
                Press(other, Key.A, PhysicalKey.A, "a");
                Press(other, Key.Enter, PhysicalKey.Enter);
                Press(other, Key.Escape, PhysicalKey.Escape);
            });
            Step("Form1.SetFocus", () => window.Invoke(root, M.SetFocus, []));
            Step("TextBox1.SetFocus, with Form2 active", () =>
            {
                other.Activate();
                Settle();
                SetFocus("TextBox1");
            });
            Step("Form1.ZOrder 1, then 0", () =>
            {
                window.Invoke(root, M.ZOrder, [FormValue.FromInteger(1)]);
                window.Invoke(root, M.ZOrder, [FormValue.FromInteger(0)]);
            });
            Step("Form2 closed from code", other.Close);
        }

        private void MoveSizeAndChangeTheState()
        {
            Step("Form1.Move 30, 40, 660, 600", () => window.Invoke(root, M.Move,
                [FormValue.FromSingle(30), FormValue.FromSingle(40), FormValue.FromSingle(660), FormValue.FromSingle(600)]));
            Extents();
            Step("Form1.Width = 650", () => window.SetExtent(P.Width, 650, CodeUnit.Pixel));
            Step("minimise", () => SetState(FormState.Minimized));
            Extents();
            Step("Form1.Move, minimised", () => window.Invoke(root, M.Move, [FormValue.FromSingle(10)]));
            Step("restore", () => SetState(FormState.Normal));
            Extents();
            Step("maximise", () => SetState(FormState.Maximized));
            Step("restore again", () => SetState(FormState.Normal));
            Step("hide", window.Hide);
            Step("SetFocus TextBox1, hidden", () => SetFocus("TextBox1"));
            Step("show again", window.Show);
        }

        private void Unload()
        {
            Step("the close box, cancelled in QueryUnload", CloseBox, Cancels(Events.QueryUnload));
            Step("the close box, cancelled in Unload", CloseBox, Cancels(Events.Unload));
            Step("Unload, cancelled in QueryUnload", () => sink.Raised.Add($"unloaded: {window.Unload()}"), Cancels(Events.QueryUnload));
            Step("Unload", () => sink.Raised.Add($"unloaded: {window.Unload()}"));
        }

        // One line for the step, then its events. The error a program would trap is a line too.
        private void Step(string name, Action act, Action<ComponentInstance, EventDefinition, FormValue[]>? handler = null)
        {
            sink.Raised.Add($"-- {name}");
            sink.Handler = handler;
            try
            {
                act();
            }
            catch (FormErrorException e)
            {
                sink.Raised.Add($"error {e.Error.Number.ToString(CultureInfo.InvariantCulture)}");
            }
            Settle();
            sink.Handler = null;
        }

        private static void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        private void Extents()
        {
            var read = new[] { P.Left, P.Top, P.Width, P.Height }.Select(p => window.ExtentOf(p, CodeUnit.Pixel).ToString(CultureInfo.InvariantCulture));
            sink.Raised.Add($"Left, Top, Width, Height: {string.Join(" ", read)}");
        }

        private static Action<ComponentInstance, EventDefinition, FormValue[]> CancelsValidate(string name) => (source, raised, arguments) =>
        {
            if (source.Name == name && ReferenceEquals(raised, Events.Validate))
                arguments[0] = FormValue.FromBoolean(true);
        };

        private static Action<ComponentInstance, EventDefinition, FormValue[]> Cancels(EventDefinition definition) => (_, raised, arguments) =>
        {
            if (ReferenceEquals(raised, definition))
                arguments[0] = FormValue.FromInteger(1);
        };

        private ComponentInstance Named(string name) => root.Descendants().Single(component => component.Name == name);

        private Control ControlOf(string name) => window.View.ControlOf(Named(name))!;

        private void SetFocus(string name) => window.Invoke(Named(name), M.SetFocus, []);

        private void SetState(FormState state) => window.Assign(root, M.WindowState, [], FormValue.FromInteger((short)state));

        private void Click(Control control, Point at, MouseButton button = MouseButton.Left)
        {
            var point = control.TranslatePoint(at, window)!.Value;
            window.MouseDown(point, button);
            window.MouseUp(point, button);
        }

        // A key pressed and released, with the text the window system types for it.
        private static void Press(Window at, Key key, PhysicalKey physical, string? text = null, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            at.KeyPress(key, modifiers, physical, text);
            if (text is not null)
                at.KeyTextInput(text);
            at.KeyRelease(key, modifiers, physical, text);
        }

        // The window system's close: Avalonia keeps it off its public API (see FormEventTests).
        private void CloseBox()
        {
            var closing = (Func<WindowCloseReason, bool>)typeof(IWindowImpl).GetProperty("Closing")!.GetValue(window.PlatformImpl)!;
            closing(WindowCloseReason.WindowClosing);
        }
    }
}
