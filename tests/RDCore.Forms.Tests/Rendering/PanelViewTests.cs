using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// Where the view shows what is in a panel, with and without a name.
[TestClass]
public sealed class PanelViewTests
{
    private const string Body = """
        <StackPanel Left="200" Top="40" Width="200" Height="160" Padding="8" Spacing="8"><CommandButton Name="cmdA" /><CommandButton Name="cmdB" /></StackPanel>
        <GridPanel Name="grd" Left="10" Top="20" Width="150" Height="100" ColumnWidths="50, *">
          <StackPanel Column="1" Top="5"><CommandButton Name="cmdC" Width="60" /></StackPanel>
          <Line Name="lin" X1="2" Y1="3" X2="2" Y2="30" />
        </GridPanel>
        """;

    private static string Document(string body) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"480\" Height=\"320\">{body}</Form>";

    private static T Shown<T>(string body, Func<RDFormsFormWindow, FormDefinition, T> ask) => UI.Run(() =>
    {
        var form = FormXaml.Read(Document(body)).Form!;
        var window = new RDFormsFormWindow(form);
        window.Show();
        Layout();
        try
        {
            return ask(window, form);
        }
        finally
        {
            window.Close();
        }
    });

    private static void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    private static Point At(RDFormsFormWindow window, FormDefinition form, string name) =>
        window.View.ControlOf(form.Find(name)!)!.TranslatePoint(default, window.View)!.Value;

    [TestMethod]
    public void AControlInAPanel_IsShownWhereThePanelPlacesIt_AndFollowsIt()
    {
        var (first, parents, moved) = Shown(Body, (window, form) =>
        {
            var at = (At(window, form, "cmdB"), At(window, form, "cmdC"));
            var parent = (ReferenceEquals(window.View.ControlOf(form.Find("cmdB")!)!.Parent, window.View),
                ReferenceEquals(window.View.ControlOf(form.Find("cmdC")!)!.Parent, ((IRDFormsContainer)window.View.ControlOf(form.Find("grd")!)!).ChildHost));
            form.Find("grd")!.Set(P.ColumnWidths, "70, *");
            form.Find("cmdA")!.Set(P.Visible, false);
            Layout();
            return (at, parent, (At(window, form, "cmdB"), At(window, form, "cmdC")));
        });

        Assert.AreEqual((new Point(208, 88), new Point(60, 25)), first);
        Assert.AreEqual((true, true), parents);
        Assert.AreEqual((new Point(208, 48), new Point(80, 25)), moved);
    }

    [TestMethod]
    public void MoveInAStack_SetsTheSizeOnly()
    {
        var place = Shown(Body, (window, form) =>
        {
            var button = form.Find("cmdB")!;
            window.Invoke(button, M.Move, [.. new[] { 0f, 0f, 100f, 30f }.Select(value => FormValue.FromSingle(value))], CodeUnit.Pixel);
            return (button.Get(P.Left), button.Get(P.Top), button.Get(P.Width), button.Get(P.Height));
        });

        Assert.AreEqual((0d, 40d, 100d, 30d), place);
    }

    [TestMethod]
    public void ALabelStretchedAcrossAStack_IsAsHighAsItsTextWrapsThere()
    {
        var (wide, narrow, below) = Shown("""
            <StackPanel Name="stk" Width="400" Height="300">
              <Label Name="lbl" Anchor="Left, Right" AutoSize="True" WordWrap="True" Caption="one two three four five six seven eight nine ten" />
              <CommandButton Name="cmd" />
            </StackPanel>
            """, (window, form) =>
        {
            var label = form.Find("lbl")!;
            var wide = label.Get(P.Height);
            form.Find("stk")!.Set(P.Width, 100d);
            return (wide, label.Get(P.Height), form.Find("cmd")!.Get(P.Top));
        });

        Assert.IsGreaterThan(wide, narrow);
        Assert.AreEqual(narrow, below);
    }

    [TestMethod]
    public void ADesignForm_ShowsThePlaces_AndFollowsAPanelsText()
    {
        static Point Of(DesignForm design, string name) => design.Places.Single(place => place.Name == name).Bounds.Position;
        var (first, line, hidden, moved) = UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Document(Body));
            var first = Of(design, "cmdB");
            var line = Of(design, "lin");
            design.Read(Document(Body.Replace("<CommandButton Name=\"cmdA\" />", "<CommandButton Name=\"cmdA\" Visible=\"False\" />")));
            var hidden = Of(design, "cmdB");
            design.Read(Document(Body.Replace("Left=\"200\"", "Left=\"210\"")));
            return (first, line, hidden, Of(design, "cmdB"));
        });

        Assert.AreEqual(new Point(208, 88), first);
        Assert.AreEqual(new Point(12, 23), line);
        Assert.AreEqual(new Point(208, 88), hidden);
        Assert.AreEqual(new Point(218, 88), moved);
    }
}
