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
    public void ACommandButtonsClick_ComesBeforeItsMouseUp_WithTheMouseInPixelsFromItsOrigin()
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
            "Command1.MouseDown(Integer 1, Integer 0, Single 10, Single 5)",
            "Command1.Click",
            "Command1.MouseUp(Integer 1, Integer 0, Single 10, Single 5)",
        }, raised);
    }

    // A CommandButton's caption is in the system's ButtonText colour, in the button's variant, never the theme's own button text, until it is given
    // a ForeColor.
    [TestMethod]
    public void ACommandButtonsCaption_IsInTheButtonTextColourOfItsVariant_UntilItIsGivenAForeColor()
    {
        var (colour, given) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.CommandButton, "Command1");
            var button = new RDFormsCommandButton(instance);
            var (window, _) = ControlHost.Show(button);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            var colour = ((ISolidColorBrush)button.Foreground!).Color;
            instance.Set(P.ForeColor, FormColor.FromRgb(0xFF, 0, 0));
            var given = ((ISolidColorBrush)button.Foreground!).Color;
            window.Close();
            return (colour, given);
        });

        Assert.AreEqual(FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonText), ThemeVariant.Dark), colour);
        Assert.AreEqual(Color.FromRgb(0xFF, 0, 0), given);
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
            "Check1.MouseDown(Integer 1, Integer 0, Single 10, Single 5)",
            "Check1.Changed",
            "Check1.Click",
            "Check1.MouseUp(Integer 1, Integer 0, Single 10, Single 5)",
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

    private static (Control, Rect) OptionAt(double top, string name, string group, out ComponentInstance option, bool selected = false) =>
        (new RDFormsOptionButton(option = new ComponentInstance(ComponentClasses.OptionButton, name).Set(P.GroupName, group)
            .Set(P.OptionButtonValue, selected)), new Rect(10, top, 120, 20));

    // From Microsoft's documentation of GroupName: the ones of one name in one container exclude each other. A name in another case is the same name.
    [TestMethod]
    [DataRow(false, DisplayName = "by a click")]
    [DataRow(true, DisplayName = "from code")]
    public void OptionButtonsOfOneGroupName_ExcludeEachOther_AndNoOther(bool fromCode)
    {
        var (values, raised) = UI.Run(() =>
        {
            var (window, sink) = ControlHost.Show(
                OptionAt(5, "Red", "Color", out var red, selected: true), OptionAt(30, "Blue", "COLOR", out var blue),
                OptionAt(55, "Small", "Size", out var small, selected: true), OptionAt(80, "Other", "", out var other, selected: true));
            if (fromCode)
                blue.Set(P.OptionButtonValue, true);
            else
            {
                window.MouseDown(new Point(60, 40), MouseButton.Left);
                window.MouseUp(new Point(60, 40), MouseButton.Left);
            }
            window.Close();
            return (new[] { red, blue, small, other }.Select(o => o.Get(P.OptionButtonValue)).ToArray(), sink.Raised);
        });

        CollectionAssert.AreEqual(new[] { false, true, true, true }, values);
        Expect.Lines(["Red.Changed", "Blue.Changed"], raised.Where(line => line.EndsWith(".Changed")));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "by a click")]
    [DataRow(true, DisplayName = "from code")]
    public void OneGroupNameInTwoContainers_IsTwoGroups(bool fromCode)
    {
        var (outside, inside) = UI.Run(() =>
        {
            var frame = new Canvas { Width = 200, Height = 60 };
            Canvas.SetTop(frame, 100);
            var (window, _) = ControlHost.Show(OptionAt(5, "Outside", "Color", out var outside, selected: true));
            ((Canvas)window.Content!).Children.Add(frame);
            frame.Children.Add(OptionAt(0, "Inside", "Color", out var inside).Item1);
            inside.Set(P.Left, 10d).Set(P.Width, 120d).Set(P.Height, 20d);
            Dispatcher.UIThread.RunJobs();
            if (fromCode)
                inside.Set(P.OptionButtonValue, true);
            else
            {
                window.MouseDown(new Point(60, 110), MouseButton.Left);
                window.MouseUp(new Point(60, 110), MouseButton.Left);
            }
            window.Close();
            return (outside.Get(P.OptionButtonValue), inside.Get(P.OptionButtonValue));
        });

        Assert.IsTrue(outside);
        Assert.IsTrue(inside);
    }

    [TestMethod]
    public void AGroupNameSetWhileTheFormRuns_MovesTheButtonToThatGroup()
    {
        var (stops, values) = UI.Run(() =>
        {
            var (red, blue, small) = (OptionAt(5, "Red", "Color", out var redOne, selected: true), OptionAt(30, "Blue", "Color", out var blueOne),
                OptionAt(55, "Small", "Size", out var smallOne));
            var (window, _) = ControlHost.Show(red, blue, small);
            bool[] Stops() => [.. new[] { red, blue, small }.Select(o => KeyboardNavigation.GetIsTabStop(o.Item1))];
            var before = Stops();
            redOne.Set(P.GroupName, "Size");
            var after = Stops();
            smallOne.Set(P.OptionButtonValue, true);
            blueOne.Set(P.OptionButtonValue, true);
            window.Close();
            return ((before, after), new[] { redOne, blueOne, smallOne }.Select(o => o.Get(P.OptionButtonValue)).ToArray());
        });

        // A group is one tab stop, its selected button, or each of them where none is selected.
        CollectionAssert.AreEqual(new[] { true, false, true }, stops.before);
        CollectionAssert.AreEqual(new[] { true, true, false }, stops.after);
        CollectionAssert.AreEqual(new[] { false, true, true }, values);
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

    // A button little higher than a line of its font, as a VB button 24 pixels high is: its caption is drawn whole and centred, the foot
    // of its letters included. The height is taken from the font's line here, whatever font the machine draws.
    [TestMethod]
    [DataRow(false, false, DisplayName = "a CommandButton")]
    [DataRow(true, false, DisplayName = "a ToggleButton")]
    [DataRow(true, true, DisplayName = "a ToggleButton whose picture was taken away")]
    public void ACaptionInAButtonLittleHigherThanItsLine_IsDrawnWholeAndCentred(bool toggle, bool pictureTakenAway)
    {
        var (line, height, top, drawn) = UI.Run(() =>
        {
            var free = new TextBlock { Text = "Buy" };
            FormFonts.Apply(free, FormFont.Default);
            free.Measure(Size.Infinity);
            var line = free.DesiredSize.Height;
            // A border of 1 pixel and 1 pixel of room, above and below.
            var height = Math.Ceiling(line) + 4;

            var instance = new ComponentInstance(toggle ? ComponentClasses.ToggleButton : ComponentClasses.CommandButton, "Button1")
                .Set(P.Caption, "Buy");
            if (pictureTakenAway)
                instance.Set(P.Picture, PictureControlTests.Png(2, 2, [.. Enumerable.Repeat(0xFFFF0000u, 4)]));
            Control control = toggle ? new RDFormsToggleButton(instance) : new RDFormsCommandButton(instance);
            var (window, _) = ControlHost.Show((control, new Rect(10, 5, 90, height)));
            if (pictureTakenAway)
            {
                instance.Reset(P.Picture);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
            var caption = control.GetVisualDescendants().OfType<TextBlock>().Single();
            var drawn = (line, height, caption.TranslatePoint(default, control)!.Value.Y, caption.Bounds.Height);
            window.Close();
            return drawn;
        });

        Assert.IsGreaterThanOrEqualTo(line, drawn, "the caption is cut");
        Assert.AreEqual(height / 2, top + drawn / 2, 1.0, "the caption is not centred");
    }
}
