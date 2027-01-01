using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The dotted frame of a control that takes the focus as with Tab: an open form keeps the one it shows, and none that it has shown. The tests follow the
// references themselves, so none waits for the garbage collector.
[TestClass]
public sealed class FocusFrameTests
{
    // Every control that adorns another, in whichever window or popup.
    private sealed class Adorners : IObserver<AvaloniaPropertyChangedEventArgs<Visual?>>, IDisposable
    {
        private readonly IDisposable subscription;

        public Adorners() => subscription = AdornerLayer.AdornedElementProperty.Changed.Subscribe(this);

        public HashSet<object> Seen { get; } = new(ReferenceEqualityComparer.Instance);

        public void OnNext(AvaloniaPropertyChangedEventArgs<Visual?> value)
        {
            if (value.NewValue.GetValueOrDefault() is not null)
                Seen.Add(value.Sender);
        }

        public void OnCompleted() { }

        public void OnError(Exception error) => throw error;

        public void Dispose() => subscription.Dispose();
    }

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double top)
    {
        var control = new ComponentInstance(type, name);
        foreach (var (property, value) in new[] { (P.Left, 8d), (P.Top, top), (P.Width, 100d), (P.Height, 24d) })
            if (type.Has(property))
                control.Set(property, value);
        control.SetContainer(container);
        return control;
    }

    // Two buttons, a button in a Frame and one on a page, and a combo.
    private static (RDFormsFormWindow Window, ComponentInstance Root) Open()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 300d);
        Add(root, ComponentClasses.CommandButton, "Command1", 8);
        Add(root, ComponentClasses.CommandButton, "Command2", 40);
        Add(Add(root, ComponentClasses.Frame, "Frame1", 72).Set(P.Height, 60d), ComponentClasses.CommandButton, "Command3", 8);
        var pages = Add(root, ComponentClasses.MultiPage, "MultiPage1", 140).Set(P.Height, 80d);
        Add(Add(pages, ComponentClasses.Page, "Page1", 0), ComponentClasses.CommandButton, "Command4", 8);
        Add(root, ComponentClasses.ComboBox, "Combo1", 230).Set(P.DropDownStyle, DropDownStyle.DropdownList).SetItems(["a", "b", "c", "d", "e", "f"]);
        var window = new RDFormsFormWindow(new FormDefinition(root)) { Program = new RDFormsProgram() };
        RDFormsControl.SetEventSink(window, new RecordingSink());
        window.Show();
        Settle();
        return (window, root);
    }

    private static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static Control ControlOf(RDFormsFormWindow window, ComponentInstance root, string name) =>
        window.View.ControlOf(root.Descendants().Single(c => c.Name == name))!;

    private static void Focus(Control control, NavigationMethod method = NavigationMethod.Tab)
    {
        Assert.IsTrue(control.Focus(method), $"{RDFormsControl.GetInstance(control)?.Name} takes the focus");
        Settle();
    }

    private static void Press(RDFormsFormWindow window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        Settle();
    }

    // How many of the frames shown the window holds, and the way to the first that is no longer shown.
    private static (int Held, string? Path) Held(RDFormsFormWindow window, HashSet<object> frames)
    {
        var held = 0;
        References.PathTo(window, value =>
        {
            held += frames.Contains(value) ? 1 : 0;
            return false;
        });
        return (held, References.PathTo(window, value => frames.Contains(value) && value is Control { Parent: null }));
    }

    private static readonly Dictionary<string, Action<RDFormsFormWindow, ComponentInstance>> Moves = new()
    {
        ["between two controls"] = (window, root) =>
        {
            for (var i = 0; i < 5; i++)
            {
                Focus(ControlOf(window, root, "Command1"));
                Focus(ControlOf(window, root, "Command2"));
            }
        },
        ["with the Tab key, through a Frame and a page"] = (window, _) =>
        {
            for (var i = 0; i < 12; i++)
                Press(window, Key.Tab, PhysicalKey.Tab);
        },
        ["down a dropped list, opened twice"] = (window, root) =>
        {
            var combo = (RDFormsComboBox)ControlOf(window, root, "Combo1");
            for (var i = 0; i < 2; i++)
            {
                combo.SelectedIndex = 0;
                Focus(combo);
                combo.IsDropDownOpen = true;
                Settle();
                for (var row = 1; row < 5; row++)
                    Focus(combo.ContainerFromIndex(row)!, NavigationMethod.Directional);
                // Avalonia's drawing of a closed popup is kept as it was until the next opening, with a frame that it still showed.
                Focus(combo, NavigationMethod.Pointer);
                combo.IsDropDownOpen = false;
                Settle();
            }
        },
        ["to controls removed while they have it"] = (window, root) =>
        {
            for (var i = 0; i < 5; i++)
            {
                var added = window.View.Form.AddControl(ComponentClasses.CommandButton, $"Added{i}").Set(P.Visible, true);
                Settle();
                Focus(window.View.ControlOf(added)!);
                window.View.Form.RemoveControl(added);
                Settle();
            }
        },
    };

    public static IEnumerable<object[]> MoveNames => Moves.Keys.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(MoveNames))]
    public void TheFocusMovedAsWithTab_LeavesTheFormTheFrameItShows_AndNoneItHasShown(string moves)
    {
        var (shown, whileShown, after, adorned, leftInLayer) = UI.Run(() =>
        {
            var adorners = new Adorners();
            var (window, root) = Open();
            Moves[moves](window, root);
            Focus(ControlOf(window, root, "Command1"));
            Focus(ControlOf(window, root, "Command2"));
            var layer = AdornerLayer.GetAdornerLayer(window.View)!;
            var adorned = layer.Children.Select(frame => RDFormsControl.GetInstance((Control)AdornerLayer.GetAdornedElement(frame)!)?.Name).ToArray();
            // It listens in a list that every adorner leads to: it would itself be what holds the frames.
            adorners.Dispose();
            var whileShown = Held(window, adorners.Seen);
            Focus(ControlOf(window, root, "Command1"), NavigationMethod.Pointer);
            var after = Held(window, adorners.Seen);
            var left = layer.Children.Count;
            window.Close();
            return (adorners.Seen.Count, whileShown, after, adorned, left);
        });

        Assert.IsGreaterThan(6, shown);
        CollectionAssert.AreEqual(new[] { "Command2" }, adorned);
        Assert.AreEqual(0, leftInLayer, "a click shows no frame");
        Assert.AreEqual(1, whileShown.Held, whileShown.Path);
        Assert.AreEqual(0, after.Held, after.Path);
    }
}
