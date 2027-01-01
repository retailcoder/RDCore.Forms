using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// An ImageList's ListImages, as a program's code reads it on the form's window, which shows no control for the ImageList.
[TestClass]
public sealed class ImageListMemberTests
{
    [TestMethod]
    [DataRow(true, DisplayName = "On the form")]
    [DataRow(false, DisplayName = "In a Frame")]
    public void ListImages_AreTheImageListsPictures_AndCannotBeAssigned(bool onTheForm)
    {
        var (isImageList, error) = UI.Run(() =>
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            var frame = new ComponentInstance(ComponentClasses.Frame, "Frame1").Set(P.Width, 100d).Set(P.Height, 100d);
            frame.SetContainer(root);
            var imageList = new ComponentInstance(ComponentClasses.ImageList, "ImageList1");
            imageList.SetContainer(onTheForm ? root : frame);
            var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);

            var images = (ListImages)window.Invoke(imageList, M.ListImages, []).AsObject()!;
            var refused = Assert.ThrowsExactly<FormErrorException>(() => window.Assign(imageList, M.ListImages, [], FormValue.Nothing));
            return (ReferenceEquals(images.Component, imageList), refused.Error.Number);
        });

        Assert.IsTrue(isImageList);
        Assert.AreEqual(383, error);
    }
}
