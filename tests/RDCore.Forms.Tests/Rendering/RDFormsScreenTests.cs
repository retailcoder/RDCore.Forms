using Avalonia;
using RDCore.Forms.Avalonia.Rendering;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

[TestClass]
public sealed class RDFormsScreenTests
{
    [TestMethod]
    [DataRow(1920, 1080, 1.0, false, 1920d, 1080d, DisplayName = "100%")]
    [DataRow(1920, 1080, 1.5, false, 1280d, 720d, DisplayName = "150%")]
    [DataRow(1366, 768, 1.25, false, 1093d, 614d, DisplayName = "125%, rounded to whole pixels")]
    [DataRow(2880, 1800, 2.0, true, 2880d, 1800d, DisplayName = "bounds already in points")]
    public void SizeOf_IsTheBounds_InPixelsOfANinetySixthOfAnInch(int width, int height, double scaling, bool inPoints, double expectedWidth, double expectedHeight)
    {
        Assert.AreEqual(new Size(expectedWidth, expectedHeight), RDFormsScreen.SizeOf(new PixelRect(0, 0, width, height), scaling, inPoints));
    }

    [TestMethod]
    public void Primary_GivesTheSizeOfThePlatformsScreen()
    {
        // Avalonia's headless platform has one screen, of 1920 x 1280 at 100%.
        Assert.AreEqual(new Size(1920, 1280), UI.Run(RDFormsScreen.Primary));
    }
}
