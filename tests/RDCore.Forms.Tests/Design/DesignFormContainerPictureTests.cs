using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

// The picture of a container without what is in it, which a designer shows its controls over as they make room.
[TestClass]
public sealed class DesignFormContainerPictureTests
{
    private const string Gray = "808080";
    private const string Blue = "102030";
    private const string Place = "Left=\"20\" Top=\"30\" Width=\"200\" Height=\"120\" ";
    private const string Red = "<Label Name=\"red\" Caption=\"\" BackColor=\"#FF0000\" Left=\"30\" Top=\"24\" Width=\"60\" Height=\"40\" />";
    private const string Whole = "Anchor=\"Left, Top, Right, Bottom\" ";

    private static string Form(string inner, string colours = "BackColor=\"#808080\"") =>
        $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"frm\" Width=\"300\" Height=\"200\" {colours}>{inner}</Form>";

    [TestMethod]
    [DataRow("<StackPanel Name=\"c\" BackColor=\"#102030\" Padding=\"8\" " + Place + ">" + Red + "</StackPanel>", "c", Blue, DisplayName = "a StackPanel with a colour and padding")]
    [DataRow("<StackPanel Name=\"c\" " + Place + ">" + Red + "</StackPanel>", "C", Gray, DisplayName = "one without a colour, by its name in another case")]
    [DataRow("<WrapPanel " + Place + ">" + Red + "</WrapPanel>", null, Gray, DisplayName = "a WrapPanel without a name")]
    [DataRow("<DockPanel Name=\"c\" BackColor=\"#102030\" " + Place + "><Label Name=\"red\" Caption=\"\" BackColor=\"#FF0000\" Dock=\"Left\" Width=\"60\" /></DockPanel>", "c", Blue, DisplayName = "a DockPanel")]
    [DataRow("<GridPanel Name=\"c\" BackColor=\"#102030\" ColumnWidths=\"100, *\" RowHeights=\"70, *\" " + Place + ">" + Red + "</GridPanel>", "c", Blue, DisplayName = "a GridPanel, whose cells keep their lines")]
    [DataRow("<StackPanel Name=\"out\" BackColor=\"#102030\" " + Place + "><Label Name=\"first\" Caption=\"1\" Width=\"60\" Height=\"20\" /><StackPanel Name=\"c\" Height=\"60\">" + Red + "</StackPanel></StackPanel>", "c", Blue, DisplayName = "a panel in a panel, which shows through it")]
    [DataRow("<StackPanel Name=\"c\" BackColor=\"#102030\" " + Place + "><GridPanel ColumnWidths=\"100, *\" Height=\"90\">" + Red + "</GridPanel></StackPanel>", "c", Blue, DisplayName = "a panel around one without a name, whose lines go too")]
    [DataRow("<Frame Name=\"c\" Caption=\"Frame\" BackColor=\"#102030\" " + Place + ">" + Red + "</Frame>", "c", Blue, DisplayName = "a Frame")]
    [DataRow("<Frame Name=\"c\" Caption=\"Frame\" BackColor=\"#102030\" ScrollHeight=\"400\" ScrollTop=\"10\" " + Place + ">" + Red + "</Frame>", "c", Blue, DisplayName = "a scrolled Frame, which keeps its scroll bar")]
    [DataRow("<PictureBox Name=\"c\" BackColor=\"#102030\" " + Place + ">" + Red + "</PictureBox>", "c", Blue, DisplayName = "a PictureBox")]
    [DataRow("<MultiPage Name=\"c\" " + Place + "><Page Name=\"p\" Caption=\"One\" BackColor=\"#102030\">" + Red + "</Page><Page Name=\"q\" Caption=\"Two\" /></MultiPage>", "c", Blue, DisplayName = "a page")]
    [DataRow("<MultiPage Name=\"m\" " + Place + "><Page Name=\"p\" Caption=\"One\" BackColor=\"#102030\"><GridPanel ColumnWidths=\"100, *\" " + Whole + ">" + Red + "</GridPanel></Page></MultiPage>", null, Blue, DisplayName = "the panel that is a page itself")]
    [DataRow(Red, "", Gray, DisplayName = "the form")]
    [DataRow("<StackPanel Name=\"c\" BackColor=\"#102030\" " + Place + " />" + Red, "c", Blue, DisplayName = "a panel with a control over it")]
    [DataRow("<StackPanel Name=\"c\" BackColor=\"#102030\" " + Place + " /><Gizmo Name=\"red\" Left=\"60\" Top=\"60\" Width=\"40\" Height=\"40\" />", "c", Blue, DisplayName = "a panel with a control over it that RDForms does not have")]
    public void AContainer_IsInThePicture_AsItIsWithoutItsControls(string inner, string? name, string background)
    {
        foreach (var scale in new[] { 1, 1.5 })
        {
            var (whole, alone, places) = Headless.Headless.Run(() =>
            {
                using var design = new DesignForm();
                design.Read(Form(inner));
                // null is the panel without a name, and no name the form.
                var container = name is null ? DesignControl.OfPanel(0) : name.Length == 0 ? null : new DesignControl(name, null);
                return (design.Draw(scale)!, design.DrawContainer(container, null, scale), design.Places);
            });
            var at = name switch
            {
                null => places.ToList().FindIndex(place => place.Control?.Panel == 0),
                "" => 0,
                _ => places.ToList().FindIndex(place => string.Equals(place.Name, name, StringComparison.OrdinalIgnoreCase)),
            };
            var area = at == 0 ? places[0].Bounds : places[at].Client!.Value;
            var (left, top) = (Pixel(area.X), Pixel(area.Y));
            var red = places.Single(place => place.Name == "red").Bounds.Center;

            Assert.IsNotNull(alone);
            Assert.AreEqual((Pixel(area.Right) - left, Pixel(area.Bottom) - top, scale), (alone.Width, alone.Height, alone.Scale));
            Assert.AreNotEqual(background, ColorAt(whole, Pixel(red.X), Pixel(red.Y)), "the form's picture has the control");
            Assert.AreEqual(background, ColorAt(alone, Pixel(red.X) - left, Pixel(red.Y) - top));
            // around what was left out, it is the form's picture.
            var leftOut = places.Skip(at + 1).Select(place => place.Bounds.Inflate(1)).ToList();
            for (var y = 0; y < alone.Height; y++)
            {
                for (var x = 0; x < alone.Width; x++)
                {
                    var point = new Point((x + left) / scale, (y + top) / scale);
                    if (!leftOut.Any(box => box.Contains(point)) && ColorAt(whole, x + left, y + top) != ColorAt(alone, x, y))
                        Assert.Fail($"At {point}, at scale {scale}: {ColorAt(alone, x, y)}, and {ColorAt(whole, x + left, y + top)} in the form's picture.");
                }
            }

            int Pixel(double value) => (int)Math.Round(value * scale, MidpointRounding.AwayFromZero);
        }
    }

    // A line of a cell goes on where a control was over it, and the outline of a panel in the container goes with the panel.
    [TestMethod]
    [DataRow("<GridPanel Name=\"c\" ColumnWidths=\"60, *\" " + Place + ">" + Red + "</GridPanel>", 59, 40, true, DisplayName = "a line of the container, under a control")]
    [DataRow("<GridPanel Name=\"c\" " + Place + "><StackPanel Left=\"30\" Top=\"20\" Width=\"60\" Height=\"60\" /></GridPanel>", 30, 40, false, DisplayName = "the outline of a panel in it")]
    [DataRow("<GridPanel Name=\"c\" " + Place + "><StackPanel Left=\"30\" Top=\"20\" Width=\"4\" Height=\"60\" /></GridPanel>", 30, 40, false, DisplayName = "the outline of a small one")]
    [DataRow("<GridPanel Name=\"c\" " + Place + "><StackPanel Left=\"20\" Top=\"20\" Padding=\"10\" Width=\"60\" Height=\"60\" /></GridPanel>", 30, 40, false, DisplayName = "the padding of a panel in it")]
    public void TheLinesOfAContainer_StayWithoutItsControls_AndThoseOfItsPanelsGo(string inner, int x, int y, bool stays)
    {
        var picture = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form(inner));
            return design.DrawContainer(new DesignControl("c", null), null)!;
        });

        Assert.AreEqual(stays, ColorAt(picture, x, y) != Gray);
    }

    [TestMethod]
    [DataRow("nothing", null, DisplayName = "a control the form does not have")]
    [DataRow("red", null, DisplayName = "a control that holds none")]
    [DataRow("m", 1, DisplayName = "a page that does not show")]
    [DataRow("hidden", null, DisplayName = "a panel on a page that does not show")]
    [DataRow("far", null, DisplayName = "a panel outside the form")]
    public void WhatThePictureDoesNotShow_HasNoPicture(string name, int? page)
    {
        var picture = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form(Red + "<MultiPage Name=\"m\" " + Place + "><Page Name=\"p\" /><Page Name=\"q\"><StackPanel Name=\"hidden\" Width=\"40\" Height=\"40\" /></Page></MultiPage>"
                + "<StackPanel Name=\"far\" Left=\"900\" Top=\"10\" Width=\"40\" Height=\"40\" />"));
            return design.DrawContainer(new DesignControl(name, null), page);
        });

        Assert.IsNull(picture);
    }

    [TestMethod]
    public void BeforeAFirstForm_ThereIsNoPicture() => Assert.IsNull(Headless.Headless.Run(() =>
    {
        using var design = new DesignForm();
        return design.DrawContainer(null, null);
    }));

    [TestMethod]
    public void AFormInTheEditorsTheme_HasItsContainersInItToo()
    {
        var (light, dark) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form("<StackPanel Name=\"c\" " + Place + ">" + Red + "</StackPanel>", "Theme=\"System\""));
            var before = Colors();
            design.IsDark = true;
            return (before, Colors());

            (string, string) Colors() => (ColorAt(design.DrawContainer(new DesignControl("c", null), null)!, 50, 20), ColorAt(design.Draw()!, 290, 190));
        });

        Assert.AreEqual((light.Item2, dark.Item2), (light.Item1, dark.Item1));
        Assert.AreNotEqual(light.Item1, dark.Item1);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true, DisplayName = "after a container could not be drawn")]
    public void TheFormsPicture_IsTheSameAfterwards(bool fails)
    {
        // a panel without a name has lines, which are left out in another way than the controls.
        var text = Form("<Label Name=\"first\" Left=\"240\" Top=\"10\" Width=\"40\" Height=\"20\" /><StackPanel Name=\"c\" " + Place + ">" + Red + "<StackPanel Padding=\"4\" Height=\"40\" /></StackPanel>");
        var (thrown, before, after) = Headless.Headless.Run(() =>
        {
            var failing = new Failing { Width = 40, Height = 20 };
            using var design = new DesignForm((component, files) => component.Name == "first" ? failing : RDFormsControls.Create(component, files));
            design.Read(text);
            var first = design.Draw(2)!;
            _ = design.Draw(1);
            failing.Fails = fails;
            var threw = false;
            try
            {
                _ = design.DrawContainer(new DesignControl("c", null), null);
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            failing.Fails = false;
            // the picture at another scale is drawn again.
            return (threw, first, design.Draw(2)!);
        });

        Assert.AreEqual(fails, thrown);
        Assert.IsTrue(before.Pixels.AsSpan().SequenceEqual(after.Pixels));
    }

    private sealed class Failing : Control
    {
        public bool Fails { get; set; }

        public override void Render(DrawingContext context)
        {
            if (Fails)
                throw new InvalidOperationException();
        }
    }

    private static string ColorAt(DesignPicture picture, int x, int y)
    {
        var at = (y * picture.Width + x) * 4;
        return $"{picture.Pixels[at + 2]:X2}{picture.Pixels[at + 1]:X2}{picture.Pixels[at]:X2}";
    }
}
