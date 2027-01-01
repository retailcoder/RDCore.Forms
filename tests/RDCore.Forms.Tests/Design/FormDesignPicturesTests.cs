using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using static RDCore.Forms.Tests.Model.TestPictures;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Design;

// The pictures of a 2026.1 document in a designer's property list: each is the path of its file, which nothing here opens.
[TestClass]
public sealed class FormDesignPicturesTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-CA");

    private static readonly string InForm = Convert.ToBase64String(Bitmap2x2);

    private static readonly string Document = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Icon='assets/app.ico'>
          <!-- the logo -->
          <Image Name="Logo" Picture="assets/logo.png" Left="8" /> <!-- beside -->
          <Image Name="Same" Picture="assets/logo.png" />
          <Image Name="Held" Picture="{InForm}" />
          <Image Name="HeldToo" Picture="{InForm}" />
          <Image Name="None" />
          <Image Name="Long"><Image.Picture>assets/long.png</Image.Picture></Image>
        </Form>
        """;

    private static DesignProperty Property(string controls, string name, string culture = "en-CA") =>
        FormDesign.PropertiesOf(Document, Named(controls), CultureInfo.GetCultureInfo(culture))!.Single(p => p.Name == name);

    private static DesignControl[] Named(string controls) =>
        [.. controls.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(name => new DesignControl(name, null))];

    private static string Applied(string document, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        return edit.Edits.OrderByDescending(e => e.Offset).Aggregate(document, (text, e) => text.Remove(e.Offset, e.Length).Insert(e.Offset, e.Text));
    }

    [TestMethod]
    [DataRow("", "Icon", "assets/app.ico", false, null)]
    [DataRow("Logo", "Picture", "assets/logo.png", false, null)]
    [DataRow("Long", "Picture", "assets/long.png", false, null)]
    [DataRow("Logo", "MouseIcon", "", true, null)]
    [DataRow("None", "Picture", "", true, null)]
    [DataRow("Held", "Picture", "", false, "(in the form itself)")]
    [DataRow("Logo Same", "Picture", "assets/logo.png", false, null)]
    [DataRow("Held HeldToo", "Picture", "", false, "(in the form itself)")]
    [DataRow("Logo Long", "Picture", null, false, null)]
    [DataRow("Held None", "Picture", null, false, null)]
    [DataRow("None Held", "Picture", null, false, null)]
    [DataRow("Logo None", "Picture", null, false, null)]
    public void APicture_IsThePathOfItsFile_AndOneInTheDocumentSaysSo(string controls, string name, string? path, bool isDefault, string? display)
    {
        var property = Property(controls, name);

        Assert.AreEqual((path, isDefault, display, DesignEditor.Picture, false),
            (property.Value, property.IsDefault, property.Display, property.Editor, property.IsReadOnly));
    }

    [TestMethod]
    public void APictureInTheDocument_SaysSoInTheClientsLanguage() =>
        Assert.AreEqual("(dans le formulaire même)", Property("Held", "Picture", "fr-CA").Display);

    [TestMethod]
    public void AnIconAndAPointer_TakeIconsAndCursors_AndAPictureTakesMore()
    {
        string[] icons = ["ico", "cur"];

        CollectionAssert.AreEqual(icons, Property("", "Icon").PictureExtensions.ToArray());
        CollectionAssert.AreEqual(icons, Property("Logo", "MouseIcon").PictureExtensions.ToArray());
        CollectionAssert.IsSubsetOf(new[] { "png", "jpg", "bmp", "gif", "ico" }, Property("Logo", "Picture").PictureExtensions.ToArray());
        Assert.IsEmpty(Property("Logo", "Name").PictureExtensions);
    }

    [TestMethod]
    [DataRow("", "icon", "assets/b.ico", "Icon='assets/app.ico'", "Icon='assets/b.ico'", DisplayName = "another file")]
    [DataRow("Logo", "Picture", @"assets\sub\a & b.png", "Picture=\"assets/logo.png\" Left", "Picture=\"assets/sub/a &amp; b.png\" Left", DisplayName = "folders and XML")]
    [DataRow("None", "Picture", "a.png", "Name=\"None\"", "Name=\"None\" Picture=\"a.png\"", DisplayName = "a first picture")]
    [DataRow("Long", "Picture", "a.png", "assets/long.png", "a.png", DisplayName = "an element")]
    [DataRow("Logo", "Picture", "", " Picture=\"assets/logo.png\" Left", " Left", DisplayName = "no picture")]
    [DataRow("Logo", "Picture", null, " Picture=\"assets/logo.png\" Left", " Left", DisplayName = "the default")]
    [DataRow("Logo", "Picture", "assets/logo.png", "", "", DisplayName = "the same file")]
    public void APath_ReplacesThePicture_AndNothingElseOfTheText(string control, string property, string? path, string before, string after)
    {
        var expected = before.Length == 0 ? Document : Document.Replace(before, after);

        Assert.AreEqual(expected, Applied(Document, FormDesign.Set(Document, Named(control), property, path, English)));
    }

    [TestMethod]
    [DataRow("assets/new.png")]
    [DataRow("")]
    public void APictureInTheDocument_IsReplacedByAPath_OrRemoved(string path)
    {
        var text = Applied(Document, FormDesign.Set(Document, Named("Held HeldToo"), "Picture", path, English));

        Assert.DoesNotContain(InForm, text);
        foreach (var name in new[] { "Held", "HeldToo" })
        {
            var image = FormXaml.Read(text).Form!.Find(name)!;
            Assert.AreEqual((path.Length == 0 ? null : path, false), (image.PicturePath(P.Picture), image.IsSet(P.Picture)));
        }
    }

    [TestMethod]
    [DataRow("logo", DisplayName = "a text with no extension, which would be read as the picture itself")]
    [DataRow("a\u0001.png", DisplayName = "a character that XML does not allow")]
    public void ATextThatIsNoPath_IsRefused(string value)
    {
        var edit = FormDesign.Set(Document, Named("Logo"), "Picture", value, English);

        Assert.IsEmpty(edit.Edits);
        StringAssert.Contains(edit.Problem, "assets/logo.png");
    }

    [TestMethod]
    public void AFormerDocument_HasNoPaths_SoItsPicturesAreReadOnly()
    {
        var former = $"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"Form1\" Picture=\"{InForm}\" />";

        var property = FormDesign.PropertiesOf(former, [], English)!.Single(p => p.Name == "Picture");

        Assert.AreEqual(("", false, DesignEditor.None, true), (property.Value, property.IsDefault, property.Editor, property.IsReadOnly));
        Assert.IsNotNull(FormDesign.Set(former, [], "Picture", "assets/logo.png", English).Problem);
    }
}
