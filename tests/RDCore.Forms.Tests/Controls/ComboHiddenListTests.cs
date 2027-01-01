using System.IO.Abstractions.TestingHelpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A list that opens on a combo that is not visible. Avalonia's popup of such a control opens itself again as it opens, until the stack
// overflows and the process ends, so each test shows the control again after a few rounds: the failure is then a failed assertion.
[TestClass]
public sealed class ComboHiddenListTests
{
    private const int Rounds = 3;

    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double top = 8, double height = 21)
    {
        var component = new ComponentInstance(type, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 120d).Set(P.Height, height);
        component.SetContainer(container);
        return component;
    }

    // A handler hides the combo, or what it is on, as its list opens.
    [TestMethod]
    [DataRow("combo", "code")]
    [DataRow("combo", "F4")]
    [DataRow("frame", "code")]
    [DataRow("form", "code")]
    [DataRow("page", "code")]
    [DataRow("another page", "code")]
    public void AComboHiddenAsItsListOpens_ShowsNoList_RaisesDropDownOnce_AndOpensAgainOnceShown(string hidden, string way)
    {
        var (first, again) = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var frame = Add(root, ComponentClasses.Frame, "Frame1", 8, 80);
            var multiPage = Add(root, ComponentClasses.MultiPage, "MultiPage1", 100, 120);
            var page = new ComponentInstance(ComponentClasses.Page, "Page1");
            page.SetContainer(multiPage);
            new ComponentInstance(ComponentClasses.Page, "Page2").SetContainer(multiPage);
            var component = Add(hidden == "frame" ? frame : hidden.EndsWith("page", StringComparison.Ordinal) ? page : root,
                ComponentClasses.ComboBox, "Combo1").SetItems(["alpha", "beta"]);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
            var sink = new RecordingSink();
            RDFormsControl.SetEventSink(window, sink);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var combo = (RDFormsComboBox)window.View.ControlOf(component)!;
            combo.Focus();
            Dispatcher.UIThread.RunJobs();

            void Away()
            {
                switch (hidden)
                {
                    case "combo": component.Set(P.Visible, false); break;
                    case "frame": frame.Set(P.Visible, false); break;
                    case "form": window.Hide(); break;
                    case "page": page.Set(P.Visible, false); break;
                    default: multiPage.Set(P.SelectedIndex, 1); break;
                }
            }

            void Back()
            {
                if (!window.IsVisible)
                    window.Show();
                component.Set(P.Visible, true);
                frame.Set(P.Visible, true);
                page.Set(P.Visible, true);
                multiPage.Set(P.SelectedIndex, 0);
                Dispatcher.UIThread.RunJobs();
            }

            var drops = 0;
            var hides = true;
            sink.Handler = (_, definition, _) =>
            {
                if (ReferenceEquals(definition, Events.DropDown) && ++drops > Rounds)
                    Back();
                else if (hides && ReferenceEquals(definition, way == "F4" ? Events.KeyDown : Events.DropDown))
                    Away();
            };

            (int Drops, bool Open, bool Shown) Open()
            {
                drops = 0;
                if (way == "F4")
                    window.KeyPress(Key.F4, RawInputModifiers.None, PhysicalKey.F4, null);
                else
                    window.Invoke(component, Methods.DropDown, []);
                Dispatcher.UIThread.RunJobs();
                return (drops, combo.IsDropDownOpen, combo.GetVisualDescendants().OfType<Popup>().Any(popup => popup.IsOpen));
            }

            var first = Open();
            hides = false;
            Back();
            combo.Focus();
            Dispatcher.UIThread.RunJobs();
            var again = Open();
            window.Close();
            return (first, again);
        });

        Assert.AreEqual((1, false, false), first);
        Assert.AreEqual((1, true, true), again);
    }

    // A handler unloads the form, or removes the combo, as its list opens. Neither leaves a window to show the combo again, so after a few
    // rounds the failsafe takes it out of its panel, which ends the rounds: the failure is then a failed assertion.
    [TestMethod]
    [DataRow("form closed")]
    [DataRow("combo removed")]
    public void AComboWhoseWindowIsGoneAsItsListOpens_ShowsNoList_AndRaisesDropDownOnce(string gone)
    {
        var result = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var placed = gone == "form closed" ? Add(root, ComponentClasses.ComboBox, "Combo1").SetItems(["alpha", "beta"]) : null;
            var form = new FormDefinition(root);
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            var sink = new RecordingSink();
            RDFormsControl.SetEventSink(window, sink);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            // Only a control added at run time can be removed.
            var component = placed ?? form.AddControl(ComponentClasses.ComboBox, "Combo1").SetItems(["alpha", "beta"])
                .Set(P.Width, 120d).Set(P.Height, 21d);
            var combo = (RDFormsComboBox)window.View.ControlOf(component)!;
            combo.ApplyTemplate();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            combo.Focus();
            Dispatcher.UIThread.RunJobs();
            var popups = combo.GetVisualDescendants().OfType<Popup>().ToList();
            Assert.HasCount(1, popups, $"the combo's popup: top level {TopLevel.GetTopLevel(combo)}, bounds {combo.Bounds}, " +
                string.Join(' ', combo.GetVisualDescendants().Select(visual => visual.GetType().Name)));

            var drops = 0;
            sink.Handler = (_, definition, _) =>
            {
                if (!ReferenceEquals(definition, Events.DropDown))
                    return;
                if (++drops > Rounds)
                    (combo.Parent as Panel)?.Children.Remove(combo);
                else if (gone == "form closed")
                    window.Unload();
                else
                    form.RemoveControl(component);
            };

            window.Invoke(component, Methods.DropDown, []);
            Dispatcher.UIThread.RunJobs();
            var result = (drops, combo.IsDropDownOpen, popups[0].IsOpen);
            window.Close();
            return result;
        });

        Assert.AreEqual((1, false, false), result);
    }

    // The list of a combo hidden before: opened as its button, F4 or UI Automation open it, and by code, which leaves TopIndex alone.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AListOpenedOnAHiddenCombo_IsNotShown_RaisesDropDownOnce_AndKeepsItsTopIndex(bool byCode)
    {
        var (drops, open, top) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ComboBox, "Combo1")
                .SetItems(Enumerable.Range(0, 30).Select(i => $"item{i:00}").ToArray());
            var combo = new RDFormsComboBox(instance);
            var (window, sink) = ControlHost.Show((combo, new Rect(10, 5, 120, 21)));
            combo.ListIndex = 20;
            combo.TopIndex = 3;
            instance.Set(P.Visible, false);
            Dispatcher.UIThread.RunJobs();
            var drops = 0;
            sink.Handler = (_, definition, _) =>
            {
                if (ReferenceEquals(definition, Events.DropDown) && ++drops > Rounds)
                    instance.Set(P.Visible, true);
            };
            if (byCode)
                combo.ShowDropDown();
            else
                combo.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            var result = (drops, combo.IsDropDownOpen, combo.TopIndex);
            window.Close();
            return result;
        });

        Assert.AreEqual((1, false, 3), (drops, open, top));
    }

    [TestMethod]
    public void ADriveListBoxHiddenByItsKeyDownOnF4_ShowsNoList_AndOpensAgainOnceShown()
    {
        var (first, again) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.DriveListBox, "Drive1");
            var drives = new RDFormsDriveListBox(instance, new MockFileSystem());
            var (window, sink) = ControlHost.Show((drives, new Rect(10, 5, 120, 21)));
            var popup = drives.GetVisualDescendants().OfType<Popup>().Single();
            var rounds = 0;
            popup.Child!.AttachedToVisualTree += (_, _) =>
            {
                if (++rounds > Rounds)
                    instance.Set(P.Visible, true);
            };
            var hides = true;
            sink.Handler = (_, definition, _) =>
            {
                if (hides && ReferenceEquals(definition, Events.KeyDown))
                    instance.Set(P.Visible, false);
            };

            (bool Open, bool Shown) Open()
            {
                drives.Focus();
                Dispatcher.UIThread.RunJobs();
                window.KeyPress(Key.F4, RawInputModifiers.None, PhysicalKey.F4, null);
                Dispatcher.UIThread.RunJobs();
                return (drives.IsDropDownOpen, popup.IsOpen);
            }

            var first = Open();
            hides = false;
            instance.Set(P.Visible, true);
            Dispatcher.UIThread.RunJobs();
            var again = Open();
            window.Close();
            return (first, again);
        });

        Assert.AreEqual((false, false), first);
        Assert.AreEqual((true, true), again);
    }
}
