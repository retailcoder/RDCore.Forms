using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A VB6 form has one default and one cancel button at a time, as measured with VB6: setting Default or Cancel on a button clears it on the one that
// had it, one button can have both, and of two in a file, the later one has it.
[TestClass]
public sealed class OneDefaultButtonTests
{
    private const string IsDefault = "Default = -1 'True", IsCancel = "Cancel = -1 'True";

    private static string Button(string name, params string[] properties) =>
        string.Join("\r\n", [$"Begin VB.CommandButton {name}", .. properties, "End"]);

    private static FormDefinition Form(params string[] contents) => VB6FormReader.Read(string.Join("\r\n",
        ["VERSION 5.00", "Begin VB.Form Form1", "Begin VB.TextBox Text1", "End", .. contents, "End", "Attribute VB_Name = \"Form1\"", ""])).Form!;

    // The buttons whose Default is True, then those whose Cancel is.
    private static string Flags(FormDefinition form) =>
        $"{Having(form, P.Default)}; {Having(form, P.Cancel)}";

    private static string Having(FormDefinition form, PropertyDefinition<bool> flag) =>
        string.Join(" ", form.Root.Descendants().Where(c => c.Class.Has(flag) && c.Get(flag)));

    [TestMethod]
    [DataRow("CmdB", "CmdA")]
    [DataRow("CmdA", "CmdB")]
    public void OfTwoInAFile_TheLaterOneHasBoth(string first, string later) =>
        Assert.AreEqual($"{later}; {later}", Flags(Form(Button(first, IsDefault, IsCancel), Button(later, IsDefault, IsCancel))));

    [TestMethod]
    public void AProgramThatSetsOne_ClearsTheOneThatHadIt_WhicheverContainerItIsIn()
    {
        var form = Form(Button("cmdOK", IsDefault), Button("cmdNo", IsCancel), "Begin VB.Frame Frame1", Button("cmd", "Index = 0"), Button("cmd", "Index = 1"), "End");
        var element = form.Root.Descendants().Single(c => c.ToString() == "cmd(1)");

        RunTime.Assign(element, P.Default, true);
        Assert.AreEqual("cmd(1); cmdNo", Flags(form));
        RunTime.Assign(element, P.Cancel, true);
        Assert.AreEqual("cmd(1); cmd(1)", Flags(form));
        RunTime.Assign(form.Find("cmdOK")!, P.Default, true);
        Assert.AreEqual("cmdOK; cmd(1)", Flags(form));
    }

    [TestMethod]
    public void AnElementLoaded_LeavesTheDefaultAndTheCancelButtonAsTheyAre()
    {
        var form = Form(Button("cmd", "Index = 0", IsDefault, IsCancel));

        form.ArrayOf("cmd")!.Load(1);

        Assert.AreEqual("cmd(0); cmd(0)", Flags(form));
    }

    [TestMethod]
    public void EnterAndEsc_ClickTheButtonsAProgramMadeTheDefaultAndTheCancelOne()
    {
        var clicked = UI.Run(() =>
        {
            var form = Form(Button("cmdOK", IsDefault), Button("cmdNo", IsCancel), Button("cmdOther"));
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            var names = new List<string>();
            RDFormsControl.SetEventSink(window, new RecordingSink
            {
                Handler = (source, definition, _) =>
                {
                    if (definition == Events.Click)
                        names.Add(source.Name);
                },
            });
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.View.ControlOf(form.Find("Text1")!)!.Focus();
            Press(Key.Enter, PhysicalKey.Enter);
            RunTime.Assign(form.Find("cmdOther")!, P.Default, true);
            RunTime.Assign(form.Find("cmdOther")!, P.Cancel, true);
            Press(Key.Enter, PhysicalKey.Enter);
            Press(Key.Escape, PhysicalKey.Escape);
            window.Close();
            return names;

            void Press(Key key, PhysicalKey physical)
            {
                window.KeyPress(key, RawInputModifiers.None, physical, null);
                window.KeyRelease(key, RawInputModifiers.None, physical, null);
                Dispatcher.UIThread.RunJobs();
            }
        });

        Expect.Lines(["cmdOK", "cmdOther", "cmdOther"], clicked);
    }
}
