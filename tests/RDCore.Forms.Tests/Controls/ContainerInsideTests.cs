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
    [DataRow("")]
    [DataRow("TabOrientation=\"Left\"")]
    [DataRow("TabOrientation=\"Bottom\" TabFixedHeight=\"40\"")]
    [DataRow("TabStyle=\"None\"")]
    public void AControlHeldToTheRight_IsThereBeforeTheFirstShowing_AndStaysThere(string tabs)
    {
        var (made, shown, distances) = UI.Run(() =>
        {
            var form = Form(tabs);
            var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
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
        foreach (var (right, bottom) in distances)
        {
            Assert.AreEqual(12, right, 0.001);
            Assert.AreEqual(10, bottom, 0.001);
        }
    }

    // What Avalonia rounds to the screen's pixels as it lays a form out: a size up, by less than a pixel; a place, a margin, a border or a padding to the
    // nearest one, by half a pixel at most.
    private const double Up = 1, Nearest = 0.5;

    // At another scaling a control's place is the same to the last digit, and so is its distance to its container's inside. Only the screen rounds: the control
    // by its own place and size, and the inside by each edge between it and the form.
    [TestMethod]
    [DataRow("", 1.25)]
    [DataRow("", 1.5)]
    [DataRow("", 1.75)]
    // Tabs of this height put the page and the control on it on half pixels at 150 %, and they round apart by two pixels, whatever the font.
    [DataRow("TabFixedHeight=\"17\"", 1.5)]
    public void AtAnotherScaling_TheFormsPlacesAreTheSame_AndTheScreenIsWithinItsRoundings(string tabs, double scale)
    {
        var (plain, scaled, distances, misses) = UI.Run(() =>
        {
            List<(double Right, double Bottom)> distances = [];
            List<string> misses = [];
            var plain = Lay(1, (_, _) => { });
            var scaled = Lay(scale, (window, name) =>
            {
                var control = window.View.Form.Find(name)!;
                var container = control.Container!;
                var inside = ContainerInside.Of(container)!.Value;
                double right = control.Get(P.Left) + control.Get(P.Width), bottom = control.Get(P.Top) + control.Get(P.Height);
                distances.Add((inside.X + inside.Width - right, inside.Y + inside.Height - bottom));

                var shown = window.View.ControlOf(control)!.Bounds;
                var isPage = ReferenceEquals(container.Class, ComponentClasses.Page);
                var client = isPage ? new Rect(window.View.ControlOf(container)!.Bounds.Size) : ((RDFormsFrame)window.View.ControlOf(container)!).Client;
                // A Frame's own size; for a page, its MultiPage's size and the two borders around it.
                var across = isPage ? Up + 2 * Nearest : Up;
                // The tabs above a page add their margin, their border, and the size their text or TabFixedHeight gives them, with the padding above and below it.
                var down = isPage ? across + 4 * Nearest + Up : across;
                // The form's own places take a line of text in whole units, so that it is up to a unit off as well.
                var line = isPage ? 1 : 0;
                Within("its right", shown.Right - right, Nearest + Up);
                Within("its bottom", shown.Bottom - bottom, Nearest + Up);
                Within("the inside's right", client.Right - (inside.X + inside.Width), across);
                Within("the inside's bottom", client.Bottom - (inside.Y + inside.Height), down, line);

                void Within(string what, double off, double pixels, double units = 0)
                {
                    if (Math.Abs(off) > pixels / scale + units + 1e-9)
                        misses.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: {what} is {off * scale} pixels off, of {pixels} and {units} units"));
                }
            });
            return (plain, scaled, distances, misses);

            List<string> Lay(double scaling, Action<RDFormsFormWindow, string> look)
            {
                var form = Form(tabs);
                var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
                window.SetRenderScaling(scaling);
                List<string> places = [Places(form)];
                window.Show();
                Look();
                form.Root.Set(P.Width, 600d).Set(P.Height, 401d);
                Look();
                form.Find("fraOne")!.Set(P.Font, FormFont.Default with { Size = 18 });
                form.Find("mlt")!.Set(P.Font, FormFont.Default with { Size = 18 });
                Look();
                window.Close();
                return places;

                void Look()
                {
                    for (var page = 0; page < 2; page++)
                    {
                        form.Find("mlt")!.Set(P.SelectedIndex, page);
                        Dispatcher.UIThread.RunJobs();
                        places.Add(Places(form));
                        foreach (var name in Commands.Where(name => name != (page == 0 ? "cmdFour" : "cmdThree")))
                            look(window, name);
                    }
                }
            }
        });

        CollectionAssert.AreEqual(plain, scaled);
        foreach (var (right, bottom) in distances)
        {
            Assert.AreEqual(12, right, 1e-9);
            Assert.AreEqual(10, bottom, 1e-9);
        }
        Assert.IsEmpty(misses, string.Join("; ", misses));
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
