using System.Globalization;
using Avalonia;
using Avalonia.Media;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Headless;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class FormDesignClassesTests
{
    [TestMethod]
    public void TheToolbox_HasEveryControlADesignerAdds_AndThePage_AndThePanels() =>
        CollectionAssert.AreEquivalent(
            ComponentClasses.AddableTo(ComponentClasses.Form).Append(ComponentClasses.Page).Concat(ComponentClasses.All.Where(ComponentClasses.IsPanel)).Select(c => c.ClassName).ToArray(),
            FormDesign.Classes(CultureInfo.GetCultureInfo("en-US")).Select(c => c.ClassName).ToArray());

    // A designer asks the same list what a user can do with a control that the form has already.
    [TestMethod]
    public void ATabStrip_IsNotOffered_AndIsStillMovedAndSized()
    {
        var kept = FormDesign.Classes(CultureInfo.InvariantCulture).Single(c => !c.IsOffered);

        Assert.AreEqual(("TabStrip", true, true), (kept.ClassName, kept.CanMove, kept.CanResize));
    }

    [TestMethod]
    public void TheFourPanels_AreMarked() =>
        CollectionAssert.AreEquivalent(new[] { "StackPanel", "WrapPanel", "GridPanel", "DockPanel" },
            FormDesign.Classes(CultureInfo.InvariantCulture).Where(c => c.IsPanel).Select(c => c.ClassName).ToArray());

    [TestMethod]
    public void EveryText_IsThere_InBothLanguages()
    {
        var french = DesignTexts.Texts.GetResourceSet(CultureInfo.GetCultureInfo("fr"), createIfNotExists: true, tryParents: false)!;
        var english = DesignTexts.Texts.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!;
        CollectionAssert.AreEquivalent(Keys(english), Keys(french));

        foreach (var added in FormDesign.Classes(CultureInfo.GetCultureInfo("fr-CA")))
        {
            Assert.IsFalse(added.Label.StartsWith("Class.", StringComparison.Ordinal), added.Label);
            Assert.IsFalse(added.Group.StartsWith("Group.", StringComparison.Ordinal), added.Group);
        }

        static string[] Keys(System.Resources.ResourceSet texts) =>
            [.. texts.Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key)];
    }

    [TestMethod]
    public void EveryClass_HasAnIconOfItsOwn_ThatStaysInItsBox() => Headless.Headless.Run(() =>
    {
        var classes = FormDesign.Classes(CultureInfo.InvariantCulture);
        // Skia measures a curve in single precision: a shape that reaches the edge may pass it by less than this.
        var box = new Rect(0, 0, 16, 16).Inflate(0.001);

        foreach (var added in classes)
        {
            // F1 is Avalonia's word for the nonzero rule, which the path data alone does not say.
            var bounds = StreamGeometry.Parse("F1 " + added.Icon).Bounds;

            Assert.IsTrue(bounds.Width > 0 && bounds.Height > 0 && box.Contains(bounds), $"{added.ClassName}: {bounds}");
        }
        Assert.AreEqual(classes.Count, classes.Select(c => c.Icon).Distinct(StringComparer.Ordinal).Count());
    });

    [TestMethod]
    [DataRow("TextBox", false, true, true)]
    [DataRow("Frame", true, true, true)]
    [DataRow("Timer", false, true, false)]
    [DataRow("Line", false, true, true)]
    [DataRow("Page", true, false, false)]
    [DataRow("StatusBar", false, false, true)]
    public void AClass_SaysWhatAUserCanDoWithIt(string name, bool isContainer, bool canMove, bool canResize)
    {
        var found = FormDesign.Classes(CultureInfo.InvariantCulture).Single(c => c.ClassName == name);

        Assert.AreEqual((isContainer, canMove, canResize), (found.IsContainer, found.CanMove, found.CanResize));
    }
}
