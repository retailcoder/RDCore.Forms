using RDCore.Forms.Model;
using RDCore.Forms.Porting;

namespace RDCore.Forms.Tests.Model;

// The RDForms events of the classes: Validate where a control takes the focus, Changed and Validated where it has a value, and
// Error where MSForms gives it, with the parameters an MSForms handler ports to, and the same events of a drag on every class that is dragged and dropped on.
[TestClass]
public sealed class FormEventDefinitionsTests
{
    private static readonly ComponentClass[] Roots =
        [ComponentClasses.Form, ComponentClasses.MDIForm, ComponentClasses.UserControl, ComponentClasses.PropertyPage];

    private static readonly ComponentClass[] WithAValue =
        [ComponentClasses.TextBox, ComponentClasses.ComboBox, ComponentClasses.ListBox, ComponentClasses.CheckBox, ComponentClasses.OptionButton,
         ComponentClasses.ScrollBar];

    private static readonly ComponentClass[] Controls =
        [ComponentClasses.CommandButton, ComponentClasses.Label, ComponentClasses.Image, .. WithAValue];

    private static string Signature(EventDefinition definition) =>
        string.Join(", ", definition.Parameters.Select(p => $"{p.Name} As {p.TypeName}"));

    private static string Signature(EventPort port) =>
        string.Join(", ", port.Parameters.Select(p => $"{p.Name} As {p.RDFormsType}"));

    [TestMethod]
    public void EveryControlThatTakesTheFocus_HasValidate_AndCausesValidation_ThatDefaultsToTrue()
    {
        var focusable = ComponentClasses.All.Where(c => !Roots.Contains(c) && c.Events.Contains(Events.GotFocus)).ToList();

        Assert.IsNotEmpty(focusable);
        foreach (var type in focusable)
        {
            Assert.IsTrue(type.Events.Contains(Events.Validate), type.TypeName);
            Assert.IsTrue(type.Has(Properties.CausesValidation), type.TypeName);
            Assert.IsTrue(new ComponentInstance(type, "x").Get(Properties.CausesValidation), type.TypeName);
        }
        Assert.AreEqual("Cancel As Boolean", Signature(Events.Validate));
    }

    [TestMethod]
    public void ARootOrAControlThatTakesNoFocus_HasNoValidate()
    {
        foreach (var type in ComponentClasses.All.Where(c => Roots.Contains(c) || !c.Events.Contains(Events.GotFocus)))
            Assert.IsFalse(type.Events.Contains(Events.Validate), type.TypeName);
    }

    [TestMethod]
    public void EveryControlWithAValue_HasChangedAndValidated_AndModified_AndNoneOfTheOldUpdateEvents()
    {
        foreach (var type in WithAValue)
        {
            Assert.IsTrue(type.Events.Contains(Events.Changed), type.TypeName);
            Assert.IsTrue(type.Events.Contains(Events.Validated), type.TypeName);
            Assert.IsNotNull(type.Method("Modified"), type.TypeName);
            Assert.IsTrue(type.Method("Modified")!.IsReadOnly, type.TypeName);
            CollectionAssert.DoesNotContain(type.Events.Select(e => e.Name).ToArray(), "Change", type.TypeName);
            CollectionAssert.DoesNotContain(type.Events.Select(e => e.Name).ToArray(), "BeforeUpdate", type.TypeName);
            CollectionAssert.DoesNotContain(type.Events.Select(e => e.Name).ToArray(), "AfterUpdate", type.TypeName);
        }
        Assert.IsFalse(ComponentClasses.CommandButton.Events.Contains(Events.Validated));
        Assert.IsNull(ComponentClasses.CommandButton.Method("Modified"));
        Assert.AreEqual("", Signature(Events.Changed));
        Assert.AreEqual("", Signature(Events.Validated));
    }

    [TestMethod]
    public void Error_IsOnTheControlsAndContainersMSFormsGivesIt()
    {
        foreach (var type in Controls.Concat([ComponentClasses.Form, ComponentClasses.Frame]))
            CollectionAssert.Contains(type.Events.ToArray(), Events.Error, type.TypeName);
    }

    // One event and one shape for each, whatever the class. What is not drawn, or takes no click, has none, nor does an MDI form's window.
    [TestMethod]
    public void EveryClassThatTakesDrops_HasAllowDropDragModeAndDragIcon_OffByDefault_AndTheSameEventsAndStartDrag()
    {
        var without = new[] { ComponentClasses.Timer, ComponentClasses.ImageList, ComponentClasses.CommonDialog, ComponentClasses.Menu,
            ComponentClasses.Line, ComponentClasses.Shape, ComponentClasses.MDIForm };

        foreach (var type in ComponentClasses.All)
        {
            var takesDrops = !without.Contains(type);
            Assert.AreEqual(takesDrops, type.Has(Properties.AllowDrop), type.TypeName);
            Assert.AreSame(takesDrops ? Events.DragOver : null, type.Event("DragOver"), type.TypeName);
            Assert.AreSame(takesDrops ? Events.DragDrop : null, type.Event("DragDrop"), type.TypeName);
            Assert.AreEqual(takesDrops, type.Has(Properties.DragMode), type.TypeName);
            Assert.AreEqual(takesDrops, type.Has(Properties.DragIcon), type.TypeName);
            Assert.AreSame(takesDrops ? Events.DragStart : null, type.Event("DragStart"), type.TypeName);
            Assert.AreSame(takesDrops ? Events.DragEnd : null, type.Event("DragEnd"), type.TypeName);
            Assert.AreSame(takesDrops ? Methods.StartDrag : null, type.Method("StartDrag"), type.TypeName);
        }
        var text = new ComponentInstance(ComponentClasses.TextBox, "Text1");
        Assert.IsFalse(text.Get(Properties.AllowDrop));
        Assert.AreEqual(DragMode.Manual, text.Get(Properties.DragMode));
    }

    [TestMethod]
    public void AMultiPageAndATabStrip_HaveChangedAndValidated_AndAPage_WhoseOtherEventsAreItsMultiPages_HasTheDragsAlone()
    {
        foreach (var type in new[] { ComponentClasses.MultiPage, ComponentClasses.TabStrip })
            CollectionAssert.IsSubsetOf(new[] { Events.Validate, Events.Changed, Events.Validated }, type.Events.ToArray(), type.TypeName);
        CollectionAssert.AreEquivalent(new[] { Events.DragStart, Events.DragOver, Events.DragDrop, Events.DragEnd }, ComponentClasses.Page.Events.ToArray());
        Assert.IsFalse(ComponentClasses.Page.Has(Properties.CausesValidation));
        Assert.AreSame(Events.Error, ComponentClasses.TabStrip.Event("Error"));
        Assert.AreSame(Events.PageError, ComponentClasses.MultiPage.Event("Error"));
    }

    [TestMethod]
    public void TheDataControl_KeepsItsOwnValidateAndError()
    {
        Assert.AreEqual("Action As Integer, Save As Integer", Signature(ComponentClasses.Data.Event("Validate")!));
        Assert.AreEqual("DataErr As Integer, Response As Integer", Signature(ComponentClasses.Data.Event("Error")!));
    }

    // An MSForms handler ports to the RDForms event of the same parameters: the port map and the model agree.
    [TestMethod]
    [DataRow("TextBox", "Exit", "RDForms.TextBox", "Validate")]
    [DataRow("Label", "Error", "RDForms.Label", "Error")]
    [DataRow("Frame", "Error", "RDForms.Frame", "Error")]
    [DataRow("MultiPage", "Exit", "RDForms.MultiPage", "Validate")]
    [DataRow("MultiPage", "Error", "RDForms.MultiPage", "Error")]
    [DataRow("MultiPage", "AddControl", "RDForms.MultiPage", "AddControl")]
    [DataRow("MultiPage", "RemoveControl", "RDForms.MultiPage", "RemoveControl")]
    [DataRow("MultiPage", "DblClick", "RDForms.MultiPage", "DblClick")]
    [DataRow("MultiPage", "MouseDown", "RDForms.MultiPage", "MouseDown")]
    [DataRow("TabStrip", "Exit", "RDForms.TabStrip", "Validate")]
    [DataRow("TabStrip", "Error", "RDForms.TabStrip", "Error")]
    [DataRow("TabStrip", "MouseUp", "RDForms.TabStrip", "MouseUp")]
    public void AnMSFormsHandler_PortsToTheEventOfItsClass_WithTheSameParameters(string legacyClass, string legacyEvent, string rdformsClass,
        string rdformsEvent)
    {
        var port = FormsPortMap.MSForms.EventOf(legacyClass, legacyEvent)!;
        var definition = ComponentClasses.ByTypeName(rdformsClass)!.Event(rdformsEvent)!;

        Assert.AreEqual(rdformsEvent, port.RDFormsName);
        Assert.AreEqual(Signature(port), Signature(definition));
    }

    [TestMethod]
    public void ADragsEvents_NameTheirRDFormsTypes()
    {
        Assert.AreEqual("Data As RDForms.DataObject, AllowedEffects As RDForms.fmDropEffect, Cancel As Boolean", Signature(Events.DragStart));
        Assert.AreEqual("Effect As RDForms.fmDropEffect", Signature(Events.DragEnd));
        Assert.AreEqual("Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, DragState As RDForms.fmDragState, "
                        + "Effect As RDForms.fmDropEffect, Shift As Integer", Signature(Events.DragOver));
        Assert.AreEqual("Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, Effect As RDForms.fmDropEffect, "
                        + "Shift As Integer", Signature(Events.DragDrop));
    }
}
