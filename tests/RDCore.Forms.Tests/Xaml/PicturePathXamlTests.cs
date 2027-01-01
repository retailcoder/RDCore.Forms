using System.Globalization;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using static RDCore.Forms.Tests.Model.TestPictures;
using K = RDCore.Forms.Xaml.FormXamlDiagnosticKind;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Xaml;

// A picture that a 2026.1 document names by the path of its file, which only the function given to the read opens.
[TestClass]
public sealed class PicturePathXamlTests
{
    private const string Missing = "'assets/none.png' is not there.";

    private static readonly byte[] AnIcon = Icon(1, PngHeader(2, 2));

    private static string Form(string body, string attributes = "") =>
        $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\"{attributes}>{body}</Form>";

    // The files of the tests, and each path that was asked for.
    private sealed class Files
    {
        public List<string> Asked { get; } = [];

        public byte[]? Open(string path, out string? problem)
        {
            Asked.Add(path);
            problem = null;
            switch (path)
            {
                case "assets/app.ico":
                    return AnIcon;
                case "assets/a.bmp":
                    return Bitmap2x2;
                case "assets/broken.png":
                    return [1, 2, 3];
                default:
                    problem = $"'{path}' is not there.";
                    return null;
            }
        }
    }

    private static T InCulture<T>(string name, Func<T> answer)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        try
        {
            return answer();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    private const string EveryPlace = """
        <Image Name="Image1" Picture="assets/a.bmp" MouseIcon="assets/app.ico" />
        <ListBox Name="List1"><ListBox.Items><ListItem Text="one" Icon="assets/a.bmp" /></ListBox.Items></ListBox>
        <StatusBar Name="StatusBar1"><StatusBar.Items><StatusBarItem Caption="one" Icon="assets/a.bmp" /></StatusBar.Items></StatusBar>
        <ImageList Name="ImageList1"><ImageList.ListImages><ListImage Picture="assets/a.bmp" /></ImageList.ListImages></ImageList>
        """;

    // Each picture of the document above, with its path.
    private static (byte[]? Picture, string? Path)[] PicturesOf(FormDefinition form)
    {
        var image = form.Find("Image1")!;
        var item = form.Find("List1")!.Get(P.Items).Single();
        var status = form.Find("StatusBar1")!.Get(P.StatusBarItems).Single();
        var listed = form.Find("ImageList1")!.Get(P.ListImages).Single();
        return
        [
            (form.Root.Get(P.Icon), form.Root.PicturePath(P.Icon)), (image.Get(P.Picture), image.PicturePath(P.Picture)),
            (image.Get(P.MouseIcon), image.PicturePath(P.MouseIcon)), (item.Icon, item.IconPath), (status.Icon, status.IconPath),
            (listed.Picture, listed.PicturePath),
        ];
    }

    private static readonly string[] EveryPath = ["assets/app.ico", "assets/a.bmp", "assets/app.ico", "assets/a.bmp", "assets/a.bmp", "assets/a.bmp"];

    [TestMethod]
    public void APath_GivesThePictureOfItsFile_EverywhereAPictureIsWritten_AndEachFileIsAskedForOnce()
    {
        var files = new Files();

        var read = FormXaml.Read(Form(EveryPlace, " Icon=\"assets/app.ico\""), files.Open);

        Assert.IsEmpty(read.Diagnostics, string.Join(Environment.NewLine, read.Diagnostics));
        var pictures = PicturesOf(read.Form!);
        CollectionAssert.AreEqual(new[] { AnIcon, Bitmap2x2, AnIcon, Bitmap2x2, Bitmap2x2, Bitmap2x2 }, pictures.Select(each => each.Picture).ToArray());
        CollectionAssert.AreEqual(EveryPath, pictures.Select(each => each.Path).ToArray());
        CollectionAssert.AreEqual(new[] { "assets/app.ico", "assets/a.bmp" }, files.Asked);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void APath_IsWrittenBackAsItWas_WhetherItsFileWasReadOrNot(bool isRead)
    {
        var document = Form(EveryPlace, " Icon=\"assets/app.ico\"");
        var read = isRead ? FormXaml.Read(document, new Files().Open) : FormXaml.Read(document);

        var again = FormXaml.Read(FormXaml.Write(read.Form!.Copy())).Form!;

        Assert.IsEmpty(read.Diagnostics);
        CollectionAssert.AreEqual(EveryPath, PicturesOf(again).Select(each => each.Path).ToArray());
        Assert.IsTrue(PicturesOf(again).All(each => each.Picture is null or []), "No file was asked for, so there is no picture.");
    }

    [TestMethod]
    public void AFormerDocument_HasNoPaths_AndAsksForNoFile()
    {
        var files = new Files();

        var read = FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"Form1\" Icon=\"assets/app.ico\">{EveryPlace}</Form>", files.Open);

        Assert.IsEmpty(files.Asked);
        Assert.IsNull(read.Form!.Root.PicturePath(P.Icon));
        Assert.AreEqual(new UnmodelledProperty("Icon", "assets/app.ico"), read.Form.Root.UnmodelledProperties.Single());
    }

    [TestMethod]
    public void APictureWithNoPeriodInItsText_IsInBase64()
    {
        var files = new Files();

        var root = FormXaml.Read(Form("", $" Icon=\"{Convert.ToBase64String(AnIcon)}\""), files.Open).Form!.Root;

        Assert.IsEmpty(files.Asked);
        CollectionAssert.AreEqual(AnIcon, root.Get(P.Icon));
        Assert.IsNull(root.PicturePath(P.Icon));
    }

    [TestMethod]
    [DataRow("assets/none.png", "en-US", "Image1.MouseIcon has no picture. 'assets/none.png' is not there.")]
    [DataRow("assets/broken.png", "en-US", "Image1.MouseIcon has no picture. 'assets/broken.png' is damaged, is larger than 16 MB, or is not a picture.")]
    [DataRow("assets/a.bmp", "en-US", "Image1.MouseIcon has no picture. 'assets/a.bmp' is not an icon or a cursor (.ico or .cur).")]
    [DataRow("assets/broken.png", "fr-CA", "Image1.MouseIcon n'a pas d'image. « assets/broken.png » est endommagé, dépasse 16 Mo ou n'est pas une image.")]
    [DataRow("assets/a.bmp", "fr-CA", "Image1.MouseIcon n'a pas d'image. « assets/a.bmp » n'est ni une icône ni un curseur (.ico ou .cur).")]
    public void AFileThatGivesNoPicture_IsReportedOnce_AndThePropertyIsAsIfItWereNotSet(string path, string culture, string message)
    {
        var read = InCulture(culture, () => FormXaml.Read(Form($"\n<Image Name=\"Image1\" MouseIcon=\"{path}\" />", " MouseIcon=\"assets/app.ico\""), new Files().Open));

        var reported = read.Diagnostics.Single();
        Assert.AreEqual((K.PictureNotRead, FormXamlSeverity.Warning, 2, message), (reported.Kind, reported.Severity, reported.Line, reported.Message));
        var image = read.Form!.Find("Image1")!;
        Assert.IsFalse(image.IsSet(P.MouseIcon));
        Assert.AreSame(AnIcon, image.Get(P.MouseIcon), "A control whose pointer is not set has its form's.");
        Assert.AreEqual(path, image.PicturePath(P.MouseIcon));
    }

    [TestMethod]
    public void AnItemWhoseFileGivesNoPicture_KeepsItsPlace_AndAProgramReadsNone()
    {
        var read = FormXaml.Read(Form("""
            <ImageList Name="ImageList1"><ImageList.ListImages><ListImage Picture="assets/none.png" /><ListImage Picture="assets/a.bmp" Name="a" /></ImageList.ListImages></ImageList>
            <ListBox Name="List1"><ListBox.Items><ListItem Text="one" Icon="assets/none.png" /></ListBox.Items></ListBox>
            <StatusBar Name="StatusBar1"><StatusBar.Items><StatusBarItem Caption="one" Icon="assets/none.png" /></StatusBar.Items></StatusBar>
            """), new Files().Open);

        CollectionAssert.AreEqual(
            new[] { $"ImageList1.ListImages(0).Picture has no picture. {Missing}", $"List1.Items(0).Icon has no picture. {Missing}", $"StatusBar1.Items(0).Icon has no picture. {Missing}" },
            read.Diagnostics.Select(each => each.Message).ToArray());
        var list = read.Form!.Find("ImageList1")!;
        var items = ListImages.Of(list);
        Assert.AreEqual(1, items.IndexOf(items["a"]));
        Assert.AreEqual(FormValue.FromObject(null), ItemClass.Of(items[0]).Member("Picture")!.Read(list, items[0]));
        Assert.IsNull(read.Form.Find("List1")!.Get(P.Items).Single().Icon);
        Assert.IsNull(read.Form.Find("StatusBar1")!.Get(P.StatusBarItems).Single().Icon);
    }

    [TestMethod]
    public void APath_IsForgotten_OnceTheProgramGivesAnotherPicture()
    {
        var form = FormXaml.Read(Form(EveryPlace, " Icon=\"assets/app.ico\""), new Files().Open).Form!;
        var image = form.Find("Image1")!;
        var item = form.Find("List1")!.Get(P.Items).Single();
        var listed = form.Find("ImageList1")!.Get(P.ListImages).Single();

        image.Set(P.Picture, Gif1x1);
        form.Root.Reset(P.Icon);

        Assert.IsNull(image.PicturePath(P.Picture));
        Assert.AreEqual("assets/app.ico", image.PicturePath(P.MouseIcon));
        Assert.IsNull(form.Root.PicturePath(P.Icon));
        Assert.IsNull((item with { Icon = Gif1x1 }).IconPath);
        Assert.AreEqual("assets/a.bmp", (item with { Tag = "x" }).IconPath);
        Assert.IsNull((listed with { Picture = Gif1x1 }).PicturePath);
        Assert.AreEqual("assets/a.bmp", (listed with { Tag = "x" }).PicturePath);
    }

    [TestMethod]
    public void WhatTheFormDeclares_HasThePathOfAPicture()
    {
        var declared = FormXamlDocumentReader.DescriptorOf(Form("", " Icon=\"assets/app.ico\""));

        Assert.AreEqual("assets/app.ico", declared.Properties["Icon"]);
    }

    [TestMethod]
    public void ADesignersPicture_ShowsTheFile_AndAnEditDecodesItNoMore() => UI.Run(() =>
    {
        string Document(string caption, string picture) => Form(
            $"<Label Name=\"Label1\" Caption=\"{caption}\" Left=\"40\" Top=\"40\" /><Image Name=\"Image1\" Picture=\"{picture}\" Left=\"0\" Top=\"0\" Width=\"2\" Height=\"2\" />",
            " Width=\"120\" Height=\"80\"");
        var files = new Files();
        using var byPath = new DesignForm();
        using var inBase64 = new DesignForm();
        byPath.Read(Document("one", "assets/a.bmp"), files.Open);
        inBase64.Read(Document("one", Convert.ToBase64String(Bitmap2x2)));
        CollectionAssert.AreEqual(inBase64.Draw()!.Pixels, byPath.Draw()!.Pixels);

        var decoded = RDFormsPicture.DecodesOnThisThread;
        byPath.Read(Document("two", "assets/a.bmp"), files.Open);
        byPath.Draw();

        Assert.AreEqual(decoded, RDFormsPicture.DecodesOnThisThread);
    });
}
