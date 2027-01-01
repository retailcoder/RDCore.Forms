using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A form's DefaultButtonName and CancelButtonName: which button Enter and Esc click, and the buttons' Default and Cancel in the former format.
[TestClass]
public sealed class DialogButtonNameTests
{
    private static string Document(string attributes, string body, string ns = FormXaml.Namespace2026_1) =>
        $"<Form xmlns=\"{ns}\" Name=\"Form1\"{attributes}>{body}</Form>";

    private const string Buttons = """
        <TextBox Name="txtCustomer" Top="0" />
        <CommandButton Name="cmdSave" Index="0" Top="32" />
        <CommandButton Name="cmdSave" Index="1" Top="64" />
        <CommandButton Name="cmdCancel" Top="96" />
        """;

    // The names of the controls Enter and Esc click, from the box that has the focus.
    private static List<string> Clicked(FormDefinition form, Action<FormDefinition>? after = null)
    {
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        var sink = new RecordingSink();
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        after?.Invoke(form);
        window.View.ControlOf(form.Find("txtCustomer")!)!.Focus();
        Dispatcher.UIThread.RunJobs();
        var clicked = new List<string>();
        sink.Handler = (source, definition, _) =>
        {
            if (definition == Events.Click)
                clicked.Add(source.ToString());
        };
        Press(window, Key.Enter, PhysicalKey.Enter);
        Press(window, Key.Escape, PhysicalKey.Escape);
        window.Close();
        return clicked;
    }

    private static void Press(RDFormsFormWindow window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    [TestMethod]
    public void TheNamesOfTheForm_AreTheButtonsEnterAndEscClick_AnElementOfAnArrayByItsIndex() => UI.Run(() =>
    {
        var form = FormXaml.Read(Document(" DefaultButtonName=\"CMDSAVE(1)\" CancelButtonName=\"cmdCancel\"", Buttons)).Form!;

        CollectionAssert.AreEqual(new[] { "cmdSave(1)", "cmdCancel" }, Clicked(form));
    });

    [TestMethod]
    public void AButtonInAPanelWithoutAName_IsNamedToo() => UI.Run(() =>
    {
        var form = FormXaml.Read(Document(" DefaultButtonName=\"cmdSave(1)\" CancelButtonName=\"cmdCancel\"", $"<StackPanel>{Buttons}</StackPanel>")).Form!;

        CollectionAssert.AreEqual(new[] { "cmdSave(1)", "cmdCancel" }, Clicked(form));
    });

    [TestMethod]
    public void AProgramsName_IsTheButtonFromThenOn_AndAnEmptyNameIsNone() => UI.Run(() =>
    {
        var form = FormXaml.Read(Document(" DefaultButtonName=\"cmdSave(1)\" CancelButtonName=\"cmdCancel\"", Buttons)).Form!;

        var clicked = Clicked(form, shown =>
        {
            RunTime.Assign(shown.Root, P.DefaultButtonName, "cmdSave(0)");
            RunTime.Assign(shown.Root, P.CancelButtonName, "");
        });

        CollectionAssert.AreEqual(new[] { "cmdSave(0)" }, clicked);
    });

    [TestMethod]
    [DataRow("txtCustomer")]
    [DataRow("cmdSave")]
    [DataRow("cmdMissing")]
    public void ANameNoButtonHas_IsError380_AndTheFormerNameStays(string name)
    {
        var form = FormXaml.Read(Document(" DefaultButtonName=\"cmdSave(1)\"", Buttons)).Form!;

        var error = Assert.ThrowsExactly<FormErrorException>(() => RunTime.Assign(form.Root, P.DefaultButtonName, name));

        Assert.AreEqual(380, error.Error.Number);
        Assert.AreEqual("cmdSave(1)", form.Root.Get(P.DefaultButtonName));
    }

    [TestMethod]
    public void ADocumentsNameThatNoButtonHas_IsReported_AndReadsAsNone()
    {
        var read = FormXaml.Read(Document(" DefaultButtonName=\"txtCustomer\"", Buttons));

        Assert.AreEqual(K.InvalidValue, read.Diagnostics.Single().Kind);
        Assert.AreEqual("", read.Form!.Root.Get(P.DefaultButtonName));
    }

    [TestMethod]
    public void AButtonsDefaultAndCancel_AreUnknownToA2026Form()
    {
        var read = FormXaml.Read(Document("", """<CommandButton Name="cmdSave" Default="True" Cancel="True" />"""));

        CollectionAssert.AreEqual(new[] { K.UnknownProperty, K.UnknownProperty }, read.Diagnostics.Select(each => each.Kind).ToArray());
        Assert.AreEqual("", read.Form!.Root.Get(P.DefaultButtonName));
        Assert.AreEqual("", read.Form.Root.Get(P.CancelButtonName));
    }

    [TestMethod]
    public void AFormerFormThatNamesNone_ReadsTheButtonsThatAreTheDefaultAndTheCancelOne_UntilItIsSet()
    {
        var form = FormXaml.Read(Document(" FormatVersion=\"2\"", """
            <CommandButton Name="cmdOther" />
            <CommandButton Name="cmdOK" Default="True" />
            <CommandButton Name="cmdNo" Cancel="True" />
            """, FormXaml.Namespace)).Form!;

        Assert.AreEqual("cmdOK", form.Root.Get(P.DefaultButtonName));
        Assert.AreEqual("cmdNo", form.Root.Get(P.CancelButtonName));
        RunTime.Assign(form.Root, P.DefaultButtonName, "");
        Assert.AreEqual("", form.Root.Get(P.DefaultButtonName));
    }

    [TestMethod]
    public void AProgramThatRenamesTheNamedButtonItAdded_LeavesItNamed()
    {
        var form = FormXaml.Read(Document("", "")).Form!;
        var added = form.AddControl(ComponentClasses.CommandButton, "cmdSave");
        RunTime.Assign(form.Root, P.DefaultButtonName, "cmdSave");

        form.RenameControl(added, "cmdStore");

        Assert.AreEqual("cmdStore", form.Root.Get(P.DefaultButtonName));
    }
}
