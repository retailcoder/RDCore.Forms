using Avalonia;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Tests.Headless;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

/// <summary>
/// The part of a container its controls can show in.
/// </summary>
[TestClass]
public sealed class DesignFormClientAreaTests
{
    private static string Form(string inner) =>
        $"<Form xmlns=\"https://rubberduckvba.ca/schemas/rdforms\" FormatVersion=\"2\" Name=\"frm\" Width=\"300\" Height=\"200\">{inner}</Form>";

    private static T Shown<T>(string inner, Func<DesignForm, T> read) => Headless.Headless.Run(() =>
    {
        using var design = new DesignForm();
        design.Read(Form(inner));
        return read(design);
    });

    private static Rect? ClientOf(string inner, string name) => Shown(inner, design => design.Places.Single(p => p.Name == name).Client);

    [TestMethod]
    [DataRow("<PictureBox Name=\"c\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"60\" />", 12, 22, 96, 56, DisplayName = "a PictureBox, within its sunken border")]
    [DataRow("<PictureBox Name=\"c\" Appearance=\"Flat\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"60\" />", 11, 21, 98, 58, DisplayName = "a flat one")]
    [DataRow("<PictureBox Name=\"c\" BorderStyle=\"None\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"60\" />", 10, 20, 100, 60, DisplayName = "one with no border")]
    [DataRow("<Frame Name=\"c\" Caption=\"\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"60\" />", 12, 29, 96, 49, DisplayName = "a Frame with no caption, within its edge")]
    public void ABorder_IsOutside(string container, double left, double top, double width, double height) =>
        Assert.AreEqual(new Rect(left, top, width, height), ClientOf(container, "c"));

    // the rows of the picture that the caption changes are the caption's: they are found in the picture, as they depend on the machine's fonts.
    [TestMethod]
    public void AFramesCaption_IsAboveItsClientArea_WhateverItsFont()
    {
        var (small, large) = (TopUnderACaptionOf(8), TopUnderACaptionOf(30));

        Assert.IsTrue(large > small + 20, $"the client area starts at {small} under 8 points, and at {large} under 30");
    }

    private static double TopUnderACaptionOf(int size)
    {
        string Frame(string caption) => $"<Frame Name=\"c\" Caption=\"{caption}\" Left=\"10\" Top=\"20\" Width=\"200\" Height=\"150\"><Frame.Font><Font Name=\"Tahoma\" Size=\"{size}\" /></Frame.Font></Frame>";
        var (client, with) = Shown(Frame("Égjy"), design => (design.Places[1].Client!.Value, design.Draw()!));
        var without = Shown(Frame(""), design => design.Draw()!);

        var row = with.Width * 4;
        var last = Enumerable.Range(0, with.Height).Last(y => !with.Pixels.AsSpan(y * row, row).SequenceEqual(without.Pixels.AsSpan(y * row, row)));
        Assert.IsTrue(last < client.Top && client.Top < last + size, $"the caption ends at {last}, and the client area starts at {client.Top}");
        Assert.AreEqual((12d, 208d, 168d), (client.Left, client.Right, client.Bottom));
        return client.Top;
    }

    [TestMethod]
    [DataRow("Top")]
    [DataRow("Bottom")]
    [DataRow("Left")]
    [DataRow("Right")]
    public void AMultiPages_IsItsPage_BesideItsTabs(string side)
    {
        var (client, page) = Shown($"""
            <MultiPage Name="c" TabOrientation="{side}" Left="10" Top="20" Width="200" Height="150">
              <Page Name="p1" Caption="One"><Label Name="corner" Left="0" Top="0" Width="40" Height="17" /></Page>
            </MultiPage>
            """, design => (design.Places[1].Client!.Value, design.Places.Single(p => p.Name == "corner").Bounds.Position));

        var insets = new Dictionary<string, double> { ["Left"] = client.Left - 10, ["Top"] = client.Top - 20, ["Right"] = 210 - client.Right, ["Bottom"] = 170 - client.Bottom };
        Assert.AreEqual(page, client.Position);
        Assert.IsTrue(insets[side] > 10, $"the tabs take {insets[side]}");
        Assert.IsTrue(insets.Where(each => each.Key != side).All(each => each.Value == 1), string.Join(", ", insets));
    }

    [TestMethod]
    public void AScrolledFrame_KeepsItsClientArea_WhereItsControlsMove()
    {
        string Frame(int top) => $"<Frame Name=\"c\" Caption=\"\" ScrollHeight=\"400\" ScrollTop=\"{top}\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"60\" />";
        var still = Shown(Frame(0), design => design.Places[1]);
        var scrolled = Shown(Frame(30), design => design.Places[1]);

        Assert.AreEqual(still.Inside - new Point(0, 30), scrolled.Inside);
        Assert.AreEqual(new Rect(12, 29, 96, 49), still.Client);
        Assert.AreEqual(still.Client, scrolled.Client);
    }

    [TestMethod]
    public void AScrollBar_IsOutside()
    {
        var client = ClientOf("<Frame Name=\"c\" Caption=\"\" ScrollBars=\"Vertical\" ScrollHeight=\"400\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"60\" />", "c")!.Value;

        Assert.AreEqual((12d, 29d, 78d), (client.Left, client.Top, client.Bottom));
        Assert.IsTrue(client.Right < 105, $"it ends at {client.Right}");
    }

    private const string Inner = "<PictureBox Name=\"c\" BorderStyle=\"None\" Left=\"60\" Top=\"40\" Width=\"100\" Height=\"100\" />";

    [TestMethod]
    [DataRow("<Frame Name=\"f\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"80\">" + Inner + "</Frame>", 70, 60, 40, 40, DisplayName = "in a smaller Frame")]
    [DataRow("<Frame Name=\"f\" ScrollWidth=\"300\" ScrollHeight=\"300\" ScrollLeft=\"70\" ScrollTop=\"50\" Left=\"10\" Top=\"20\" Width=\"100\" Height=\"80\">" + Inner + "</Frame>", 10, 20, 90, 80, DisplayName = "in a scrolled Frame")]
    [DataRow("<Frame Name=\"f\" Left=\"10\" Top=\"20\" Width=\"50\" Height=\"80\">" + Inner + "</Frame>", 0, 0, 0, 0, DisplayName = "where the Frame does not show it")]
    [DataRow("<PictureBox Name=\"c\" BorderStyle=\"None\" Left=\"250\" Top=\"150\" Width=\"100\" Height=\"100\" />", 250, 150, 50, 50, DisplayName = "past the form's edges")]
    public void AContainer_HasTheClientAreaThatShows(string form, double left, double top, double width, double height) =>
        Assert.AreEqual(new Rect(left, top, width, height), ClientOf(form, "c"));

    [TestMethod]
    [DataRow("<GridPanel Left=\"10\" Top=\"20\" Width=\"100\" Height=\"80\">" + Inner + "</GridPanel>", 70, 60, 40, 40, DisplayName = "in a panel")]
    [DataRow("<DockPanel Left=\"10\" Top=\"20\" Width=\"80\" Height=\"80\"><GridPanel Left=\"0\" Top=\"0\" Width=\"200\" Height=\"200\">" + Inner + "</GridPanel></DockPanel>", 70, 60, 20, 40, DisplayName = "in a panel in a panel")]
    public void APanelWithoutAName_CutsTheClientArea(string panel, double left, double top, double width, double height)
    {
        var document = $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"frm\" Width=\"300\" Height=\"200\">{panel}</Form>";

        var client = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(document);
            return design.Places.Single(p => p.Name == "c").Client;
        });

        Assert.AreEqual(new Rect(left, top, width, height), client);
    }

    [TestMethod]
    public void TheForm_AndAControlThatHoldsNone_HaveNone() =>
        Assert.IsTrue(Shown("<Label Name=\"l\" Left=\"0\" Top=\"0\" Width=\"40\" Height=\"17\" />", design => design.Places.All(p => p.Client is null)));
}
