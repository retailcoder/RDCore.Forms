using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// The properties a running program cannot set (382), or can neither read (393) nor set, as measured with VB6 by reading each scalar property of
// each class late bound and assigning it, then a different value, native and p-code agreeing. On an RDForms form, a program sets the ones
// Microsoft Forms 2.0's class has writable.
[TestClass]
public sealed class RunTimeAccessTests
{
    private static readonly string[] WritableOnAnRDFormsForm =
        ["ComboBox.DropDownStyle", "ListBox.IntegralHeight", "TextBox.MultiLine", "TextBox.ScrollBars", "ListBox.SelectionMode", "ListBox.CheckBoxes"];

    private static readonly string[] ReadOnly =
    [
        "Form.StartUpPosition", "Form.ShowInTaskbar", "Form.MaxButton", "Form.MinButton", "MDIForm.StartUpPosition",
        "CommandButton.ButtonStyle", "CheckBox.ButtonStyle", "OptionButton.ButtonStyle", "ComboBox.IntegralHeight", "FileListBox.SelectionMode",
        "ListBox.Sorted", "ComboBox.Sorted",
        "Menu.WindowList", "Menu.Shortcut", "Menu.NegotiatePosition", "Timer.Left", "Timer.Top", "Data.Negotiate",
        "ImageList.Left", "ImageList.Top", "ImageList.ListImages", "CommonDialog.Left", "CommonDialog.Top", "DataGrid.Columns", "ListBox.Items",
        "ComboBox.Items", "StatusBar.Items", "TreeView.Items", "ListBox.Columns", "ComboBox.Columns",
    ];

    private static readonly string[] NotAvailable =
        ["Menu.Shortcut", "Menu.NegotiatePosition", "Timer.Left", "Timer.Top", "Data.Negotiate", "ImageList.Left", "ImageList.Top",
            "ImageList.ListImages", "CommonDialog.Left", "CommonDialog.Top", "DataGrid.Columns", "ListBox.Items", "ComboBox.Items",
            "StatusBar.Items", "TreeView.Items", "ListBox.Columns", "ComboBox.Columns"];

    private static IEnumerable<string> Where(Func<ComponentClass, PropertyDefinition, bool> flagged) =>
        ComponentClasses.All.SelectMany(c => c.Properties.Where(p => flagged(c, p)).Select(p => $"{c.ClassName}.{p.Name}")).Order();

    [TestMethod]
    public void TheReadOnlyAtRunTimeProperties_OnAVisualBasic6Form_AreTheMeasuredOnes()
        => CollectionAssert.AreEqual(ReadOnly.Concat(WritableOnAnRDFormsForm).Order().ToArray(),
            Where((c, p) => c.IsReadOnlyAtRunTimeOnAVisualBasic6Form(p)).ToArray());

    [TestMethod]
    public void TheReadOnlyAtRunTimeProperties_OnAnRDFormsForm_LeaveOutTheOnesMSFormsWrites()
        => CollectionAssert.AreEqual(ReadOnly.Order().ToArray(), Where((c, p) => c.IsReadOnlyAtRunTime(p)).ToArray());

    [TestMethod]
    public void AProgramsAssignment_OfATextBoxsMultiLine_IsRefusedOnAVisualBasic6Form_AndSetOnAnRDFormsForm()
    {
        var box = new ComponentInstance(ComponentClasses.TextBox, "Text1");

        Assert.AreEqual(FormError.SetNotSupportedAtRuntime,
            Assert.ThrowsExactly<FormErrorException>(() => RunTime.Assign(box, P.MultiLine, true)).Error);
        RunTime.Assign(box, P.MultiLine, true, onAVisualBasic6Form: false);
        Assert.IsTrue(box.Get(P.MultiLine));
        Assert.ThrowsExactly<FormErrorException>(() =>
            RunTime.Assign(new ComponentInstance(ComponentClasses.FileListBox, "File1"), P.SelectionMode, SelectionMode.Multiple, onAVisualBasic6Form: false));
    }

    [TestMethod]
    public void AClassMakingAPropertyWritableOnAnRDFormsForm_ThatIsNotReadOnly_IsRefused()
        => Assert.ThrowsExactly<ArgumentException>(() => new ComponentClass("Test.Thing", "Thing", ComponentKind.Control,
            [P.Enabled], [], writableAtRunTimeOnAnRDFormsForm: [P.Enabled]));

    [TestMethod]
    public void ThePropertiesNotAvailableAtRunTime_AreTheMeasuredOnes()
        => CollectionAssert.AreEqual(NotAvailable.Order().ToArray(), Where((c, p) => c.IsNotAvailableAtRunTime(p)).ToArray());

    [TestMethod]
    public void ATimersLeftAndTop_AreNotAvailable_AndTheSameDefinitionsElsewhereAre()
    {
        Assert.IsTrue(ComponentClasses.Timer.IsNotAvailableAtRunTime(P.Left));
        Assert.IsTrue(ComponentClasses.Timer.IsReadOnlyAtRunTime(P.Top));
        Assert.IsFalse(P.Left.NotAvailableAtRunTime);
        Assert.IsFalse(ComponentClasses.MDIForm.IsNotAvailableAtRunTime(P.Left));
        Assert.IsFalse(ComponentClasses.MDIForm.IsReadOnlyAtRunTime(P.Top));
    }

    [TestMethod]
    public void AClassMakingAPropertyItDoesNotHaveUnavailable_IsRefused()
        => Assert.ThrowsExactly<ArgumentException>(() => new ComponentClass("Test.Thing", "Thing", ComponentKind.Control,
            [P.Enabled], [], notAvailableAtRunTime: [P.Left]));

    // A form in the format 2026.1 has Dock, DefaultButtonName and CancelButtonName in their place, and the class keeps the three for the other forms.
    [TestMethod]
    [DataRow("CommandButton", "Default")]
    [DataRow("CommandButton", "cancel")]
    [DataRow("PictureBox", "Align")]
    [DataRow("StatusBar", "ALIGN")]
    public void AFormerName_IsError438OnA2026Form_AndReachedOnTheOthers(string className, string name)
    {
        var type = ComponentClasses.ByTypeName("RDForms." + className)!;
        var property = type.Property(name)!;
        ComponentInstance On(FormFormat format)
        {
            var control = new ComponentInstance(type, "Control1");
            control.SetContainer(new ComponentInstance(ComponentClasses.Form, "Form1") { Format = format });
            return control;
        }

        var current = On(FormFormat.V2026_1);
        Assert.IsNull(RunTime.PropertyOf(current, name));
        var error = Assert.ThrowsExactly<FormErrorException>(() => RunTime.Assign(current, property, current.GetBoxed(property), onAVisualBasic6Form: false));
        Assert.AreEqual(438, error.Error.Number);
        Assert.AreSame(type.Property("left"), RunTime.PropertyOf(current, "left"));
        Assert.IsNull(RunTime.PropertyOf(current, "Nothing1"));

        foreach (var format in new[] { FormFormat.Former, FormFormat.VB6 })
            Assert.AreSame(property, RunTime.PropertyOf(On(format), name), format.ToString());
    }
}
