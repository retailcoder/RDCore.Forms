using System.Globalization;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Xaml;
using static RDCore.Forms.Tests.Model.TestPictures;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Design;

// The picture files of a document that stays the same are read again once the host says that they changed.
[TestClass]
public sealed class DesignFormPictureFilesTests
{
    private static readonly string Document = $"""
        <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Icon="app.ico" Width="200" Height="140">
          <Image Name="Image1" Picture="a.bmp" Left="0" Top="0" Width="10" Height="10" />
          <Image Name="Image2" Picture="a.bmp" Left="20" Top="0" Width="10" Height="10" />
          <PictureBox Name="Picture1" Picture="a.bmp" Left="0" Top="20" Width="60" Height="40"><Label Name="Label1" Caption="On it" Left="10" Top="10" Width="40" Height="17" /></PictureBox>
          <MultiPage Name="Pages" Left="80" Top="20" Width="100" Height="80"><Page Name="One" Caption="One" /><Page Name="Two" Caption="Two" /></MultiPage>
        </Form>
        """;

    private static readonly DesignControl Box = new("Picture1", null);

    // The files there are, and each path that was asked for.
    private sealed class Files
    {
        public Dictionary<string, byte[]> There { get; } = [];

        public List<string> Asked { get; } = [];

        public byte[]? Open(string path, out string? problem)
        {
            Asked.Add(path);
            problem = There.ContainsKey(path) ? null : $"'{path}' is not there.";
            return There.GetValueOrDefault(path);
        }
    }

    private static Files FilesOf(string picture)
    {
        var files = new Files();
        if (picture == "none")
            return files;
        var content = (byte[])Bitmap2x2.Clone();
        if (picture == "grey")
            content.AsSpan(54).Fill(0x80);
        files.There["a.bmp"] = content;
        files.There["app.ico"] = Icon(1, PngHeader(2, 2));
        return files;
    }

    [TestMethod]
    [DataRow("none", "colours", DisplayName = "put back")]
    [DataRow("colours", "none", DisplayName = "gone")]
    [DataRow("colours", "grey", DisplayName = "changed")]
    public void AChangedFile_IsShownAsOnANewForm_AndTheFormIsNotMadeAgain(string before, string after) => UI.Run(() =>
    {
        using var form = new DesignForm();
        form.Read(Document, FilesOf(before).Open);
        form.ShowPage("Pages", null, 1);
        var (whole, box) = (form.Draw()!.Pixels, form.DrawContainer(Box, null)!.Pixels);
        var made = form.Rebuilds;
        using var anew = new DesignForm();
        var expected = anew.Read(Document, FilesOf(after).Open);
        anew.ShowPage("Pages", null, 1);

        form.ForgetPictureFiles();
        var edit = form.Place(Document, [new DesignMove(new DesignControl("Image1", null), 5, 5, 10, 10)], CultureInfo.InvariantCulture);
        var read = form.Read(Document, FilesOf(after).Open);

        Assert.IsNull(edit.Problem);
        CollectionAssert.AreEqual(expected.Diagnostics.ToArray(), read.Diagnostics.ToArray());
        CollectionAssert.AreNotEqual(whole, form.Draw()!.Pixels);
        CollectionAssert.AreEqual(anew.Draw()!.Pixels, form.Draw()!.Pixels);
        CollectionAssert.AreNotEqual(box, form.DrawContainer(Box, null)!.Pixels);
        CollectionAssert.AreEqual(anew.DrawContainer(Box, null)!.Pixels, form.DrawContainer(Box, null)!.Pixels);
        Assert.AreEqual(1, form.Places.Single(place => place.Name == "Pages").SelectedPage);
        Assert.AreEqual(made, form.Rebuilds);
    });

    [TestMethod]
    public void FilesThatAreTheSame_AreAskedForOnceMore_AndThePictureStays() => UI.Run(() =>
    {
        var files = FilesOf("colours");
        using var form = new DesignForm();
        form.Read(Document, files.Open);
        var picture = form.Draw();
        files.Asked.Clear();

        form.ForgetPictureFiles();
        form.Read(Document, files.Open);
        form.Read(Document, files.Open);

        CollectionAssert.AreEquivalent(new[] { "app.ico", "a.bmp" }, files.Asked);
        Assert.AreSame(picture, form.Draw());
    });

    [TestMethod]
    public void ADocumentWithNoPictureFile_IsNotReadAgain() => UI.Run(() =>
    {
        const string document = $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"Form1\" />";
        using var form = new DesignForm();
        var read = form.Read(document, FilesOf("colours").Open);

        form.ForgetPictureFiles();

        Assert.AreSame(read, form.Read(document, FilesOf("colours").Open));
    });
}
