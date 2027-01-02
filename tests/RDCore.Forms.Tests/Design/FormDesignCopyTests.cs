using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class FormDesignCopyTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static string Form(string controls, string attributes = "") =>
        $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\"{attributes} Width=\"480\" Height=\"320\">\n{controls}\n</Form>\n";

    private static DesignControl Named(string name) => new(name, null);

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        foreach (var change in edit.Edits.Reverse())
            text = text.Remove(change.Offset, change.Length).Insert(change.Offset, change.Text);
        return text;
    }

    private static string Copied(string text, params string[] names)
    {
        var copy = FormDesign.Copy(text, [.. names.Select(Named)], English);
        Assert.IsNull(copy.Problem);
        return copy.Elements;
    }

    // Its place in Controls is the copied control's own: two controls would have it.
    [TestMethod]
    public void APastedControl_HasNoControlsIndex()
    {
        var text = Form("  <Frame Name=\"f\" ControlsIndex=\"1\">\n    <Label Name=\"a\" ControlsIndex=\"0\" />\n  </Frame>");

        var pasted = FormXaml.Read(Applied(text, FormDesign.Paste(text, Copied(text, "f"), null, null, English))).Form!;

        Assert.AreEqual("f:1 a:0 f1: a1:", string.Join(" ", pasted.Components.Where(c => c.Container is not null).Select(c => $"{c.Name}:{c.ControlsIndex}")));
    }

    [TestMethod]
    public void Order_PutsControlsLast_OrFirst_AndKeepsTheirOrderAndTheirText()
    {
        var text = Form("  <!-- one -->\n  <Label Name='a' Left=\"1\" /> <!-- of a -->\n  <Label Name=\"b\"/>\n  <Label Name=\"c\" />");
        Assert.AreEqual(Form("  <!-- one -->\n  <Label Name=\"c\" />\n  <Label Name='a' Left=\"1\" /> <!-- of a -->\n  <Label Name=\"b\"/>"),
            Applied(text, FormDesign.Order(text, [Named("B"), Named("a")], toFront: true, English)));
        Assert.AreEqual(Form("  <Label Name=\"c\" />\n  <!-- one -->\n  <Label Name='a' Left=\"1\" /> <!-- of a -->\n  <Label Name=\"b\"/>"),
            Applied(text, FormDesign.Order(text, [Named("c")], toFront: false, English)));
        Assert.IsEmpty(FormDesign.Order(text, [Named("c"), Named("b")], toFront: true, English).Edits);
    }

    [TestMethod]
    public void Order_OfAContainerAndOfAControlInIt_MovesEachInItsOwn()
    {
        var text = Form("  <Frame Name=\"f\">\n    <Label Name=\"a\" />\n    <Label Name=\"b\" />\n  </Frame>\n  <Label Name=\"c\" />");
        Assert.AreEqual(Form("  <Label Name=\"c\" />\n  <Frame Name=\"f\">\n    <Label Name=\"b\" />\n    <Label Name=\"a\" />\n  </Frame>"),
            Applied(text, FormDesign.Order(text, [Named("a"), Named("f")], toFront: true, English)));
    }

    [TestMethod]
    public void Order_InAFormerDocument_HasTheFirstInFront()
    {
        const string text = "<Form FormatVersion=\"2\" Name=\"F\" xmlns=\"https://rubberduckvba.ca/schemas/rdforms\">\n  <TextBox Name=\"a\" />\n  <TextBox Name=\"b\" />\n</Form>";
        var changed = Applied(text, FormDesign.Order(text, [Named("b")], toFront: true, English));
        Assert.IsLessThan(changed.IndexOf("\"a\"", StringComparison.Ordinal), changed.IndexOf("\"b\"", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("<StackPanel><Label Name=\"a\" /><Label Name=\"b\" /></StackPanel>", DisplayName = "in a stack")]
    [DataRow("<Label Name=\"a\" Dock=\"Top\" /><Label Name=\"b\" />", DisplayName = "docked")]
    public void Order_OfAControlThatTheOrderPlaces_IsRefused(string controls)
    {
        var edit = FormDesign.Order(Form(controls), [Named("a")], toFront: true, English);
        Assert.IsNotNull(edit.Problem);
        Assert.IsEmpty(edit.Edits);
    }

    [TestMethod]
    public void Copy_HasEachControlOnce_InTheOrderOfTheDocument_WithItsNamespace()
    {
        var text = Form("  <Frame Name=\"f\">\n    <Label Name=\"a\" />\n  </Frame>\n  <Label Name=\"b\" />");
        Assert.AreEqual($"<Frame xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"f\">\n  <Label Name=\"a\" />\n</Frame>\n<Label xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"b\" />",
            Copied(text, "b", "a", "f"));
    }

    [TestMethod]
    public void Copy_OfThePageOfAMultiPage_OrOfTheForm_IsRefused()
    {
        var text = Form("  <MultiPage Name=\"m\"><Page Name=\"p\" /></MultiPage>");
        Assert.IsNotNull(FormDesign.Copy(text, [DesignControl.OfPage(Named("m"), 0)], English).Problem);
        var form = FormDesign.Copy(text, [], English);
        Assert.IsNotNull(form.Problem);
        Assert.AreEqual("", form.Elements);
    }

    [TestMethod]
    public void Paste_InTheSameForm_GivesNewNames_Places_AndTabs()
    {
        var text = Form("  <CommandButton Name=\"cmdOK\" Left=\"16\" Top=\"24\" TabIndex=\"0\" />\n  <Frame Name=\"Frame1\" Left=\"8\" Top=\"60\">\n    <TextBox Name=\"Text1\" Left=\"1\" Top=\"2\" TabIndex=\"1\" />\n  </Frame>");
        var edit = FormDesign.Paste(text, Copied(text, "cmdOK", "Frame1"), null, null, English);
        var changed = Applied(text, edit);
        Assert.AreEqual(text.Replace("\n</Form>", "\n  <CommandButton Name=\"cmdOK1\" Left=\"24\" Top=\"32\" TabIndex=\"2\" />\n  <Frame Name=\"Frame2\" Left=\"16\" Top=\"68\" TabIndex=\"3\">\n"
            + "    <TextBox Name=\"Text2\" Left=\"1\" Top=\"2\" TabIndex=\"4\" />\n  </Frame>\n</Form>", StringComparison.Ordinal), changed);
        CollectionAssert.AreEqual(new[] { Named("cmdOK1"), Named("Frame2") }, edit.Select.ToArray());

        // Once more: each goes past the copy that is there.
        var again = Applied(changed, FormDesign.Paste(changed, Copied(text, "CMDOK"), null, null, English));
        Assert.Contains("Name=\"cmdOK2\" Left=\"32\" Top=\"40\"", again);
    }

    [TestMethod]
    public void Paste_OfAControlThatWasCut_HasItsNameAndItsPlace()
    {
        var text = Form("  <Label Name=\"a\" Left=\"5\" Top=\"6\" />\n  <Label Name=\"b\" />");
        var cut = Applied(text, FormDesign.Delete(text, [Named("a")], English));
        Assert.AreEqual(Form("  <Label Name=\"b\" />\n  <Label Name=\"a\" Left=\"5\" Top=\"6\" TabIndex=\"1\" />"), Applied(cut, FormDesign.Paste(cut, Copied(text, "a"), null, null, English)));
    }

    [TestMethod]
    public void Paste_OfTwoElementsOfAControlArray_MakesNoArray()
    {
        var text = Form("  <Label Name=\"a\" Index=\"0\" />\n  <Label Name=\"a\" Index=\"1\" Left=\"50\" />");
        var copy = FormDesign.Copy(text, [new("a", 0), new("a", 1)], English).Elements;
        var empty = Form("  <!-- none -->");
        var edit = FormDesign.Paste(empty, copy, null, null, English);
        Assert.DoesNotContain(" Index", Applied(empty, edit));
        CollectionAssert.AreEqual(new[] { Named("a"), Named("a1") }, edit.Select.ToArray());
    }

    [TestMethod]
    [DataRow("<TextBox Name=\"a\" Top=\"5\" Width=\"40\" Anchor=\"Top, Right\" Margin=\"0, 0, 20, 0\" TabIndex=\"0\" />",
        "<TextBox Name=\"a1\" Top=\"13\" Width=\"40\" Anchor=\"Top, Right\" Margin=\"0, 0, 12, 0\" TabIndex=\"1\" />", DisplayName = "held to the right")]
    [DataRow("<Line Name=\"a\" X1=\"1\" Y1=\"2\" X2=\"30\" Y2=\"40\" />", "<Line Name=\"a1\" X1=\"9\" Y1=\"10\" X2=\"38\" Y2=\"48\" />", DisplayName = "a line has ends")]
    [DataRow("<TextBox Name=\"a\" Dock=\"Top\" TabIndex=\"0\" />", "<TextBox Name=\"a1\" Dock=\"Top\" TabIndex=\"1\" />", DisplayName = "docked")]
    public void Paste_BesideTheOneCopied_GoesRightAndDown(string control, string expected)
    {
        var text = Form("  " + control);
        Assert.AreEqual(Form($"  {control}\n  {expected}"), Applied(text, FormDesign.Paste(text, Copied(text, "a"), null, null, English)));
    }

    [TestMethod]
    public void Paste_OfALine_CountsInTheScaleOfTheForm()
    {
        const string scale = " ScaleMode=\"User\" ScaleLeft=\"100\" ScaleTop=\"50\" ScaleWidth=\"960\" ScaleHeight=\"320\"";
        var text = Form("  <Line Name=\"a\" X1=\"110\" Y1=\"60\" X2=\"130\" Y2=\"90\" />", scale);
        Assert.Contains("<Line Name=\"a1\" X1=\"126\" Y1=\"68\" X2=\"146\" Y2=\"98\" />", Applied(text, FormDesign.Paste(text, Copied(text, "a"), null, null, English)));
    }

    [TestMethod]
    public void Paste_KeepsAContextMenu_OnlyWhereTheFormHasIt()
    {
        var text = Form("  <Menu Name=\"mnuEdit\" />\n  <TextBox Name=\"a\" ContextMenu=\"mnuEdit\" />");
        var other = Form("  <Label Name=\"b\" />");
        var copy = Copied(text, "a");
        Assert.Contains("Name=\"a1\" ContextMenu=\"mnuEdit\"", Applied(text, FormDesign.Paste(text, copy, null, null, English)));
        Assert.DoesNotContain("ContextMenu", Applied(other, FormDesign.Paste(other, copy, null, null, English)));
    }

    [TestMethod]
    public void Paste_InAStack_WritesNoPlace_AndAPanelWithoutANameIsSelectedByItsNumber()
    {
        var text = Form("  <StackPanel>\n    <Label Name=\"a\" />\n  </StackPanel>\n  <WrapPanel Left=\"9\" Top=\"9\" GridRow=\"1\">\n    <Label Name=\"b\" />\n  </WrapPanel>");
        var copy = FormDesign.Copy(text, [DesignControl.OfPanel(1)], English).Elements;
        var edit = FormDesign.Paste(text, copy, DesignControl.OfPanel(0), null, English);
        Assert.AreEqual(text.Replace("<Label Name=\"a\" />\n", "<Label Name=\"a\" />\n    <WrapPanel>\n      <Label Name=\"b1\" TabIndex=\"1\" />\n    </WrapPanel>\n", StringComparison.Ordinal), Applied(text, edit));
        CollectionAssert.AreEqual(new[] { DesignControl.OfPanel(1) }, edit.Select.ToArray());
    }

    [TestMethod]
    public void Paste_WritesTheLineEndsAndTheNamespacesOfTheDocument()
    {
        var text = Form("  <Label Name=\"a\" />").ReplaceLineEndings("\r\n").Replace("<Form xmlns=", "<r:Form xmlns:r=", StringComparison.Ordinal)
            .Replace("<Label", "<r:Label", StringComparison.Ordinal).Replace("</Form", "</r:Form", StringComparison.Ordinal);
        var copy = Copied(Form("  <Frame Name=\"f\">\n    <Label Name=\"b\" />\n  </Frame>"), "f");
        var changed = Applied(text, FormDesign.Paste(text, copy, null, null, English));
        Assert.AreEqual(changed.ReplaceLineEndings("\r\n"), changed);
        Assert.IsNotNull(FormXaml.Read(changed).Form!.Find("b", null));
        Assert.Contains("<Label xmlns:r=", Copied(text, "a").Replace("r:Label", "Label", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("Hello", DisplayName = "a word")]
    [DataRow("", DisplayName = "nothing")]
    [DataRow("<Label Name=\"a\" />", DisplayName = "no namespace")]
    [DataRow("<Label xmlns=\"https://rubberduckvba.ca/schemas/rdforms\" Name=\"a\" />", DisplayName = "the former format")]
    [DataRow("<Form xmlns=\"https://rubberduckvba.ca/schemas/2026.1/rdforms\" Name=\"a\" />", DisplayName = "a form")]
    [DataRow("<Page xmlns=\"https://rubberduckvba.ca/schemas/2026.1/rdforms\" Name=\"a\" />", DisplayName = "a page")]
    [DataRow("<Gauge xmlns=\"https://rubberduckvba.ca/schemas/2026.1/rdforms\" Name=\"a\" />", DisplayName = "a class there is not")]
    [DataRow("<Label xmlns=\"https://rubberduckvba.ca/schemas/2026.1/rdforms\" Name=\"a\" Caption=\"{Binding X}\" />", DisplayName = "a binding")]
    [DataRow("</Copied><Copied>", DisplayName = "the end of an element")]
    public void Paste_OfWhatIsNotControls_IsRefused(string elements)
    {
        var edit = FormDesign.Paste(Form("  <Label Name=\"b\" />"), elements, null, null, English);
        Assert.IsNotNull(edit.Problem);
        Assert.IsEmpty(edit.Edits);
    }

    [TestMethod]
    public void Properties_SayTheSides_WhatIsInherited_AndTheColorsOfTheTheme()
    {
        var text = Form("  <Label Name=\"a\" Anchor=\"Right, Top\" />\n  <Label Name=\"b\" BackColor=\"Window\" />", " BackColor=\"#102030\"");
        DesignProperty Of(string text, string control, string property, bool isDark = false) =>
            FormDesign.PropertiesOf(text, [Named(control)], isDark, English)!.Single(each => each.Name == property);

        var anchor = Of(text, "a", "Anchor");
        Assert.AreEqual((DesignEditor.Sides, "Top, Right"), (anchor.Editor, anchor.Value));
        CollectionAssert.AreEqual(new[] { "Left", "Top", "Right", "Bottom" }, anchor.Choices.Select(choice => choice.Value).ToArray());
        Assert.AreEqual((true, true, "#102030"), (Of(text, "a", "BackColor").IsInherited, Of(text, "a", "BackColor").IsDefault, Of(text, "a", "BackColor").Value));
        Assert.IsFalse(Of(text, "b", "BackColor").IsInherited);
        Assert.IsFalse(Of(text, "a", "ForeColor").IsInherited, "the form sets none");

        string? Window(string text, bool isDark) => Of(text, "b", "BackColor", isDark).Choices.Single(choice => choice.Value == "Window").Color;
        Assert.AreEqual("#FFFFFF", Window(text, false));
        Assert.AreNotEqual("#FFFFFF", Window(text, true));
        Assert.AreEqual("#FFFFFF", Window(text.Replace("Name=\"Form1\"", "Name=\"Form1\" Theme=\"Light\"", StringComparison.Ordinal), true));
    }
}
