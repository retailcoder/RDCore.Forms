using RDCore.Forms.Import.MSForms;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using RDCore.SDK.Runtime.Libraries;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// A form's Theme in its document, in code, in the port and in the libraries.
[TestClass]
public sealed class FormThemeModelTests
{
    private const string VB6Form = "VERSION 5.00\r\nBegin VB.Form Form1 \r\nEnd\r\n";

    private static FormDefinition Read(bool latest, string attributes = "") => FormXaml.Read(
        $"<Form xmlns=\"{(latest ? FormXaml.Namespace2026_1 : FormXaml.Namespace)}\" {(latest ? "" : "FormatVersion=\"2\" ")}Name=\"Form1\" {attributes}/>").Form!;

    [TestMethod]
    [DataRow(false, "", FormTheme.Light)]
    [DataRow(true, "", FormTheme.System)]
    [DataRow(false, "Theme=\"Dark\"", FormTheme.Dark)]
    [DataRow(true, "Theme=\"light\"", FormTheme.Light)]
    [DataRow(false, "Theme=\"System\"", FormTheme.System)]
    public void AFormsTheme_IsTheDocuments_OrItsFormatsDefault(bool latest, string attribute, FormTheme theme) =>
        Assert.AreEqual(theme, Read(latest, attribute).Root.Get(P.Theme));

    [TestMethod]
    public void ATheme_ThatIsNoneOfTheThree_IsRefused_AndKeptAsText()
    {
        var root = Read(latest: true, "Theme=\"7\"").Root;

        Assert.AreEqual((FormTheme.System, "7"), (root.Get(P.Theme), root.UnmodelledProperties.Single(p => p.Name == "Theme").Text));
    }

    [TestMethod]
    public void AVB6Form_ReadsLight_AndCannotBeSetDark()
    {
        var root = VB6FormReader.Read(VB6Form).Form!.Root;

        Assert.IsFalse(root.TrySet(P.Theme, FormTheme.Dark));
        Assert.AreEqual(FormTheme.Light, root.Get(P.Theme));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APortedVB6Form_IsWrittenLight_AndTheFormReadIsUnchanged(bool wholePixels)
    {
        var form = VB6FormReader.Read(VB6Form).Form!;

        var written = FormXaml.Read(wholePixels ? FormXaml.WritePorted(form) : FormXaml.Write(form)).Form!.Root;

        Assert.IsTrue(written.IsSet(P.Theme));
        Assert.AreEqual(FormTheme.Light, written.Get(P.Theme));
        Assert.IsFalse(form.Root.IsSet(P.Theme));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AUserForm_IsWrittenLight(bool wholePixels)
    {
        var form = MSFormsFormReader.Read("VERSION 5.00\r\nBegin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} UserForm1 \r\nEnd\r\n").Form!;

        var written = FormXaml.Read(wholePixels ? FormXaml.WritePorted(form) : FormXaml.Write(form)).Form!.Root;

        Assert.IsTrue(written.IsSet(P.Theme));
        Assert.AreEqual(FormTheme.Light, written.Get(P.Theme));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADocument_WrittenAgain_GainsNoTheme(bool latest) =>
        Assert.DoesNotContain("Theme", FormXaml.Write(Read(latest)));

    [TestMethod]
    public void RDFormsForm_ReadsAndWritesItsTheme_AndVB6sFormHasNone()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("rdforms", out var rdforms));
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("vb", out var vb));

        var theme = rdforms.Classes.Single(c => c.Name == "Form").Members.Where(m => m.Name == "Theme").ToArray();
        CollectionAssert.AreEqual(new[] { MemberKind.PropertyGet, MemberKind.PropertyLet }, theme.Select(m => m.Kind).ToArray());
        Assert.AreEqual("ThemeConstants", theme[0].Type);
        CollectionAssert.AreEqual(new[] { ("ThemeSystem", 0L), ("ThemeLight", 1L), ("ThemeDark", 2L) },
            rdforms.Enums.Single(e => e.Name == "ThemeConstants").Members.Select(m => (m.Name, (long)m.Value)).ToArray());
        Assert.IsEmpty(vb.Classes.Single(c => c.Name == "Form").Members.Where(m => m.Name == "Theme"));
    }
}
