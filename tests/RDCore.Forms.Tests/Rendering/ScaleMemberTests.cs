using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// TextWidth, TextHeight, ScaleX and ScaleY, as a program's code reaches them on the form's window: by name, on the component's class. A name
// the class does not have is error 438, as the host answers it. The font is the Inter the application carries, and no test pins its widths.
[TestClass]
public sealed class ScaleMemberTests
{
    private const int User = 0, Twips = 1, Points = 2, Pixels = 3, Characters = 4, Inches = 5, Millimeters = 6, Centimeters = 7, Himetric = 8;

    private static readonly FormFont Inter = FormFont.Default with { Name = "fonts:Inter#Inter" };

    // A form of 320 by 240 pixels inside, or a PictureBox with no border of that inside on it, in a window that is not shown, as in Form_Load.
    private sealed class Program
    {
        public Program(bool onAPictureBox = false, Action<ComponentInstance>? scale = null)
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var box = new ComponentInstance(ComponentClasses.PictureBox, "Picture1").Set(P.BorderStyle, BorderStyle.None).Set(P.Width, 320d)
                .Set(P.Height, 240d);
            box.SetContainer(root);
            Component = onAPictureBox ? box : root;
            Component.Set(P.Font, Inter);
            scale?.Invoke(Component);
            Window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        }

        public RDFormsFormWindow Window { get; }

        public ComponentInstance Component { get; }

        public FormValue Call(string member, params FormValue?[] arguments) => Window.Invoke(Component,
            Component.Class.Method(member) ?? throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod), arguments);

        public float Measure(string member, string text) => Call(member, FormValue.FromString(text)).AsSingle();

        public float Scale(string member, double length, int? from = null, int? to = null) =>
            Call(member, FormValue.FromSingle((float)length), Number(from), Number(to)).AsSingle();

        private static FormValue? Number(int? scale) => scale is { } number ? FormValue.FromLong(number) : null;
    }

    // A user scale over 320 by 240 pixels, from 50 at its left, and from its bottom up: 150 twips across, 300 down.
    private static void UserScale(ComponentInstance component) =>
        component.Set(P.ScaleMode, ScaleMode.User).Set(P.ScaleLeft, 50d).Set(P.ScaleTop, 12d).Set(P.ScaleWidth, 32d).Set(P.ScaleHeight, -12d);

    // Me.TextWidth("x"), Picture1.TextHeight("x"), once the form is shown.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AText_IsAsWideAsItsLongestLine_AndAsHighAsItsLines(bool onAPictureBox)
    {
        var (empty, one, three, lines, line, noLine, two) = UI.Run(() =>
        {
            var program = new Program(onAPictureBox);
            program.Window.Show();
            Dispatcher.UIThread.RunJobs();
            var measured = (program.Measure("TextWidth", ""), program.Measure("TextWidth", "x"), program.Measure("TextWidth", "xxx"),
                program.Measure("TextWidth", "x\r\nxxx\r\nxx"), program.Measure("TextHeight", "x"), program.Measure("TextHeight", ""),
                program.Measure("TextHeight", "x\r\nx"));
            program.Window.Close();
            return measured;
        });

        Assert.AreEqual(0f, empty);
        Assert.IsGreaterThan(0f, one);
        Assert.AreEqual(3 * one, three);
        Assert.AreEqual(three, lines);
        Assert.IsGreaterThan(0f, line);
        Assert.AreEqual(line, noLine);
        Assert.AreEqual(2 * line, two);
    }

    [TestMethod]
    public void ATextsSize_IsInTheFontTheFormHasAtTheCall()
    {
        var (width, height, widthAfter, heightAfter) = UI.Run(() =>
        {
            var program = new Program();
            var (width, height) = (program.Measure("TextWidth", "Hello"), program.Measure("TextHeight", "Hello"));
            program.Component.Set(P.Font, Inter with { Size = 24 });
            return (width, height, program.Measure("TextWidth", "Hello"), program.Measure("TextHeight", "Hello"));
        });

        Assert.IsGreaterThan(width, widthAfter);
        Assert.IsGreaterThan(height, heightAfter);
    }

    // Pixels where the scale was never set, then twips, then the user scale, whose direction gives a size no sign.
    [TestMethod]
    public void ATextsSize_IsInTheFormsScale()
    {
        var (twips, pixels, user) = UI.Run(() =>
        {
            var program = new Program();
            (float, float) Size() => (program.Measure("TextWidth", "Hello"), program.Measure("TextHeight", "Hello"));
            var pixels = Size();
            program.Component.Set(P.ScaleMode, ScaleMode.Twip);
            var twips = Size();
            UserScale(program.Component);
            return (twips, pixels, Size());
        });

        Assert.AreEqual((15 * pixels.Item1, 15 * pixels.Item2), twips);
        Assert.AreEqual(twips.Item1 / 150, user.Item1, 0.001f);
        Assert.AreEqual(twips.Item2 / 300, user.Item2, 0.001f);
    }

    [TestMethod]
    [DataRow("ScaleX", 1440d, Twips, Pixels, 96d)]
    [DataRow("ScaleY", 1d, Pixels, Twips, 15d)]
    [DataRow("ScaleX", 100d, Twips, Pixels, 100 / 15d, DisplayName = "A result keeps its part of a pixel")]
    [DataRow("ScaleX", -2d, Points, Twips, -40d)]
    [DataRow("ScaleX", 1d, Characters, Twips, 120d)]
    [DataRow("ScaleY", 1d, Characters, Twips, 240d)]
    [DataRow("ScaleX", 1d, Inches, Millimeters, 25.4d)]
    [DataRow("ScaleY", 2.54d, Centimeters, Inches, 1d)]
    [DataRow("ScaleX", 2540d, Himetric, Twips, 1440d)]
    [DataRow("ScaleY", 1d, Pixels, Himetric, 2540 / 96d)]
    public void ALength_IsConvertedFromOneUnitToAnother(string member, double length, int from, int to, double expected)
    {
        var (form, box) = UI.Run(() => (new Program().Scale(member, length, from, to), new Program(onAPictureBox: true).Scale(member, length, from, to)));

        Assert.AreEqual(expected, form, 0.0001);
        Assert.AreEqual(expected, box, 0.0001);
    }

    // ScaleX(2540), ScaleX(2540, , vbTwips) and ScaleX(30, vbTwips), on a form in pixels.
    [TestMethod]
    public void AScaleLeftOut_IsHimetricToConvertFrom_AndTheFormsOwnToConvertTo()
    {
        var (neither, noFrom, noTo) = UI.Run(() =>
        {
            var program = new Program(scale: component => component.Set(P.ScaleMode, ScaleMode.Pixel));
            return (program.Scale("ScaleX", 2540), program.Scale("ScaleX", 2540, to: Twips), program.Scale("ScaleX", 30, from: Twips));
        });

        Assert.AreEqual(96f, neither, 0.0001f);
        Assert.AreEqual(1440f, noFrom, 0.0001f);
        Assert.AreEqual(2f, noTo, 0.0001f);
    }

    // Neither ScaleLeft nor the direction of the scale counts.
    [TestMethod]
    public void AUserScale_ConvertsALength_ByItsUnitAlone()
    {
        var (across, down, back) = UI.Run(() =>
        {
            var program = new Program(scale: UserScale);
            return (program.Scale("ScaleX", 10, User, Twips), program.Scale("ScaleY", 10, User, Twips), program.Scale("ScaleY", 3000, Twips, User));
        });

        Assert.AreEqual(1500f, across, 0.001f);
        Assert.AreEqual(3000f, down, 0.001f);
        Assert.AreEqual(10f, back, 0.001f);
    }

    [TestMethod]
    public void WhatIsNoScaleNoTextOrNoSingle_IsRefused()
    {
        var errors = UI.Run(() =>
        {
            var program = new Program();
            var one = FormValue.FromSingle(1);
            var twips = FormValue.FromInteger(Twips);
            string Error(string what, string member, params FormValue?[] arguments)
            {
                try
                {
                    return $"{what}: {program.Call(member, arguments)}";
                }
                catch (FormErrorException e)
                {
                    return $"{what}: {e.Error.Number}";
                }
            }

            return new[]
            {
                Error("from 9", "ScaleX", one, FormValue.FromInteger(9), twips),
                Error("to 10", "ScaleY", one, twips, FormValue.FromInteger(10)),
                Error("from -1", "ScaleX", one, FormValue.FromInteger(-1), twips),
                Error("from x", "ScaleX", one, FormValue.FromString("x"), twips),
                Error("to Null", "ScaleX", one, twips, FormValue.Null),
                Error("from 40000", "ScaleX", one, FormValue.FromLong(40000), twips),
                Error("past a Single", "ScaleX", FormValue.FromSingle(3E+38f), FormValue.FromInteger(Inches), twips),
                Error("no length", "ScaleX"),
                Error("four arguments", "ScaleY", one, twips, twips, twips),
                Error("a Null text", "TextWidth", FormValue.Null),
                Error("no text", "TextHeight"),
            };
        });

        Assert.AreEqual("from 9: 5, to 10: 5, from -1: 5, from x: 13, to Null: 94, from 40000: 6, past a Single: 6, no length: 449, "
            + "four arguments: 450, a Null text: 94, no text: 449", string.Join(", ", errors));
    }
}
