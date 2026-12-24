using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Controls;

// A control that is not templated takes its ForeColor as the text its content draws in, from the one shared path.
[TestClass]
public sealed class ForeColorBindingTests
{
    private static readonly FormColor Red = FormColor.FromRgb(255, 0, 0);
    private static readonly FormColor Green = FormColor.FromRgb(0, 255, 0);

    private static Color? TextColour(Control control) => (TextElement.GetForeground(control) as ISolidColorBrush)?.Color;

    [TestMethod]
    [DataRow("DataGrid")]
    [DataRow("Frame")]
    [DataRow("Label")]
    [DataRow("MultiPage")]
    [DataRow("PictureBox")]
    [DataRow("TabStrip")]
    [DataRow("TreeView")]
    public void AControlsForeColor_IsItsTextForeground_WhenItIsMade_AndWhenItChanges(string name)
    {
        var (made, changed) = UI.Run(() =>
        {
            var (instance, control) = name switch
            {
                "Frame" => Make(ComponentClasses.Frame, i => new RDFormsFrame(i)),
                "Label" => Make(ComponentClasses.Label, i => new RDFormsLabel(i)),
                "DataGrid" => Make(ComponentClasses.DataGrid, i => new RDFormsDataGrid(i)),
                "MultiPage" => Make(ComponentClasses.MultiPage, i => new RDFormsMultiPage(i)),
                "PictureBox" => Make(ComponentClasses.PictureBox, i => new RDFormsPictureBox(i)),
                "TreeView" => Make(ComponentClasses.TreeView, i => new RDFormsTreeView(i)),
                _ => Make(ComponentClasses.TabStrip, i => new RDFormsTabStrip(i)),
            };
            // A control follows its component's changes once it is in a window.
            var (window, _) = ControlHost.Show(control);
            var made = TextColour(control);
            instance.Set(P.ForeColor, Green);
            var changed = TextColour(control);
            window.Close();
            return (made, changed);
        });

        Assert.AreEqual(Color.FromRgb(255, 0, 0), made);
        Assert.AreEqual(Color.FromRgb(0, 255, 0), changed);
    }

    private static (ComponentInstance Instance, Control Control) Make(ComponentClass componentClass, Func<ComponentInstance, Control> create)
    {
        var instance = new ComponentInstance(componentClass, "Control1").Set(P.ForeColor, Red);
        return (instance, create(instance));
    }
}
