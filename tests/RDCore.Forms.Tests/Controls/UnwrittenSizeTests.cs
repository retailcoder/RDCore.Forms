using Avalonia.Layout;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// The caption of a button or a box: its Alignment, and the size AutoSize gives a control whose document writes none.
[TestClass]
public sealed class UnwrittenSizeTests
{
    private static FormDefinition Show(string body, string ns = FormXaml.Namespace2026_1)
    {
        var form = FormXaml.Read($"<Form xmlns=\"{ns}\" Name=\"Form1\">{body}</Form>").Form!;
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return form;
    }

    // Each class's usual width, which a document that writes none stands for, is wider than this caption needs.
    [TestMethod]
    [DataRow("CheckBox", 144d)]
    [DataRow("OptionButton", 144d)]
    [DataRow("CommandButton", 96d)]
    [DataRow("ToggleButton", 96d)]
    public void AWidthThatIsNotWritten_IsFittedToTheCaption(string type, double usual) => UI.Run(() =>
    {
        var control = Show($"<{type} Name=\"C1\" Caption=\"a\" AutoSize=\"True\" WordWrap=\"False\" />").Find("C1")!;

        Assert.IsTrue(control.Get(P.Width) < usual, $"{control.Get(P.Width)}");
        Assert.IsTrue(control.Get(P.Width) > 0);
    });

    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("CommandButton")]
    public void AWrittenSize_AndASizeWithoutAutoSize_Stay(string type) => UI.Run(() =>
    {
        var form = Show($"""
            <{type} Name="Written" Caption="a" AutoSize="True" WordWrap="False" Width="130" Height="70" />
            <{type} Name="Plain" Caption="a" Top="80" />
            """);

        Assert.AreEqual((130d, 70d), (form.Find("Written")!.Get(P.Width), form.Find("Written")!.Get(P.Height)));
        Assert.IsFalse(form.Find("Plain")!.IsSet(P.Width));
        Assert.IsFalse(form.Find("Plain")!.IsSet(P.Height));
    });

    [TestMethod]
    public void AWidthTheLayoutGives_IsNotFitted() => UI.Run(() =>
    {
        var control = Show("""<CheckBox Name="C1" Caption="a" AutoSize="True" WordWrap="False" Anchor="Left, Right" />""").Find("C1")!;

        // Held to both sides of a form 480 wide.
        Assert.AreEqual(480d, control.Get(P.Width));
    });

    // A panel reads the Anchor across its line only. It is 300 wide.
    [TestMethod]
    [DataRow("Vertical", false)]
    [DataRow("Horizontal", true)]
    public void InAStackPanel_AWidthAlongTheLine_IsFitted(string orientation, bool isFitted) => UI.Run(() =>
    {
        var width = Show($"""
            <StackPanel Width="300" Height="100" Orientation="{orientation}">
              <CommandButton Name="C1" Caption="a" AutoSize="True" WordWrap="False" Anchor="Left, Right" />
            </StackPanel>
            """).Find("C1")!.Get(P.Width);

        Assert.AreEqual(isFitted, width is > 0 and < 96, $"{width}");
        Assert.AreEqual(!isFitted, width == 300, $"{width}");
    });

    [TestMethod]
    public void AFormerForm_IsShownAtTheSizeItHas() => UI.Run(() =>
    {
        var control = Show("""<CheckBox Name="C1" Caption="a" AutoSize="True" />""", FormXaml.Namespace).Find("C1")!;

        Assert.IsFalse(control.IsSet(P.Width));
        Assert.IsFalse(control.IsSet(P.Height));
    });

    [TestMethod]
    [DataRow("LeftJustify", HorizontalAlignment.Left)]
    [DataRow("RightJustify", HorizontalAlignment.Right)]
    public void AButtonsAlignment_PutsItsCaptionOnThatSide(string alignment, HorizontalAlignment side) => UI.Run(() =>
    {
        var form = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\"><CommandButton Name=\"C1\" Alignment=\"{alignment}\" /></Form>").Form!;
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.AreEqual(side, ((global::Avalonia.Controls.Button)window.View.ControlOf(form.Find("C1")!)!).HorizontalContentAlignment);
    });

    [TestMethod]
    public void ABoxsAlignment_IsItsCaptionsIn2026_AndItsBoxsSideInTheFormerFormat()
    {
        var current = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\"><CheckBox Name=\"C1\" Alignment=\"RightJustify\" /></Form>")
            .Form!.Find("C1")!;
        // VB6's number, which a former document holds for the box's side.
        var former = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" Name=\"Form1\"><CheckBox Name=\"C1\" Alignment=\"1\" /></Form>")
            .Form!.Find("C1")!;

        Assert.AreEqual(TextAlignment.RightJustify, current.Get(P.Alignment));
        Assert.IsFalse(current.IsSet(P.CheckAlign));
        Assert.IsTrue(former.IsSet(P.CheckAlign));
        Assert.IsFalse(former.IsSet(P.Alignment));
        Assert.AreEqual(BackStyle.Opaque, current.Get(P.BackStyle));
    }
}
