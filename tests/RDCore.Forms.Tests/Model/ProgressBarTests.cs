using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

[TestClass]
public sealed class ProgressBarTests
{
    // A refused assignment is a program's 380.
    [TestMethod]
    [DataRow(10d, 50d, 10d, true)]
    [DataRow(10d, 50d, 50d, true)]
    [DataRow(10d, 50d, 9.99d, false)]
    [DataRow(10d, 50d, 50.01d, false)]
    [DataRow(50d, 10d, 30d, true, DisplayName = "Min is the greater")]
    [DataRow(50d, 10d, 51d, false, DisplayName = "Min is the greater, and Value past it")]
    [DataRow(10d, 50d, double.NaN, false)]
    public void AProgram_SetsAValueFromMinToMax_AndNoOther(double min, double max, double value, bool accepted)
    {
        var bar = new ComponentInstance(ComponentClasses.ProgressBar, "Bar1").Set(P.ProgressBarMin, min).Set(P.ProgressBarMax, max).Set(P.ProgressBarValue, 20d);

        Assert.AreEqual(accepted, bar.TrySet(P.ProgressBarValue, value));
        Assert.AreEqual(accepted ? value : 20d, bar.Get(P.ProgressBarValue));
    }

    [TestMethod]
    public void MinAndMax_AreNumbers()
    {
        var bar = new ComponentInstance(ComponentClasses.ProgressBar, "Bar1");

        Assert.IsFalse(bar.TrySet(P.ProgressBarMin, double.NaN));
        Assert.IsFalse(bar.TrySet(P.ProgressBarMax, double.PositiveInfinity));
        Assert.AreEqual((0d, 100d, 0d), (bar.Get(P.ProgressBarMin), bar.Get(P.ProgressBarMax), bar.Get(P.ProgressBarValue)));
    }
}
