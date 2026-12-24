using RDCore.Forms.Model;
using static RDCore.Forms.Tests.Model.TestPictures;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// An ImageList's pictures as a program reaches them, without a view: ListImage, ListImages and the ImageList's ListImages property.
[TestClass]
public sealed class ListImagesTests
{
    private static ComponentInstance ImageList(params ListImage[] images) =>
        new ComponentInstance(ComponentClasses.ImageList, "ImageList1").Set(P.ListImages, images);

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    private static string Names(ListImages images) => string.Join(" ", images.Select(image => image.Name));

    [TestMethod]
    public void Of_IsAnImageLists_AndNoOtherComponents()
    {
        var imageList = ImageList();

        Assert.AreSame(imageList, ListImages.Of(imageList).Component);
        Assert.ThrowsExactly<ArgumentException>(() => ListImages.Of(new ComponentInstance(ComponentClasses.StatusBar, "Status1")));
    }

    [TestMethod]
    public void Add_GivesThePictureAdded_LastOrAtItsIndex_FoundByItsNameWithoutRegardToCase()
    {
        var imageList = ImageList();
        var images = ListImages.Of(imageList);

        images.Add("open", Bitmap2x2);
        images.Add(picture: Gif1x1);
        var first = images.Add("save", Gif1x1, 0);

        Assert.AreEqual("save open ", Names(images));
        Assert.AreSame(first, images["SAVE"]);
        CollectionAssert.AreEqual(new[] { Gif1x1, Bitmap2x2, Gif1x1 }, imageList.Get(P.ListImages).Select(image => image.Picture).ToArray());
    }

    [TestMethod]
    public void APictureThereIsNoneOf_Is381_AndANameAnotherHas5_AndNothingChanges()
    {
        var images = ListImages.Of(ImageList(new(Gif1x1) { Name = "a" }, new(Gif1x1) { Name = "b" }));

        foreach (var index in new[] { -1, 2 })
        {
            Assert.AreEqual(381, CodeOf(() => _ = images[index]), $"{index}");
            Assert.AreEqual(381, CodeOf(() => images.Remove(index)), $"{index}");
        }

        Assert.AreEqual(381, CodeOf(() => images.Add("c", Gif1x1, 3)));
        Assert.AreEqual(381, CodeOf(() => _ = images["c"]));
        Assert.AreEqual(381, CodeOf(() => images.Remove("c")));
        Assert.AreEqual(5, CodeOf(() => images.Add("A", Gif1x1)));
        Assert.AreEqual(5, CodeOf(() => images.Replace(1, images[1] with { Name = "A" })));
        Assert.IsFalse(P.ListImages.Accepts(new ListImage[] { new(Gif1x1) { Name = "a" }, new(Gif1x1) { Name = "A" } }));
        Assert.AreEqual("a b", Names(images));
    }

    [TestMethod]
    public void NoPicture_OrOneThatIsRefused_Is481_AddedOrGiven()
    {
        var images = ListImages.Of(ImageList(new ListImage(Gif1x1) { Name = "a" }));

        List<byte[]?> none = [null, [], Hex("89504E47")];
        foreach (var refused in none)
            Assert.AreEqual(481, CodeOf(() => images.Add("b", refused)));
        foreach (var refused in none.Skip(1))
            Assert.AreEqual(481, CodeOf(() => images.Replace(0, images[0] with { Picture = refused! })));

        Assert.AreSame(Gif1x1, images.Single().Picture);
        images.Replace(0, images[0] with { Picture = Bitmap2x2 });
        Assert.AreSame(Bitmap2x2, images[0].Picture);
    }

    // A form's file can hold a picture that is refused where it is shown: the item it is on still takes a name.
    [TestMethod]
    public void ARefusedPictureOfTheFile_StaysItsItems_AsTheItemIsRenamed()
    {
        var refused = Hex("89504E47");
        var images = ListImages.Of(ImageList(new ListImage(refused)));

        images.Replace(0, images[0] with { Name = "a" });

        Assert.AreSame(refused, images["a"].Picture);
    }

    [TestMethod]
    public void Remove_TakesAPictureOutByItsIndexOrItsName_AndClearEveryOne()
    {
        var images = ListImages.Of(ImageList(new(Gif1x1) { Name = "a" }, new(Gif1x1) { Name = "b" }, new(Gif1x1) { Name = "c" }, new(Gif1x1) { Name = "d" }));

        images.Remove("B");
        Assert.AreEqual("a c d", Names(images));
        images.Remove(0);
        Assert.AreEqual("c d", Names(images));
        images.Clear();
        Assert.AreEqual(0, images.Count);
    }

    [TestMethod]
    public void TwoPictures_AreEqual_WhereTheirBytesNamesAndTagsAreTheSame()
    {
        ListImage first = new([1, 2]) { Name = "n", Tag = "t" }, second = new([1, 2]) { Name = "n", Tag = "t" };

        Assert.AreEqual(first, second);
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        foreach (var other in new[] { first with { Name = "" }, first with { Tag = "" }, first with { Picture = [1, 3] } })
            Assert.AreNotEqual(first, other);
    }

    [TestMethod]
    public void ACopiedImageListsPictures_AreItsOwn()
    {
        var imageList = ImageList(new ListImage(Gif1x1) { Name = "a", Tag = "t" });
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        imageList.SetContainer(root);

        var copy = new FormDefinition(root).Copy().Find("ImageList1")!;

        CollectionAssert.AreEqual(imageList.Get(P.ListImages).ToArray(), copy.Get(P.ListImages).ToArray());
        Assert.AreEqual(-1, ListImages.Of(copy).IndexOf(imageList.Get(P.ListImages)[0]));
    }
}
