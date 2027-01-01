using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Avalonia.Dialogs;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using RDCore.SDK.Runtime.Abstract.StdLib;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

[TestClass]
public sealed class FormThemeTests
{
    private static readonly Color Own = Color.FromRgb(0x12, 0x34, 0xAB);

    private static string Document(bool latest, string? theme) =>
        $"<Form xmlns=\"{(latest ? FormXaml.Namespace2026_1 : FormXaml.Namespace)}\" {(latest ? "" : "FormatVersion=\"2\" ")}Name=\"Form1\""
        + $" Width=\"300\" Height=\"200\"{(theme is null ? "" : $" Theme=\"{theme}\"")}>"
        + "<CommandButton Name=\"Command1\" Caption=\"OK\" Left=\"0\" Top=\"0\" Width=\"96\" Height=\"32\" />"
        + "<TextBox Name=\"Text1\" BackColor=\"#1234AB\" Left=\"0\" Top=\"40\" Width=\"96\" Height=\"24\" />"
        + "</Form>";

    private static ThemeVariant Variant(string name) => name == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;

    private static Color Face(string variant) => FormPalette.ToColor(FormColor.FromSystem(SystemColor.ButtonFace), Variant(variant));

    private static Color Of(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    // The variant of the form, its button's face and its box's own colour.
    private static (string Form, Color Face, Color Rgb) LookOf(RDFormsFormView view)
    {
        TemplatedControl Named(string name) => (TemplatedControl)view.ControlOf(view.Form.Root.Contents.Single(c => c.Name == name))!;
        return (view.ActualThemeVariant == ThemeVariant.Dark ? "Dark" : "Light", Of(Named("Command1").Background), Of(Named("Text1").Background));
    }

    private static (string, Color, Color) Drawn(string variant) => (variant, Face(variant), Own);

    private static T Under<T>(string application, Func<T> test) => UI.Run(() =>
    {
        var app = Application.Current!;
        var before = app.RequestedThemeVariant;
        app.RequestedThemeVariant = Variant(application);
        try
        {
            Dispatcher.UIThread.RunJobs();
            return test();
        }
        finally
        {
            app.RequestedThemeVariant = before;
            Dispatcher.UIThread.RunJobs();
        }
    });

    private static void Desktop(string variant)
    {
        Application.Current!.RequestedThemeVariant = Variant(variant);
        Dispatcher.UIThread.RunJobs();
    }

    private static RDFormsFormWindow Open(string document, bool keep = false)
    {
        var window = new RDFormsFormWindow(FormXaml.Read(document).Form!, TestLetCoercion.Instance) { KeepSystemTheme = keep };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [TestMethod]
    [DataRow(false, null, false, "Dark", "Light")]
    [DataRow(true, null, false, "Dark", "Dark")]
    [DataRow(true, null, false, "Light", "Light")]
    [DataRow(true, "Light", false, "Dark", "Light")]
    [DataRow(false, "Dark", false, "Light", "Dark")]
    [DataRow(false, "System", false, "Dark", "Dark")]
    // App.KeepSystemTheme: a form that has Theme ignores it, and a former form that sets none follows it as before.
    [DataRow(true, "Light", true, "Dark", "Light")]
    [DataRow(false, "Light", true, "Dark", "Light")]
    [DataRow(false, null, true, "Dark", "Dark")]
    public void AForm_IsDrawnInItsTheme(bool latest, string? theme, bool keep, string desktop, string drawn)
    {
        var look = Under(desktop, () =>
        {
            var window = Open(Document(latest, theme), keep);
            var look = (LookOf(window.View), window.ActualThemeVariant == ThemeVariant.Dark);
            window.Close();
            return look;
        });

        Assert.AreEqual((Drawn(drawn), drawn == "Dark"), look);
    }

    [TestMethod]
    public void OpenForms_EachFollowTheirOwnTheme_AsTheDesktopsChanges_AndAsCodeSetsIt()
    {
        var looks = Under("Light", () =>
        {
            var follows = Open(Document(latest: true, null));
            var dark = Open(Document(latest: true, "Dark"));
            var former = Open(Document(latest: false, null));
            var looks = new List<(object, object, object)>();
            void Step(Action change)
            {
                change();
                Dispatcher.UIThread.RunJobs();
                looks.Add((LookOf(follows.View), LookOf(dark.View), LookOf(former.View)));
            }

            Step(() => { });
            Step(() => Desktop("Dark"));
            Step(() => former.Root.Set(P.Theme, FormTheme.Dark));
            Step(() => follows.Root.Set(P.Theme, FormTheme.Light));
            Step(() => former.Root.Reset(P.Theme));
            Step(() => follows.Root.Set(P.Theme, FormTheme.System));
            Step(() => Desktop("Light"));
            follows.Close();
            dark.Close();
            former.Close();
            return looks;
        });

        (object, object, object) Row(string follows, string former) => (Drawn(follows), Drawn("Dark"), Drawn(former));
        CollectionAssert.AreEqual(new[]
        {
            Row("Light", "Light"), Row("Dark", "Light"), Row("Dark", "Dark"), Row("Light", "Dark"), Row("Light", "Light"), Row("Dark", "Light"), Row("Light", "Light"),
        }, looks);
    }

    [TestMethod]
    public void AFormNotShownYet_TakesTheThemeCodeSets()
    {
        var (form, window) = Under("Light", () =>
        {
            var window = new RDFormsFormWindow(FormXaml.Read(Document(latest: true, null)).Form!, TestLetCoercion.Instance);
            window.Root.Set(P.Theme, FormTheme.Dark);
            Dispatcher.UIThread.RunJobs();
            var look = (window.View.ActualThemeVariant, window.ActualThemeVariant);
            window.Close();
            return look;
        });

        Assert.AreEqual((ThemeVariant.Dark, ThemeVariant.Dark), (form, window));
    }

    // RDCore gives each dialog App.KeepSystemTheme, False unless the program sets it: it does not decide the dialog's theme.
    [TestMethod]
    [DataRow("Light", "Dark", "Light")]
    [DataRow("Dark", "Light", "Dark")]
    [DataRow(null, "Dark", "Dark")]
    [DataRow(null, "Light", "Light")]
    public void ADialog_IsDrawnInTheThemeOfTheFormItIsShownOver_OrInTheDesktops(string? form, string desktop, string drawn)
    {
        var (message, input) = Under(desktop, () =>
        {
            var owner = form is null ? null : Open(Document(latest: true, form));
            ThemeVariant Shown(Window dialog, Action show)
            {
                show();
                Dispatcher.UIThread.RunJobs();
                var variant = dialog.ActualThemeVariant;
                dialog.Close();
                Dispatcher.UIThread.RunJobs();
                return variant;
            }

            var messageBox = new RDFormsMessageBox("Prompt", "Title", VBMsgBoxStyle.VBOKOnly) { KeepSystemTheme = false };
            var inputBox = new RDFormsInputBox("Prompt", "Title", "") { KeepSystemTheme = false };
            var shown = (Shown(messageBox, () => _ = messageBox.ShowAsync(owner)), Shown(inputBox, () => _ = inputBox.ShowAsync(owner)));
            owner?.Close();
            return shown;
        });

        Assert.AreEqual((Variant(drawn), Variant(drawn)), (message, input));
    }

    // A Frame gives its colours to a label and a check box, and none to a box, which has the window's.
    [TestMethod]
    [DataRow("", DisplayName = "a Frame that sets no colour")]
    [DataRow(" BackColor=\"ButtonFace\"", DisplayName = "a Frame that sets a system colour")]
    [DataRow(" ForeColor=\"ButtonText\"", DisplayName = "a Frame that sets its text's")]
    public void AFrameInADarkForm_HoldsBoxesWithLightTextOnDark(string frame)
    {
        string[] boxes = ["TextBox", "ListBox", "ComboBox"];
        string[] texts = ["Label", "CheckBox", "OptionButton"];
        var looks = Under("Light", () =>
        {
            var window = Open($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\" Width=\"300\" Height=\"300\" Theme=\"Dark\">"
                + $"<Frame Name=\"fra\"{frame} Width=\"280\" Height=\"280\">"
                + string.Concat(boxes.Concat(texts).Select((name, at) => $"<{name} Name=\"{name}1\" Left=\"8\" Top=\"{20 + at * 40}\" Width=\"96\" Height=\"24\" />"))
                + "</Frame></Form>");
            var held = window.Root.Contents.Single().Contents;
            var shown = held.Select(component => window.View.ControlOf(component)!).ToArray();
            var looks = held.Select((component, at) =>
                (component.Name, Back: boxes.Contains(component.Class.ClassName) ? Of(((TemplatedControl)shown[at]).Background) : default, Text: Of(shown[at].GetValue(TextElement.ForegroundProperty)))).ToArray();
            window.Close();
            return looks;
        });

        Color Dark(SystemColor colour) => FormPalette.ToColor(FormColor.FromSystem(colour), ThemeVariant.Dark);
        CollectionAssert.AreEqual(
            boxes.Select(name => (name + "1", Dark(SystemColor.Window), Dark(SystemColor.WindowText)))
                .Concat(texts.Select(name => (name + "1", default(Color), Dark(SystemColor.ButtonText)))).ToArray(), looks);
    }

    // The designer's picture: the editor's theme counts where the form's Theme is System alone.
    [TestMethod]
    [DataRow(true, null, "Dark")]
    [DataRow(true, "Light", "Light")]
    [DataRow(false, null, "Light")]
    [DataRow(false, "Dark", "Dark")]
    public void ADesignForm_InADarkEditor_DrawsTheFormInItsTheme(bool latest, string? theme, string drawn)
    {
        var (view, menu) = Under("Light", () =>
        {
            using var design = new DesignForm();
            design.Read(Document(latest, theme));
            design.IsDark = true;
            var form = design.Picture!.GetVisualDescendants().OfType<RDFormsFormView>().Single();
            var bar = design.Picture!.GetVisualDescendants().OfType<RDFormsMenuBar>().Single();
            return (LookOf(form), bar.ActualThemeVariant);
        });

        Assert.AreEqual((Drawn(drawn), Variant(drawn)), (view, menu));
    }

    [TestMethod]
    public void ADesignForm_WhoseTextGainsATheme_DrawsItAgainInIt()
    {
        var looks = Under("Light", () =>
        {
            using var design = new DesignForm { IsDark = true };
            (string, Color, Color) Look(string? theme)
            {
                design.Read(Document(latest: true, theme));
                return LookOf(design.Picture!.GetVisualDescendants().OfType<RDFormsFormView>().Single());
            }

            var looks = new[] { Look(null), Look("Light"), Look(null) };
            design.IsDark = false;
            return looks.Append(LookOf(design.Picture!.GetVisualDescendants().OfType<RDFormsFormView>().Single())).ToArray();
        });

        CollectionAssert.AreEqual(new[] { Drawn("Dark"), Drawn("Light"), Drawn("Dark"), Drawn("Light") }, looks);
    }
}
