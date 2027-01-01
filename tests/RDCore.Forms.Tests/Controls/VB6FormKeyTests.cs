using System.Text;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Import.MSForms;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// The keys of a VB6 form that is not ported, as measured with VB6 6.00.8176, where they differ from those of the other forms.
[TestClass]
public sealed class VB6FormKeyTests
{
    private const string VB6 = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight    =   3600
           ClientWidth     =   4800
           Begin VB.TextBox Text1
              Height          =   375
              Left            =   120
              TabIndex        =   0
              Top             =   120
              Width           =   1800
           End
           Begin VB.TextBox Text2
              Height          =   375
              Left            =   120
              TabIndex        =   1
              Top             =   720
              Width           =   1800
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private const string UserForm = """
        VERSION 5.00
        Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} Form1
           Caption         =   "Form1"
           ClientHeight    =   3600
           ClientWidth     =   4800
        End
        Attribute VB_Name = "Form1"
        """;

    // A form of each kind, with Text1 and then Text2. The VB6 form is a copy, as the one a program shows is.
    private static FormDefinition Form(string kind, int codePage = 1252)
    {
        if (kind == "VB6")
            return VB6FormReader.Read(VB6, options: new() { Encoding = CodePagesEncodingProvider.Instance.GetEncoding(codePage)! }).Form!.Copy();
        var form = kind == "UserForm"
            ? MSFormsFormReader.Read(UserForm).Form!
            : new FormDefinition(new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d));
        foreach (var (name, top) in new[] { ("Text1", 8d), ("Text2", 48d) })
        {
            var box = new ComponentInstance(ComponentClasses.TextBox, name).Set(P.Left, 8d).Set(P.Top, top).Set(P.Width, 120d).Set(P.Height, 25d);
            box.SetContainer(form.Root);
        }
        return form;
    }

    // What the act raises with Text1 focused, but for the focus events and the mouse's, then the name of the control that has the focus.
    private static (List<string> Raised, string? Focused, string Text) Do(FormDefinition form, Action<RDFormsFormWindow> act,
        Action<ComponentInstance, EventDefinition, FormValue[]>? handler = null) => UI.Run(() =>
    {
        var sink = new RecordingSink { Handler = handler };
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var text1 = form.Root.Contents.Single(component => component.Name == "Text1");
        window.View.ControlOf(text1)!.Focus();
        Dispatcher.UIThread.RunJobs();
        sink.Raised.Clear();
        act(window);
        Dispatcher.UIThread.RunJobs();
        var raised = sink.Raised.Where(line => line.Contains(".Key", StringComparison.Ordinal) || line.EndsWith(".Click", StringComparison.Ordinal)).ToList();
        var result = (raised, window.ActiveControl?.Name, text1.Get(P.TextValue));
        window.Close();
        return result;
    });

    private static void Press(RDFormsFormWindow window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    // The handler zeroes every key it does not list: in VB6 it never sees Tab, and the user can leave the box.
    [TestMethod]
    [DataRow("VB6", "", "Text2")]
    [DataRow("UserForm", "Text1.KeyDown(Integer 9, Integer 0)|Text1.KeyUp(Integer 9, Integer 0)", "Text1")]
    [DataRow("RDForms", "Text1.KeyDown(Integer 9, Integer 0)|Text1.KeyUp(Integer 9, Integer 0)", "Text1")]
    public void ATabThatAKeyDownWouldZero_StillLeavesTheBox_OnAVB6FormAlone(string kind, string events, string focused)
    {
        var result = Do(Form(kind), window => Press(window, Key.Tab, PhysicalKey.Tab), (_, definition, arguments) =>
        {
            if (ReferenceEquals(definition, Events.KeyDown))
                arguments[0] = FormValue.FromInteger(0);
        });

        Expect.Lines(events.Split('|', StringSplitOptions.RemoveEmptyEntries), result.Raised);
        Assert.AreEqual(focused, result.Focused);
    }

    // The character typed, its KeyAscii (none where no KeyPress is raised), the code the handler leaves, and the text after it.
    [TestMethod]
    [DataRow("é", 1252, 233, 233, "é")]
    [DataRow("€", 1252, 128, 128, "€")]
    [DataRow("€", 1252, 128, 0, "")]
    [DataRow("e", 1252, 101, 128, "€")]
    [DataRow("ą", 1252, 97, 97, "a")]
    [DataRow("ą", 1250, 185, 185, "ą")]
    [DataRow("?", 1252, 63, 63, "?")]
    [DataRow("Ж", 1252, null, 0, "Ж")]
    public void ACharacterOnAVB6Form_HasItsCodeInTheAnsiCodePage_AndTypesTheCharacterOfTheCodeLeft(string typed, int codePage, int? ascii, int left,
        string expected)
    {
        var form = Form("VB6", codePage);
        form.Root.Set(P.KeyPreview, true);

        var result = Do(form, window => window.KeyTextInput(typed), (source, definition, arguments) =>
        {
            if (ReferenceEquals(definition, Events.KeyPress) && source.Name == "Text1")
                arguments[0] = FormValue.FromInteger((short)left);
        });

        Expect.Lines(ascii is null ? [] : [$"Form1.KeyPress(Integer {ascii})", $"Text1.KeyPress(Integer {ascii})"], result.Raised);
        Assert.AreEqual(expected, result.Text);
    }

    [TestMethod]
    public void ACharacterOnAVB6FormWithNoControlFocused_HasItsAnsiCode()
    {
        var form = VB6FormReader.Read("VERSION 5.00\r\nBegin VB.Form Form1 \r\nEnd\r\n").Form!;
        var raised = UI.Run(() =>
        {
            var sink = new RecordingSink();
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            RDFormsControl.SetEventSink(window, sink);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            sink.Raised.Clear();
            window.KeyTextInput("€");
            Press(window, Key.Tab, PhysicalKey.Tab);
            var lines = sink.Raised.Where(line => line.Contains(".Key", StringComparison.Ordinal)).ToList();
            window.Close();
            return lines;
        });

        Expect.Lines(["Form1.KeyPress(Integer 128)"], raised);
    }

    // VB6's row: the button's Click, and nothing else. On the other forms, the box's KeyDown comes first (DefaultCancelTests).
    [TestMethod]
    public void EnterAndEscThatAButtonTakes_RaiseTheClickAlone_OnAVB6Form()
    {
        var form = Form("VB6");
        form.AddControl(ComponentClasses.CommandButton, "Yes1").Set(P.Visible, true).Set(P.Default, true);
        form.AddControl(ComponentClasses.CommandButton, "No1").Set(P.Visible, true).Set(P.Cancel, true);

        var result = Do(form, window =>
        {
            Press(window, Key.Enter, PhysicalKey.Enter);
            Press(window, Key.Escape, PhysicalKey.Escape);
        });

        Expect.Lines(["Yes1.Click", "No1.Click"], result.Raised);
    }
}
