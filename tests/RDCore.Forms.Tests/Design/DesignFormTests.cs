using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Design;
using RDCore.Forms.Tests.Headless;
using RDCore.Forms.Xaml;
using System.Globalization;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class DesignFormTests
{
    private const string Ns = "xmlns=\"https://rubberduckvba.ca/schemas/rdforms\"";

    private static string Form(string inner) => $"<Form {Ns} FormatVersion=\"2\" Name=\"frm\" Width=\"300\" Height=\"200\">{inner}</Form>";

    [TestMethod]
    public void AnOrdinaryForm_HasItsPlaces_AndAPicture()
    {
        var (places, picture, png) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form("""
                <Label Name="lbl" Caption="Name:" Left="8" Top="8" Width="60" Height="17" />
                <TextBox Name="txt" Left="80" Top="6" Width="120" Height="21" />
                <CommandButton Name="cmd" Caption="OK" Left="8" Top="40" Width="80" Height="25" />
                <Frame Name="fra" Caption="Box" Left="8" Top="80" Width="120" Height="80"><Label Name="in" Left="4" Top="4" Width="40" Height="17" /></Frame>
                <MultiPage Name="mp" Left="140" Top="40" Width="150" Height="120">
                  <Page Name="p1" Caption="One"><Label Name="a" Left="4" Top="4" Width="40" Height="17" /></Page>
                  <Page Name="p2" Caption="Two"><Label Name="b" Left="4" Top="4" Width="40" Height="17" /></Page>
                </MultiPage>
                """));
            var drawn = design.Draw()!;
            return (design.Places, drawn, drawn.ToPng());
        });

        var all = string.Join(Environment.NewLine, places);
        Assert.IsNull(places[0].Name);
        Assert.AreEqual(new Rect(0, 0, 300, 200), places[0].Bounds, all);
        Assert.AreEqual((300, 200), (picture.Width, picture.Height));
        var inner = places.Single(p => p.Name == "in");
        Assert.AreEqual(("fra", places.Single(p => p.Name == "fra").Inside + new Point(4, 4)), (inner.Parent!.Name, inner.Bounds.Position), all);
        var other = places.Single(p => p.Name == "b");
        Assert.AreEqual(("mp", 1, false, 40d), (other.Parent!.Name, other.Page, other.IsShown, other.Bounds.Width), all);
        CollectionAssert.AreEqual(new[] { "One", "Two" }, places.Single(p => p.Name == "mp").Pages.ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }

    // The picture says where a control is, and a move writes where it goes: the two speak of one rectangle.
    [TestMethod]
    public void AControlPutWhereItIs_StaysThere()
    {
        var culture = CultureInfo.GetCultureInfo("en-CA");
        var inside = FormDesign.Classes(culture).Where(c => c.ClassName != "Page" && !c.ClassName.EndsWith("Panel", StringComparison.Ordinal) && c.CanMove).ToArray();
        var document = Form("<Line Name=\"level\" X1=\"50\" Y1=\"100\" X2=\"150\" Y2=\"100\" /><Line Name=\"back\" X1=\"90\" Y1=\"20\" X2=\"30\" Y2=\"60\" />"
            + "<Frame Name=\"box\" Left=\"20\" Top=\"30\" Width=\"100\" Height=\"90\"><Line Name=\"held\" X1=\"5\" Y1=\"6\" X2=\"5\" Y2=\"40\" /></Frame>");
        foreach (var added in inside)
            document = Edited(document, FormDesign.Add(document, added.ClassName, null, null, 40, 50, null, null, culture));

        var (before, after) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(document);
            var places = design.Places.Where(p => p.Name is not null).ToArray();
            var corners = design.Places.ToDictionary(p => p.Name ?? "", p => p.Inside);
            var moves = places.Select(p =>
            {
                var corner = corners[p.Parent?.Name ?? ""];
                return new DesignMove(new(p.Name!, p.Index), p.Bounds.X - corner.X, p.Bounds.Y - corner.Y, p.Bounds.Width, p.Bounds.Height);
            }).Where(m => inside.Any(c => places.First(p => p.Name == m.Control!.Name).ClassName == c.ClassName)).ToArray();
            design.Read(Edited(document, FormDesign.Place(document, moves, culture)));
            return (places, design.Places.Where(p => p.Name is not null).ToArray());
        });

        Assert.IsTrue(before.Length > 20, $"{before.Length} places");
        var moved = before.Zip(after).Where(p => p.First.Name != p.Second.Name || p.First.Bounds != p.Second.Bounds)
            .Select(p => $"{p.First.ClassName} {p.First.Name}: {p.First.Bounds} became {p.Second.Bounds}");
        Assert.AreEqual("", string.Join("; ", moved));
        Assert.AreEqual(new Rect(50, 100, 100, 0), before.Single(p => p.Name == "level").Bounds);
    }

    [TestMethod]
    [DataRow("8.3333333333", "86.66666666666667", "17")]
    [DataRow("8.75", "60.5", "16.25")]
    [DataRow("8.5", "60.1", "24.25")]
    public void AFractionOfAPixel_IsInThePlace_SoThatAMoveAloneLeavesTheSize(string left, string width, string height)
    {
        var document = Form($"<Label Name=\"lbl\" Left=\"{left}\" Top=\"10\" Width=\"{width}\" Height=\"{height}\" />");
        var bounds = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(document);
            return design.Places.Single(p => p.Name == "lbl").Bounds;
        });

        var edit = FormDesign.Place(document, [new(new("lbl", null), bounds.X, bounds.Y + 5, bounds.Width, bounds.Height)], CultureInfo.InvariantCulture);

        Assert.AreEqual(document.Replace("Top=\"10\"", "Top=\"15\""), Edited(document, edit));
    }

    // The picture has the running form's order, and the document its own: an edit of another control makes no new form.
    [TestMethod]
    public void ASortedList_IsShownInOrder_AndReadAsItIs()
    {
        var document = Form("""<ListBox Name="l" Sorted="True"><ListBox.Items><ListItem Text="b" /><ListItem Text="a" /></ListBox.Items></ListBox><Label Name="x" Caption="1" />""");
        var (read, rebuilds) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(document);
            var form = design.Read(document.Replace("Caption=\"1\"", "Caption=\"2\"")).Form!;
            return (string.Concat(form.Find("l")!.Get(RDCore.Forms.Model.Properties.Items).Select(item => item.Text)), design.Rebuilds);
        });

        Assert.AreEqual(("ba", 1), (read, rebuilds));
    }

    private static string Edited(string document, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        return edit.Edits.OrderByDescending(e => e.Offset).Aggregate(document, (text, e) => text.Remove(e.Offset, e.Length).Insert(e.Offset, e.Text));
    }

    [TestMethod]
    [DataRow("""<Label Name="lbl" Caption="Name" Left="8" Top="8" Width="60" Height="17" /><CheckBox Name="c" Caption="Vest" Left="8" Top="40" Width="90" Height="17" />""", DisplayName = "a label and a check box")]
    [DataRow("""<ListBox Name="l" Left="8" Top="8" Width="100" Height="80"><ListBox.Items><ListItem Text="one" /><ListItem Text="two" /><ListItem Text="three" /></ListBox.Items></ListBox>""", DisplayName = "a list")]
    [DataRow("""<ListBox Name="l" Sorted="True" Left="8" Top="8" Width="100" Height="80"><ListBox.Items><ListItem Text="one" /><ListItem Text="two" /><ListItem Text="three" /></ListBox.Items></ListBox>""", DisplayName = "a sorted list")]
    [DataRow("""<TreeView Name="t" Left="150" Top="100" Width="100" Height="80"><TreeView.Items><TreeItem Text="one" Expanded="True"><TreeItem Text="two" /></TreeItem><TreeItem Text="three" /></TreeView.Items></TreeView>""", DisplayName = "a tree")]
    public void ADesignForm_DrawsWhatTheRunningFormsViewDraws(string controls)
    {
        var document = Form(controls);
        var (design, running) = Headless.Headless.Run(() =>
        {
            using var form = new DesignForm();
            form.Read(document);
            var view = new RDFormsFormView(FormXaml.Read(document).Form!);
            // the one thing the design picture sets of its own: text in greys, on every machine.
            TextOptions.SetTextRenderingMode(view, TextRenderingMode.Antialias);
            var window = new Window { Content = view, SizeToContent = SizeToContent.WidthAndHeight };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new PixelSize(300, 200));
            bitmap.Render(view);
            using var stream = new MemoryStream();
            bitmap.Save(stream);
            window.Close();
            return (form.Draw()!.ToPng(), stream.ToArray());
        });

        CollectionAssert.AreEqual(Pixels(running), Pixels(design));

        static byte[] Pixels(byte[] png)
        {
            using var bitmap = SkiaSharp.SKBitmap.Decode(png);
            return bitmap.Bytes;
        }
    }

    [TestMethod]
    public void ATimer_NeverAsksTheSystemsClock()
    {
        var stopped = Headless.Headless.Run(() =>
        {
            TimeProvider? clock = null;
            using var design = new DesignForm((component, files) =>
            {
                var control = RDFormsControls.Create(component, files);
                control!.AttachedToLogicalTree += (_, _) => clock = RDFormsControl.GetTimeProvider(control);
                return control;
            });
            design.Read(Form("""<Label Name="l" Left="0" Top="0" Width="40" Height="17" /><Timer Name="t" Interval="10" Left="8" Top="8" />"""));
            return clock?.GetType().Name;
        });

        Assert.AreEqual("StoppedClock", stopped);
    }

    [TestMethod]
    public void TheFileLists_NeverReachTheMachine()
    {
        var (folders, files, drives) = Headless.Headless.Run(() =>
        {
            var lists = new List<Control>();
            using var design = new DesignForm((component, system) =>
            {
                var control = RDFormsControls.Create(component, system)!;
                lists.Add(control);
                return control;
            });
            design.Read(Form("""
                <DirListBox Name="d" Left="0" Top="0" Width="90" Height="90" />
                <FileListBox Name="f" Left="100" Top="0" Width="90" Height="90" />
                <DriveListBox Name="v" Left="0" Top="100" Width="90" Height="21" />
                """));
            return (((ItemsControl)lists[0]).ItemCount, ((ItemsControl)lists[1]).ItemCount, ((ItemsControl)lists[2]).ItemCount);
        });

        Assert.AreEqual((1, 0, 0), (folders, files, drives));
    }

    [TestMethod]
    public void AHiddenControl_IsDrawn_AndPlaced()
    {
        const string hidden = """<CommandButton Name="cmd" Caption="OK" Visible="False" Left="8" Top="8" Width="80" Height="25" />""";
        var (design, running) = Headless.Headless.Run(() =>
        {
            Control? made = null;
            using var form = new DesignForm((component, files) => made = RDFormsControls.Create(component, files));
            form.Read(Form(hidden));
            var view = new RDFormsFormView(FormXaml.Read(Form(hidden)).Form!);
            return ((made!.IsVisible, form.Places[1].Bounds.Width), view.ControlOf(view.Form.Find("cmd")!)!.IsVisible);
        });

        Assert.AreEqual((true, 80d), design);
        Assert.IsFalse(running);
    }

    [TestMethod]
    public void AControlOnAnotherPage_HasItsPlace_AndShowPageShowsIt()
    {
        var document = Form("""
            <MultiPage Name="mp" Left="0" Top="0" Width="200" Height="120">
              <Page Name="p1" Caption="One"><Label Name="a" Caption="first" Left="4" Top="4" Width="60" Height="17" /></Page>
              <Page Name="p2" Caption="Two"><Label Name="b" Caption="second" Left="4" Top="4" Width="60" Height="17" /></Page>
            </MultiPage>
            """);
        var (before, after, redrawn, reread, missing) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(document);
            var first = design.Draw()!.Pixels;
            var was = design.Places.Single(p => p.Name == "b").IsShown;
            Assert.IsTrue(design.ShowPage("mp", null, 1));
            var shown = design.Places.Single(p => p.Name == "b").IsShown;
            var changed = !first.AsSpan().SequenceEqual(design.Draw()!.Pixels);
            design.Read(document);
            return (was, shown, changed, design.Places.Single(p => p.Name == "b").IsShown, design.ShowPage("mp", null, 2));
        });

        Assert.AreEqual((false, true, true, true, false), (before, after, redrawn, reread, missing));
    }

    [TestMethod]
    [DataRow("""<Timer Name="x" Left="8" Top="8" />""", null)]
    [DataRow("""<ImageList Name="x" Left="8" Top="8" />""", null)]
    [DataRow("""<CommonDialog Name="x" Left="8" Top="8" />""", null)]
    [DataRow("""<Gizmo Name="x" Left="8" Top="8" />""", null)]
    [DataRow("""<Label Name="x" Left="8" Top="8" Width="80" Height="32" />""", "boom")]
    public void WhatHasNoLook_IsANamedBox(string element, string? failure)
    {
        var place = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm((component, files) =>
                failure is null ? RDFormsControls.Create(component, files) : throw new InvalidOperationException(failure));
            design.Read(Form(element));
            return design.Places.Single(p => p.Name == "x");
        });

        Assert.AreEqual((8d, 8d, failure), (place.Bounds.X, place.Bounds.Y, place.Failure));
        Assert.IsTrue(place.Bounds.Width > 10 && place.Bounds.Height > 5, place.ToString());
    }

    [TestMethod]
    [DataRow("<Form")]
    [DataRow("<Nothing />")]
    public void TextThatHoldsNoForm_KeepsTheLastPicture(string broken)
    {
        var (kept, places, form) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form("""<Label Name="l" Caption="a" Left="8" Top="8" Width="40" Height="17" />"""));
            var before = design.Draw()!.Pixels;
            var read = design.Read(broken);
            return (before.AsSpan().SequenceEqual(design.Draw()!.Pixels), design.Places.Count, read.Form);
        });

        Assert.AreEqual((true, 2), (kept, places));
        Assert.IsNull(form);
    }

    [TestMethod]
    [DataRow(1.0, 300, 200)]
    [DataRow(1.5, 450, 300)]
    [DataRow(2.0, 600, 400)]
    public void APicture_IsBgra_AtItsScale(double scale, int width, int height)
    {
        var (picture, decoded) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form("").Replace("Name=\"frm\"", "Name=\"frm\" BackColor=\"#FF0000\""));
            var drawn = design.Draw(scale)!;
            using var bitmap = SkiaSharp.SKBitmap.Decode(drawn.ToPng());
            return (drawn, bitmap.GetPixel(1, 1));
        });

        Assert.AreEqual((width, height, width * height * 4), (picture.Width, picture.Height, picture.Pixels.Length));
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255, 255 }, picture.Pixels[..4]);
        Assert.AreEqual(new SkiaSharp.SKColor(255, 0, 0), decoded);
    }
}
