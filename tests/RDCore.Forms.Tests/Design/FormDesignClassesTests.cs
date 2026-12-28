using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class FormDesignClassesTests
{
    [TestMethod]
    public void TheToolbox_HasEveryControlADesignerAdds_AndThePage() =>
        CollectionAssert.AreEquivalent(
            ComponentClasses.AddableTo(ComponentClasses.Form).Append(ComponentClasses.Page).Select(c => c.ClassName).ToArray(),
            FormDesign.Classes(CultureInfo.GetCultureInfo("en-US")).Select(c => c.ClassName).ToArray());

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
