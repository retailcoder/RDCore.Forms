using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using ModelTextAlignment = RDCore.Forms.Model.TextAlignment;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// MSForms' members of the buttons and of an Image, on RDForms' controls.
[TestClass]
public sealed class ButtonMemberTests
{
    private static ComponentInstance New(string className) => new(ComponentClasses.All.Single(c => c.ClassName == className), className + "1");

    private static Control Make(ComponentInstance instance) => RDFormsControls.Create(instance)!;

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Window window, Point at)
    {
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static (double Left, double Top, double Width, double Height) Extent(ComponentInstance instance) =>
        (instance.Get(P.Left), instance.Get(P.Top), instance.Get(P.Width), instance.Get(P.Height));

    [TestMethod]
    [DataRow("CommandButton")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    public void AutoSize_FitsTheCaptionAProgramSets_AndNotTheOneItLoadsWith_KeepingItsCorner(string className)
    {
        var (loaded, small, wide, whole, kept) = UI.Run(() =>
        {
            var instance = New(className).Set(P.AutoSize, true).Set(P.WordWrap, false).Set(P.Caption, "Go");
            var (window, _) = ControlHost.Show((Make(instance), new Rect(10, 5, 200, 60)));
            var loaded = Extent(instance);
            instance.Set(P.Caption, "Stop");
            var small = Extent(instance);
            instance.Set(P.Caption, "Alpha Beta Gamma Delta");
            Settle(window);
            var wide = Extent(instance);
            var caption = window.GetVisualDescendants().OfType<TextBlock>().Single();
            var whole = caption.TextLayout.TextLines.Count == 1 && caption.Bounds.Width >= caption.TextLayout.Width;
            instance.Set(P.AutoSize, false).Set(P.Caption, "Go");
            var kept = Extent(instance);
            window.Close();
            return (loaded, small, wide, whole, kept);
        });

        Assert.AreEqual((10d, 5d, 200d, 60d), loaded);
        Assert.AreEqual((10d, 5d), (small.Left, small.Top));
        Assert.IsLessThan(loaded.Width, small.Width);
        Assert.IsLessThan(loaded.Height, small.Height);
        Assert.IsGreaterThan(small.Width, wide.Width);
        Assert.AreEqual(small.Height, wide.Height);
        Assert.IsTrue(whole);
        Assert.AreEqual(wide, kept);
    }

    [TestMethod]
    [DataRow("CommandButton")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    public void AutoSizeWithWordWrap_KeepsTheWidth_AndGrowsDownToTheLines(string className)
    {
        var (one, more, lines, room) = UI.Run(() =>
        {
            var instance = New(className).Set(P.WordWrap, true).Set(P.AutoSize, true);
            var control = Make(instance);
            var (window, _) = ControlHost.Show((control, new Rect(10, 5, 80, 60)));
            instance.Set(P.Caption, "Go");
            var one = Extent(instance);
            instance.Set(P.Caption, "Alpha Beta Gamma Delta Epsilon");
            Settle(window);
            var caption = control.GetVisualDescendants().OfType<TextBlock>().Single();
            var result = (one, Extent(instance), caption.TextLayout.TextLines.Count, control.Bounds.Height - caption.TextLayout.Height);
            window.Close();
            return result;
        });

        Assert.AreEqual(80d, one.Width);
        Assert.AreEqual(80d, more.Width);
        Assert.IsGreaterThan(one.Height, more.Height);
        Assert.IsGreaterThan(1, lines);
        Assert.IsGreaterThanOrEqualTo(-1d, room);
    }

    // The picture is 16 pixels: beside the caption it adds its width and the pixel between, and above it its height.
    [TestMethod]
    public void AutoSize_FitsAToggleButtonsPictureToo()
    {
        var (plain, beside, above) = UI.Run(() =>
        {
            var instance = New("ToggleButton").Set(P.WordWrap, false).Set(P.Caption, "Alpha Beta").Set(P.PicturePosition, PicturePosition.LeftCenter);
            var (window, _) = ControlHost.Show(Make(instance));
            instance.Set(P.AutoSize, true);
            var plain = Extent(instance);
            instance.Set(P.Picture, PictureControlTests.Png(16, 40, [.. Enumerable.Repeat(0xFFFF0000u, 640)]));
            var beside = Extent(instance);
            instance.Set(P.PicturePosition, PicturePosition.AboveCenter);
            var above = Extent(instance);
            window.Close();
            return (plain, beside, above);
        });

        Assert.AreEqual((plain.Width + 17, 48d), (beside.Width, beside.Height));
        Assert.AreEqual((plain.Width, plain.Height + 41), (above.Width, above.Height));
    }

    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    public void Alignment_PutsTheCaptionOnItsSide(string className)
    {
        var (left, center, right) = UI.Run(() =>
        {
            var instance = New(className).Set(P.Caption, "Go").Set(P.Alignment, ModelTextAlignment.LeftJustify);
            var control = Make(instance);
            var (window, _) = ControlHost.Show((control, new Rect(0, 0, 200, 30)));
            double Caption()
            {
                Settle(window);
                var caption = control.GetVisualDescendants().OfType<TextBlock>().Single();
                return caption.TranslatePoint(new Point(caption.TextLayout.HitTestTextPosition(0).X, 0), control)!.Value.X;
            }
            var left = Caption();
            instance.Set(P.Alignment, ModelTextAlignment.Center);
            var center = Caption();
            instance.Set(P.Alignment, ModelTextAlignment.RightJustify);
            var right = Caption();
            window.Close();
            return (left, center, right);
        });

        Assert.IsLessThan(60, left);
        Assert.IsTrue(center is > 80 and < 120, $"{center}");
        Assert.IsGreaterThan(170, right);
    }

    [TestMethod]
    [DataRow("CommandButton", ButtonStyle.Standard)]
    [DataRow("CommandButton", ButtonStyle.Graphical)]
    [DataRow("CheckBox", ButtonStyle.Graphical)]
    [DataRow("OptionButton", ButtonStyle.Standard)]
    public void ATransparentButton_ShowsWhatIsBehindIt(string className, ButtonStyle style)
    {
        var (opaque, transparent) = UI.Run(() =>
        {
            var instance = New(className).Set(P.ButtonStyle, style).Set(P.BackColor, FormColor.FromRgb(255, 255, 0));
            var (window, _) = ControlHost.Show((Make(instance), new Rect(10, 10, 100, 40)));
            window.Background = Brushes.Red;
            Color Drawn()
            {
                Settle(window);
                return PictureControlTests.PixelsAt(window, new PixelPoint(100, 40)).Single();
            }
            var opaque = Drawn();
            instance.Set(P.BackStyle, BackStyle.Transparent);
            var transparent = Drawn();
            window.Close();
            return (opaque, transparent);
        });

        Assert.AreNotEqual(Colors.Red, opaque);
        Assert.AreEqual(Colors.Red, transparent);
    }

    [TestMethod]
    public void ACommandButtonsForeColor_IsItsCaptionsColour()
    {
        var (made, set) = UI.Run(() =>
        {
            var instance = New("CommandButton").Set(P.Caption, "Go");
            var control = (RDFormsCommandButton)Make(instance);
            var (window, _) = ControlHost.Show(control);
            Color Drawn() => ((ISolidColorBrush)control.GetVisualDescendants().OfType<TextBlock>().Single().Foreground!).Color;
            var made = Drawn();
            instance.Set(P.ForeColor, FormColor.FromRgb(255, 0, 0));
            var set = Drawn();
            window.Close();
            return (made, set);
        });

        Assert.AreEqual(FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonText)), made);
        Assert.AreEqual(Colors.Red, set);
    }

    [TestMethod]
    [DataRow(true, "CommandButton1")]
    [DataRow(false, "TextBox1")]
    public void AClickOnACommandButton_MovesTheFocus_WhereTakeFocusOnClickIsTrue(bool takes, string expected)
    {
        var (focused, raised, tabbed) = UI.Run(() =>
        {
            var text = New("TextBox").Set(P.TabIndex, (short)0);
            var button = New("CommandButton").Set(P.TabIndex, (short)1).Set(P.TakeFocusOnClick, takes);
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 300d).Set(P.Height, 200d);
            foreach (var (control, top) in new[] { (text, 10d), (button, 60d) })
                control.Set(P.Left, 10d).Set(P.Top, top).Set(P.Width, 100d).Set(P.Height, 30d).SetContainer(root);
            var window = new RDFormsFormWindow(new FormDefinition(root));
            var sink = new RecordingSink();
            RDFormsControl.SetEventSink(window, sink);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            string? Focused() => window.FocusManager?.GetFocusedElement() is Visual visual
                ? visual.GetSelfAndVisualAncestors().OfType<Control>().Select(RDFormsControl.GetInstance).FirstOrDefault(c => c is not null)?.Name : null;
            sink.Raised.Clear();
            Click(window, new Point(40, 75));
            var focused = Focused();
            var raised = sink.WithoutMoves;
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            var tabbed = Focused();
            RDFormsControl.SetEventSink(window, null);
            window.Close();
            return (focused, raised, tabbed);
        });

        Assert.AreEqual(expected, focused);
        CollectionAssert.Contains(raised, "CommandButton1.Click");
        Assert.AreEqual(takes, raised.Any(e => e.StartsWith("TextBox1.")), string.Join(", ", raised));
        Assert.AreEqual(takes ? "TextBox1" : "CommandButton1", tabbed);
    }

    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    public void ALockedCheckBoxOrOptionButton_KeepsItsValueThroughAClickAndTheFocus_AndCodeChangesIt(string className)
    {
        var (clicked, focused, raised, coded) = UI.Run(() =>
        {
            var instance = New(className).Set(P.Locked, true);
            var control = Make(instance);
            var (window, sink) = ControlHost.Show(control);
            object? Value() => instance.GetBoxed(instance.Class.Property("Value")!);
            Click(window, new Point(20, 20));
            var clicked = Value();
            window.FocusManager!.Focus(null);
            control.Focus(NavigationMethod.Tab);
            var focused = Value();
            var raised = sink.WithoutMoves;
            instance.TrySet(instance.Class.Property("Value")!, true);
            var coded = Value();
            window.Close();
            return (clicked, focused, raised, coded);
        });

        Assert.AreEqual(false, clicked);
        Assert.AreEqual(false, focused);
        Assert.IsTrue(raised.Any(e => e.Contains(".MouseDown")));
        Assert.IsFalse(raised.Any(e => e.EndsWith(".Changed")), string.Join(", ", raised));
        Assert.AreEqual(true, coded);
    }

    [TestMethod]
    [DataRow(Appearance.Flat, RDFormsEdgeStyle.Single)]
    [DataRow(Appearance.ThreeD, RDFormsEdgeStyle.Sunken)]
    [DataRow(Appearance.Raised, RDFormsEdgeStyle.Raised)]
    [DataRow(Appearance.Etched, RDFormsEdgeStyle.Etched)]
    [DataRow(Appearance.Bump, RDFormsEdgeStyle.Bump)]
    public void AnImage_DrawsTheEdgeOfItsAppearance(Appearance appearance, RDFormsEdgeStyle expected)
    {
        var edge = UI.Run(() => ((RDFormsImage)Make(New("Image").Set(P.BorderStyle, BorderStyle.FixedSingle).Set(P.Appearance, appearance))).Edge);

        Assert.AreEqual(expected, edge);
    }

    [TestMethod]
    public void AnImage_PaintsItsBackColorWhereItIsOpaque_AndItsBorderColorOnAFlatBorder()
    {
        var (inside, border, transparent) = UI.Run(() =>
        {
            var instance = New("Image").Set(P.BorderStyle, BorderStyle.FixedSingle).Set(P.Appearance, Appearance.Flat)
                .Set(P.BackColor, FormColor.FromRgb(0, 255, 0)).Set(P.BorderColor, FormColor.FromRgb(0, 0, 255)).Set(P.BackStyle, BackStyle.Opaque);
            var (window, _) = ControlHost.Show((Make(instance), new Rect(10, 10, 60, 40)));
            window.Background = Brushes.Red;
            Settle(window);
            var drawn = PictureControlTests.PixelsAt(window, new PixelPoint(30, 30), new PixelPoint(10, 30));
            instance.Set(P.BackStyle, BackStyle.Transparent);
            Settle(window);
            var transparent = PictureControlTests.PixelsAt(window, new PixelPoint(30, 30)).Single();
            window.Close();
            return (drawn[0], drawn[1], transparent);
        });

        Assert.AreEqual(Color.FromRgb(0, 255, 0), inside);
        Assert.AreEqual(Color.FromRgb(0, 0, 255), border);
        Assert.AreEqual(Colors.Red, transparent);
    }

    [TestMethod]
    public void AnImageWithoutAutoSize_KeepsItsSize_UntilAutoSizeIsSet()
    {
        var (kept, fitted) = UI.Run(() =>
        {
            var instance = New("Image").Set(P.AutoSize, false);
            var (window, _) = ControlHost.Show((Make(instance), new Rect(10, 10, 60, 40)));
            instance.Set(P.Picture, PictureControlTests.Png(16, 12, [.. Enumerable.Repeat(0xFFFF0000u, 192)]));
            var kept = Extent(instance);
            instance.Set(P.AutoSize, true);
            var fitted = Extent(instance);
            window.Close();
            return (kept, fitted);
        });

        Assert.AreEqual((10d, 10d, 60d, 40d), kept);
        Assert.AreEqual((10d, 10d, 16d, 12d), fitted);
    }

    // Microsoft's documentation of BorderStyle and SpecialEffect: one other than 0 makes the other 0.
    [TestMethod]
    public void OnAUserForm_ABorderStyleAndASpecialEffect_ExcludeEachOther()
    {
        var answers = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "UserForm1") { IsOnUserForm = true };
            root.Set(P.Width, 200d).Set(P.Height, 100d);
            var form = new FormDefinition(root);
            var window = new RDFormsFormWindow(form);
            window.Show();
            var image = form.AddControl(ComponentClasses.Image, "Image1");
            var (border, effect) = (FormsPortMap.MSForms.HostedMemberOf("Image", "BorderStyle")!, FormsPortMap.MSForms.HostedMemberOf("Image", "SpecialEffect")!);
            var answers = new List<(int Border, int Effect)>();
            void Read() => answers.Add((window.Invoke(image, border, []).AsLong(), window.Invoke(image, effect, []).AsLong()));
            void Let(MethodDefinition member, int value)
            {
                window.Assign(image, member, [], FormValue.FromLong(value));
                Read();
            }
            Read();
            Let(effect, 3);
            Let(border, 1);
            Let(effect, 6);
            Let(effect, 0);
            Assert.AreEqual(380, Assert.ThrowsExactly<FormErrorException>(() => Let(effect, 4)).Error.Number);
            window.Close();
            return answers;
        });

        CollectionAssert.AreEqual(new[] { (1, 0), (0, 3), (1, 0), (0, 6), (0, 0) }, answers);
    }

    [TestMethod]
    [DataRow("Image", true)]
    [DataRow("CommandButton", false)]
    public void ARaisedAppearance_IsForAClassThatDrawsIt(string className, bool taken)
    {
        var instance = New(className);
        void Assign() => RunTime.Assign(instance, P.Appearance, Appearance.Raised);
        if (taken)
            Assign();
        else
            Assert.AreEqual(380, Assert.ThrowsExactly<FormErrorException>(Assign).Error.Number);

        Assert.AreEqual(taken ? Appearance.Raised : Appearance.ThreeD, instance.Get(P.Appearance));
    }
}
