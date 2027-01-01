using System.Runtime.InteropServices;
using Avalonia.Headless;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Import.MSForms;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using RDCore.SDK.Forms;
using RDCore.SDK.Workspace.Forms;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A ported form looks the same in the format 2026.1 as in the one before it.
[TestClass]
public sealed class PortedPictureTests
{
    private static string Fixture(params string[] path) => Path.Combine([AppContext.BaseDirectory, "Import", .. path]);

    private static (byte[] Pixels, int Width) PictureOf(string document)
    {
        var window = new RDFormsFormWindow(FormXaml.Read(document).Form!, TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        // No text box has the focus, whose caret would blink.
        window.FocusManager!.Focus(null);
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        using var buffer = frame.Lock();
        var pixels = new byte[buffer.RowBytes * buffer.Size.Height];
        Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
        var width = buffer.Size.Width;
        window.Close();
        return (pixels, width);
    }

    private static void AreTheSame(string former, string current) => UI.Run(() =>
    {
        StringAssert.Contains(former, FormXaml.Namespace + "\"");
        StringAssert.Contains(current, FormXaml.Namespace2026_1);
        var (one, width) = PictureOf(former);
        var (other, otherWidth) = PictureOf(current);
        Assert.AreEqual((width, one.Length), (otherWidth, other.Length));
        Assert.IsTrue(MemoryMarshal.Cast<byte, int>(one).ToArray().Distinct().Count() > 1, "something is drawn");
        var differing = Enumerable.Range(0, one.Length).Where(i => one[i] != other[i]).Select(i => i / 4).Distinct().ToList();
        Assert.IsEmpty(differing, differing.Count == 0 ? "" : $"{differing.Count} pixels, the first at {differing[0] % width}, {differing[0] / width}\n{current}");
    });

    private static void AVB6FormLooksTheSame(FormDefinition form)
    {
        var former = form.Copy();
        CentreTheButtons(former);
        AreTheSame(FormXaml.Written(former, FormFormat.Former, wholePixels: true), FormXaml.Written(form, FormFormat.V2026_1, wholePixels: true));
    }

    // The one picture that changes on purpose: the format 2026.1 centres each line of a push button's caption, as VB6 does. The format before it does so where the
    // button sets its Alignment.
    private static void CentreTheButtons(FormDefinition form)
    {
        foreach (var button in form.Components.Where(component => component.Class == ComponentClasses.CommandButton && !component.IsSet(Properties.Alignment)))
            button.Set(Properties.Alignment, TextAlignment.Center);
    }

    [TestMethod]
    [DataRow("Intrinsics.frm")]
    [DataRow("Misplaced.frm")]
    [DataRow("UserScale.frm")]
    [DataRow("HexIDE/five/Form1.frm")]
    public void AVB6Form(string file) => AVB6FormLooksTheSame(VB6FormReader.ReadFile(Fixture(["VB6", "Fixtures", .. file.Split('/')])).Form!);

    [TestMethod]
    [DataRow("AllControls")]
    [DataRow("ExampleView")]
    [DataRow("Resources")]
    public void AUserForm(string name)
    {
        string text;
        MSFormsDesign design;
        if (name == "AllControls")
        {
            text = $"VERSION 5.00\r\nBegin {FormDesigner.MSFormsClassId:B} AllControls \r\n   ClientHeight = 3600\r\n   ClientWidth = 4800\r\nEnd\r\n";
            design = MSFormsReader.Read(File.ReadAllBytes(Fixture("MSForms", "Fixtures", name + ".storage")));
        }
        else
        {
            text = File.ReadAllText(Fixture("MSForms", "Fixtures", name + ".frm"));
            design = MSFormsReader.Read(FormDesigner.StateOf(text, File.ReadAllBytes(Fixture("MSForms", "Fixtures", name + ".frx"))).Span);
        }

        var former = MSFormsFormReader.Read(text, design, FormFormat.Former).Form!;
        var current = MSFormsFormReader.Read(text, design, FormFormat.V2026_1).Form!;
        CentreTheButtons(former);
        // That form has every control at one place, and the port to the former format stacked a UserForm's controls the wrong way round.
        if (name == "AllControls")
        {
            SpreadOut(former);
            SpreadOut(current);
        }
        AreTheSame(FormXaml.WritePorted(former), FormXaml.WritePorted(current));
    }

    private static void SpreadOut(FormDefinition form)
    {
        form.Root.Set(Properties.Width, 1240d).Set(Properties.Height, 840d);
        foreach (var (control, i) in form.Root.Contents.OrderBy(control => control.Name, StringComparer.Ordinal).Select((control, i) => (control, i)))
            control.Set(Properties.Left, 8d + 308 * (i % 4)).Set(Properties.Top, 8d + 208 * (i / 4));
        // The Frame in the Frame, under the text box beside it.
        form.Find("Inner")!.Set(Properties.Top, 40d);
    }

    // What a form of the format before it says by leaving it out: each control overlaps the next one, in the form, in a Frame and in a box that is docked, with a font
    // and colours that the form has and some of the controls have not.
    [TestMethod]
    public void AFormWhereEverythingOverlaps()
    {
        const string font = "BeginProperty Font\n Name = \"Arial\"\n Size = 14.25\n Charset = 0\n Weight = 700\n Underline = 0\n Italic = -1\n Strikethrough = 0\nEndProperty\n";
        const string plain = "BeginProperty Font\n Name = \"MS Sans Serif\"\n Size = 8.25\n Charset = 0\n Weight = 400\n Underline = 0\n Italic = 0\n Strikethrough = 0\nEndProperty\n";
        static string Controls(string prefix) => string.Concat(new[] { "Label", "CommandButton", "TextBox", "Label", "CheckBox", "Shape", "ListBox" }.Select((type, i) =>
            $"Begin VB.{type} {prefix}{i}\n Left = {150 + 300 * i}\n Top = {600 + 100 * i}\n Width = 900\n Height = 420\n"
            + type switch
            {
                "Label" => $"Caption = \"{{{prefix}}}\"\n BackColor = &H0000FF{i}0&\n TabIndex = {i}\n" + (i == 0 ? plain : ""),
                "CheckBox" => $"Caption = \"{prefix}\"\n TabIndex = {i}\n",
                "CommandButton" => $"Caption = \"{prefix}\"\n Default = -1\n TabIndex = {i}\n" + plain,
                "Shape" => "FillStyle = 0\n FillColor = &H00FF0000&\n",
                _ => $"TabIndex = {i}\n",
            } + "End\n"));
        var text = "VERSION 5.00\nBegin VB.Form Form1\n BackColor = &H000000FF&\n ForeColor = &H00FFFFFF&\n ClientWidth = 7200\n ClientHeight = 6000\n" + font
            + "Begin VB.PictureBox picSide\n Align = 3\n Width = 1500\n Height = 6000\n BackColor = &H00FFFF00&\n" + Controls("s") + "End\n"
            + Controls("f")
            + "Begin VB.Frame fra\n Caption = \"Frame\"\n Left = 2400\n Top = 1500\n Width = 3600\n Height = 2400\n" + Controls("g") + "End\n"
            + "Begin VB.PictureBox picTop\n Align = 1\n Width = 7200\n Height = 450\n BackColor = &H0000FFFF&\nEnd\n"
            + "End\nAttribute VB_Name = \"Form1\"\n";
        var import = VB6FormReader.Read(text.Replace("\n", "\r\n", StringComparison.Ordinal));
        Assert.IsEmpty(import.Diagnostics);

        AVB6FormLooksTheSame(import.Form!);
    }
}
