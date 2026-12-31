using RDCore.Forms.Model;

namespace RDCore.Forms.Tests.Model;

// Frame1.Controls and Page1.Controls. That Frame1.Controls finds a control of the Frame and none of the form's others, and that the form's own Controls
// finds the Frame's, is as measured with MSForms.
[TestClass]
public sealed class ContainerControlsTests
{
    // Text1 on the form; Text2, and Frame2 holding Text3, in Frame1: all of the form's file.
    private static (FormDefinition Form, ContainerControls Controls) Frame()
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1");
        Placed(ComponentClasses.TextBox, "Text1", root);
        var frame = Placed(ComponentClasses.Frame, "Frame1", root);
        Placed(ComponentClasses.TextBox, "Text2", frame);
        Placed(ComponentClasses.TextBox, "Text3", Placed(ComponentClasses.Frame, "Frame2", frame));
        var form = new FormDefinition(root);
        return (form, ContainerControls.Of(form, frame));
    }

    private static ComponentInstance Placed(ComponentClass type, string name, ComponentInstance container)
    {
        var control = new ComponentInstance(type, name);
        control.SetContainer(container);
        return control;
    }

    private static int CodeOf(Action action) => Assert.ThrowsExactly<FormErrorException>(action).Error.Number;

    private static string Names(IEnumerable<ComponentInstance> controls) => string.Join(" ", controls.Select(control => control.Name));

    [TestMethod]
    public void TheyAreTheControlsInTheContainer_AtAnyDepth_AndNoOthers()
    {
        var (form, controls) = Frame();

        Assert.AreEqual("Text2 Frame2 Text3", Names(controls));
        Assert.AreEqual(3, controls.Count);
        Assert.AreSame(form.Find("Text3"), controls[2]);
        Assert.AreSame(form.Find("Text2"), controls["TEXT2"]);
        Assert.AreEqual(730, CodeOf(() => _ = controls["Text1"]));
        Assert.AreEqual(5, CodeOf(() => _ = controls[3]));
        Assert.AreEqual(5, CodeOf(() => _ = controls[-1]));
    }

    [TestMethod]
    public void Add_PlacesTheControlInTheContainer_AmongTheFormsControlsToo_UnderANameTheFormHasFree()
    {
        var (form, controls) = Frame();

        var named = controls.Add("RDForms.CommandButton", "cmdNew");
        var unnamed = controls.Add("rdforms.textbox");

        Assert.AreSame(controls.Container, named.Container);
        Assert.AreEqual("Text4", unnamed.Name);
        Assert.AreEqual("Text2 Frame2 Text3 cmdNew Text4", Names(controls));
        CollectionAssert.IsSubsetOf(new[] { named, unnamed }, form.Controls.ToArray());
        Assert.AreEqual(727, CodeOf(() => controls.Add("RDForms.TextBox", "Text1")));
        Assert.AreEqual(711, CodeOf(() => controls.Add("RDForms.Nothing")));
    }

    [TestMethod]
    public void Remove_TakesAControlAddedAtRunTime_AndNoneOfTheFileNorOfAnotherContainer()
    {
        var (form, controls) = Frame();
        controls.Add("RDForms.TextBox", "txtA");
        controls.Add("RDForms.TextBox", "txtB");
        form.AddControl("RDForms.TextBox", "txtOnTheForm");

        controls.Remove("TXTA");
        controls.Remove(3);

        Assert.AreEqual("Text2 Frame2 Text3", Names(controls));
        Assert.AreEqual(729, CodeOf(() => controls.Remove("Text2")));
        Assert.AreEqual(730, CodeOf(() => controls.Remove("txtOnTheForm")));
        Assert.IsNotNull(form.Find("txtOnTheForm"));
    }

    [TestMethod]
    public void Clear_RemovesEveryControl_OrNone_WhereOneIsOfTheFile()
    {
        var (form, controls) = Frame();
        var added = controls.Add("RDForms.Frame", "fraNew");
        var inside = ContainerControls.Of(form, added);
        inside.Add("RDForms.TextBox", "txtA");
        inside.Add("RDForms.MultiPage", "mpgA");

        Assert.AreEqual(729, CodeOf(controls.Clear));
        Assert.AreEqual("txtA mpgA Page1 Page2", Names(inside));
        inside.Clear();

        Assert.AreEqual("", Names(inside));
        Assert.AreEqual("Text2 Frame2 Text3 fraNew", Names(controls));
    }

    [TestMethod]
    public void OfAControlThatHoldsNone_OrOfAnotherForm_IsRefused()
    {
        var (form, _) = Frame();
        var (other, _) = Frame();

        Assert.ThrowsExactly<ArgumentException>(() => ContainerControls.Of(form, form.Find("Text1")!));
        Assert.ThrowsExactly<ArgumentException>(() => ContainerControls.Of(form, other.Find("Frame1")!));
    }
}
