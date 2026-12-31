using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A proof for the layout of anchored controls: the inside of a container is known from its component alone, from the statement after the form's window is made
// on, which is where Form_Initialize starts. Inside is what the drawing side would answer. It is compared with a copy of the form, shown and laid out by
// Avalonia: the same at a scale of 1, and at 1.5 within the screen's two pixels that Avalonia's rounding of a place and of a size can move an edge by.
[TestClass]
public sealed class LayoutBeforeShowTests
{
    private static readonly FormFont Inter = FormFont.Default with { Name = "fonts:Inter#Inter" };

    public TestContext TestContext { get; set; } = null!;

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double left, double top, double width, double height)
    {
        var control = new ComponentInstance(type, name).Set(P.Font, Inter).Set(P.Left, left).Set(P.Top, top).Set(P.Width, width).Set(P.Height, height);
        control.SetContainer(container);
        return control;
    }

    private static ComponentInstance[] AddPages(ComponentInstance multiPage, params string[] captions) => [.. captions.Select((caption, index) =>
    {
        var page = new ComponentInstance(ComponentClasses.Page, $"{multiPage.Name}_{index + 1}").Set(P.Caption, caption);
        page.SetContainer(multiPage);
        return page;
    })];

    // Two Frames, a TabStrip whose tabs need several rows, and a MultiPage whose second page, never selected, holds a Frame that holds a MultiPage.
    private static FormDefinition Form(Action<ComponentInstance>? more = null)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 480d).Set(P.Height, 320d).Set(P.Font, Inter);
        new ComponentInstance(ComponentClasses.Menu, "mnuFile").Set(P.Caption, "&File").SetContainer(root);
        Add(root, ComponentClasses.Frame, "Captioned", 8, 8, 120, 80).Set(P.Caption, "Address");
        Add(root, ComponentClasses.Frame, "Plain", 8, 100, 120, 80).Set(P.Caption, "");
        Add(root, ComponentClasses.TabStrip, "Strip", 8, 190, 160, 110).Set(P.MultiRow, true)
            .Set(P.Tabs, new Tab[] { new("a", "Customers"), new("b", "Suppliers"), new("c", "Orders"), new("d", "Invoices") });
        var outer = Add(root, ComponentClasses.MultiPage, "Outer", 180, 8, 280, 280);
        var deep = Add(AddPages(outer, "General", "More")[1], ComponentClasses.Frame, "Deep", 8, 8, 240, 200).Set(P.Caption, "Deep");
        AddPages(Add(deep, ComponentClasses.MultiPage, "Deeper", 8, 24, 200, 150), "One", "Two");
        more?.Invoke(root);
        return new FormDefinition(root);
    }

    private static ComponentInstance Named(FormDefinition form, string name) => form.Components.Single(component => component.Name == name);

    private static IEnumerable<ComponentInstance> Containers(FormDefinition form) => form.Components.Where(component =>
        component.Class == ComponentClasses.Frame || component.Class == ComponentClasses.TabStrip || component.Class == ComponentClasses.MultiPage);

    private static RDFormsFormWindow Window(FormDefinition form, double scale = 1)
    {
        var window = new RDFormsFormWindow(form);
        if (scale != 1)
            window.SetRenderScaling(scale);
        return window;
    }

    // The inside Avalonia has given a container.
    private static Rect LaidOut(Control container) => container switch
    {
        RDFormsFrame frame => frame.Client,
        RDFormsTabStrip strip => new Rect(strip.ClientLeft, strip.ClientTop, strip.ClientWidth, strip.ClientHeight),
        RDFormsMultiPage pages => new Rect(pages.ChildHost.TranslatePoint(default, pages)!.Value, pages.ChildHost.Bounds.Size),
        _ => throw new ArgumentException(container.GetType().Name),
    };

    // The inside of a container, from its component. The text is measured on controls of its own, in no window: a text in a window that was never shown is
    // measured for a scale of 1, and for the screen's once it is shown, so the answer would change.
    private static Rect Inside(ComponentInstance container)
    {
        var (width, height) = (container.Get(P.Width), container.Get(P.Height));
        if (container.Class == ComponentClasses.Frame)
        {
            const double edge = 2;
            var top = 7 + edge;
            if (container.Get(P.Caption) is { Length: > 0 } caption)
            {
                var text = RDFormsCaption.Present(caption);
                FormFonts.Apply(text, container.Get(P.Font));
                text.Measure(Size.Infinity);
                top = Math.Max(top, text.DesiredSize.Height);
            }
            return new Rect(edge, top, Math.Max(0, width - 2 * edge), Math.Max(0, height - edge - top));
        }
        IReadOnlyList<TabHeader> tabs = container.Class == ComponentClasses.TabStrip
            ? [.. container.Get(P.Tabs).Select(tab => new TabHeader(tab.Caption, "", tab.Enabled, tab.Visible))]
            : [.. container.Contents.Select(page => new TabHeader(page.Get(P.Caption), "", page.Get(P.Enabled), page.Get(P.Visible)))];
        var side = container.Get(P.TabOrientation);
        var headers = new RDFormsTabHeaders();
        FormFonts.Apply(headers, container.Get(P.Font));
        headers.Show(tabs, container.Get(P.SelectedIndex), container.Get(P.TabStyle), side, container.Get(P.MultiRow), container.Get(P.TabFixedWidth),
            container.Get(P.TabFixedHeight), Brushes.Transparent, null);
        headers.Measure(new Size(width, height));
        var taken = headers.DesiredSize;
        var (left, above, right, below) = side switch
        {
            TabOrientation.Bottom => (0d, 0d, 0d, taken.Height),
            TabOrientation.Left => (taken.Width, 0d, 0d, 0d),
            TabOrientation.Right => (0d, 0d, taken.Width, 0d),
            _ => (0d, taken.Height, 0d, 0d),
        };
        return new Rect(left + 1, above + 1, Math.Max(0, width - left - right - 2), Math.Max(0, height - above - below - 2));
    }

    private static string Lines(IEnumerable<(string Name, Rect Inside)> insides) => string.Join("; ", insides.Select(line =>
        FormattableString.Invariant($"{line.Name} {line.Inside.X:0.###},{line.Inside.Y:0.###} {line.Inside.Width:0.###}x{line.Inside.Height:0.###}")));

    private static List<(string Name, Rect Inside)> Asked(FormDefinition form) =>
        [.. Containers(form).Select(container => (container.Name, Inside(container)))];

    private static double Tolerance(double scale) => scale == 1 ? 0.001 : 2 / scale;

    private static void AssertSame(IReadOnlyList<(string Name, Rect Inside)> shown, IReadOnlyList<(string Name, Rect Inside)> asked, double scale)
    {
        var tolerance = Tolerance(scale);
        var same = shown.Count == asked.Count && shown.Zip(asked).All(pair => pair.First.Name == pair.Second.Name
            && Math.Abs(pair.First.Inside.X - pair.Second.Inside.X) <= tolerance && Math.Abs(pair.First.Inside.Y - pair.Second.Inside.Y) <= tolerance
            && Math.Abs(pair.First.Inside.Width - pair.Second.Inside.Width) <= tolerance
            && Math.Abs(pair.First.Inside.Height - pair.Second.Inside.Height) <= tolerance);
        Assert.IsTrue(same, $"at {scale}, shown: {Lines(shown)} | asked: {Lines(asked)}");
    }

    // The insides on the screen: each container is read with the pages it is in selected.
    private static List<(string Name, Rect Inside)> OnTheScreen(RDFormsFormWindow window)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return [.. Containers(window.View.Form).Select(container =>
        {
            for (var holder = container.Container; holder is not null; holder = holder.Container)
            {
                if (holder.Class == ComponentClasses.Page)
                    holder.Container!.Set(P.SelectedIndex, holder.Container.Contents.ToList().IndexOf(holder));
            }
            Dispatcher.UIThread.RunJobs();
            return (container.Name, LaidOut(window.View.ControlOf(container)!));
        })];
    }

    private static List<(string Name, Rect Inside)> OnTheScreen(FormDefinition form, double scale)
    {
        var window = Window(form, scale);
        var shown = OnTheScreen(window);
        window.Close();
        return shown;
    }

    [TestMethod]
    [DataRow(1d)]
    [DataRow(1.5)]
    public void AnInside_AskedOnAWindowNeverShown_IsTheOneOnTheScreen_AfterEachChange(double scale)
    {
        var (untouched, steps) = UI.Run(() =>
        {
            var form = Form();
            var window = Window(form, scale);
            var untouched = Containers(form).Select(container => LaidOut(window.View.ControlOf(container)!).Size).ToList();
            var steps = new List<(List<(string, Rect)> Asked, List<(string, Rect)> Shown)>();
            void Step(Action code)
            {
                code();
                steps.Add((Asked(form), OnTheScreen(form.Copy(), scale)));
            }
            Step(() => { });
            Step(() =>
            {
                foreach (var container in Containers(form))
                    container.Set(P.Font, Inter with { Size = 18 });
            });
            Step(() =>
            {
                foreach (var container in Containers(form))
                    container.Set(P.Width, container.Get(P.Width) + 101).Set(P.Height, container.Get(P.Height) + 33);
            });
            Step(() =>
            {
                Named(form, "Captioned").Set(P.Caption, "");
                Named(form, "Deeper").Set(P.TabOrientation, TabOrientation.Left).Contents[0].Set(P.Caption, "A longer caption");
                Named(form, "Strip").Set(P.TabStyle, TabStyle.None);
            });
            Assert.IsFalse(window.IsVisible);
            window.Close();
            return (untouched, steps);
        });

        Assert.IsTrue(untouched.All(size => size.Width <= 0 || size.Height <= 0), "Avalonia had laid the form out before it was asked");
        foreach (var (asked, shown) in steps)
        {
            TestContext.WriteLine($"{scale}: asked {Lines(asked)} | shown {Lines(shown)}");
            AssertSame(shown, asked, scale);
        }
        Assert.HasCount(4, steps.Select(step => Lines(step.Asked)).Distinct().ToList());
    }

    // From the form in: each container takes the size its own container's inside gives it, then its own inside is asked.
    [TestMethod]
    [DataRow(1d)]
    [DataRow(1.5)]
    public void ContainersThatFillEachOther_AreSizedInOnePass_OnAWindowNeverShown(double scale)
    {
        var (before, after, shown) = UI.Run(() =>
        {
            var form = Form();
            var window = Window(form, scale);
            List<(string, Rect)> Layout()
            {
                var room = new Size(form.Root.Get(P.Width), form.Root.Get(P.Height));
                List<(string, Rect)> lines = [];
                foreach (var name in new[] { "Outer", "Deep", "Deeper" })
                {
                    var inside = Inside(Named(form, name).Set(P.Width, room.Width - 16).Set(P.Height, room.Height - 32));
                    lines.Add((name, inside));
                    room = inside.Size;
                }
                return lines;
            }
            var before = Layout();
            form.Root.Set(P.Width, 600d).Set(P.Height, 401d);
            var after = Layout();
            var shown = OnTheScreen(form.Copy(), scale)[^3..];
            window.Close();
            return (before, after, shown);
        });

        TestContext.WriteLine($"{scale}: {Lines(before)} | {Lines(after)} | shown {Lines(shown)}");
        AssertSame(shown, after, scale);
        Assert.AreNotEqual(Lines(before), Lines(after));
    }

    [TestMethod]
    [DataRow("Outer_1")]
    [DataRow("Outer_2", DisplayName = "On a page never selected")]
    [DataRow("Captioned")]
    public void AnAutoSizeLabel_ChangedOnAWindowNeverShown_HasTheSizeItTakesOnTheScreen(string container)
    {
        var (loaded, before, onTheScreen) = UI.Run(() =>
        {
            (string Loaded, string Changed) Sizes(bool show)
            {
                var form = Form(root => Add(root.Descendants().Single(c => c.Name == container), ComponentClasses.Label, "Label1", 4, 4, 30, 10).Set(P.AutoSize, true));
                var label = Named(form, "Label1");
                var window = new RDFormsFormWindow(form);
                var loaded = $"{label.Get(P.Width)} {label.Get(P.Height)}";
                if (show)
                    OnTheScreen(window);
                label.Set(P.Caption, "Postal code").Set(P.Font, Inter with { Size = 18 });
                var changed = $"{label.Get(P.Width)} {label.Get(P.Height)}";
                window.Close();
                return (loaded, changed);
            }
            var (loaded, before) = Sizes(show: false);
            return (loaded, before, Sizes(show: true).Changed);
        });

        TestContext.WriteLine($"{loaded} | {before}");
        Assert.AreEqual(onTheScreen, before);
        Assert.AreNotEqual(loaded, before);
    }

    // The layout follows the root from before its window does, so its places are there when the window raises Resize, before the form is shown and after.
    [TestMethod]
    public void ALayoutThatFollowsTheRoot_IsDoneBeforeResize_AndItsBoxesRaiseTheirsBeforeTheForms()
    {
        var raised = UI.Run(() =>
        {
            var form = Form(root =>
            {
                Add(root, ComponentClasses.CommandButton, "cmdOK", 364, 268, 96, 32);
                Add(root, ComponentClasses.PictureBox, "Picture1", 0, 0, 480, 20);
            });
            var (button, box) = (Named(form, "cmdOK"), Named(form, "Picture1"));
            form.Root.PropertyChanged += (_, e) =>
            {
                if (e.Property == P.Width)
                {
                    button.Set(P.Left, form.Root.Get(P.Width) - 116);
                    box.Set(P.Width, form.Root.Get(P.Width));
                }
            };
            var window = new RDFormsFormWindow(form);
            List<string> raised = [];
            var sink = new RecordingSink
            {
                Handler = (source, e, _) =>
                {
                    if (e.Name is "Resize" or "Activate")
                        raised.Add($"{source.Name}.{e.Name} {button.Get(P.Left)}");
                },
            };
            RDFormsControl.SetEventSink(window, sink);
            raised.Add("Initialize");
            window.SetExtent(P.Width, 600, CodeUnit.Pixel);
            raised.Add("Show");
            window.Show();
            Dispatcher.UIThread.RunJobs();
            raised.Add("Code");
            window.SetExtent(P.Width, 700, CodeUnit.Pixel);
            RDFormsControl.SetEventSink(window, null);
            window.Close();
            return raised;
        });

        Expect.Lines(["Initialize", "Picture1.Resize 484", "Form1.Resize 484", "Show", "Form1.Resize 484", "Form1.Activate 484", "Code",
            "Picture1.Resize 584", "Form1.Resize 584"], raised);
    }

    // A bar held to the form's width: one line as the bar is, and as many as it needs were it to wrap.
    [TestMethod]
    [DataRow(false, 1d)]
    [DataRow(false, 1.5)]
    [DataRow(true, 1d)]
    [DataRow(true, 1.5)]
    public void AMenuBarHeldToTheFormsWidth_MeasuredOnAWindowNeverShown_HasItsHeightOnTheScreen(bool wraps, double scale)
    {
        var (counted, shown, width, insideBefore, insideAfter) = UI.Run(() =>
        {
            var window = Window(NarrowWithMenus(), scale);
            window.MenuBar.MaxWidth = 150;
            if (wraps)
                window.MenuBar.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel());
            var counted = window.ExtentOf(P.Height, CodeUnit.Pixel) - 100;
            window.SetExtent(P.Height, 300, CodeUnit.Pixel);
            var before = window.Root.Get(P.Height);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var result = (counted, window.MenuBar.Bounds.Height, window.ClientSize.Width, before, window.Root.Get(P.Height));
            window.Close();
            return result;
        });

        TestContext.WriteLine($"wraps {wraps}, {scale}: counted {counted}, shown {shown}, window {width}, inside {insideBefore}, then {insideAfter}");
        Assert.IsGreaterThan(wraps ? 30 : 0, shown);
        Assert.AreEqual(shown, counted, Tolerance(scale));
        Assert.AreEqual(insideAfter, insideBefore, Tolerance(scale));
        Assert.AreEqual(150, width, 0.001);
    }

    private static FormDefinition NarrowWithMenus()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 150d).Set(P.Height, 100d);
        foreach (var caption in new[] { "&File", "&Edit", "&View", "&Tools", "&Window", "&Help" })
            new ComponentInstance(ComponentClasses.Menu, "mnu" + caption[1..]).Set(P.Caption, caption).SetContainer(root);
        return new FormDefinition(root);
    }
}
