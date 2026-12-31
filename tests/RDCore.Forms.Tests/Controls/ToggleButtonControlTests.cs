using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

[TestClass]
public sealed class ToggleButtonControlTests
{
    private static void Click(global::Avalonia.Controls.Window window)
    {
        window.MouseDown(new Point(20, 10), MouseButton.Left);
        window.MouseUp(new Point(20, 10), MouseButton.Left);
    }

    [TestMethod]
    public void AClick_PutsItDown_AndRaisesChangeThenClick_BeforeMouseUp()
    {
        var (value, shown, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1");
            var button = new RDFormsToggleButton(instance);
            var (window, sink) = ControlHost.Show(button);
            Click(window);
            var shown = button.IsChecked;
            window.Close();
            return (instance.Get(P.TriStateValue), shown, sink.WithoutMoves);
        });

        Assert.IsTrue(value);
        Assert.IsTrue(shown);
        Expect.Lines(new[]
        {
            "ToggleButton1.GotFocus",
            "ToggleButton1.MouseDown(Integer 1, Integer 0, Single 10, Single 5)",
            "ToggleButton1.Changed",
            "ToggleButton1.Click",
            "ToggleButton1.MouseUp(Integer 1, Integer 0, Single 10, Single 5)",
        }, raised);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "TripleState False: down, up, down")]
    [DataRow(true, DisplayName = "TripleState True: down, Null, up")]
    public void EachClick_TakesItToItsNextValue(bool tripleState)
    {
        var values = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1").Set(P.TripleState, tripleState);
            var (window, _) = ControlHost.Show(new RDFormsToggleButton(instance));
            var values = new List<bool?>();
            for (var i = 0; i < 3; i++)
            {
                Click(window);
                values.Add(instance.Get(P.TriStateValue));
            }
            window.Close();
            return values;
        });

        CollectionAssert.AreEqual(tripleState ? new bool?[] { true, null, false } : new bool?[] { true, false, true }, values);
    }

    [TestMethod]
    public void AValueFromCode_ShowsInTheButton_AndRaisesItsEvents_OnlyWhenItChanges_ANullOneDrawnUp()
    {
        var (down, nullShown, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1");
            var button = new RDFormsToggleButton(instance);
            var (window, sink) = ControlHost.Show(button);
            instance.Set(P.TriStateValue, true);
            instance.Set(P.TriStateValue, true);
            var down = button.IsChecked;
            instance.Set(P.TriStateValue, null);
            var nullShown = button.IsChecked;
            window.Close();
            return (down, nullShown, sink.Raised);
        });

        Assert.IsTrue(down);
        Assert.IsFalse(nullShown);
        Expect.Lines(new[] { "ToggleButton1.Changed", "ToggleButton1.Click", "ToggleButton1.Changed", "ToggleButton1.Click" }, raised);
    }

    [TestMethod]
    public void ALockedButton_KeepsItsValueThroughAClick()
    {
        var (value, raised) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1").Set(P.Locked, true);
            var (window, sink) = ControlHost.Show(new RDFormsToggleButton(instance));
            Click(window);
            window.Close();
            return (instance.Get(P.TriStateValue), sink.WithoutMoves);
        });

        Assert.IsFalse(value);
        Assert.IsFalse(raised.Any(e => e.EndsWith(".Changed") || e.EndsWith(".Click")), string.Join(", ", raised));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "the caption alone")]
    [DataRow(true, DisplayName = "with a picture")]
    public void ACaptionLongerThanTheButton_WrapsCentred_UnlessWordWrapIsFalse(bool picture)
    {
        var (made, unwrapped, again, alignment) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1").Set(P.Caption, "Alpha Beta Gamma Delta");
            if (picture)
                instance.Set(P.Picture, PictureControlTests.Png(16, 16, [.. Enumerable.Repeat(0xFFFF0000u, 256)]));
            var button = new RDFormsToggleButton(instance);
            var (window, _) = ControlHost.Show((button, new Rect(0, 0, 70, 90)));
            TextBlock Caption()
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                return button.GetVisualDescendants().OfType<TextBlock>().Single();
            }
            var made = Caption().TextLayout.TextLines.Count;
            instance.Set(P.WordWrap, false);
            var unwrapped = Caption().TextLayout.TextLines.Count;
            instance.Set(P.WordWrap, true);
            var again = Caption().TextLayout.TextLines.Count;
            var alignment = Caption().TextAlignment;
            window.Close();
            return (made, unwrapped, again, alignment);
        });

        Assert.IsGreaterThan(1, made);
        Assert.AreEqual(1, unwrapped);
        Assert.AreEqual(made, again);
        Assert.AreEqual(global::Avalonia.Media.TextAlignment.Center, alignment);
    }

    [TestMethod]
    public void ATransparentButton_PaintsNoBackground_WhateverItsBackColor_ExceptWhileDown()
    {
        var (transparent, recoloured, down, opaque) = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1")
                .Set(P.BackColor, FormColor.FromRgb(255, 0, 0)).Set(P.BackStyle, BackStyle.Transparent);
            var button = new RDFormsToggleButton(instance);
            var (window, _) = ControlHost.Show(button);
            Color Drawn()
            {
                Dispatcher.UIThread.RunJobs();
                var presenter = button.GetVisualDescendants().OfType<ContentPresenter>().First(p => p.Name == "PART_ContentPresenter");
                return ((ISolidColorBrush)presenter.Background!).Color;
            }
            var transparent = Drawn();
            instance.Set(P.BackColor, FormColor.FromRgb(0, 255, 0));
            var recoloured = Drawn();
            instance.Set(P.TriStateValue, true);
            var down = Drawn();
            instance.Set(P.TriStateValue, false).Set(P.BackStyle, BackStyle.Opaque);
            var opaque = Drawn();
            window.Close();
            return (transparent, recoloured, down, opaque);
        });

        Assert.AreEqual(Colors.Transparent, transparent);
        Assert.AreEqual(Colors.Transparent, recoloured);
        Assert.AreNotEqual(Colors.Transparent, down);
        Assert.AreEqual(Color.FromRgb(0, 255, 0), opaque);
    }

    [TestMethod]
    public void TheFactory_MakesAToggleButtonsView()
    {
        var made = UI.Run(() => RDFormsControls.Create(new ComponentInstance(ComponentClasses.ToggleButton, "ToggleButton1")));

        Assert.IsInstanceOfType<RDFormsToggleButton>(made);
    }
}
