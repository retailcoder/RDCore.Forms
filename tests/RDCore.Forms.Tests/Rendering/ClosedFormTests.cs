using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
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
        var window = new RDFormsFormWindow(form) { Program = program };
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
        ["ZOrder, never shown"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Invoke(form.Root, Methods.ZOrder, []);
            window.Close();
        },
        ["ZOrder after the close"] = (form, program) =>
        {
            var window = Window(form, program);
            window.Show();
            RunAll();
            window.Close();
            window.Invoke(form.Root, Methods.ZOrder, []);
        },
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

    // Follows references from an object: its fields, the entries of what it holds, and what the libraries' tables keep for it as a key.
    private static class References
    {
        private static readonly Assembly[] Libraries = [typeof(FormDefinition).Assembly, typeof(RDFormsFormWindow).Assembly];

        // The way from an object to the first control it holds, however far, or null where it holds none.
        public static string? PathToAControl(object from)
        {
            var tables = TablesOf();
            var cameFrom = new Dictionary<object, (object? Holder, string By)>(ReferenceEqualityComparer.Instance) { [from] = (null, "") };
            var next = new Queue<object>([from]);
            while (next.TryDequeue(out var holder))
            {
                if (holder is Visual)
                    return Path(holder, cameFrom);
                foreach (var (held, by) in HeldBy(holder).Concat(tables.GetValueOrDefault(holder, [])))
                {
                    if (IsFollowed(held) && cameFrom.TryAdd(held, (holder, by)))
                        next.Enqueue(held);
                }
            }
            return null;
        }

        private static string Path(object found, Dictionary<object, (object? Holder, string By)> cameFrom)
        {
            var path = found.GetType().Name;
            for (var at = cameFrom[found]; at.Holder is not null; at = cameFrom[at.Holder])
                path = $"{at.Holder.GetType().Name}.{at.By} > {path}";
            return path;
        }

        private static bool IsFollowed(object value) =>
            value is not (string or Pointer or MemberInfo or Module or Assembly) && !value.GetType().IsPrimitive && !value.GetType().IsEnum;

        private static IEnumerable<(object Held, string By)> HeldBy(object holder)
        {
            if (holder is Array array)
            {
                if (array.GetType().GetElementType()!.IsPrimitive)
                    yield break;
                foreach (var item in array)
                    if (item is not null)
                        yield return (item, "[]");
                yield break;
            }
            for (var type = holder.GetType(); type is not null; type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!field.FieldType.IsPointer && !field.FieldType.IsByRefLike && field.GetValue(holder) is { } held)
                        yield return (held, field.Name);
                }
            }
        }

        // What each key of the libraries' ConditionalWeakTables holds: a table keeps its value as long as its key lives.
        private static Dictionary<object, List<(object Held, string By)>> TablesOf()
        {
            var held = new Dictionary<object, List<(object, string)>>(ReferenceEqualityComparer.Instance);
            foreach (var type in Libraries.SelectMany(library => library.GetTypes()).Where(type => !type.ContainsGenericParameters))
            {
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (!field.FieldType.IsGenericType || field.FieldType.GetGenericTypeDefinition() != typeof(ConditionalWeakTable<,>)
                        || field.GetValue(null) is not IEnumerable entries)
                        continue;
                    foreach (var entry in entries)
                    {
                        var key = entry.GetType().GetProperty("Key")!.GetValue(entry)!;
                        if (entry.GetType().GetProperty("Value")!.GetValue(entry) is not { } value)
                            continue;
                        if (!held.TryGetValue(key, out var values))
                            held.Add(key, values = []);
                        values.Add((value, $"{type.Name}.{field.Name}"));
                    }
                }
            }
            return held;
        }
    }
}
