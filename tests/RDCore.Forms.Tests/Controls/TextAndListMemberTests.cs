using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using ModelTextAlignment = RDCore.Forms.Model.TextAlignment;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// MSForms' members of the text boxes, the lists, the TabStrip and the form, on RDForms' controls.
[TestClass]
public sealed class TextAndListMemberTests
{
    // A control on a shown form, with a TextBox after it in the tab order.
    private sealed class Shown
    {
        public Shown(string className, Action<ComponentInstance> set, bool nextValidates = true)
        {
            Tested = new ComponentInstance(ComponentClasses.All.Single(c => c.ClassName == className), "Tested1")
                .Set(P.Left, 10d).Set(P.Top, 10d).Set(P.Width, 120d).Set(P.Height, className == "ListBox" ? 80d : 24d).Set(P.TabIndex, (short)0);
            set(Tested);
            var next = new ComponentInstance(ComponentClasses.TextBox, "Next1").Set(P.Left, 10d).Set(P.Top, 120d).Set(P.Width, 100d).Set(P.Height, 24d)
                .Set(P.TabIndex, (short)1).Set(P.CausesValidation, nextValidates);
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 300d).Set(P.Height, 200d);
            Tested.SetContainer(root);
            next.SetContainer(root);
            Next = next;
            Window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(Window, Sink);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public ComponentInstance Tested { get; }

        public ComponentInstance Next { get; }

        public RDFormsFormWindow Window { get; }

        public RecordingSink Sink { get; } = new();

        public Control Control => Window.View.ControlOf(Tested)!;

        public string? Focused => Window.ActiveControl?.Name;

        public void Type(string text)
        {
            foreach (var character in text)
                Window.KeyTextInput(character.ToString());
            Dispatcher.UIThread.RunJobs();
        }

        public void Press(Key key, PhysicalKey physical)
        {
            Window.KeyPress(key, RawInputModifiers.None, physical, null);
            Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            Dispatcher.UIThread.RunJobs();
        }

        public FormValue Get(MethodDefinition member) => Window.Invoke(Tested, member, []);

        public T Closing<T>(T result)
        {
            RDFormsControl.SetEventSink(Window, null);
            Window.Close();
            return result;
        }
    }

    private static IReadOnlyList<ListItem> Items(params string[] texts) => [.. texts.Select(text => new ListItem(text))];

    [TestMethod]
    [DataRow("TextBox", true, "Next1")]
    [DataRow("TextBox", false, "Tested1")]
    [DataRow("ComboBox", true, "Next1")]
    [DataRow("ComboBox", false, "Tested1")]
    public void AutoTab_MovesTheFocus_AsTheLastCharacterIsTyped(string className, bool autoTab, string expected)
    {
        var (before, after, text) = UI.Run(() =>
        {
            var shown = new Shown(className, c => c.Set(P.MaxLength, 3).Set(P.AutoTab, autoTab));
            shown.Type("ab");
            var before = shown.Focused;
            shown.Type("c");
            var after = shown.Focused;
            shown.Type("d");
            return shown.Closing((before, after, shown.Tested.Get(P.TextValue)));
        });

        Assert.AreEqual("Tested1", before);
        Assert.AreEqual(expected, after);
        Assert.AreEqual("abc", text);
    }

    [TestMethod]
    [DataRow(true, true, "a\tb", "Tested1")]
    [DataRow(true, false, "a", "Next1")]
    [DataRow(false, true, "a", "Next1")]
    public void TabKeyBehavior_TypesATab_InAMultiLineBox(bool multiLine, bool types, string text, string focused)
    {
        var result = UI.Run(() =>
        {
            var shown = new Shown("TextBox", c => c.Set(P.MultiLine, multiLine).Set(P.TabKeyBehavior, types));
            shown.Type("a");
            shown.Press(Key.Tab, PhysicalKey.Tab);
            shown.Type("b");
            return shown.Closing((shown.Tested.Get(P.TextValue), shown.Focused));
        });

        Assert.AreEqual((text, focused), result);
    }

    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ComboBox")]
    public void AutoSize_FitsTheTextOfABox_AsItChanges(string className)
    {
        var (loaded, small, wide, fits) = UI.Run(() =>
        {
            var shown = new Shown(className, c => c.Set(P.AutoSize, true).Set(P.TextValue, "Go"));
            var loaded = shown.Tested.Get(P.Width);
            shown.Tested.Set(P.TextValue, "Stop");
            var small = shown.Tested.Get(P.Width);
            shown.Tested.Set(P.TextValue, "Alpha Beta Gamma Delta Epsilon Zeta");
            Dispatcher.UIThread.RunJobs();
            var viewer = shown.Control.GetVisualDescendants().OfType<ScrollViewer>().First();
            return shown.Closing((loaded, small, shown.Tested.Get(P.Width), viewer.Extent.Width <= viewer.Viewport.Width));
        });

        Assert.AreEqual(120d, loaded);
        Assert.IsLessThan(loaded, small);
        Assert.IsGreaterThan(loaded, wide);
        Assert.IsTrue(fits);
    }

    [TestMethod]
    public void AutoSize_OfAMultiLineBox_KeepsItsWidth_AndTakesTheHeightOfItsLines()
    {
        var (width, one, three, empty) = UI.Run(() =>
        {
            var shown = new Shown("TextBox", c => c.Set(P.MultiLine, true).Set(P.AutoSize, true));
            double Height(string text)
            {
                shown.Tested.Set(P.TextValue, text);
                return shown.Tested.Get(P.Height);
            }
            var (one, three) = (Height("a"), Height("a\r\nb\r\nc"));
            var width = shown.Tested.Get(P.Width);
            Height("");
            return shown.Closing((width, one, three, shown.Tested.Get(P.Width)));
        });

        Assert.AreEqual(120d, width);
        Assert.IsGreaterThan(2 * one, three + 8);
        Assert.IsGreaterThan(one, three);
        Assert.IsLessThan(30, empty);
    }

    [TestMethod]
    public void MatchFound_SaysWhetherTheTextIsAnItems_AndIsReadOnly()
    {
        var (matched, unmatched, error) = UI.Run(() =>
        {
            var shown = new Shown("ComboBox", c => c.Set(P.Items, Items("Oak", "Pine")).Set(P.TextValue, "pINE"));
            var matched = shown.Get(Methods.MatchFound).AsBoolean();
            shown.Tested.Set(P.TextValue, "Pin");
            var unmatched = shown.Get(Methods.MatchFound).AsBoolean();
            var error = Assert.ThrowsExactly<FormErrorException>(() => shown.Window.Assign(shown.Tested, Methods.MatchFound, [], FormValue.FromBoolean(true)));
            return shown.Closing((matched, unmatched, error.Error.Number));
        });

        Assert.IsTrue(matched);
        Assert.IsFalse(unmatched);
        Assert.AreEqual(FormError.PropertyIsReadOnly("MatchFound").Number, error);
    }

    [TestMethod]
    [DataRow("Elm", true, true, "Tested1")]
    [DataRow("Oak", true, true, "Next1")]
    [DataRow("", true, true, "Next1")]
    [DataRow("Elm", false, true, "Next1")]
    [DataRow("Elm", true, false, "Next1", DisplayName = "to a control whose CausesValidation is False")]
    public void MatchRequired_KeepsTheFocus_WhileTheTextIsNoItems(string text, bool required, bool nextValidates, string expected)
    {
        var focused = UI.Run(() =>
        {
            var shown = new Shown("ComboBox", c => c.Set(P.Items, Items("Oak", "Pine")).Set(P.TextValue, text).Set(P.MatchRequired, required), nextValidates);
            shown.Press(Key.Tab, PhysicalKey.Tab);
            return shown.Closing(shown.Focused);
        });

        Assert.AreEqual(expected, focused);
    }

    [TestMethod]
    public void MaxLength_OfACombo_StopsTheTyping_AndCutsNoItem()
    {
        var (typed, chosen) = UI.Run(() =>
        {
            var shown = new Shown("ComboBox", c => c.Set(P.Items, Items("Chestnut")).Set(P.MaxLength, 3).Set(P.MatchEntry, MatchEntry.None));
            shown.Type("abcd");
            var typed = shown.Tested.Get(P.TextValue);
            shown.Window.Assign(shown.Tested, Methods.SelectedIndex, [], FormValue.FromLong(0));
            return shown.Closing((typed, shown.Tested.Get(P.TextValue)));
        });

        Assert.AreEqual("abc", typed);
        Assert.AreEqual("Chestnut", chosen);
    }

    [TestMethod]
    [DataRow(0d, 120d)]
    [DataRow(200d, 200d)]
    [DataRow(60d, 60d)]
    public void ListWidth_IsTheWidthOfTheOpenList(double listWidth, double expected)
    {
        var width = UI.Run(() =>
        {
            var shown = new Shown("ComboBox", c => c.Set(P.Items, Items("Oak", "Pine")).Set(P.ListWidth, listWidth));
            shown.Get(Methods.DropDown);
            Dispatcher.UIThread.RunJobs();
            var popup = shown.Control.GetVisualDescendants().OfType<Popup>().Single();
            return shown.Closing(popup.Child!.Bounds.Width);
        });

        Assert.AreEqual(expected, width);
    }

    [TestMethod]
    [DataRow(RDCore.Forms.Model.SelectionMode.Single)]
    [DataRow(RDCore.Forms.Model.SelectionMode.Multiple)]
    [DataRow(RDCore.Forms.Model.SelectionMode.Extended)]
    public void ALockedListBox_KeepsItsSelection_AndCodeChangesIt(RDCore.Forms.Model.SelectionMode mode)
    {
        var (count, raised, focused, coded) = UI.Run(() =>
        {
            var shown = new Shown("ListBox", c => c.Set(P.Items, Items("Oak", "Pine", "Elm")).Set(P.SelectionMode, mode).Set(P.Locked, true));
            var list = (RDFormsListBox)shown.Control;
            shown.Window.MouseDown(new Point(30, 25), MouseButton.Left);
            shown.Window.MouseMove(new Point(30, 40));
            shown.Window.MouseUp(new Point(30, 40), MouseButton.Left);
            shown.Press(Key.Down, PhysicalKey.ArrowDown);
            shown.Press(Key.Space, PhysicalKey.Space);
            shown.Type("e");
            var (count, raised) = (list.SelCount, shown.Sink.WithoutMoves);
            list.SetSelected(1, true);
            return shown.Closing((count, raised, shown.Focused, list.GetSelected(1)));
        });

        Assert.AreEqual(0, count);
        Assert.IsTrue(raised.Any(e => e.StartsWith("Tested1.MouseDown")), string.Join(", ", raised));
        Assert.IsFalse(raised.Any(e => e is "Tested1.Click" or "Tested1.Changed" or "Tested1.SelectionChanged"), string.Join(", ", raised));
        Assert.AreEqual("Tested1", focused);
        Assert.IsTrue(coded);
    }

    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void Alignment_PutsTheTextOnItsSide(string className)
    {
        var (left, right) = UI.Run(() =>
        {
            var shown = new Shown(className, c =>
            {
                c.Set(P.Items, Items("Oak"));
                if (className == "ComboBox")
                    c.Set(P.TextValue, "Oak");
            });
            double Text()
            {
                Dispatcher.UIThread.RunJobs();
                shown.Window.UpdateLayout();
                var (visual, layout) = className == "ComboBox"
                    ? shown.Control.GetVisualDescendants().OfType<global::Avalonia.Controls.Presenters.TextPresenter>().Select(p => ((Visual)p, p.TextLayout)).First()
                    : shown.Control.GetVisualDescendants().OfType<TextBlock>().Select(t => ((Visual)t, t.TextLayout)).First();
                return visual.TranslatePoint(new Point(layout.HitTestTextPosition(0).X, 0), shown.Control)!.Value.X;
            }
            var left = Text();
            shown.Tested.Set(P.Alignment, ModelTextAlignment.RightJustify);
            return shown.Closing((left, Text()));
        });

        Assert.IsLessThan(20, left);
        Assert.IsGreaterThan(60, right);
    }

    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void ABoxsBorder_IsItsBorderColorWhereItIsFlat_AndNoneWhereItsBorderStyleIsNone(string className)
    {
        var (theme, threeD, flat, none) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.All.Single(c => c.ClassName == className), "Tested1");
            var box = (TemplatedControl)RDFormsControls.Create(instance)!;
            var (window, _) = ControlHost.Show(box);
            Color? Brush() => (box.BorderBrush as ISolidColorBrush)?.Color;
            var theme = Brush();
            instance.Set(P.BorderColor, FormColor.FromRgb(0, 0, 255));
            var threeD = Brush();
            instance.Set(P.Appearance, Appearance.Flat);
            var flat = Brush();
            instance.Set(P.BorderStyle, BorderStyle.None);
            var none = box.BorderThickness;
            window.Close();
            return (theme, threeD, flat, none);
        });

        Assert.AreEqual(theme, threeD);
        Assert.AreEqual(Color.FromRgb(0, 0, 255), flat);
        Assert.AreEqual(default, none);
    }

    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ComboBox")]
    public void ATransparentBox_PaintsNoBackground(string className)
    {
        var (opaque, transparent) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.All.Single(c => c.ClassName == className), "Tested1").Set(P.BackColor, FormColor.FromRgb(255, 255, 0));
            var box = (TemplatedControl)RDFormsControls.Create(instance)!;
            var (window, _) = ControlHost.Show(box);
            Color Background() => ((ISolidColorBrush)box.Background!).Color;
            var opaque = Background();
            instance.Set(P.BackStyle, BackStyle.Transparent);
            var transparent = Background();
            window.Close();
            return (opaque, transparent);
        });

        Assert.AreEqual(Colors.Yellow, opaque);
        Assert.AreEqual(Colors.Transparent, transparent);
    }

    [TestMethod]
    public void ATabStripsClientArea_IsTheOneItsTabsLeave_AndIsReadOnly()
    {
        var (area, strip, error) = UI.Run(() =>
        {
            var shown = new Shown("TabStrip", c => c.Set(P.Height, 90d));
            var control = (RDFormsTabStrip)shown.Control;
            var area = new[] { Methods.ClientLeft, Methods.ClientTop, Methods.ClientWidth, Methods.ClientHeight }.Select(m => shown.Get(m).AsDouble()).ToArray();
            var strip = new[] { control.ClientLeft, control.ClientTop, control.ClientWidth, control.ClientHeight };
            var error = Assert.ThrowsExactly<FormErrorException>(() => shown.Window.Assign(shown.Tested, Methods.ClientTop, [], FormValue.FromLong(1)));
            return shown.Closing((area, strip, error.Error.Number));
        });

        CollectionAssert.AreEqual(strip, area);
        Assert.IsTrue(area[1] > 0 && area[2] is > 0 and <= 120 && area[3] is > 0 and < 90, string.Join(", ", area));
        Assert.AreEqual(FormError.PropertyIsReadOnly("ClientTop").Number, error);
    }

    [TestMethod]
    public void TheMembersOfAFormAndItsBoxes_SurviveItsFile()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.InsideBorderStyle, BorderStyle.FixedSingle).Set(P.Appearance, Appearance.Etched)
            .Set(P.BorderColor, FormColor.FromRgb(1, 2, 3));
        new ComponentInstance(ComponentClasses.TextBox, "Text1").Set(P.Appearance, Appearance.Bump).Set(P.AutoTab, true).Set(P.TabKeyBehavior, true).SetContainer(root);
        new ComponentInstance(ComponentClasses.ComboBox, "Combo1").Set(P.ListWidth, 150d).Set(P.MatchRequired, true).Set(P.BorderStyle, BorderStyle.None)
            .SetContainer(root);

        var read = FormXaml.Read(FormXaml.Write(new FormDefinition(root))).Form!;

        Assert.AreEqual((BorderStyle.FixedSingle, Appearance.Etched, FormColor.FromRgb(1, 2, 3)),
            (read.Root.Get(P.InsideBorderStyle), read.Root.Get(P.Appearance), read.Root.Get(P.BorderColor)));
        var (text, combo) = (read.Find("Text1")!, read.Find("Combo1")!);
        Assert.AreEqual((Appearance.Bump, true, true), (text.Get(P.Appearance), text.Get(P.AutoTab), text.Get(P.TabKeyBehavior)));
        Assert.AreEqual((150d, true, BorderStyle.None), (combo.Get(P.ListWidth), combo.Get(P.MatchRequired), combo.Get(P.BorderStyle)));
    }
}
