using RDCore.Forms.Drawing;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// A form VB6FormReader read is in twips where it states no ScaleMode, until it is ported: written as a document, and read back.
[TestClass]
public sealed class VB6FormUnitTests
{
    private static FormDefinition VB6Form() => VB6FormReader.Read(string.Join("\r\n",
    [
        "VERSION 5.00",
        "Begin VB.Form Form1 ",
        "   ClientHeight    =   3600",
        "   ClientWidth     =   4800",
        "   ScaleHeight     =   3600",
        "   ScaleWidth      =   4800",
        "   Begin VB.Frame Frame1 ",
        "      Height          =   900",
        "      Left            =   2400",
        "      Top             =   2250",
        "      Width           =   1500",
        "      Begin VB.PictureBox Picture1 ",
        "         Height          =   300",
        "         Left            =   150",
        "         Top             =   150",
        "         Width           =   300",
        "      End",
        "      Begin VB.Line Line2 ",
        "         X1              =   150",
        "         X2              =   450",
        "         Y1              =   300",
        "         Y2              =   610",
        "      End",
        "   End",
        "   Begin VB.Line Line1 ",
        "      X1              =   150",
        "      X2              =   450",
        "      Y1              =   300",
        "      Y2              =   600",
        "   End",
        "End",
        "Attribute VB_Name = \"Form1\"",
        "",
    ])).Form!;

    private static (double, double, double, double) Ends(FormDefinition form, string line) =>
        (form.Find(line)!.Get(P.X1), form.Find(line)!.Get(P.Y1), form.Find(line)!.Get(P.X2), form.Find(line)!.Get(P.Y2));

    // What the form's code finds of a unit nobody states: a PictureBox added at run time, and a Frame's scale.
    private static (ScaleMode Added, DrawingScale InAFrame) Unstated(FormDefinition form) =>
        (form.AddControl(ComponentClasses.PictureBox, "Added").Get(P.ScaleMode), DrawingScale.Of(form.Find("Frame1")));

    // A host builds a definition of its own around the root it is given, and each form of a program is a copy.
    [TestMethod]
    public void TheFormsUnit_IsItsRoots_AndSurvivesACopyAndAnotherDefinition()
    {
        Assert.AreEqual((ScaleMode.Twip, DrawingScale.Twips), Unstated(new FormDefinition(VB6Form().Copy().Root)));
    }

    [TestMethod]
    public void AFormOfRDForms_IsInPixels_WhereItStatesNoScaleMode()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        new ComponentInstance(ComponentClasses.Frame, "Frame1").SetContainer(root);

        Assert.AreEqual((ScaleMode.Pixel, new DrawingScale(15, 15, 0, 0)), Unstated(new FormDefinition(root)));
        Assert.AreEqual(ScaleMode.Pixel, root.Get(P.ScaleMode));
    }

    // A form with no designer text of its own is read from two lines, and is a VB6 form as any other.
    [TestMethod]
    public void AFormReadFromNoMoreThanItsName_IsInTwips()
    {
        var root = VB6FormReader.Read("Begin VB.Form Form1\r\nEnd\r\n").Form!.Root;

        Assert.AreEqual("Form1", root.Name);
        Assert.AreEqual(ScaleMode.Twip, root.Get(P.ScaleMode));
        Assert.AreEqual(ScaleMode.Twip, new FormDefinition(root).AddControl(ComponentClasses.PictureBox, "Added").Get(P.ScaleMode));
    }

    // The document states the twips that the VB6 file left out, so the ported code that draws in them stands. A Frame has no ScaleMode to
    // state them: the ends of its Line are written in pixels. The form written keeps its twips.
    [TestMethod]
    public void AVB6FormWritten_StatesItsTwips_AndALineInAFrame_IsInPixels()
    {
        var form = VB6Form();

        var ported = FormXaml.Read(FormXaml.Write(form)).Form!;

        Assert.IsTrue(ported.Root.IsSet(P.ScaleMode) && ported.Find("Picture1")!.IsSet(P.ScaleMode));
        Assert.AreEqual((ScaleMode.Twip, ScaleMode.Twip), (ported.Root.Get(P.ScaleMode), ported.Find("Picture1")!.Get(P.ScaleMode)));
        Assert.AreEqual((150d, 300d, 450d, 600d), Ends(ported, "Line1"));
        Assert.AreEqual((10d, 20d, 30d, 610 / 15d), Ends(ported, "Line2"));
        Assert.AreEqual((ScaleMode.Pixel, new DrawingScale(15, 15, 0, 0)), Unstated(ported));
        Assert.AreEqual((150d, 300d, 450d, 610d), Ends(form, "Line2"));
    }
}
