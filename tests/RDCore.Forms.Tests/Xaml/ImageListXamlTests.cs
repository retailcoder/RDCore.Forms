using RDCore.Forms.Model;
using RDCore.Forms.Tests.Model;
using RDCore.Forms.Xaml;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Xaml;

[TestClass]
public sealed class ImageListXamlTests
{
    private const string Ns = FormXaml.Namespace;

    private static FormXamlRead Read(string body) => FormXaml.Read($"<Form xmlns=\"{Ns}\" FormatVersion=\"1\" Name=\"Form1\">{body}</Form>");

    [TestMethod]
    public void AnImageListsPictures_AreWrittenAndReadBack_WithTheirNamesAndTags()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var imageList = new ComponentInstance(ComponentClasses.ImageList, "ImageList1").Set(P.ImageWidth, (short)2).Set(P.ImageHeight, (short)2)
            .Set(P.ListImages, [new ListImage(TestPictures.Bitmap2x2) { Name = "red", Tag = "first" }, new ListImage(TestPictures.Gif1x1)]);
        imageList.SetContainer(root);
        var written = FormXaml.Write(new FormDefinition(root));

        var read = FormXaml.Read(written);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        Assert.AreEqual(written, FormXaml.Write(read.Form!));
        CollectionAssert.AreEqual(imageList.Get(P.ListImages).ToArray(), read.Form!.Root.Contents.Single().Get(P.ListImages).ToArray());
        StringAssert.Contains(written, "<ImageList.ListImages>");
        StringAssert.Contains(written, $"<ListImage Picture=\"{Convert.ToBase64String(TestPictures.Bitmap2x2)}\" Name=\"red\" Tag=\"first\" />");
        StringAssert.Contains(written, $"<ListImage Picture=\"{Convert.ToBase64String(TestPictures.Gif1x1)}\" />");
    }

    [TestMethod]
    public void AnImageListWithNoListImagesWritten_HasNone_AndIsNotSet()
    {
        var imageList = Read("<ImageList Name=\"ImageList1\" />").Form!.Root.Contents.Single();

        Assert.IsEmpty(imageList.Get(P.ListImages));
        Assert.IsFalse(imageList.IsSet(P.ListImages));
    }

    [TestMethod]
    [DataRow("<ListImage Name=\"k\" />", DisplayName = "No Picture")]
    [DataRow("<ListImage Picture=\"not base64!\" />", DisplayName = "A Picture that is not base64")]
    [DataRow("<ListImage Picture=\"\" />", DisplayName = "A Picture of no bytes")]
    [DataRow("<Image Picture=\"R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==\" />", DisplayName = "Another element")]
    public void AListImageThatIsNotOne_IsKeptAsText_AndTheOthersAreRead(string item)
    {
        var read = Read($"<ImageList Name=\"ImageList1\"><ImageList.ListImages>{item}"
            + $"<ListImage Picture=\"{Convert.ToBase64String(TestPictures.Gif1x1)}\" Name=\"kept\" /></ImageList.ListImages></ImageList>");
        var imageList = read.Form!.Root.Contents.Single();

        Assert.AreEqual(K.UnmodelledElement, read.Diagnostics.Single().Kind);
        Assert.AreEqual("kept", imageList.Get(P.ListImages).Single().Name);
        Assert.HasCount(1, imageList.UnmodelledContents);
    }

    // RDCore.Forms 0.3 wrote a picture's name as its Key.
    [TestMethod]
    [DataRow("Key=\"open\"", DisplayName = "A Key")]
    [DataRow("Key=\"old\" Name=\"open\"", DisplayName = "Both: the Name")]
    public void AnOlderFilesKey_IsReadAsTheName_AndWrittenAsIt(string attributes)
    {
        var read = Read("<ImageList Name=\"ImageList1\"><ImageList.ListImages>"
            + $"<ListImage Picture=\"{Convert.ToBase64String(TestPictures.Gif1x1)}\" {attributes} /></ImageList.ListImages></ImageList>");

        Assert.IsEmpty(read.Diagnostics);
        Assert.AreEqual("open", read.Form!.Root.Contents.Single().Get(P.ListImages).Single().Name);
        var written = FormXaml.Write(read.Form);
        StringAssert.Contains(written, " Name=\"open\" />");
        Assert.IsFalse(written.Contains(" Key=", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("Name")]
    [DataRow("Key")]
    public void ANameAnotherPictureHas_IsReported_AndThePictureStaysWithNone(string attribute)
    {
        var gif = Convert.ToBase64String(TestPictures.Gif1x1);
        var read = Read("<ImageList Name=\"ImageList1\"><ImageList.ListImages>"
            + $"<ListImage Picture=\"{gif}\" {attribute}=\"a\" /><ListImage Picture=\"{gif}\" {attribute}=\"A\" /></ImageList.ListImages></ImageList>");
        var imageList = read.Form!.Root.Contents.Single();

        Assert.AreEqual(K.InvalidValue, read.Diagnostics.Single().Kind);
        CollectionAssert.AreEqual(new[] { "a", "" }, imageList.Get(P.ListImages).Select(image => image.Name).ToArray());
        Assert.AreEqual(new UnmodelledProperty($"ListImages(1).{attribute}", "A"), imageList.UnmodelledProperties.Single());
    }
}
