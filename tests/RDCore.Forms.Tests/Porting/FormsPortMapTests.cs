using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Porting;

[TestClass]
public sealed class FormsPortMapTests
{
    private static readonly FormsPortMap VB6 = FormsPortMap.VB6;
    private static readonly FormsPortMap MSForms = FormsPortMap.MSForms;

    private static readonly string[] MSFormsControls =
        ["CommandButton", "Label", "TextBox", "ComboBox", "ListBox", "CheckBox", "OptionButton", "Frame", "Image", "ToggleButton", "ScrollBar",
         "SpinButton", "MultiPage", "Page", "TabStrip"];

    [TestMethod]
    public void EachMap_NamesItsLibrary_AndItsUnit()
    {
        Assert.AreEqual("VB", VB6.Library);
        Assert.AreEqual(LegacyUnit.Twips, VB6.LegacyUnit);
        Assert.AreEqual("MSForms", MSForms.Library);
        Assert.AreEqual(LegacyUnit.Points, MSForms.LegacyUnit);
    }

    [TestMethod]
    public void TheMSFormsMap_NamesTheUserFormWindowClass_AndTheVB6MapNone()
    {
        Assert.AreEqual("ThunderDFrame", MSForms.FormWindowClass);
        Assert.IsNull(VB6.FormWindowClass);
    }

    // Types

    // The classes only MSForms has: a VB6 form has none of them.
    private static readonly ComponentClass[] MSFormsOnly =
        [ComponentClasses.ToggleButton, ComponentClasses.SpinButton, ComponentClasses.MultiPage, ComponentClasses.Page, ComponentClasses.TabStrip];

    // MSComctlLib's ImageList, ProgressBar, StatusBar and TreeView (MSCOMCTL.OCX), and RDForms' own CommonDialog and DataGrid: VB's library
    // has none of them.
    private static readonly ComponentClass[] NotOfVB =
    [
        ComponentClasses.ImageList, ComponentClasses.ProgressBar, ComponentClasses.StatusBar, ComponentClasses.TreeView,
        ComponentClasses.CommonDialog, ComponentClasses.DataGrid,
    ];

    // A ScrollBar is VB's HScrollBar and VScrollBar: see VBsTwoScrollBars_AreOneScrollBar_EachWithItsOrientation.
    [TestMethod]
    public void EveryClassOfTheModel_IsTheRDFormsClassItsVBClassPortsTo_ButThoseVBDoesNotHave()
    {
        foreach (var rdFormsClass in ComponentClasses.All.Except(MSFormsOnly).Except(NotOfVB).Where(c => c != ComponentClasses.ScrollBar))
        {
            var name = rdFormsClass.TypeName["RDForms.".Length..];
            var port = VB6.TypeOf("VB." + name);
            Assert.IsNotNull(port, rdFormsClass.TypeName);
            Assert.AreEqual(rdFormsClass.TypeName, port.RDFormsName);
            Assert.AreEqual(TypePortKind.Class, port.Kind);
            Assert.AreEqual("VB", port.LegacyLibrary);
            Assert.AreEqual(name, port.LegacyName);
            Assert.AreSame(port, VB6.TypeOf(name));
        }
    }

    [TestMethod]
    public void TheClassesOnlyMSFormsHas_AreTheRDFormsClassesItsClassesPortTo_AndVBHasNone()
    {
        foreach (var rdFormsClass in MSFormsOnly)
        {
            var name = rdFormsClass.TypeName["RDForms.".Length..];
            Assert.IsNull(VB6.TypeOf("VB." + name), rdFormsClass.TypeName);
            var port = MSForms.TypeOf("MSForms." + name);
            Assert.IsNotNull(port, rdFormsClass.TypeName);
            Assert.AreEqual(rdFormsClass.TypeName, port.RDFormsName);
            Assert.AreEqual(TypePortKind.Class, port.Kind);
            Assert.AreSame(port, MSForms.TypeOf(name));
        }
    }

    [TestMethod]
    public void TheClassesVBDoesNotHave_AreNotMSFormssEither()
    {
        foreach (var rdFormsClass in NotOfVB)
        {
            var name = rdFormsClass.TypeName["RDForms.".Length..];
            Assert.IsNull(VB6.TypeOf("VB." + name), rdFormsClass.TypeName);
            Assert.IsNull(MSForms.TypeOf("MSForms." + name), rdFormsClass.TypeName);
        }
    }

    [TestMethod]
    public void VBsControlAndDataObject_PortToRDForms()
    {
        Assert.AreEqual("RDForms.Control", VB6.TypeOf("VB.Control")?.RDFormsName);
        Assert.AreEqual("RDForms.Control", VB6.TypeOf("Control")?.RDFormsName);
        Assert.AreEqual("RDForms.Form", VB6.TypeOf("Form")?.RDFormsName);
        Assert.AreEqual("RDForms.DataObject", VB6.TypeOf("DataObject")?.RDFormsName);
    }

    [TestMethod]
    public void AUserForm_PortsToAnRDFormsForm()
    {
        Assert.AreEqual("RDForms.Form", MSForms.TypeOf("UserForm")?.RDFormsName);
        Assert.AreEqual("RDForms.Form", MSForms.TypeOf("MSForms.UserForm")?.RDFormsName);
        Assert.AreEqual(TypePortKind.Class, MSForms.TypeOf("UserForm")?.Kind);
    }

    [TestMethod]
    public void AnRDFormsClassName_FindsTheLegacyClassThatPortsToIt()
    {
        var classes = VB6.Types.Where(type => type is { Kind: TypePortKind.Class, Orientation: null }).ToList();
        Assert.IsNotEmpty(classes);
        // Two ProgressBars port to RDForms.ProgressBar: the first in Types.
        foreach (var port in classes.DistinctBy(port => port.RDFormsName))
            Assert.AreSame(port, VB6.LegacyTypeOf(port.RDFormsName), port.RDFormsName);
        Assert.AreSame(VB6.TypeOf("Label"), VB6.LegacyTypeOf("rdforms.label"));
        // NewFont and Font both port to RDForms.Font: the first in Types.
        Assert.AreSame(MSForms.TypeOf("NewFont"), MSForms.LegacyTypeOf("RDForms.Font"));
        Assert.IsNull(VB6.LegacyTypeOf("RDForms.Nope"));
        // an enum and a return wrapper port to these names, and neither is a class.
        Assert.IsNull(MSForms.LegacyTypeOf("RDForms.fmTextAlign"));
        Assert.IsNull(MSForms.LegacyTypeOf("Integer"));
    }

    [TestMethod]
    public void EveryMSFormsControlClass_PortsToTheRDFormsClassOfItsName()
    {
        foreach (var name in MSFormsControls.Append("Control").Append("Tab").Append("Controls").Append("Pages").Append("Tabs"))
        {
            var port = MSForms.TypeOf("MSForms." + name);
            Assert.IsNotNull(port, name);
            Assert.AreEqual("RDForms." + name, port.RDFormsName);
            Assert.AreEqual(TypePortKind.Class, port.Kind);
            Assert.AreEqual("MSForms", port.LegacyLibrary);
            Assert.IsNull(port.Orientation);
        }
    }

    [TestMethod]
    public void MSFormsHelperClasses_PortToTheirRDFormsClasses()
    {
        Assert.AreEqual("RDForms.DataObject", MSForms.TypeOf("MSForms.DataObject")?.RDFormsName);
        Assert.AreEqual("RDForms.Font", MSForms.TypeOf("MSForms.NewFont")?.RDFormsName);
        Assert.AreEqual("RDForms.Font", MSForms.TypeOf("MSForms.Font")?.RDFormsName);
    }

    [TestMethod]
    [DataRow("ReturnInteger", "Integer")]
    [DataRow("ReturnBoolean", "Boolean")]
    [DataRow("ReturnString", "String")]
    [DataRow("ReturnSingle", "Single")]
    [DataRow("ReturnEffect", "RDForms.fmDropEffect")]
    public void AReturnWrapper_PortsToItsValuesType_AsAParameter(string wrapper, string type)
    {
        var port = MSForms.TypeOf("MSForms." + wrapper);
        Assert.IsNotNull(port);
        Assert.AreEqual(type, port.RDFormsName);
        Assert.AreEqual(TypePortKind.Parameter, port.Kind);
    }

    [TestMethod]
    public void EveryFmEnum_PortsToTheRDFormsEnumOfItsName()
    {
        var enums = MSForms.Types.Where(t => t.Kind == TypePortKind.Enum).ToList();
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet("msforms", out var fm20));
        CollectionAssert.AreEquivalent(fm20.Enums.Select(declared => declared.Name).Where(name => name != "fmPicPosition").ToArray(),
            enums.Select(port => port.LegacyName).ToArray());
        foreach (var port in enums)
        {
            StringAssert.StartsWith(port.LegacyName, "fm");
            Assert.AreEqual("RDForms." + port.LegacyName, port.RDFormsName);
        }

        Assert.AreEqual("RDForms.fmTextAlign", MSForms.TypeOf("MSForms.fmTextAlign")?.RDFormsName);
        Assert.AreEqual("RDForms.fmDragState", MSForms.TypeOf("fmDragState")?.RDFormsName);
        // RDForms declares one list of picture positions, fmPicturePosition.
        Assert.IsNull(MSForms.TypeOf("fmPicPosition"));
    }

    [TestMethod]
    [DataRow("HScrollBar", ControlOrientation.Horizontal)]
    [DataRow("VScrollBar", ControlOrientation.Vertical)]
    public void VBsTwoScrollBars_AreOneScrollBar_EachWithItsOrientation(string legacyClass, ControlOrientation orientation)
    {
        var port = VB6.TypeOf("VB." + legacyClass)!;

        Assert.AreEqual("RDForms.ScrollBar", port.RDFormsName);
        Assert.AreEqual(TypePortKind.Class, port.Kind);
        Assert.AreEqual<ControlOrientation?>(orientation, port.Orientation);
        Assert.AreEqual("RDForms.ScrollBar", VB6.ProgIdOf("VB." + legacyClass));
    }

    // The class's name alone doesn't say which of VB's two a scroll bar is; a control does, an Auto one by its shape.
    [TestMethod]
    [DataRow(ControlOrientation.Horizontal, 10d, 100d, "HScrollBar")]
    [DataRow(ControlOrientation.Vertical, 100d, 10d, "VScrollBar")]
    [DataRow(ControlOrientation.Auto, 100d, 10d, "HScrollBar")]
    [DataRow(ControlOrientation.Auto, 10d, 100d, "VScrollBar")]
    [DataRow(ControlOrientation.Auto, 20d, 20d, "VScrollBar")]
    public void AScrollBar_FindsItsVBClass_ByItsOrientation(ControlOrientation orientation, double width, double height, string legacyClass)
    {
        var bar = Instance("RDForms.ScrollBar").Set(P.Orientation, orientation).Set(P.Width, width).Set(P.Height, height);

        Assert.AreSame(VB6.TypeOf(legacyClass), VB6.LegacyTypeOf(bar));
        Assert.IsNull(VB6.LegacyTypeOf("RDForms.ScrollBar"));
        Assert.AreSame(MSForms.TypeOf("ScrollBar"), MSForms.LegacyTypeOf(bar));
        Assert.AreSame(MSForms.TypeOf("ScrollBar"), MSForms.LegacyTypeOf("RDForms.ScrollBar"));
    }

    [TestMethod]
    public void AnyOtherComponent_FindsTheLegacyClassOfItsClass()
    {
        Assert.AreSame(VB6.TypeOf("Label"), VB6.LegacyTypeOf(Instance("RDForms.Label")));
        Assert.IsNull(VB6.LegacyTypeOf(Instance("RDForms.SpinButton")));
    }

    [TestMethod]
    public void ANameNeitherMapHas_PortsUnchanged()
    {
        Assert.IsNull(VB6.TypeOf("Collection"));
        Assert.IsNull(MSForms.TypeOf("MSForms.HTMLSubmit2"));
        Assert.IsNull(VB6.TypeOf("MSForms.TextBox"));
    }

    // Members

    [TestMethod]
    [DataRow("Left")]
    [DataRow("Top")]
    [DataRow("Width")]
    [DataRow("Height")]
    [DataRow("Move")]
    public void AVBControlsPlace_IsInItsContainersScale_AndAFormsInTwips(string member)
    {
        var control = VB6.MemberOf("VB.TextBox", member);
        Assert.IsNotNull(control);
        Assert.AreEqual(PortUnit.ContainerLength, control.Unit);
        Assert.AreEqual(FormsPortMap.ExtenderClass, control.LegacyClass);
        Assert.AreEqual(member, control.RDFormsName);
        Assert.IsFalse(control.IsRenamed);

        Assert.AreEqual(PortUnit.Length, VB6.MemberOf("Form", member)?.Unit);
        Assert.AreEqual(PortUnit.Length, VB6.MemberOf("MDIForm", member)?.Unit);
    }

    [TestMethod]
    [DataRow("X1")]
    [DataRow("Y1")]
    [DataRow("X2")]
    [DataRow("Y2")]
    public void AVBLinesEnds_PortUnchanged_AsRDFormsHasThemInItsContainersScaleToo(string member) =>
        Assert.IsNull(VB6.MemberOf("Line", member));

    [TestMethod]
    public void AVBImagesStretch_IsPictureSizeMode()
    {
        var port = VB6.MemberOf("Image", "Stretch");
        Assert.AreEqual("PictureSizeMode", port?.RDFormsName);
        Assert.IsNotNull(port?.Value);
    }

    [TestMethod]
    public void AVBListBoxsStyle_IsCheckBoxes()
    {
        var port = VB6.MemberOf("ListBox", "Style");
        Assert.AreEqual("CheckBoxes", port?.RDFormsName);
        Assert.AreEqual(false, port?.Value?.Convert(0).Value);
        Assert.AreEqual(true, port?.Value?.Convert(1).Value);
        Assert.IsFalse(port!.Value!.Convert(2).IsConvertible);
        Assert.AreEqual("True", port.Value.Constants["vbListBoxCheckbox"]);
    }

    [TestMethod]
    public void AnMSFormsListBoxsListStyle_IsCheckBoxes()
    {
        var port = MSForms.MemberOf("MSForms.ListBox", "ListStyle");
        Assert.AreEqual("CheckBoxes", port?.RDFormsName);
        Assert.AreEqual(false, port?.Value?.Convert(0).Value);
        Assert.AreEqual(true, port?.Value?.Convert(1).Value);
        Assert.AreEqual("True", port!.Value!.Constants["fmListStyleOption"]);
    }

    [TestMethod]
    public void AVBCheckBoxsValue_ConvertsItsValues_AndAnOptionButtonsPortsUnchanged()
    {
        var port = VB6.MemberOf("CheckBox", "Value");
        Assert.AreEqual("Value", port?.RDFormsName);
        Assert.IsTrue(port?.Value?.GrayedComparesWithIsNull);
        Assert.IsNull(VB6.MemberOf("OptionButton", "Value"));
    }

    [TestMethod]
    [DataRow("Left")]
    [DataRow("Top")]
    [DataRow("Width")]
    [DataRow("Height")]
    [DataRow("Move")]
    public void AnMSFormsPlace_IsALengthInPoints(string member)
    {
        Assert.AreEqual(PortUnit.Length, MSForms.MemberOf("MSForms.TextBox", member)?.Unit);
        Assert.AreEqual(PortUnit.Length, MSForms.MemberOf("UserForm", member)?.Unit);
    }

    [TestMethod]
    [DataRow("Controls", "Move")]
    [DataRow("UserForm", "ScrollLeft")]
    [DataRow("Frame", "ScrollTop")]
    [DataRow("Page", "ScrollWidth")]
    [DataRow("UserForm", "ScrollHeight")]
    [DataRow("TabStrip", "TabFixedWidth")]
    [DataRow("MultiPage", "TabFixedHeight")]
    [DataRow("TabStrip", "ClientLeft")]
    [DataRow("TabStrip", "ClientTop")]
    [DataRow("TabStrip", "ClientWidth")]
    [DataRow("TabStrip", "ClientHeight")]
    [DataRow("ListBox", "ListWidth")]
    [DataRow("ComboBox", "ListWidth")]
    public void AnMSFormsLength_KeepsItsName_InDIP(string legacyClass, string member)
    {
        var port = MSForms.MemberOf(legacyClass, member);
        Assert.IsNotNull(port);
        Assert.AreEqual(PortUnit.Length, port.Unit);
        Assert.AreEqual(member, port.RDFormsName);
    }

    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("Page")]
    [DataRow("Tab")]
    [DataRow("UserForm")]
    public void ControlTipText_IsToolTipText(string legacyClass)
    {
        var port = MSForms.MemberOf(legacyClass, "ControlTipText");
        Assert.AreEqual("ToolTipText", port?.RDFormsName);
        Assert.IsTrue(port?.IsRenamed);
        Assert.IsNull(VB6.MemberOf(legacyClass, "ToolTipText"));
    }

    [TestMethod]
    [DataRow("UserForm")]
    [DataRow("Frame")]
    [DataRow("Page")]
    public void TheInsideOfAContainer_IsItsScale_InTwips(string legacyClass)
    {
        var width = MSForms.MemberOf(legacyClass, "InsideWidth");
        var height = MSForms.MemberOf(legacyClass, "InsideHeight");
        Assert.AreEqual("ScaleWidth", width?.RDFormsName);
        Assert.AreEqual("ScaleHeight", height?.RDFormsName);
        Assert.AreEqual(PortUnit.ScaleLength, width?.Unit);
        Assert.AreEqual(PortUnit.ScaleLength, height?.Unit);
    }

    [TestMethod]
    [DataRow("Label")]
    [DataRow("TextBox")]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void TextAlign_IsAlignment_WithVBsValues(string legacyClass)
    {
        var port = MSForms.MemberOf(legacyClass, "TextAlign");
        Assert.AreEqual("Alignment", port?.RDFormsName);
        Assert.AreEqual(0, port?.Value?.Convert(1).Value);
    }

    [TestMethod]
    [DataRow("CheckBox", "CheckAlign")]
    [DataRow("OptionButton", "CheckAlign")]
    [DataRow("ToggleButton", "Alignment")]
    public void AnMSFormsCaptionsSide_IsTheBoxsSide_Inverted(string legacyClass, string name)
    {
        var port = MSForms.MemberOf(legacyClass, "Alignment");
        Assert.AreEqual(name, port?.RDFormsName);
        Assert.AreEqual(1, port?.Value?.Convert(0).Value);
        Assert.AreEqual(0, port?.Value?.Convert(1).Value);
    }

    [TestMethod]
    [DataRow("Label")]
    [DataRow("CommandButton")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    [DataRow("Page")]
    [DataRow("Tab")]
    public void AnAcceleratorAssignment_IsReported(string legacyClass)
    {
        var port = MSForms.MemberOf(legacyClass, "Accelerator");
        Assert.IsNotNull(port);
        Assert.AreEqual("Caption", port.RDFormsName);
        Assert.AreEqual(PortDiagnosticKind.AcceleratorAssignment, port.Diagnostic?.Kind);
    }

    [TestMethod]
    public void AText_IsItsValue_AndAnMSFormsListBoxsValue_IsSelectedValue_AndAComboBoxsKeepsItsName()
    {
        foreach (var legacyClass in new[] { "TextBox", "ComboBox", "ListBox" })
        {
            Assert.AreEqual("Value", VB6.MemberOf(legacyClass, "Text")?.RDFormsName, legacyClass);
            Assert.AreEqual("Value", MSForms.MemberOf("MSForms." + legacyClass, "Text")?.RDFormsName, legacyClass);
        }

        // The bound column, with nothing to convert. A ComboBox's Value is its text as well: a form's stored one is read, and the code port does not
        // rewrite it.
        foreach (var (legacyClass, name) in new[] { ("ComboBox", "Value"), ("ListBox", "SelectedValue") })
        {
            var bound = MSForms.MemberOf("MSForms." + legacyClass, "value");
            Assert.IsNotNull(bound, legacyClass);
            Assert.AreEqual(name, bound.RDFormsName);
            Assert.IsNull(bound.Value, legacyClass);
            Assert.IsNull(bound.Diagnostic, legacyClass);
        }

        Assert.IsNull(VB6.MemberOf("ListBox", "Value"));
        Assert.IsNull(MSForms.MemberOf("MSForms.TextBox", "Value"));
        Assert.IsNull(MSForms.MemberOf("CheckBox", "Value"));
    }

    [TestMethod]
    [DataRow("Caption")]
    [DataRow("BackColor")]
    [DataRow("Enabled")]
    [DataRow("List")]
    [DataRow("MousePointer")]
    [DataRow("BorderStyle")]
    [DataRow("PictureSizeMode")]
    public void AMemberOfTheSameNameAndMeaning_PortsUnchanged(string member)
    {
        Assert.IsNull(MSForms.MemberOf("ComboBox", member));
        Assert.IsNull(VB6.MemberOf("ComboBox", member));
    }

    [TestMethod]
    [DataRow("VB", "ComboBox", "Style", "DropDownStyle")]
    [DataRow("VB", "CommandButton", "Style", "ButtonStyle")]
    [DataRow("VB", "CheckBox", "Style", "ButtonStyle")]
    [DataRow("VB", "OptionButton", "Style", "ButtonStyle")]
    [DataRow("MSForms", "ComboBox", "Style", "DropDownStyle")]
    [DataRow("MSForms", "MultiPage", "Style", "TabStyle")]
    [DataRow("MSForms", "TabStrip", "Style", "TabStyle")]
    [DataRow("MSForms", "MultiPage", "Value", "SelectedIndex")]
    [DataRow("MSForms", "TabStrip", "Value", "SelectedIndex")]
    public void AStyle_AndATabControlsValue_AreRenamed_WithTheirValuesUnchanged(string library, string legacyClass, string member, string name)
    {
        var port = (library == "VB" ? VB6 : MSForms).MemberOf(legacyClass, member);

        Assert.AreEqual((name, PortUnit.None, null, null), (port?.RDFormsName, port?.Unit, port?.Value, port?.Diagnostic));
    }

    [TestMethod]
    [DataRow("VB", "Shape", "BorderStyle", "LineStyle")]
    [DataRow("VB", "Shape", "BorderWidth", "LineWidth")]
    [DataRow("VB", "Line", "BorderStyle", "LineStyle")]
    [DataRow("VB", "Line", "BorderWidth", "LineWidth")]
    [DataRow("VB", "Form", "DrawWidth", "LineWidth")]
    [DataRow("VB", "PictureBox", "DrawWidth", "LineWidth")]
    [DataRow("VB", "UserControl", "DrawWidth", "LineWidth")]
    [DataRow("VB", "ListBox", "MultiSelect", "SelectionMode")]
    [DataRow("VB", "FileListBox", "MultiSelect", "SelectionMode")]
    [DataRow("MSForms", "ListBox", "MultiSelect", "SelectionMode")]
    public void ALinesStyleAndWidth_AndAListsSelectionMode_AreRenamed_WithTheirValuesUnchanged(string library, string legacyClass, string member,
        string name)
    {
        var port = (library == "VB" ? VB6 : MSForms).MemberOf(legacyClass, member);

        Assert.AreEqual((name, PortUnit.None, null, null), (port?.RDFormsName, port?.Unit, port?.Value, port?.Diagnostic));
    }

    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    public void AVBBoxsAlignment_IsCheckAlign_WithItsValuesUnchanged_AndALabelsPortsUnchanged(string legacyClass)
    {
        var port = VB6.MemberOf(legacyClass, "Alignment");

        Assert.AreEqual(("CheckAlign", PortUnit.None, null, null), (port?.RDFormsName, port?.Unit, port?.Value, port?.Diagnostic));
        Assert.IsNull(VB6.MemberOf("Label", "Alignment"));
    }

    // RDForms' PropertyPage models no line width, so that its DrawWidth is still VB's.
    [TestMethod]
    public void APropertyPagesDrawWidth_PortsUnchanged() => Assert.IsNull(VB6.MemberOf("PropertyPage", "DrawWidth"));

    [TestMethod]
    [DataRow("ListBox", "ListIndex", "SelectedIndex")]
    [DataRow("ListBox", "ListCount", "ItemCount")]
    [DataRow("ComboBox", "ListIndex", "SelectedIndex")]
    [DataRow("ComboBox", "ListCount", "ItemCount")]
    public void AListsIndexAndCount_AreRenamed_ByBothMaps_WithTheirValuesUnchanged(string legacyClass, string member, string name)
    {
        foreach (var map in new[] { VB6, MSForms })
        {
            var port = map.MemberOf(legacyClass, member);
            Assert.AreEqual((name, PortUnit.None, null, null), (port?.RDFormsName, port?.Unit, port?.Value, port?.Diagnostic), map.Library);
        }
    }

    [TestMethod]
    [DataRow("DriveListBox", "Drive List")]
    [DataRow("DirListBox", "Path List")]
    [DataRow("FileListBox", "Path FileName Pattern List Selected")]
    public void AFileSystemListsIndexAndCount_AreRenamed_AndItsOwnMembersPortUnchanged(string legacyClass, string unchanged)
    {
        foreach (var (member, name) in new[] { ("ListIndex", "SelectedIndex"), ("ListCount", "ItemCount") })
        {
            var port = VB6.MemberOf(legacyClass, member);
            Assert.AreEqual((name, PortUnit.None, null, null), (port?.RDFormsName, port?.Unit, port?.Value, port?.Diagnostic));
        }
        foreach (var member in unchanged.Split(' '))
            Assert.IsNull(VB6.MemberOf(legacyClass, member), member);
    }

    // Events

    [TestMethod]
    public void AVBControlsDrag_IsStartDrag_WhereItsArgumentBeginsOne()
    {
        var drag = VB6.MemberOf("TextBox", "Drag");

        Assert.AreEqual("StartDrag", drag?.RDFormsName);
        Assert.IsNull(drag?.Value, "an argument is not a value the member takes");
        CollectionAssert.AreEqual(new[] { "vbBeginDrag" }, drag?.DroppedArgument?.Constants.Keys.ToArray());
        Assert.IsTrue(drag?.DroppedArgument?.Convert(1).IsConvertible);
        Assert.IsFalse(drag?.DroppedArgument?.Convert(0).IsConvertible, "vbCancel");
        Assert.IsFalse(drag?.DroppedArgument?.Convert(2).IsConvertible, "vbEndDrag");
    }

    [TestMethod]
    public void AVBControlsDragIcon_HasNoEffect_AndKeepsItsName()
    {
        CollectionAssert.AreEqual(new[] { "DragIcon" }, VB6.Members.Where(port => port.HasNoEffect).Select(port => port.LegacyName).ToArray());
        Assert.IsFalse(VB6.MemberOf("ListBox", "DragIcon")?.IsRenamed);
        Assert.IsNotNull(ComponentClasses.ListBox.Property("DragIcon"));
    }

    [TestMethod]
    [DataRow("TextBox", true)]
    [DataRow("ComboBox", true)]
    [DataRow("OptionButton", false)]
    [DataRow("UserForm", false)]
    public void ABeforeDropOrPaste_IsRaisedByAPaste_WhereTheUserPastesText(string legacyClass, bool expected) =>
        Assert.AreEqual(expected, MSForms.EventOf(legacyClass, "BeforeDropOrPaste")?.IsRaisedByAPaste);

    [TestMethod]
    public void AnMSFormsDataObjectsStartDrag_IsTheWorkOfADragStartHandler() =>
        Assert.AreEqual("DragStart", MSForms.MemberOf("DataObject", "StartDrag")?.RDFormsEvent);

    [TestMethod]
    public void AVBKeyPressHandler_PortsUnchanged() => Assert.IsNull(VB6.EventOf("TextBox", "KeyPress"));

    [TestMethod]
    [DataRow("MouseDown")]
    [DataRow("MouseMove")]
    [DataRow("MouseUp")]
    public void AVBMouseHandler_ConvertsItsCoordinates(string name)
    {
        var port = VB6.EventOf("VB.PictureBox", name);
        Assert.IsNotNull(port);
        Assert.AreEqual(name, port.RDFormsName);
        Assert.IsTrue(port.CoordinatesInLegacyUnit);
        CollectionAssert.AreEqual(new[] { "Button", "Shift", "X", "Y" }, port.Parameters.Select(p => p.Name).ToArray());
        Assert.IsTrue(port.Parameters.All(p => p.ByRef && !p.UnwrapsValue && p.LegacyType == p.RDFormsType));
    }

    [TestMethod]
    public void AVBDragHandler_ConvertsItsCoordinates_AndTypesItsSourceAnRDFormsControl()
    {
        var dragDrop = VB6.EventOf("Form", "DragDrop");
        Assert.IsTrue(dragDrop?.CoordinatesInLegacyUnit);
        Assert.AreEqual("RDForms.Control", dragDrop?.Parameters[0].RDFormsType);
        Assert.AreEqual("Control", dragDrop?.Parameters[0].LegacyType);
        Assert.IsTrue(VB6.EventOf("Form", "DragOver")?.CoordinatesInLegacyUnit);
        Assert.AreEqual("RDForms.DataObject", VB6.EventOf("TextBox", "OLEDragDrop")?.Parameters[0].RDFormsType);
        Assert.IsTrue(VB6.EventOf("TextBox", "OLEDragOver")?.CoordinatesInLegacyUnit);
        Assert.IsTrue(VB6.EventOf("UserControl", "HitTest")?.CoordinatesInLegacyUnit);
    }

    // A VB DblClick handler takes no parameter; the port adds the Cancel the RDForms event has.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("Form")]
    [DataRow("VB.ListBox")]
    public void AVBDblClickHandler_GainsCancel(string legacyClass)
    {
        var port = VB6.EventOf(legacyClass, "DblClick");

        Assert.IsNotNull(port);
        Assert.AreEqual(new ParameterPort("Cancel", null, "Boolean", ByRef: true, UnwrapsValue: false), port.Parameters.Single());
        Assert.IsTrue(port.Parameters.Single().IsAdded);
        Assert.IsFalse(port.CoordinatesInLegacyUnit);
        Assert.AreEqual("Cancel As Boolean", string.Join(", ", Events.DblClick.Parameters.Select(p => $"{p.Name} As {p.TypeName}")));
    }

    [TestMethod]
    public void AnMSFormsKeyPressHandler_TakesItsKeyAsciiByRef_Unwrapped()
    {
        var port = MSForms.EventOf("MSForms.TextBox", "KeyPress");
        Assert.IsNotNull(port);
        Assert.AreEqual("KeyPress", port.RDFormsName);
        var keyAscii = port.Parameters.Single();
        Assert.AreEqual(new ParameterPort("KeyAscii", "MSForms.ReturnInteger", "Integer", ByRef: true, UnwrapsValue: true), keyAscii);
        Assert.IsFalse(port.CoordinatesInLegacyUnit);
        Assert.IsNull(port.Note);
    }

    [TestMethod]
    [DataRow("KeyDown")]
    [DataRow("KeyUp")]
    public void AnMSFormsKeyHandler_TakesItsKeyCodeByRef_Unwrapped(string name)
    {
        var port = MSForms.EventOf("ComboBox", name);
        Assert.AreEqual(2, port?.Parameters.Count);
        Assert.AreEqual(new ParameterPort("KeyCode", "MSForms.ReturnInteger", "Integer", true, true), port?.Parameters[0]);
        Assert.AreEqual(new ParameterPort("Shift", "Integer", "Integer", true, false), port?.Parameters[1]);
    }

    [TestMethod]
    public void Enter_IsGotFocus()
    {
        var port = MSForms.EventOf("TextBox", "Enter");
        Assert.AreEqual("GotFocus", port?.RDFormsName);
        Assert.IsTrue(port?.IsRenamed);
        Assert.AreEqual(0, port?.Parameters.Count);
        Assert.IsNull(port?.Note);
    }

    [TestMethod]
    public void Exit_IsValidate_WithANote()
    {
        var port = MSForms.EventOf("TextBox", "Exit");
        Assert.AreEqual("Validate", port?.RDFormsName);
        Assert.AreEqual(new ParameterPort("Cancel", "MSForms.ReturnBoolean", "Boolean", true, true), port?.Parameters.Single());
        Assert.AreEqual(PortDiagnosticKind.ExitPortedToValidate, port?.Note?.Kind);
    }

    // An event that ports with no condition runs on every raise of the RDForms event.
    [TestMethod]
    public void AnEventPort_HasNoCondition_ByDefault()
    {
        Assert.AreEqual(EventCondition.Always, new EventPort("TextBox", "Enter", "GotFocus", [], false, null).When);
        Assert.AreEqual(EventCondition.Always, MSForms.EventOf("TextBox", "Enter")?.When);
        Assert.AreEqual(EventCondition.Always, MSForms.EventOf("TextBox", "Exit")?.When);
        Assert.AreEqual(EventCondition.Always, MSForms.EventOf("TextBox", "KeyPress")?.When);
        Assert.AreEqual(EventCondition.Always, VB6.EventOf("TextBox", "DblClick")?.When);
        Assert.AreEqual(EventCondition.Always, VB6.EventOf("PictureBox", "MouseDown")?.When);
    }

    // Change, Click and the update events: the RDForms event each one's handler is heard on, and the condition under which it is.

    // VB6 raises Change for these, once for each change of the value, whoever made it.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("Label")]
    [DataRow("PictureBox")]
    [DataRow("HScrollBar")]
    [DataRow("VScrollBar")]
    [DataRow("DriveListBox")]
    [DataRow("DirListBox")]
    public void AVBChangeHandler_IsChanged(string legacyClass) => AssertEventPort(VB6, legacyClass, "Change", "Changed", EventCondition.Always);

    // VB6 raises Change for the text of a ComboBox only, which leaves ListIndex at -1: a pick is a Click.
    [TestMethod]
    public void AVBComboBoxChangeHandler_IsChanged_WhereNoItemIsSelected() =>
        AssertEventPort(VB6, "ComboBox", "Change", "Changed", EventCondition.NoItemSelected);

    [TestMethod]
    public void AVBCheckBoxClickHandler_IsChanged() => AssertEventPort(VB6, "CheckBox", "Click", "Changed", EventCondition.Always);

    // The OptionButton the selection clears raises Change in VB6 and no Click.
    [TestMethod]
    public void AVBOptionButtonClickHandler_IsChanged_WhereTheValueIsTrue() =>
        AssertEventPort(VB6, "OptionButton", "Click", "Changed", EventCondition.ValueIsTrue);

    // A ListBox and a FileListBox, one list control in VB6, raise Click on every click on an item, the selected one included: the
    // handler keeps its name, and runs on every Click, as it did.
    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("FileListBox")]
    public void AVBListClickHandler_KeepsItsName_AndRunsOnEveryClick(string legacyClass)
    {
        AssertEventPort(VB6, legacyClass, "Click", "Click", EventCondition.Always, renamed: false);
        Assert.IsTrue(ComponentClasses.ByTypeName("RDForms." + legacyClass)!.Events.Contains(Events.Click), "the RDForms class raises Click");
    }

    [TestMethod]
    public void AVBComboBoxClickHandler_IsSelectionChanged_WhereAnItemIsSelected() =>
        AssertEventPort(VB6, "ComboBox", "Click", "SelectionChanged", EventCondition.ItemSelected);

    // Every other Click stays one: the control raises it as VB6 does.
    [TestMethod]
    [DataRow("DirListBox")]
    [DataRow("CommandButton")]
    [DataRow("TextBox")]
    [DataRow("Label")]
    [DataRow("PictureBox")]
    [DataRow("Frame")]
    [DataRow("Image")]
    public void AVBClickHandler_OfAnotherClass_KeepsItsName(string legacyClass) =>
        AssertEventPort(VB6, legacyClass, "Click", "Click", EventCondition.Always, renamed: false);

    [TestMethod]
    public void AVBFormsClickHandler_PortsUnchanged() => Assert.IsNull(VB6.EventOf("Form", "Click"));

    // VB6 has no Change on these: a Check1_Change sub never ran, and it stays as it is.
    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ListBox")]
    [DataRow("FileListBox")]
    public void AVBChangeHandler_OfAClassWithNoChange_PortsUnchanged(string legacyClass) => Assert.IsNull(VB6.EventOf(legacyClass, "Change"));

    // The classes come from VB6.OLB: each that declares a Change has a row, and each row is of a class that declares it.
    [TestMethod]
    public void EveryVBClass_ThatDeclaresChange_HasAChangedRow()
    {
        var classes = ClassesDeclaring(VB6, "Change");

        Assert.IsGreaterThan(5, classes.Count);
        foreach (var legacyClass in classes)
            Assert.AreEqual("Changed", VB6.EventOf(legacyClass, "Change")?.RDFormsName, legacyClass);
        foreach (var port in VB6.Events.Where(port => port.LegacyName == "Change"))
            CollectionAssert.Contains(classes, port.LegacyClass);
    }

    // Excel raises Change for each change of the value of these, a pick of a ComboBox or a ListBox included.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    [DataRow("ScrollBar")]
    [DataRow("SpinButton")]
    [DataRow("MultiPage")]
    [DataRow("TabStrip")]
    public void AnMSFormsChangeHandler_IsChanged(string legacyClass) => AssertEventPort(MSForms, legacyClass, "Change", "Changed", EventCondition.Always);

    [TestMethod]
    public void EveryMSFormsClass_ThatDeclaresChange_HasAChangedRow()
    {
        var classes = ClassesDeclaring(MSForms, "Change");

        Assert.IsGreaterThan(5, classes.Count);
        foreach (var legacyClass in classes)
            Assert.AreEqual("Changed", MSForms.EventOf(legacyClass, "Change")?.RDFormsName, legacyClass);
        foreach (var port in MSForms.Events.Where(port => port.LegacyName == "Change"))
            CollectionAssert.Contains(classes, port.LegacyClass);
    }

    // The classes the map has a type for that the legacy library's description declares the event on.
    private static List<string> ClassesDeclaring(FormsPortMap map, string eventName)
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet(map.Library, out var library));
        return [.. map.Types.Where(type => type.Kind == TypePortKind.Class)
            .Select(type => type.LegacyName)
            .Where(name => library.Classes.Any(declared => declared.Name == name && declared.Events.Any(raised => raised.Name == eventName)))];
    }

    // Click comes once for each change of a CheckBox's or a ToggleButton's value, from the user or from code.
    [TestMethod]
    [DataRow("CheckBox")]
    [DataRow("ToggleButton")]
    public void AnMSFormsClickHandler_OfACheckBoxOrAToggleButton_IsChanged(string legacyClass) =>
        AssertEventPort(MSForms, legacyClass, "Click", "Changed", EventCondition.Always);

    // The OptionButton the selection clears raises Change only.
    [TestMethod]
    public void AnMSFormsOptionButtonClickHandler_IsChanged_WhereTheValueIsTrue() =>
        AssertEventPort(MSForms, "OptionButton", "Click", "Changed", EventCondition.ValueIsTrue);

    // Excel raises no Click where ListIndex is -1: Change only.
    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("ComboBox")]
    public void AnMSFormsClickHandler_OfAListBoxOrAComboBox_IsSelectionChanged_WhereAnItemIsSelected(string legacyClass) =>
        AssertEventPort(MSForms, legacyClass, "Click", "SelectionChanged", EventCondition.ItemSelected);

    // A MultiPage's and a TabStrip's Click names the page or tab, and an RDForms event has no such argument.
    [TestMethod]
    [DataRow("CommandButton")]
    [DataRow("Label")]
    [DataRow("Frame")]
    [DataRow("Image")]
    [DataRow("UserForm")]
    [DataRow("MultiPage")]
    [DataRow("TabStrip")]
    public void AnMSFormsClickHandler_OfAnotherClass_PortsUnchanged(string legacyClass) => Assert.IsNull(MSForms.EventOf(legacyClass, "Click"));

    // BeforeUpdate asks whether the value that changed may be kept: Validate, where the control's value changed since it took the focus.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ComboBox")]
    [DataRow("ListBox")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    [DataRow("ScrollBar")]
    [DataRow("SpinButton")]
    public void AnMSFormsBeforeUpdateHandler_IsValidate_WhereTheValueIsModified(string legacyClass)
    {
        AssertEventPort(MSForms, legacyClass, "BeforeUpdate", "Validate", EventCondition.Modified, "Cancel As MSForms.ReturnBoolean");
        Assert.AreEqual(new ParameterPort("Cancel", "MSForms.ReturnBoolean", "Boolean", true, true), MSForms.EventOf(legacyClass, "BeforeUpdate")?.Parameters.Single());
    }

    // AfterUpdate of a text field comes at the leave, after an accepted change: Validated.
    [TestMethod]
    [DataRow("TextBox")]
    [DataRow("ComboBox")]
    public void AnMSFormsAfterUpdateHandler_OfATextOrAComboBox_IsValidated(string legacyClass) =>
        AssertEventPort(MSForms, legacyClass, "AfterUpdate", "Validated", EventCondition.Always);

    // Excel raises it of the other controls right after the change.
    [TestMethod]
    [DataRow("ListBox")]
    [DataRow("CheckBox")]
    [DataRow("OptionButton")]
    [DataRow("ToggleButton")]
    [DataRow("ScrollBar")]
    [DataRow("SpinButton")]
    public void AnMSFormsAfterUpdateHandler_OfAnotherControl_IsChanged(string legacyClass) =>
        AssertEventPort(MSForms, legacyClass, "AfterUpdate", "Changed", EventCondition.Always);

    // Excel raises Change, Click, BeforeUpdate, AfterUpdate, then Exit (a CheckBox: Change Click BeforeUpdate AfterUpdate, then Exit at the
    // leave); VB6 raises Change, then Click. A tool that calls the legacy handlers from one RDForms event's handler calls them in the order of
    // each row's LegacyOrder. A row of one of the five has its number whether or not another lands on its RDForms event; any other is 0.
    [TestMethod]
    [DataRow("MSForms", "TextBox", "Change", 1)]
    [DataRow("MSForms", "ComboBox", "Change", 1)]
    [DataRow("MSForms", "CheckBox", "Change", 1)]
    [DataRow("MSForms", "CheckBox", "Click", 2)]
    [DataRow("MSForms", "OptionButton", "Click", 2)]
    [DataRow("MSForms", "ListBox", "Click", 2)]
    [DataRow("MSForms", "ComboBox", "Click", 2)]
    [DataRow("MSForms", "TextBox", "BeforeUpdate", 3)]
    [DataRow("MSForms", "ComboBox", "BeforeUpdate", 3)]
    [DataRow("MSForms", "TextBox", "AfterUpdate", 4)]
    [DataRow("MSForms", "ComboBox", "AfterUpdate", 4)]
    [DataRow("MSForms", "CheckBox", "AfterUpdate", 4)]
    [DataRow("MSForms", "TextBox", "Exit", 5)]
    [DataRow("MSForms", "TextBox", "Enter", 0)]
    [DataRow("MSForms", "TextBox", "KeyPress", 0)]
    [DataRow("VB", "TextBox", "Change", 1)]
    [DataRow("VB", "ComboBox", "Change", 1)]
    [DataRow("VB", "CheckBox", "Click", 2)]
    [DataRow("VB", "ComboBox", "Click", 2)]
    [DataRow("VB", "ListBox", "Click", 2)]
    [DataRow("VB", "FileListBox", "Click", 2)]
    [DataRow("VB", "TextBox", "DblClick", 0)]
    public void AnEventPort_HasItsPlaceInTheLegacyOrder(string library, string legacyClass, string legacyEvent, int expected)
    {
        var map = library == "VB" ? VB6 : MSForms;

        Assert.AreEqual(expected, map.EventOf(legacyClass, legacyEvent)?.LegacyOrder, $"{library}.{legacyClass}.{legacyEvent}");
    }

    // 0 is any event other than the five, and nothing else is: each of the five is numbered, wherever it lands.
    [TestMethod]
    public void AnEventOutsideTheFive_HasOrder0_AndOneOfTheFive_HasItsOwnNonZeroOrder()
    {
        string[] five = ["Change", "Click", "BeforeUpdate", "AfterUpdate", "Exit"];
        foreach (var port in VB6.Events.Concat(MSForms.Events))
        {
            if (five.Contains(port.LegacyName))
                Assert.AreEqual(Array.IndexOf(five, port.LegacyName) + 1, port.LegacyOrder, $"{port.LegacyClass}.{port.LegacyName}");
            else
                Assert.AreEqual(0, port.LegacyOrder, $"{port.LegacyClass}.{port.LegacyName}");
        }
    }

    // The legacy events of one control that land on one RDForms event are told apart by their orders: distinct, and none 0. Each class is
    // read through the lookup, so that a row held once for every class (BeforeUpdate, AfterUpdate, Exit) counts for it.
    [TestMethod]
    [DataRow("MSForms", "TextBox")]
    [DataRow("MSForms", "ComboBox")]
    [DataRow("MSForms", "ListBox")]
    [DataRow("MSForms", "CheckBox")]
    [DataRow("MSForms", "OptionButton")]
    [DataRow("MSForms", "ToggleButton")]
    [DataRow("MSForms", "ScrollBar")]
    [DataRow("MSForms", "SpinButton")]
    [DataRow("MSForms", "MultiPage")]
    [DataRow("MSForms", "TabStrip")]
    [DataRow("VB", "TextBox")]
    [DataRow("VB", "ComboBox")]
    [DataRow("VB", "CheckBox")]
    [DataRow("VB", "OptionButton")]
    [DataRow("VB", "ListBox")]
    [DataRow("VB", "FileListBox")]
    public void TheEventsOfAControlThatLandOnOneRDFormsEvent_HaveDistinctOrders_NoneOfThemZero(string library, string legacyClass)
    {
        var map = library == "VB" ? VB6 : MSForms;
        string[] events = ["Change", "Click", "BeforeUpdate", "AfterUpdate", "Exit"];
        var ports = events.Select(name => map.EventOf(legacyClass, name)).OfType<EventPort>().ToList();

        foreach (var group in ports.GroupBy(port => port.RDFormsName, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            var orders = group.Select(port => port.LegacyOrder).ToList();
            CollectionAssert.AreEquivalent(orders.Distinct().ToList(), orders, $"{library}.{legacyClass}.{group.Key}");
            Assert.IsFalse(orders.Contains(0), $"{library}.{legacyClass}.{group.Key}");
        }
        Assert.IsNotEmpty(ports, $"{library}.{legacyClass}");
    }

    // A component's MultiSelect decides where the never-raised rule holds, as the form's file has it.
    [TestMethod]
    public void NeverRaisedWhenMultiSelect_HoldsOfAComponentWhoseMultiSelectIsNotNone_AndOfNoOther()
    {
        var single = new ComponentInstance(ComponentClasses.ListBox, "List1");
        var simple = new ComponentInstance(ComponentClasses.ListBox, "List2").Set(P.SelectionMode, SelectionMode.Multiple);
        var extended = new ComponentInstance(ComponentClasses.ListBox, "List3").Set(P.SelectionMode, SelectionMode.Extended);
        var text = new ComponentInstance(ComponentClasses.TextBox, "Text1");

        Assert.IsFalse(EventSuppression.MultiSelect.Holds(single));
        Assert.IsTrue(EventSuppression.MultiSelect.Holds(simple));
        Assert.IsTrue(EventSuppression.MultiSelect.Holds(extended));
        Assert.IsFalse(EventSuppression.MultiSelect.Holds(text));
        Assert.IsFalse(EventSuppression.None.Holds(extended));
        Assert.ThrowsExactly<ArgumentNullException>(() => EventSuppression.MultiSelect.Holds(null!));
    }

    [TestMethod]
    public void NeverRaisedWhenAutomaticDrag_HoldsOfAComponentWhoseDragModeIsAutomatic_AndOfNoOther()
    {
        var dragged = new ComponentInstance(ComponentClasses.Label, "Label1").Set(P.DragMode, DragMode.Automatic);

        Assert.IsTrue(EventSuppression.AutomaticDrag.Holds(dragged));
        Assert.IsFalse(EventSuppression.AutomaticDrag.Holds(new ComponentInstance(ComponentClasses.Label, "Label2")));
        Assert.IsFalse(EventSuppression.AutomaticDrag.Holds(new ComponentInstance(ComponentClasses.Shape, "Shape1")), "a class with no DragMode");
        Assert.IsFalse(EventSuppression.MultiSelect.Holds(dragged));
    }

    // Excel raises no Click of a ListBox that selects more than one item, so that its handler never ran. VB6 raises no MouseDown, MouseUp or Click on a
    // control whose DragMode is Automatic; a Click that takes another name in RDForms, as a CheckBox's does, is not marked.
    [TestMethod]
    public void AnMSFormsListBoxsClick_AndAPressOnAVBControl_AreTheEventsThatCanBeNeverRaised()
    {
        Assert.AreEqual(EventSuppression.MultiSelect, MSForms.EventOf("ListBox", "Click")?.NeverRaisedWhen);
        Assert.AreEqual(EventSuppression.None, new EventPort("TextBox", "Enter", "GotFocus", [], false, null).NeverRaisedWhen);

        var others = VB6.Events.Select(port => ("VB", port)).Concat(MSForms.Events.Select(port => ("MSForms", port)))
            .Where(each => each.port.NeverRaisedWhen != EventSuppression.None).Select(each => $"{each.Item1}.{each.port.LegacyClass}.{each.port.LegacyName}");
        CollectionAssert.AreEquivalent(new[]
        {
            "VB.Control.MouseDown", "VB.Control.MouseUp", "VB.CommandButton.Click", "VB.TextBox.Click", "VB.Label.Click", "VB.Frame.Click",
            "VB.ListBox.Click", "VB.PictureBox.Click", "VB.Image.Click", "VB.DirListBox.Click", "VB.FileListBox.Click", "MSForms.ListBox.Click",
        }, others.ToArray());
    }

    // The rows are the port's: what a VB6 form that is not ported hears is VB6.OLB's, as it was.
    [TestMethod]
    [DataRow("RDForms.TextBox", "Changed", "Change")]
    [DataRow("RDForms.ComboBox", "Changed", "Change")]
    [DataRow("RDForms.CheckBox", "Changed", null)]
    [DataRow("RDForms.OptionButton", "Changed", null)]
    [DataRow("RDForms.ListBox", "Changed", null)]
    [DataRow("RDForms.ComboBox", "SelectionChanged", null)]
    [DataRow("RDForms.ListBox", "SelectionChanged", null)]
    [DataRow("RDForms.CheckBox", "Click", "Click")]
    [DataRow("RDForms.OptionButton", "Click", "Click")]
    [DataRow("RDForms.ListBox", "Click", "Click")]
    [DataRow("RDForms.ComboBox", "Click", "Click")]
    [DataRow("RDForms.FileListBox", "Click", "Click")]
    [DataRow("RDForms.ProgressBar", "Changed", null)]
    [DataRow("RDForms.ProgressBar", "MouseDown", "MouseDown")]
    public void LegacyNameOf_IsNotChangedByTheRows(string typeName, string eventName, string? expected)
    {
        // A Click is an event of a ListBox and a FileListBox, and of no other class that passes it: those controls raise it for a VB6 form
        // that is not ported alone.
        var definition = eventName == "Click" ? Events.Click : ComponentClasses.ByTypeName(typeName)!.Events.Single(raised => raised.Name == eventName);
        Assert.AreEqual(expected, VB6.LegacyNameOf(Instance(typeName), definition));
    }

    private static void AssertEventPort(FormsPortMap map, string legacyClass, string legacyEvent, string expected, EventCondition when,
        string parameters = "", bool renamed = true)
    {
        var port = map.EventOf(legacyClass, legacyEvent);
        var row = $"{map.Library}.{legacyClass}.{legacyEvent}";

        Assert.IsNotNull(port, row);
        Assert.AreEqual(legacyEvent, port.LegacyName, row);
        Assert.AreEqual(expected, port.RDFormsName, row);
        Assert.AreEqual(renamed, port.IsRenamed, row);
        Assert.AreEqual(when, port.When, row);
        Assert.AreEqual(parameters, string.Join(", ", port.Parameters.Select(p => $"{p.Name} As {p.LegacyType}")), row);
        Assert.IsFalse(port.CoordinatesInLegacyUnit, row);
        Assert.IsNull(port.Note, row);
    }

    // VB6.OLB declares a Change on these classes, and on no other control the model has.
    [TestMethod]
    [DataRow("RDForms.TextBox")]
    [DataRow("RDForms.ComboBox")]
    [DataRow("RDForms.ScrollBar")]
    [DataRow("RDForms.DriveListBox")]
    [DataRow("RDForms.DirListBox")]
    [DataRow("RDForms.Label")]
    [DataRow("RDForms.PictureBox")]
    public void LegacyNameOf_Changed_IsChange_WhereVB6DeclaresOne(string typeName) =>
        Assert.AreEqual("Change", VB6.LegacyNameOf(Instance(typeName), Events.Changed));

    [TestMethod]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    [DataRow("RDForms.ListBox")]
    [DataRow("RDForms.FileListBox")]
    [DataRow("RDForms.ToggleButton")]
    public void LegacyNameOf_Changed_IsNone_WhereVB6DeclaresNoChange(string typeName) =>
        Assert.IsNull(VB6.LegacyNameOf(Instance(typeName), Events.Changed));

    // VB6.OLB declares Validated on no class: a VB6 form that is not ported never hears it.
    [TestMethod]
    [DataRow("RDForms.TextBox")]
    [DataRow("RDForms.CheckBox")]
    [DataRow("RDForms.OptionButton")]
    [DataRow("RDForms.ComboBox")]
    [DataRow("RDForms.ListBox")]
    [DataRow("RDForms.ScrollBar")]
    [DataRow("RDForms.DriveListBox")]
    [DataRow("RDForms.DirListBox")]
    public void LegacyNameOf_Validated_IsNone(string typeName)
    {
        Assert.IsTrue(ComponentClasses.ByTypeName(typeName)!.Events.Contains(Events.Validated), "the class raises Validated");
        Assert.IsNull(VB6.LegacyNameOf(Instance(typeName), Events.Validated));
    }

    // A list's SelectionChanged is RDForms' own: VB6 declares it on its PropertyPage only.
    [TestMethod]
    [DataRow("RDForms.ListBox", null)]
    [DataRow("RDForms.ComboBox", null)]
    [DataRow("RDForms.PropertyPage", "SelectionChanged")]
    public void LegacyNameOf_SelectionChanged_IsVB6s_OnItsPropertyPageOnly(string typeName, string? expected) =>
        Assert.AreEqual(expected, VB6.LegacyNameOf(Instance(typeName), Events.SelectionChanged));

    // The events RDForms raises on these classes that VB6.OLB does not declare on them, or declares with other arguments.
    [TestMethod]
    [DataRow("RDForms.Frame", "GotFocus")]
    [DataRow("RDForms.Frame", "Validate")]
    [DataRow("RDForms.CommandButton", "Validate")]
    [DataRow("RDForms.Form", "ViewScroll")]
    [DataRow("RDForms.TextBox", "DragOver")]
    [DataRow("RDForms.TextBox", "DragDrop")]
    public void LegacyNameOf_AnEventVB6DoesNotDeclareOnTheClass_IsNone(string typeName, string eventName)
    {
        var definition = ComponentClasses.ByTypeName(typeName)!.Events.Single(raised => raised.Name == eventName);
        Assert.IsNull(VB6.LegacyNameOf(Instance(typeName), definition));
    }

    [TestMethod]
    public void LegacyNameOf_AnEventVB6DeclaresOnTheClass_IsItsOwnName()
    {
        Assert.AreEqual("Click", VB6.LegacyNameOf(Instance("RDForms.CheckBox"), Events.Click));
        Assert.AreEqual("Load", VB6.LegacyNameOf(Instance("RDForms.Form"), Events.Load));
        Assert.AreEqual("QueryUnload", VB6.LegacyNameOf(Instance("RDForms.Form"), Events.QueryUnload));
    }

    // A UserControl the project defines has no VB6 class: its events keep their names, and it raises no Changed of its own.
    [TestMethod]
    public void LegacyNameOf_OnAClassNoVB6ClassPortsTo_IsItsOwnName_AndNoneForChanged()
    {
        var placed = new ComponentInstance(UserControlClasses.Of(new FormDefinition(new ComponentInstance(ComponentClasses.UserControl, "Gauge")),
            "Project1"), "Gauge1");
        Assert.AreEqual("GotFocus", VB6.LegacyNameOf(placed, Events.GotFocus));
        Assert.IsNull(VB6.LegacyNameOf(placed, Events.Changed));
    }

    private static ComponentInstance Instance(string typeName) => new(ComponentClasses.ByTypeName(typeName)!, "Control1");

    [TestMethod]
    public void AnMSFormsDblClickHandler_TakesItsCancelByRef() =>
        Assert.AreEqual("Boolean", MSForms.EventOf("CommandButton", "DblClick")?.Parameters.Single().RDFormsType);

    [TestMethod]
    [DataRow("MouseDown")]
    [DataRow("MouseMove")]
    [DataRow("MouseUp")]
    public void AnMSFormsMouseHandler_ConvertsItsCoordinates(string name)
    {
        Assert.IsTrue(MSForms.EventOf("Label", name)?.CoordinatesInLegacyUnit);
        Assert.IsTrue(MSForms.EventOf("UserForm", name)?.CoordinatesInLegacyUnit);
    }

    [TestMethod]
    [DataRow("MultiPage")]
    [DataRow("TabStrip")]
    public void AMultiPagesAndATabStripsHandlers_NameTheIndexFirst(string legacyClass)
    {
        foreach (var name in new[] { "MouseDown", "MouseMove", "MouseUp", "DblClick" })
        {
            var port = MSForms.EventOf(legacyClass, name);
            Assert.AreEqual(legacyClass, port?.LegacyClass, name);
            Assert.AreEqual(new ParameterPort("Index", "Long", "Long", true, false), port?.Parameters[0], name);
        }

        Assert.AreEqual("Index", MSForms.EventOf("MultiPage", "Error")?.Parameters[0].Name);
        Assert.AreEqual("Number", MSForms.EventOf("TabStrip", "Error")?.Parameters[0].Name);
    }

    // The RDForms handler's parameters, a + before each one the port adds, and what becomes of each of the legacy handler's, in its order.
    [TestMethod]
    [DataRow("VB", "TextBox", "DragDrop", "DragDrop(Source, +Data, X, Y, +Effect, +Shift)", "Source: Source, X: X, Y: Y")]
    [DataRow("VB", "Form", "DragOver", "DragOver(Source, +Data, X, Y, DragState, +Effect, +Shift)", "Source: Source, X: X, Y: Y, State: DragState")]
    [DataRow("MSForms", "TextBox", "BeforeDragOver", "DragOver(+Source, Data, X, Y, DragState, Effect, Shift)",
        "Cancel: AppliesEffect, Data: Data, X: X, Y: Y, DragState: DragState, Effect: Effect, Shift: Shift")]
    [DataRow("MSForms", "ListBox", "BeforeDropOrPaste", "DragDrop(+Source, Data, X, Y, Effect, Shift)",
        "Cancel: AppliesEffect, Action: Constant fmActionDragDrop, Data: Data, X: X, Y: Y, Effect: Effect, Shift: Shift")]
    [DataRow("MSForms", "UserForm", "BeforeDragOver", "DragOver(+Source, Data, X, Y, DragState, Effect, Shift)",
        "Cancel: AppliesEffect, Control: None, Data: Data, X: X, Y: Y, State: DragState, Effect: Effect, Shift: Shift")]
    [DataRow("MSForms", "Frame", "BeforeDropOrPaste", "DragDrop(+Source, Data, X, Y, Effect, Shift)",
        "Cancel: AppliesEffect, Control: None, Action: Constant fmActionDragDrop, Data: Data, X: X, Y: Y, Effect: Effect, Shift: Shift")]
    [DataRow("MSForms", "MultiPage", "BeforeDragOver", "DragOver(+Source, Data, X, Y, DragState, Effect, Shift)",
        "Index: AtPosition IndexAt, Cancel: AppliesEffect, Control: None, Data: Data, X: X, Y: Y, State: DragState, Effect: Effect, Shift: Shift")]
    [DataRow("MSForms", "TabStrip", "BeforeDropOrPaste", "DragDrop(+Source, Data, X, Y, Effect, Shift)",
        "Index: AtPosition IndexAt, Cancel: AppliesEffect, Action: Constant fmActionDragDrop, Data: Data, X: X, Y: Y, Effect: Effect, Shift: Shift")]
    public void AHandlerOfADrop_HasRDFormsParameters_AndSaysWhatBecomesOfItsOwn(string library, string legacyClass, string legacyEvent, string ported, string legacy)
    {
        var port = (library == "VB" ? VB6 : MSForms).EventOf(legacyClass, legacyEvent);

        Assert.IsNotNull(port);
        Assert.AreEqual(ported, $"{port.RDFormsName}({string.Join(", ", port.Parameters.Select(own => (own.IsAdded ? "+" : "") + own.Name))})");
        Assert.AreEqual(legacy, string.Join(", ", port.LegacyParameters.Select(own => own.Use == LegacyParameterUse.Kept
            ? $"{own.Name}: {own.RDFormsName}" : $"{own.Name}: {own.Use} {own.RDFormsName}".TrimEnd())));
        CollectionAssert.AreEqual(ComponentClasses.TextBox.Event(port.RDFormsName)!.Parameters.Select(own => (own.Name, own.TypeName)).ToArray(),
            port.Parameters.Select(own => (own.Name, own.RDFormsType)).ToArray());
        Assert.AreEqual("AllowDrop", port.RaisedWhere);
        Assert.AreEqual(library == "VB", port.IsOfTheProgramsDragsOnly);
        Assert.IsTrue(port.CoordinatesInLegacyUnit);
    }

    [TestMethod]
    public void AnMSFormsEffect_IsItsValue() => Assert.AreEqual(new ParameterPort("Effect", "MSForms.ReturnEffect", "RDForms.fmDropEffect", true, true),
        MSForms.EventOf("TextBox", "BeforeDragOver")?.Parameters[5]);

    [TestMethod]
    public void AnErrorHandler_UnwrapsItsDescriptionAndItsCancelDisplay()
    {
        var parameters = MSForms.EventOf("TextBox", "Error")!.Parameters.ToDictionary(p => p.Name);
        Assert.HasCount(7, parameters);
        Assert.AreEqual(new ParameterPort("Description", "MSForms.ReturnString", "String", true, true), parameters["Description"]);
        Assert.AreEqual("Boolean", parameters["CancelDisplay"].RDFormsType);
        Assert.IsFalse(parameters["SCode"].UnwrapsValue);
    }

    [TestMethod]
    [DataRow("UserForm")]
    [DataRow("Frame")]
    [DataRow("MultiPage")]
    public void AContainersHandlers_TypeTheirControlAnRDFormsControl(string legacyClass)
    {
        Assert.AreEqual("RDForms.Control", MSForms.EventOf(legacyClass, "AddControl")?.Parameters[^1].RDFormsType);
        Assert.AreEqual("RDForms.Control", MSForms.EventOf(legacyClass, "RemoveControl")?.Parameters[^1].RDFormsType);
        var scroll = MSForms.EventOf(legacyClass, "Scroll")!.Parameters.ToDictionary(p => p.Name);
        Assert.AreEqual(new ParameterPort("ActualDx", "MSForms.ReturnSingle", "Single", true, true), scroll["ActualDx"]);
        Assert.AreEqual("RDForms.fmScrollAction", scroll["ActionX"].RDFormsType);
    }

    [TestMethod]
    public void QueryClose_IsQueryUnload_KeepingItsParametersNames()
    {
        var port = MSForms.EventOf("UserForm", "QueryClose");
        Assert.IsNotNull(port);
        Assert.AreEqual("QueryUnload", port.RDFormsName);
        CollectionAssert.AreEqual(
            new[] { new ParameterPort("Cancel", "Integer", "Integer", true, false), new ParameterPort("CloseMode", "Integer", "Integer", true, false) },
            port.Parameters.ToArray());
    }

    [TestMethod]
    public void AnEventOnlyOneLibraryHas_PortsUnchanged()
    {
        Assert.IsNull(MSForms.EventOf("UserForm", "Layout"));
        Assert.IsNull(MSForms.EventOf("UserForm", "Initialize"));
        Assert.IsNull(MSForms.EventOf("ScrollBar", "Scroll"));
        Assert.IsNull(MSForms.EventOf("SpinButton", "SpinUp"));
    }

    // ProgIDs and handler names

    [TestMethod]
    public void AnMSFormsProgID_NamesItsRDFormsClass()
    {
        foreach (var name in new[] { "CommandButton", "Label", "TextBox", "ListBox", "ComboBox", "CheckBox", "OptionButton", "ToggleButton",
                     "Frame", "Image", "ScrollBar", "SpinButton", "MultiPage", "TabStrip" })
        {
            Assert.AreEqual("RDForms." + name, MSForms.ProgIdOf("Forms." + name + ".1"), name);
        }

        Assert.AreEqual("RDForms.Form", MSForms.ProgIdOf("Forms.Form.1"));
        Assert.IsNull(MSForms.ProgIdOf("Forms.HTMLText.1"));
        Assert.IsNull(MSForms.ProgIdOf("VB.TextBox"));
    }

    [TestMethod]
    public void AVBProgID_NamesItsRDFormsClass()
    {
        Assert.AreEqual("RDForms.TextBox", VB6.ProgIdOf("VB.TextBox"));
        Assert.AreEqual("RDForms.Timer", VB6.ProgIdOf("VB.Timer"));
        Assert.IsNull(VB6.ProgIdOf("Forms.TextBox.1"));
        Assert.IsNull(VB6.ProgIdOf("MSComctlLib.TreeCtrl.2"));
    }

    // The ProgressBar of MSCOMCTL.OCX and of COMCTL32.OCX. A project can have its own class of the name, so its library is needed.
    [TestMethod]
    [DataRow("MSComctlLib", "MSComctlLib.ProgCtrl.2")]
    [DataRow("ComctlLib", "COMCTL.ProgCtrl.1")]
    public void AProgressBar_IsFoundByItsNameWithItsLibrary_AndByItsProgID(string library, string progId)
    {
        var name = library + ".ProgressBar";
        var port = VB6.TypeOf(name.ToUpperInvariant());

        Assert.AreEqual(new TypePort(library, "ProgressBar", "RDForms.ProgressBar", TypePortKind.Class), port);
        Assert.AreEqual("RDForms.ProgressBar", VB6.ProgIdOf(progId));
        Assert.IsNull(VB6.TypeOf("ProgressBar"));
        Assert.IsNull(MSForms.TypeOf(name));
        // Horizontal is 0 there, and 1 in RDForms.
        var orientation = VB6.MemberOf(name, "Orientation")!.Value!;
        Assert.AreEqual<object?>(1, orientation.Convert(0).Value);
        Assert.AreEqual<object?>(0, orientation.Convert(1).Value);
        Assert.AreEqual("1", orientation.Constants["ccOrientationHorizontal"]);
        Assert.AreEqual("0", orientation.Constants["ccOrientationVertical"]);
        Assert.AreEqual(PortUnit.ContainerLength, VB6.MemberOf(name, "Left")?.Unit);
    }

    // The code port warns about a name in the map that its RDForms class does not have.
    [TestMethod]
    public void AProgressBarsScrollingAndClick_AreInTheMap_AndNotOnTheRDFormsClass()
    {
        Assert.AreEqual("Scrolling", VB6.MemberOf("MSComctlLib.ProgressBar", "Scrolling")?.RDFormsName);
        Assert.IsNull(ComponentClasses.ProgressBar.Property("Scrolling"));
        Assert.AreEqual("Click", VB6.EventOf("MSComctlLib.ProgressBar", "Click")?.RDFormsName);
        Assert.IsFalse(ComponentClasses.ProgressBar.Events.Any(raised => raised.Name == "Click"));
    }

    [TestMethod]
    public void AUserFormsHandlers_AreAFormsHandlers()
    {
        Assert.AreEqual("Form", MSForms.HandlerObjectOf("UserForm"));
        Assert.IsNull(MSForms.HandlerObjectOf("TextBox1"));
        Assert.IsNull(VB6.HandlerObjectOf("Form"));
    }

    // Constants

    [TestMethod]
    public void EveryFmConstant_PortsUnchanged_AsRDFormsDeclaresIt()
    {
        Assert.IsEmpty(MSForms.Constants);
        Assert.IsNull(MSForms.ConstantOf("fmBorderStyleSingle"));
        Assert.IsNull(MSForms.ConstantOf("fmMousePointerCustom"));
        Assert.IsEmpty(VB6.Constants);
        Assert.IsNull(VB6.ConstantOf("vbChecked"));
    }

    [TestMethod]
    public void AMembersOwnConstants_StillConvertWithItsValues()
        => Assert.AreEqual("1", MSForms.MemberOf("TextBox", "TextAlign")?.Value?.Constants["fmTextAlignRight"]);

    // Names compare as VBA compares them

    [TestMethod]
    public void EveryLookup_IgnoresCase()
    {
        Assert.AreEqual("RDForms.TextBox", MSForms.TypeOf("msforms.TEXTBOX")?.RDFormsName);
        Assert.AreEqual("RDForms.TextBox", VB6.TypeOf("vb.textbox")?.RDFormsName);
        Assert.AreEqual("ToolTipText", MSForms.MemberOf("msforms.textbox", "controltiptext")?.RDFormsName);
        Assert.AreEqual("ScaleWidth", MSForms.MemberOf("USERFORM", "insidewidth")?.RDFormsName);
        Assert.AreEqual("Validate", MSForms.EventOf("control", "EXIT")?.RDFormsName);
        Assert.AreEqual("QueryUnload", MSForms.EventOf("userform", "queryclose")?.RDFormsName);
        Assert.AreEqual("RDForms.TextBox", MSForms.ProgIdOf("forms.textbox.1"));
        Assert.AreEqual("RDForms.TextBox", VB6.ProgIdOf("vb.TEXTBOX"));
        Assert.AreEqual("Form", MSForms.HandlerObjectOf("userform"));
        Assert.AreEqual("RDForms.fmSpecialEffect", MSForms.TypeOf("FMSPECIALEFFECT")?.RDFormsName);
        Assert.AreEqual("2", MSForms.MemberOf("TextBox", "TextAlign")?.Value?.Constants["FMTEXTALIGNCENTER"]);
    }

    [TestMethod]
    public void EveryEntry_IsFoundByItsOwnLookup()
    {
        foreach (var map in new[] { VB6, MSForms })
        {
            foreach (var type in map.Types)
            {
                Assert.AreSame(type, map.TypeOf(type.LegacyLibrary + "." + type.LegacyName), type.LegacyName);
                if (type.LegacyLibrary == map.Library)
                    Assert.AreSame(type, map.TypeOf(type.LegacyName), type.LegacyName);
                else
                    Assert.AreEqual("ProgressBar", type.LegacyName, "the only class of another library");
            }

            foreach (var member in map.Members)
            {
                Assert.AreSame(member, map.MemberOf(member.LegacyClass, member.LegacyName), $"{member.LegacyClass}.{member.LegacyName}");
            }

            foreach (var port in map.Events)
            {
                Assert.AreSame(port, map.EventOf(port.LegacyClass, port.LegacyName), $"{port.LegacyClass}.{port.LegacyName}");
            }
        }
    }
}
