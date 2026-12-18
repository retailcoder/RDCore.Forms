using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

[TestClass]
public sealed class ButtonControlTests
{
    [TestMethod]
    public void ACommandButtonsClick_ComesBeforeItsMouseUp_WithTheMouseInTwipsFromItsOrigin()
    {
        var raised = UI.Run(() =>
        {
            var (window, sink) = ControlHost.Show(new RDFormsCommandButton(new ComponentInstance(ComponentClasses.CommandButton, "Command1")));
            window.MouseDown(new Point(20, 10), MouseButton.Left);
            window.MouseUp(new Point(20, 10), MouseButton.Left);
            window.Close();
            return sink.WithoutMoves;
        });

        Expect.Lines(new[]
        {
            "Command1.GotFocus",
            "Command1.MouseDown(Integer 1, Integer 0, Single 150, Single 75)",
            "Command1.Click",
            "Command1.MouseUp(Integer 1, Integer 0, Single 150, Single 75)",
        }, raised);
    }

    // A CommandButton has no ForeColor: its caption is in the system's ButtonText colour, in the button's variant, never the theme's
    // own button text, and a ForeColor is not taken.
    [TestMethod]
    public void ACommandButtonsCaption_IsInTheButtonTextColourOfItsVariant_AndItTakesNoForeColor()
    {
        var (colour, taken) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.CommandButton, "Command1");
            var button = new RDFormsCommandButton(instance);
            var (window, _) = ControlHost.Show(button);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            var colour = ((ISolidColorBrush)button.Foreground!).Color;
            var taken = instance.TrySet(P.ForeColor, FormColor.FromRgb(0xFF, 0, 0));
            window.Close();
            return (colour, taken);
        });

        Assert.AreEqual(FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonText), ThemeVariant.Dark), colour);
        Assert.IsFalse(taken);
    }

    // A Standard button's face and caption are both the form's system colours, ButtonFace and ButtonText of the button's variant, at
    // rest and pressed: the theme's own button colours would otherwise mix with the form's.
    [TestMethod]
    public void AStandardCommandButtonsFace_IsTheButtonFaceColourOfItsVariant_UnderTheDarkVariant_AtRestAndPressed()
    {
        var (atRest, pressed) = UI.Run(() =>
        {
            var button = new RDFormsCommandButton(new ComponentInstance(ComponentClasses.CommandButton, "Command1"));
            var (window, _) = ControlHost.Show(button);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>().First(p => p.Name == "PART_ContentPresenter");
            (Color Face, Color Text) Look() => (((ISolidColorBrush)presenter.Background!).Color, ((ISolidColorBrush)presenter.Foreground!).Color);
            var atRest = Look();
            window.MouseDown(new Point(20, 10), MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            var pressed = (button.IsPressed, Look());
            window.MouseUp(new Point(20, 10), MouseButton.Left);
            window.Close();
            return (atRest, pressed);
        });

        var system = (FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonFace), ThemeVariant.Dark),
            FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonText), ThemeVariant.Dark));
        Assert.AreEqual(system, atRest);
        Assert.AreEqual((true, system), pressed);
    }

    [TestMethod]
    public void ACaptionsAmpersand_MarksItsAccessKey_AndADoubledOneShowsOne()
    {
        var (key, doubled) = UI.Run(() =>
        {
            var command = new RDFormsCommandButton(new ComponentInstance(ComponentClasses.CommandButton, "Command1").Set(P.Caption, "E&xit"));
            var key = RDFormsCaption.Present((string)command.Content!);
            var doubled = RDFormsCaption.Present("Tom && Jerry");
            return ((key.GetType(), key.Text), (doubled.GetType(), doubled.Text));
        });

        Assert.AreEqual((typeof(AccessText), "E_xit"), key);
        Assert.AreEqual((typeof(TextBlock), "Tom & Jerry"), doubled);
    }

    [TestMethod]
    public void ACaptionWithAnUnderscoreBeforeItsKey_IsPlainText_SoThatItAnswersToNoKey()
    {
        var parsed = RDFormsCaption.Parse("a_b &c");

        Assert.AreEqual("a_b c", parsed.Shown);
        Assert.AreEqual(4, parsed.AccessKey);
        Assert.IsFalse(parsed.FitsAccessText);
        Assert.AreEqual("Trail", RDFormsCaption.AsShown("Trail&"));
    }

    [TestMethod]
    public void ACheckBoxClicked_TakesTheNewValue_AndRaisesChangeThenClick_BeforeMouseUp()
    {
        var (value, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.CheckBox, "Check1");
            var (window, sink) = ControlHost.Show(new RDFormsCheckBox(instance));
            window.MouseDown(new Point(20, 10), MouseButton.Left);
            window.MouseUp(new Point(20, 10), MouseButton.Left);
            window.Close();
            return (instance.Get(P.TriStateValue), sink.WithoutMoves);
        });

        Assert.AreEqual<bool?>(true, value);
        Expect.Lines(new[]
        {
            "Check1.GotFocus",
            "Check1.MouseDown(Integer 1, Integer 0, Single 150, Single 75)",
            "Check1.Changed",
            "Check1.Click",
            "Check1.MouseUp(Integer 1, Integer 0, Single 150, Single 75)",
        }, raised);
    }

    [TestMethod]
    public void ACheckBoxsValueFromCode_RaisesClick_OnlyWhenItChanges_AndAClickClearsANullBox()
    {
        var (raised, shown, afterClick) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.CheckBox, "Check1");
            var check = new RDFormsCheckBox(instance);
            var (window, sink) = ControlHost.Show(check);
            instance.Set(P.TriStateValue, null);
            instance.Set(P.TriStateValue, null);
            var shown = check.IsChecked;
            window.MouseDown(new Point(20, 10), MouseButton.Left);
            window.MouseUp(new Point(20, 10), MouseButton.Left);
            window.Close();
            return (sink.Raised.Count(e => e == "Check1.Click"), shown, instance.Get(P.TriStateValue));
        });

        Assert.AreEqual(2, raised);
        Assert.IsNull(shown);
        Assert.AreEqual<bool?>(false, afterClick);
    }

    [TestMethod]
    public void ACheckBoxWithTripleState_GoesFromCheckedToNull_AndAClickThenClearsIt()
    {
        var values = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.CheckBox, "Check1").Set(P.TripleState, true);
            var (window, _) = ControlHost.Show(new RDFormsCheckBox(instance));
            var seen = new List<bool?>();
            for (var click = 0; click < 3; click++)
            {
                window.MouseDown(new Point(20, 10), MouseButton.Left);
                window.MouseUp(new Point(20, 10), MouseButton.Left);
                seen.Add(instance.Get(P.TriStateValue));
            }

            window.Close();
            return seen;
        });

        CollectionAssert.AreEqual(new bool?[] { true, null, false }, values);
    }

    [TestMethod]
    public void AnOptionButtonSelectedFromCode_ClearsTheOtherInItsContainer_WithAChange_AndRaisesItsOwnEvents()
    {
        var (first, second, raised) = UI.Run(() =>
        {
            var one = new ComponentInstance(ComponentClasses.OptionButton, "Option1").Set(P.OptionButtonValue, true);
            var two = new ComponentInstance(ComponentClasses.OptionButton, "Option2");
            var (window, sink) = ControlHost.Show((new RDFormsOptionButton(one), new Rect(10, 5, 120, 20)), (new RDFormsOptionButton(two), new Rect(10, 30, 120, 20)));
            two.Set(P.OptionButtonValue, true);
            two.Set(P.OptionButtonValue, true);
            window.Close();
            return (one.Get(P.OptionButtonValue), two.Get(P.OptionButtonValue), sink.Raised);
        });

        Assert.IsFalse(first);
        Assert.IsTrue(second);
        // As measured in Excel (row option-group): the one it clears raises its Changed first, with no Click.
        Expect.Lines(new[] { "Option1.Changed", "Option2.Changed", "Option2.Click" }, raised);
    }

    [TestMethod]
    public void TheSelectedOptionButtonClearedFromCode_LeavesNoneSelected_AndRaisesChangeOnly()
    {
        var (first, second, raised) = UI.Run(() =>
        {
            var one = new ComponentInstance(ComponentClasses.OptionButton, "Option1").Set(P.OptionButtonValue, true);
            var two = new ComponentInstance(ComponentClasses.OptionButton, "Option2");
            var (window, sink) = ControlHost.Show((new RDFormsOptionButton(one), new Rect(10, 5, 120, 20)), (new RDFormsOptionButton(two), new Rect(10, 30, 120, 20)));
            one.Set(P.OptionButtonValue, false);
            window.Close();
            return (one.Get(P.OptionButtonValue), two.Get(P.OptionButtonValue), sink.Raised);
        });

        Assert.IsFalse(first);
        Assert.IsFalse(second);
        Expect.Lines(["Option1.Changed"], raised);
    }

    [TestMethod]
    public void AnOptionButtonFocusedFromCode_IsSelected_AndItsClickComesAfterItsGotFocus()
    {
        var raised = UI.Run(() =>
        {
            var one = new ComponentInstance(ComponentClasses.OptionButton, "Option1");
            var option = new RDFormsOptionButton(one);
            var (window, sink) = ControlHost.Show(option);
            option.Focus(NavigationMethod.Unspecified);
            window.Close();
            return sink.Raised;
        });

        Expect.Lines(new[] { "Option1.GotFocus", "Option1.Changed", "Option1.Click" }, raised);
    }
}
