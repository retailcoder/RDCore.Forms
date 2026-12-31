using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

// A design form underlines its captions' access keys; a running form waits for Alt.
[TestClass]
public sealed class DesignFormAccessKeyTests
{
    // Every kind of caption, each with a key, and the two a designer draws as plain text for the underscore before the key.
    private static string Form(string suffix = "") => $"""
        <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="frm" Width="400" Height="400">
          <Menu Name="mnuFile" Caption="&amp;Items{suffix}" />
          <Label Name="l" Caption="&amp;Label{suffix}" Left="0" Top="0" Width="90" Height="17" />
          <Label Name="plain" Caption="&amp;Off" UseMnemonic="False" Left="0" Top="20" Width="90" Height="17" />
          <Label Name="both" Caption="Tom &amp;&amp; Jerry" Left="0" Top="40" Width="90" Height="17" />
          <Label Name="under" Caption="a_b &amp;c{suffix}" Left="0" Top="60" Width="90" Height="17" />
          <CommandButton Name="b" Caption="&amp;Button{suffix}" Left="0" Top="80" Width="90" Height="24" />
          <CommandButton Name="gb" ButtonStyle="Graphical" Caption="B&amp;raphical{suffix}" Left="100" Top="80" Width="90" Height="24" />
          <CommandButton Name="ub" Caption="x_y &amp;z{suffix}" Left="200" Top="80" Width="90" Height="24" />
          <CheckBox Name="c" Caption="&amp;Check{suffix}" Left="0" Top="110" Width="90" Height="17" />
          <CheckBox Name="gc" ButtonStyle="Graphical" Caption="C&amp;hecked{suffix}" Left="100" Top="110" Width="90" Height="24" />
          <OptionButton Name="o" Caption="&amp;Option{suffix}" Left="0" Top="140" Width="90" Height="17" />
          <OptionButton Name="go" ButtonStyle="Graphical" Caption="O&amp;pted{suffix}" Left="100" Top="140" Width="90" Height="24" />
          <ToggleButton Name="t" Caption="&amp;Toggle{suffix}" Left="0" Top="170" Width="90" Height="24" />
          <Frame Name="f" Caption="&amp;Frame{suffix}" Left="0" Top="200" Width="120" Height="50" />
          <TabStrip Name="ts" Left="0" Top="260" Width="160" Height="50"><TabStrip.Tabs><Tab Name="t1" Caption="&amp;Strip{suffix}" /></TabStrip.Tabs></TabStrip>
          <MultiPage Name="mp" Left="180" Top="260" Width="160" Height="60"><Page Name="p1" Caption="&amp;Page{suffix}" /></MultiPage>
        </Form>
        """;

    // Each caption an AccessText draws, as it is spelled for one, and whether it underlines its key; then each plain text with a key, with where
    // the line is.
    private static (string[] Keyed, string[] Plain) CaptionsOf(Visual root)
    {
        var all = root.GetVisualDescendants().ToList();
        return ([.. all.OfType<AccessText>().Select(text => $"{text.Text} {text.GetValue(AccessText.ShowAccessKeyProperty)}").Order(StringComparer.Ordinal)],
            [.. all.OfType<DesignKeyText>().Select(text => $"{text.Text} {text.Underlined?.ToString() ?? "-"}").Order(StringComparer.Ordinal)]);
    }

    private static string[] Sorted(params string[] texts) => [.. texts.Order(StringComparer.Ordinal)];

    private static string[] Keyed(bool shown, string suffix) => Sorted([.. new[]
    {
        "_Items", "_Label", "_Button", "B_raphical", "_Check", "C_hecked", "_Option", "O_pted", "_Toggle", "_Frame", "_Strip", "_Page",
    }.Select(caption => $"{caption}{suffix} {shown}")]);

    [TestMethod]
    public void EveryCaptionWithAnAccessKey_UnderlinesIt_AsReadAndAsItsTextChanges()
    {
        var (read, edited, rebuilds) = Headless.Headless.Run(() =>
        {
            using var design = new DesignForm();
            design.Read(Form());
            var first = CaptionsOf(design.Picture!);
            var made = design.Rebuilds;
            design.Read(Form("!"));
            return (first, CaptionsOf(design.Picture!), design.Rebuilds - made);
        });

        CollectionAssert.AreEqual(Keyed(true, ""), read.Keyed);
        CollectionAssert.AreEqual(Sorted("a_b c 4", "x_y z 4"), read.Plain);
        CollectionAssert.AreEqual(Keyed(true, "!"), edited.Keyed);
        CollectionAssert.AreEqual(Sorted("a_b c! 4", "x_y z! 4"), edited.Plain);
    }

    [TestMethod]
    public void ARunningForm_ShowsNoAccessKey_UntilAltIsPressed()
    {
        var shown = Headless.Headless.Run(() =>
        {
            var form = FormXaml.Read(Form()).Form!;
            var panel = new StackPanel { Children = { new RDFormsMenuBar(form.Root), new RDFormsFormView(form) } };
            var window = new Window { Content = panel, Width = 400, Height = 450 };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var captions = CaptionsOf(panel);
            window.Close();
            return captions;
        });

        CollectionAssert.AreEqual(Keyed(false, ""), shown.Keyed);
        CollectionAssert.AreEqual(Sorted("a_b c -", "x_y z -"), shown.Plain);
    }
}
