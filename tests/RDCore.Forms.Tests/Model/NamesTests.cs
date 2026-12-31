using Avalonia;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Model;

// Case is not regarded in any name, as in VBA: each kind of name a program or a form's file gives, written once in one case and looked up in another.
[TestClass]
public sealed class NamesTests
{
    [TestMethod]
    public void ANameOfAnyKind_IsTheSameInAnotherCase()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        var form = new FormDefinition(root);
        var frame = form.AddControl(ComponentClasses.Frame, "Frame1");
        var inner = ContainerControls.Of(form, frame).Add("rdforms.textbox", "Inner");
        var multiPage = form.AddControl(ComponentClasses.MultiPage, "MultiPage1");
        var strip = form.AddControl(ComponentClasses.TabStrip, "TabStrip1").Set(P.Tabs, [new Tab("First", ""), new Tab("Second", "")]);
        var data = new DataObject();
        data.SetText("text", "Html");

        Assert.AreSame(inner, form.Find("INNER"), "a control");
        Assert.AreSame(inner, ContainerControls.Of(form, frame)["INNER"], "a container's control");
        Assert.AreSame(multiPage.Contents[1], Pages.Of(form, multiPage)["PAGE2"], "a page");
        Assert.AreEqual(1, Tabs.Of(strip).IndexOf("SECOND"), "a tab");
        Assert.AreEqual("text", data.GetText("HTML"), "a data format");
        Assert.AreSame(P.Caption, ComponentClasses.Form.Property("CAPTION"), "a property");
        Assert.IsFalse(Group("Color", "COLOR"), "a group");
        Assert.IsTrue(Group("Color", "Size"), "another group");
        form.RemoveControl("INNER");
        Assert.IsNull(form.Find("Inner"), "a control removed");
    }

    // Whether the selected option button of one group stays selected as one of the other is.
    private static bool Group(string group, string other) => UI.Run(() =>
    {
        var first = new ComponentInstance(ComponentClasses.OptionButton, "Option1").Set(P.GroupName, group).Set(P.OptionButtonValue, true);
        var second = new ComponentInstance(ComponentClasses.OptionButton, "Option2").Set(P.GroupName, other);
        var (window, _) = ControlHost.Show((new RDFormsOptionButton(first), new Rect(10, 5, 120, 20)),
            (new RDFormsOptionButton(second), new Rect(10, 30, 120, 20)));
        second.Set(P.OptionButtonValue, true);
        window.Close();
        return first.Get(P.OptionButtonValue);
    });
}
