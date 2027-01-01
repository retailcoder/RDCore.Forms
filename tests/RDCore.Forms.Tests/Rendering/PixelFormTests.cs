using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The lengths a program reads agree with each other at a known click: in pixels on a form of RDForms, and in twips on a VB6 form that is
// not ported.
[TestClass]
public sealed class PixelFormTests
{
    private static ComponentInstance Add(ComponentInstance container, ComponentClass type, string name, double left, double top,
        double width, double height)
    {
        var component = new ComponentInstance(type, name).Set(P.Left, left).Set(P.Top, top).Set(P.Width, width).Set(P.Height, height);
        component.SetContainer(container);
        return component;
    }

    private static ComponentInstance AddLine(ComponentInstance container, string name, double x1, double y1, double x2, double y2)
    {
        var line = new ComponentInstance(ComponentClasses.Line, name).Set(P.X1, x1).Set(P.Y1, y1).Set(P.X2, x2).Set(P.Y2, y2);
        line.SetContainer(container);
        return line;
    }

    // The X and Y of the MouseDown each click raises, as "Command1 20, 15", on a window shown with the form. Read is asked before it closes.
    private static (List<string> Clicks, T Read) Click<T>(FormDefinition form, Func<RDFormsFormWindow, T> read, params Point[] points) => UI.Run(() =>
    {
        List<string> clicks = [];
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, new RecordingSink
        {
            Handler = (source, raised, arguments) =>
            {
                if (ReferenceEquals(raised, Events.MouseDown))
                    clicks.Add(FormattableString.Invariant($"{source.Name} {arguments[2].AsSingle():G7}, {arguments[3].AsSingle():G7}"));
            },
        });
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        foreach (var point in points)
        {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }
        var result = read(window);
        window.Close();
        return (clicks, result);
    });

    [TestMethod]
    public void OnAFormOfRDForms_EveryLengthIsInPixels_AtAClick()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        Add(root, ComponentClasses.CommandButton, "Command1", 40, 30, 100, 50);
        // Its 3D border is two pixels wide, and its scale starts inside it.
        var box = Add(root, ComponentClasses.PictureBox, "Picture1", 10, 150, 80, 60);
        var frame = Add(root, ComponentClasses.Frame, "Frame1", 160, 150, 100, 60);
        var line = AddLine(root, "Line1", 200, 100, 300, 100);
        var inFrame = AddLine(frame, "Line2", 10, 20, 30, 40);

        var (clicks, read) = Click(new FormDefinition(root), window => (
            Width: window.ExtentOf(P.Width, CodeUnit.Pixel), ScaleWidth: root.Get(P.ScaleWidth), BoxWidth: box.Get(P.ScaleWidth),
            Line: ((RDFormsLine)window.View.ControlOf(line)!).Start / 15, InFrame: ((RDFormsLine)window.View.ControlOf(inFrame)!).End / 15),
            new Point(60, 45), new Point(200, 100), new Point(17, 158));

        Expect.Lines(["Command1 20, 15", "Form1 200, 100", "Picture1 5, 6"], clicks);
        Assert.AreEqual((320d, 320d, 76d), (read.Width, read.ScaleWidth, read.BoxWidth));
        Assert.AreEqual(new Point(200, 100), read.Line);
        Assert.AreEqual(new Point(30, 40), read.InFrame);
    }

    // The form's ScaleMode is the form's and the PictureBox's own is its own: another control has pixels whatever they are.
    [TestMethod]
    [DataRow(ScaleMode.Twip, "Picture1 75, 90")]
    [DataRow(ScaleMode.Pixel, "Picture1 5, 6")]
    [DataRow(ScaleMode.User, "Picture1 11, 12")]
    public void APictureBoxsMouse_IsInTheScaleItStates(ScaleMode mode, string expected)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d).Set(P.ScaleMode, ScaleMode.Twip);
        Add(root, ComponentClasses.CommandButton, "Command1", 40, 30, 100, 50);
        var box = Add(root, ComponentClasses.PictureBox, "Picture1", 10, 150, 80, 60).Set(P.BorderStyle, BorderStyle.None).Set(P.ScaleMode, mode);
        // Two units a pixel across from 1, and down from 0.
        if (mode == ScaleMode.User)
            box.Set(P.ScaleLeft, 1d).Set(P.ScaleWidth, 160d).Set(P.ScaleHeight, 120d);

        var (clicks, _) = Click(new FormDefinition(root), _ => 0, new Point(60, 45), new Point(15, 156));

        Expect.Lines(["Command1 20, 15", expected], clicks);
    }

    // A document of version 1 states no unit for a control's X and Y: they are pixels in it too, in a form whose own are twips.
    [TestMethod]
    public void InAVersion1Document_AControlsMouse_IsInPixels()
    {
        var form = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"1\" Name=\"Form1\" Width=\"320\" Height=\"240\">"
            + "<CommandButton Name=\"Command1\" Left=\"40\" Top=\"30\" Width=\"100\" Height=\"50\" /></Form>").Form!;

        var (clicks, _) = Click(form, _ => 0, new Point(60, 45), new Point(200, 100));

        Expect.Lines(["Command1 20, 15", "Form1 3000, 1500"], clicks);
    }

    // X and Y of pixel (61, 31) of each control's client area, as measured with VB6: a form and a PictureBox have their own scale, never their
    // container's, and a control with no scale has twips on every form.
    [TestMethod]
    [DataRow("", "", "915, 465", "8550, 1500", DisplayName = "all in twips")]
    [DataRow("", Pixels, "61, 31", "8550, 1500", DisplayName = "a PictureBox in pixels")]
    [DataRow("", UserScale, "20.33333, 10.33333", "8550, 1500", DisplayName = "a PictureBox in a scale of its own")]
    [DataRow(Pixels, "", "915, 465", "570, 100", DisplayName = "a form in pixels")]
    [DataRow(UserScale, "", "915, 465", "95, 25", DisplayName = "a form in a scale of its own")]
    public void OnAVB6FormNotPorted_TheMouse_IsInTheControlsOwnScale_OrInTwips(string formScale, string boxScale, string onTheBox, string onTheForm)
    {
        var form = VB6FormReader.Read($"""
            VERSION 5.00
            Begin VB.Form Form1 
               ClientHeight    =   3000
               ClientWidth     =   9000
               {formScale}
               Begin VB.PictureBox Picture1 
                  Height          =   2310
                  Left            =   0
                  {boxScale}
                  Top             =   0
                  Width           =   4560
               End
               Begin VB.TextBox Text1 
                  BorderStyle     =   0  'None
                  Height          =   750
                  Left            =   4800
                  Top             =   0
                  Width           =   1500
               End
               Begin VB.Label Label1 
                  Height          =   750
                  Left            =   6600
                  Top             =   0
                  Width           =   1500
               End
            End
            Attribute VB_Name = "Form1"
            """).Form!;

        // The PictureBox's inside is 300 by 150 pixels, within a border of 2.
        var (clicks, _) = Click(form, _ => 0, new Point(63, 33), new Point(381, 31), new Point(501, 31), new Point(570, 100));

        Expect.Lines([$"Picture1 {onTheBox}", "Text1 915, 465", "Label1 915, 465", $"Form1 {onTheForm}"], clicks);
    }

    private const string Pixels = "ScaleMode       =   3  'Pixel";

    private const string UserScale = "ScaleHeight = 50\r\nScaleLeft = 0\r\nScaleMode = 0  'User\r\nScaleTop = 0\r\nScaleWidth = 100";

    [TestMethod]
    public void OnAVB6FormNotPorted_ALineInAFrame_IsInTwips()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1") { Format = FormFormat.VB6 }.Set(P.Width, 320d).Set(P.Height, 240d);
        var line = AddLine(Add(root, ComponentClasses.Frame, "Frame1", 160, 150, 100, 60), "Line1", 150, 300, 450, 600);

        var (_, end) = Click(new FormDefinition(root), window => ((RDFormsLine)window.View.ControlOf(line)!).End);

        Assert.AreEqual(new Point(450, 600), end);
    }
}
