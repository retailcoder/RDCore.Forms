using System.Text;
using RDCore.Forms.Import.VB6;

namespace RDCore.Forms.Tests.Import;

[TestClass]
public sealed class DesignerFileTextTests
{
    [TestMethod]
    [DataRow(new byte[] { 0x43, 0x61, 0x66, 0xE9 }, 1252, "Café", DisplayName = "Windows-1252")]
    [DataRow(new byte[] { 0x43, 0x61, 0x66, 0xC3, 0xA9 }, 1252, "Café", DisplayName = "UTF-8")]
    [DataRow(new byte[] { 0xEF, 0xBB, 0xBF, 0x43, 0x61, 0x66, 0xC3, 0xA9 }, 1252, "Café", DisplayName = "UTF-8 with a byte order mark")]
    [DataRow(new byte[] { 0xE9 }, 1251, "й", DisplayName = "the code page the caller names")]
    public void ADesignerFile_IsReadInTheEncodingItIsIn(byte[] bytes, int codePage, string expected)
    {
        var ansi = CodePagesEncodingProvider.Instance.GetEncoding(codePage)!;

        Assert.AreEqual(expected, VB6FormReader.TextOf(bytes, ansi));
    }
}
