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
          <StackPanel GridColumn="1" Top="5"><CommandButton Name="cmdC" Width="60" /></StackPanel>
          <Line Name="lin" X1="2" Y1="3" X2="2" Y2="30" />
        </GridPanel>
        """;

    private static string Document(string body) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"480\" Height=\"320\">{body}</Form>";

    private static T Shown<T>(string body, Func<RDFormsFormWindow, FormDefinition, T> ask) => UI.Run(() =>
    {
        var form = FormXaml.Read(Document(body)).Form!;
        var window = new RDFormsFormWindow(form, TestLetCoercion.Instance);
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

    // Where controls are in the picture of a running form or of a design form, and what a Frame or a page leaves them, as it is drawn.
    private static T Drawn<T>(bool isDesigned, string body, Func<Func<string, Rect>, Func<string, Rect>, T> ask)
    {
        if (!isDesigned)
            return Shown(body, (window, form) =>
            {
                Control Of(string name) => window.View.ControlOf(form.Find(name)!)!;
                Rect In(Visual around, Rect area) => area.Translate(around.TranslatePoint(default, window.View)!.Value);
                return ask(name => In(Of(name), new Rect(Of(name).Bounds.Size)), name => Of(name) is RDFormsFrame frame
                    ? In(frame, frame.Client)
                    : In(Of("pag"), new Rect(Of("pag").Bounds.Size)));
            });
        return UI.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Document(body));
            DesignPlace Of(string name) => design.Places.Single(place => place.Name == name);
            return ask(name => Of(name).Bounds, name => Of(name).Client!.Value);
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatAFrameHolds_IsInsideItsEdge_AndUnderItsCaption(bool isDesigned)
    {
        var (caption, label, padded, panel, filled, button) = Drawn(isDesigned, """
            <Frame Name="fraPadded" Left="10" Top="20" Width="200" Height="120" Caption="Padded"><GridPanel Anchor="Left, Top, Right, Bottom" Padding="8" /><Label Name="lbl" /></Frame>
            <Frame Name="fraStack" Left="230" Top="20" Width="200" Height="120" Caption="Stack">
              <StackPanel Name="stk" Anchor="Left, Top, Right, Bottom"><CommandButton Name="cmd" /></StackPanel>
            </Frame>
            """, (boundsOf, insideOf) => (insideOf("fraPadded").Top - boundsOf("fraPadded").Top, boundsOf("lbl").Position, insideOf("fraPadded").Position,
                boundsOf("stk"), insideOf("fraStack"), boundsOf("cmd").Position));

        Assert.IsGreaterThan(8d, caption, "the caption takes room");
        Assert.AreEqual(padded + new Point(8, 8), label);
        Assert.AreEqual(filled, panel);
        Assert.AreEqual(filled.Position, button);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatAPageHolds_EndsWhereThePageDoes(bool isDesigned)
    {
        var (outer, inside, bottom, filled) = Drawn(isDesigned, """
            <MultiPage Name="mlt" Left="10" Top="20" Width="200" Height="120">
              <Page Name="pag" Caption="One">
                <GridPanel Anchor="Left, Top, Right, Bottom" ColumnWidths="*, 100" />
                <CommandButton Name="cmd" Anchor="Left, Bottom" />
                <StackPanel Name="stk" GridColumn="1" Anchor="Left, Top, Right, Bottom"><CommandButton Name="cmdIn" /></StackPanel>
              </Page>
            </MultiPage>
            """, (boundsOf, insideOf) => (boundsOf("mlt"), insideOf("mlt"), boundsOf("cmd").Bottom, boundsOf("stk")));

        Assert.IsGreaterThan(8d, outer.Height - inside.Height, "the tabs take room");
        Assert.AreEqual(inside.Bottom, bottom);
        Assert.AreEqual(new Rect(inside.Right - 100, inside.Top, 100, inside.Height), filled);
    }
}
