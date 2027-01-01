using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A control held to the right and the bottom of a Frame or of a page: its container's inside is the one on the screen, and is known before it is there.
[TestClass]
public sealed class ContainerInsideTests
{
    private const string Held = "Width=\"60\" Height=\"20\" Anchor=\"Right, Bottom\" Margin=\"0, 0, 12, 10\"";

    // A Frame with a caption and one without, and a MultiPage whose second page, never selected, holds a Frame.
    private static FormDefinition Form(string tabs)
    {
        const string fills = "Left=\"4\" Top=\"20\" Anchor=\"Left, Top, Right, Bottom\" Margin=\"0, 0, 4, 4\"";
        var read = FormXaml.Read($"""
            <Form xmlns="{FormXaml.Namespace2026_1}" Name="Form1" Width="480" Height="320">
              <Frame Name="fraOne" Left="8" Top="8" Width="200" Height="100" Caption="Address" Anchor="Left, Top, Right">
                <CommandButton Name="cmdOne" {Held} />
              </Frame>
              <Frame Name="fraTwo" Left="8" Top="110" Width="100" Height="60" Caption="">
                <CommandButton Name="cmdTwo" {Held} />
              </Frame>
              <MultiPage Name="mlt" Left="220" Top="110" Width="250" Height="200" Anchor="Left, Top, Right, Bottom" {tabs}>
                <Page Name="pagOne" Caption="General"><CommandButton Name="cmdThree" {Held} /></Page>
                <Page Name="pagTwo" Caption="More">
                  <Frame Name="fraDeep" {fills} Caption="Deep"><CommandButton Name="cmdFour" {Held} /></Frame>
                </Page>
              </MultiPage>
            </Form>
            """);
        Assert.IsEmpty(read.Diagnostics);
        return read.Form!;
    }

    private static readonly string[] Commands = ["cmdOne", "cmdTwo", "cmdThree", "cmdFour"];

    private static string Places(FormDefinition form) => string.Join(" | ", Commands.Select(name => form.Find(name)!)
        .Select(command => string.Create(CultureInfo.InvariantCulture, $"{command.Get(P.Left)},{command.Get(P.Top)}")));

    // How far a control on the screen is from the right and the bottom of its container's inside.
    private static (double Right, double Bottom) Distance(RDFormsFormWindow window, string name)
    {
        var command = window.View.Form.Find(name)!;
        var inside = window.View.ControlOf(command.Container!) switch
        {
            RDFormsFrame frame => frame.Client,
            Control page => new Rect(page.Bounds.Size),
            _ => default,
        };
        var bounds = window.View.ControlOf(command)!.Bounds;
        return (inside.Right - bounds.Right, inside.Bottom - bounds.Bottom);
    }

    [TestMethod]
    [DataRow("", 1d)]
    [DataRow("", 1.5)]
    [DataRow("TabOrientation=\"Left\"", 1d)]
    [DataRow("TabOrientation=\"Bottom\" TabFixedHeight=\"40\"", 1d)]
    [DataRow("TabStyle=\"None\"", 1d)]
    public void AControlHeldToTheRight_IsThereBeforeTheFirstShowing_AndStaysThere(string tabs, double scale)
    {
        var (made, shown, distances) = UI.Run(() =>
        {
            var form = Form(tabs);
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            if (scale != 1)
                window.SetRenderScaling(scale);
            var made = Places(form);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var shown = Places(form);
            List<(double Right, double Bottom)> distances = [];
            void Measure()
            {
                for (var page = 0; page < 2; page++)
                {
                    form.Find("mlt")!.Set(P.SelectedIndex, page);
                    Dispatcher.UIThread.RunJobs();
                    distances.AddRange(Commands.Where(name => name != (page == 0 ? "cmdFour" : "cmdThree")).Select(name => Distance(window, name)));
                }
            }
            Measure();
            form.Root.Set(P.Width, 600d).Set(P.Height, 401d);
            Measure();
            form.Find("fraOne")!.Set(P.Font, FormFont.Default with { Size = 18 });
            form.Find("mlt")!.Set(P.Font, FormFont.Default with { Size = 18 });
            Measure();
            window.Close();
            return (made, shown, distances);
        });

        Assert.AreEqual(made, shown);
        // At another scaling, Avalonia rounds each edge to the screen's pixels.
        var tolerance = scale == 1 ? 0.001 : 2 / scale;
        foreach (var (right, bottom) in distances)
        {
            Assert.AreEqual(12, right, tolerance);
            Assert.AreEqual(10, bottom, tolerance);
        }
    }

    // A page moved to another tab, added or hidden changes the rows the tabs need.
    [TestMethod]
    public void ThePagesOfTabsInSeveralRows_AreLaidOutAgain_AsTheTabsChange()
    {
        var (before, after) = UI.Run(() =>
        {
            var form = Form("MultiRow=\"True\" TabFixedWidth=\"100\" TabFixedHeight=\"20\"");
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
            var before = form.Find("cmdThree")!.Get(P.Top);
            var pages = Pages.Of(form, form.Find("mlt")!);
            pages.Add(caption: "Third");
            var after = form.Find("cmdThree")!.Get(P.Top);
            window.Close();
            return (before, after);
        });

        Assert.IsLessThan(before, after);
    }

    [TestMethod]
    public void AContainerTheModelKnowsTheInsideOf_IsNotAsked()
    {
        var box = new ComponentInstance(ComponentClasses.PictureBox, "pic");

        Assert.IsNull(ContainerInside.Of(box));
    }
}
