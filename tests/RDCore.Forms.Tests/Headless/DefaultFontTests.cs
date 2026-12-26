using Avalonia.Media;
using RDCore.Forms.Avalonia;

namespace RDCore.Forms.Tests.Headless;

[TestClass]
public sealed class DefaultFontTests
{
    [TestMethod]
    [DataRow(null, 0, DisplayName = "no default name, no font")]
    [DataRow("", 1, DisplayName = "an empty default name, an empty family name")]
    public void WhereTheSystemGivesNoDefaultFont_TheCarriedInterIsTheDefault(string? systemDefault, int emptyFamilyNames)
    {
        var name = RDFormsApplication.OptionsWhereNoFontIsDefault(systemDefault, Enumerable.Repeat("", emptyFamilyNames))?.DefaultFamilyName;

        Assert.IsNotNull(name);
        var family = Headless.Run(() => FontManager.Current.TryGetGlyphTypeface(new Typeface(name), out var typeface) ? typeface.FamilyName : null);
        Assert.AreEqual("Inter", family);
    }

    [TestMethod]
    [DataRow("Segoe UI", "", DisplayName = "a default name, no installed font")]
    [DataRow("", "DejaVu Sans", DisplayName = "no default name, an installed font")]
    public void WhereTheSystemGivesADefaultFont_ItIsLeftAlone(string systemDefault, string installed)
        => Assert.IsNull(RDFormsApplication.OptionsWhereNoFontIsDefault(systemDefault, [installed]));
}
