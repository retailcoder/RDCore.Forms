using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// The text of a disabled Label, Frame, MultiPage or TabStrip is the grey text colour, whatever its ForeColor.
[TestClass]
public sealed class DisabledTextTests
{
    private static readonly FormColor Red = FormColor.FromRgb(255, 0, 0);
    private static readonly FormColor Green = FormColor.FromRgb(0, 255, 0);

    private static Color GrayText(ThemeVariant variant) => FormPalette.ToColor(FormColor.FromSystem(SystemColor.GrayText), variant);

    // The colour of the first text a control draws: a Label's caption, a Frame's, or the first tab's.
    private static Color TextColour(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        return ((ISolidColorBrush)control.GetVisualDescendants().OfType<TextBlock>().First().Foreground!).Color;
    }

    private static (ComponentInstance Instance, Control Control) Make(string name)
    {
        var componentClass = name switch
        {
            "Label" => ComponentClasses.Label,
            "Frame" => ComponentClasses.Frame,
            "MultiPage" => ComponentClasses.MultiPage,
            _ => ComponentClasses.TabStrip,
        };
        var instance = new ComponentInstance(componentClass, "Control1").Set(P.ForeColor, Red);
        if (componentClass == ComponentClasses.Label || componentClass == ComponentClasses.Frame)
            instance.Set(P.Caption, "Name");
        Control control = name switch
        {
            "Label" => new RDFormsLabel(instance),
            "Frame" => new RDFormsFrame(instance),
            "MultiPage" => new RDFormsMultiPage(instance),
            _ => new RDFormsTabStrip(instance),
        };
        if (control is RDFormsMultiPage multiPage)
        {
            var page = new ComponentInstance(ComponentClasses.Page, "Page1").Set(P.Caption, "General");
            page.SetContainer(instance);
            multiPage.ChildHost.Children.Add(new RDFormsPage(page));
        }
        return (instance, control);
    }

    [TestMethod]
    [DataRow("Label")]
    [DataRow("Frame")]
    [DataRow("MultiPage")]
    [DataRow("TabStrip")]
    public void ADisabledControlsText_IsTheGreyTextColour_AndAForeColorSetMeanwhileShowsOnceItIsEnabled(string name)
    {
        var (enabled, disabled, recoloured, kept, again) = UI.Run(() =>
        {
            var (instance, control) = Make(name);
            var (window, _) = ControlHost.Show(control);
            var enabled = TextColour(control);
            instance.Set(P.Enabled, false);
            var disabled = TextColour(control);
            instance.Set(P.ForeColor, Green);
            var recoloured = TextColour(control);
            var kept = instance.Get(P.ForeColor);
            instance.Set(P.Enabled, true);
            var again = TextColour(control);
            window.Close();
            return (enabled, disabled, recoloured, kept, again);
        });

        Assert.AreEqual(Color.FromRgb(255, 0, 0), enabled);
        Assert.AreEqual(GrayText(ThemeVariant.Light), disabled);
        Assert.AreEqual(GrayText(ThemeVariant.Light), recoloured);
        Assert.AreEqual(Green, kept);
        Assert.AreEqual(Color.FromRgb(0, 255, 0), again);
    }

    [TestMethod]
    public void ALabelInAFrame_HasGreyTextWhileTheFrameIsDisabled_AndItsForeColorOnceItIsNot()
    {
        var (disabled, enabled, again) = UI.Run(() =>
        {
            var frameInstance = new ComponentInstance(ComponentClasses.Frame, "Frame1").Set(P.Enabled, false);
            var frame = new RDFormsFrame(frameInstance);
            var labelInstance = new ComponentInstance(ComponentClasses.Label, "Label1").Set(P.Caption, "Name").Set(P.ForeColor, Red);
            var label = new RDFormsLabel(labelInstance);
            frame.ChildHost.Children.Add(label);
            var (window, _) = ControlHost.Show(frame);
            var disabled = TextColour(label);
            frameInstance.Set(P.Enabled, true);
            var enabled = TextColour(label);
            frameInstance.Set(P.Enabled, false);
            var again = TextColour(label);
            window.Close();
            return (disabled, enabled, again);
        });

        Assert.AreEqual(GrayText(ThemeVariant.Light), disabled);
        Assert.AreEqual(Color.FromRgb(255, 0, 0), enabled);
        Assert.AreEqual(GrayText(ThemeVariant.Light), again);
    }

    [TestMethod]
    public void ADisabledLabelsText_UnderTheDarkVariant_IsTheDarkGreyTextColour()
    {
        var colour = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.Label, "Label1").Set(P.Caption, "Name").Set(P.Enabled, false);
            var label = new RDFormsLabel(instance);
            var (window, _) = ControlHost.Show(label);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            var colour = TextColour(label);
            window.Close();
            return colour;
        });

        Assert.AreEqual(GrayText(ThemeVariant.Dark), colour);
    }

    [TestMethod]
    public void ADisabledPictureBox_KeepsItsForeColor()
    {
        var colour = UI.Run(() =>
        {
            var instance = new ComponentInstance(ComponentClasses.PictureBox, "Picture1").Set(P.ForeColor, Red).Set(P.Enabled, false);
            var box = new RDFormsPictureBox(instance);
            var (window, _) = ControlHost.Show(box);
            var colour = (TextElement.GetForeground(box) as ISolidColorBrush)?.Color;
            window.Close();
            return colour;
        });

        Assert.AreEqual(Color.FromRgb(255, 0, 0), colour);
    }
}
