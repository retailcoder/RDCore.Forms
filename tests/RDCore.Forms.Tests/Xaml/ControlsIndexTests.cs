using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class ControlsIndexTests
{
    private const string Document = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Width="320" Height="240">
          <CommandButton Name="a" ControlsIndex="7" />
          <Frame Name="f" ControlsIndex="1">
            <CommandButton Name="b" ControlsIndex="0" />
          </Frame>
          <CommandButton Name="none" />
          <CommandButton Name="c" Index="0" ControlsIndex="7" />
        </Form>
        """;

    private static FormDefinition Form() => FormXaml.Read(Document).Form!;

    private static string Names(IEnumerable<ComponentInstance> components) => string.Join(" ", components);

    [TestMethod]
    public void Controls_GoesByTheNumbersOverTheWholeForm_ThenTheOthers_ThenWhatCodeAdds()
    {
        var form = Form();
        form.ArrayOf("c")!.Load(1);

        Assert.AreEqual("b f a c(0) none c(1)", Names(form.Controls));
        Assert.AreEqual("b f a c(0) none c(1)", Names(form.Copy().Controls));
    }

    [TestMethod]
    public void TheNumbers_AreWrittenBack() =>
        Assert.AreEqual(Document.ReplaceLineEndings("\n"), FormXaml.Write(Form()));

    // Each button has the TabIndex 0. A later element is on top whatever its number.
    [TestMethod]
    public void TheNumbers_SettleATieOfTabIndex_AndStackNothing()
    {
        var (order, stacked) = UI.Run(() =>
        {
            var window = new RDFormsFormWindow(Form(), TestLetCoercion.Instance);
            window.Show();
            var order = Names(window.View.TabOrder.Select(control => RDFormsControl.GetInstance(control)!));
            var stacked = Names(window.View.Form.Root.Contents.OrderBy(component => window.View.ControlOf(component)!.ZIndex));
            window.Close();
            return (order, stacked);
        });

        Assert.AreEqual("b f a c(0) none", order);
        Assert.AreEqual("a f none c(0)", stacked);
    }

    [TestMethod]
    [DataRow("<Label Name=\"x\" ControlsIndex=\"-1\" />", K.InvalidValue)]
    [DataRow("<Label Name=\"x\" ControlsIndex=\"first\" />", K.InvalidValue)]
    [DataRow("<Menu Name=\"x\" ControlsIndex=\"1\" />", K.UnknownProperty)]
    [DataRow("<MultiPage Name=\"m\"><Page Name=\"x\" ControlsIndex=\"1\" /></MultiPage>", K.UnknownProperty)]
    public void ANumberThatIsNone_OrThatIsNotOnAControl_IsReported(string body, K kind) => Reports(FormXaml.Namespace2026_1, body, kind);

    [TestMethod]
    public void AFormerDocument_HasNoSuchWord() => Reports(FormXaml.Namespace, "<Label Name=\"x\" ControlsIndex=\"1\" />", K.UnknownProperty);

    private static void Reports(string ns, string body, K kind)
    {
        var version = ns == FormXaml.Namespace ? " FormatVersion=\"2\"" : "";
        var read = FormXaml.Read($"<Form xmlns=\"{ns}\"{version} Name=\"Form1\">{body}</Form>");

        Assert.AreEqual(kind, read.Diagnostics.Single().Kind);
        Assert.IsNull(read.Form!.Find("x")!.ControlsIndex);
    }
}
