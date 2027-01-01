using System.Globalization;
using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using static RDCore.Forms.Porting.PortUnit;

namespace RDCore.Forms.Porting;

// The port map of the MSForms library, from its FM20 type library: the classes take RDForms' names, places and mouse coordinates
// convert from points to pixels, the Return* wrappers become ByRef values, and the members MSForms names differently take the RDForms
// member of their concept.
internal static class MSFormsPortData
{
    private const string Library = "MSForms";
    private const string Extender = FormsPortMap.ExtenderClass;

    // FM20's other list of picture positions, which no member of its classes takes: RDForms has fmPicturePosition only.
    internal const string UndeclaredEnumeration = "fmPicPosition";

    // The classes of the same name in RDForms. UserForm is RDForms.Form, NewFont RDForms.Font.
    private static readonly string[] SameNamedClasses =
        [Extender, "CommandButton", "Label", "TextBox", "ComboBox", "ListBox", "CheckBox", "OptionButton", "Frame", "Image", "ToggleButton",
         "ScrollBar", "SpinButton", "MultiPage", "Page", "Controls", "Pages", "DataObject", "ReturnEffect"];

    // A TabStrip is a MultiPage whose pages hold nothing.
    private static readonly (string Class, string RDFormsClass)[] TabStripClasses = [("TabStrip", "MultiPage"), ("Tab", "Page"), ("Tabs", "Pages")];

    // The classes Controls.Add creates by ProgID, Forms.<class>.1.
    private static readonly string[] CreatableControls =
        ["CommandButton", "Label", "TextBox", "ListBox", "ComboBox", "CheckBox", "OptionButton", "ToggleButton", "Frame", "Image",
         "ScrollBar", "SpinButton", "MultiPage"];

    // The classes of the map that FM20 declares a Change on, where a control that has a value raises Changed.
    private static readonly string[] ChangedClasses = [.. SameNamedClasses.Where(c => c != Extender), "TabStrip"];

    private static readonly (string Wrapper, string Type)[] ReturnWrappers =
        [("ReturnInteger", "Integer"), ("ReturnBoolean", "Boolean"), ("ReturnString", "String"), ("ReturnSingle", "Single")];

    private static readonly PortDiagnostic Accelerator = PortDiagnostic.AcceleratorAssignment();

    public static FormsPortMap Build() => new(Library, LegacyUnit.Points, Types(), Members(), Events(),
        progIds:
        [
            ("Forms.Form.1", "RDForms.Form"),
            .. CreatableControls.Select(c => ("Forms." + c + ".1", "RDForms." + c)),
            ("Forms.TabStrip.1", "RDForms.MultiPage"),
        ],
        handlerObjects: [("UserForm", "Form")],
        // RDForms declares the enumerations MSForms' members take, so their constants port unchanged.
        constants: [],
        formWindowClass: "ThunderDFrame");

    private static TypePort[] Types() =>
    [
        new(Library, "UserForm", "RDForms.Form", TypePortKind.Class),
        .. SameNamedClasses.Select(c => new TypePort(Library, c, "RDForms." + c, TypePortKind.Class)),
        // After the class of the same name, which a class of RDForms is named by on a form that is not ported.
        .. TabStripClasses.Select(c => new TypePort(Library, c.Class, "RDForms." + c.RDFormsClass, TypePortKind.Class)),
        new(Library, "NewFont", "RDForms.Font", TypePortKind.Class),
        new(Library, "Font", "RDForms.Font", TypePortKind.Class),
        .. ReturnWrappers.Select(r => new TypePort(Library, r.Wrapper, r.Type, TypePortKind.Parameter)),
        .. Enumerations().Select(name => new TypePort(Library, name, "RDForms." + name, TypePortKind.Enum)),
    ];

    // The enumerations of FM20's type library that RDForms declares, by their names.
    private static IEnumerable<string> Enumerations() =>
        RDFormsLibraries.Instance.TryGet(RDFormsLibraries.MSForms, out var fm20)
            ? fm20.Enums.Select(declared => declared.Name).Where(name => name != UndeclaredEnumeration)
            : [];

    private static MemberPort[] Members() =>
    [
        .. new[] { "Left", "Top", "Width", "Height", "Move" }.Select(m => Member(Extender, m, m, Length)),
        Member("Controls", "Move", "Move", Length),
        Member(Extender, "ControlTipText", "ToolTipText"),

        // The inside of a form, a Frame or a Page is its scale, in pixels where the ported form states no other. A scroll length is in DIP.
        .. new[] { "UserForm", "Frame", "Page" }.SelectMany(c => new[]
        {
            Member(c, "InsideWidth", "ScaleWidth", ScaleLength),
            Member(c, "InsideHeight", "ScaleHeight", ScaleLength),
            Member(c, "ScrollLeft", "ScrollLeft", Length),
            Member(c, "ScrollTop", "ScrollTop", Length),
            Member(c, "ScrollWidth", "ScrollWidth", Length),
            Member(c, "ScrollHeight", "ScrollHeight", Length),
        }),
        .. new[] { "TabStrip", "MultiPage" }.SelectMany(c => new[]
        {
            Member(c, "TabFixedWidth", "TabFixedWidth", Length),
            Member(c, "TabFixedHeight", "TabFixedHeight", Length),
        }),
        .. new[] { "ClientLeft", "ClientTop", "ClientWidth", "ClientHeight" }.Select(m => Member("TabStrip", m, m, Length)),
        Member("TabStrip", "Tabs", "Pages"),
        .. new[] { "ListBox", "ComboBox" }.Select(c => Member(c, "ListWidth", "ListWidth", Length)),

        // TextAlign's left, center and right are VB's Alignment values.
        .. new[] { "Label", "TextBox", "ListBox", "ComboBox", "CheckBox", "OptionButton", "ToggleButton" }.Select(c => Member(c, "TextAlign", "Alignment", value: new ValuePort(
            new Dictionary<object, object> { [1] = 0, [2] = 2, [3] = 1 },
            new Dictionary<string, string> { ["fmTextAlignLeft"] = "0", ["fmTextAlignCenter"] = "2", ["fmTextAlignRight"] = "1" }))),

        // A form's BorderStyle is its window's frame in VB, and the border inside it in MSForms.
        Member("UserForm", "BorderStyle", "InsideBorderStyle"),
        .. new[] { "UserForm", "Frame" }.Select(c => Member(c, "Repaint", "Refresh")),

        // MSForms names the caption's side, VB the box's: fmAlignmentRight, the default, has the box on the left, as VB's 0.
        // RDForms names it CheckAlign. A ToggleButton has no box, and its class no CheckAlign: its Alignment has no effect in MSForms.
        .. new[] { "CheckBox", "OptionButton", "ToggleButton" }.Select(c => Member(c,
            "Alignment", "CheckAlign", value: new ValuePort(
                new Dictionary<object, object> { [0] = 1, [1] = 0 },
                new Dictionary<string, string> { ["fmAlignmentLeft"] = "1", ["fmAlignmentRight"] = "0" }))),

        // SpecialEffect's five edges are Appearance's, where the class has them. A CheckBox and an OptionButton have the flat and the sunken one
        // alone, which they name fmButtonEffect. A ToggleButton has no Appearance.
        .. SpecialEffects(["UserForm", "Label", "TextBox", "ListBox", "ComboBox", "Image"], "fmSpecialEffect", Enum.GetValues<Appearance>()),
        .. SpecialEffects(["Frame"], "fmSpecialEffect", [Appearance.Flat, Appearance.ThreeD]),
        .. SpecialEffects(["CheckBox", "OptionButton"], "fmButtonEffect", [Appearance.Flat, Appearance.ThreeD]),

        // A ListBox shows check boxes where ListStyle is fmListStyleOption: RDForms' CheckBoxes, a Boolean.
        Member("ListBox", "ListStyle", "CheckBoxes", value: new ValuePort(
            new Dictionary<object, object> { [0] = false, [1] = true },
            new Dictionary<string, string> { ["fmListStylePlain"] = "False", ["fmListStyleOption"] = "True" })),

        // An access key is a & in the caption.
        .. new[] { "Label", "CommandButton", "CheckBox", "OptionButton", "ToggleButton", "Page", "Tab" }
            .Select(c => new MemberPort(c, "Accelerator", "Caption", None, null, Accelerator)),

        // RDForms' TextBox, ComboBox and ListBox have Value, their text and their default member, and no Text. MSForms' Value of a ListBox is
        // the bound column of its selected row: SelectedValue. A ComboBox's is its text too where no row is selected, and keeps its name.
        .. new[] { "TextBox", "ComboBox", "ListBox" }.Select(c => Member(c, "Text", "Value")),
        Member("ComboBox", "Value", "Value"),
        Member("ListBox", "Value", "SelectedValue"),

        // A Style is named for what it styles, and the index of the selected page or tab as a list's selected item is.
        Member("ComboBox", "Style", "DropDownStyle"),
        .. new[] { "MultiPage", "TabStrip" }.SelectMany(c => new[]
        {
            Member(c, "Style", "TabStyle"),
            Member(c, "Value", "SelectedIndex"),
        }),

        Member("ListBox", "MultiSelect", "SelectionMode"),

        // A list's selected item and its number of items have the names a DataGrid's have.
        .. new[] { "ListBox", "ComboBox" }.SelectMany(c => new[]
        {
            Member(c, "ListIndex", "SelectedIndex"),
            Member(c, "ListCount", "ItemCount"),
        }),
    ];

    // MSForms' value of an Appearance, and the name its constant ends with.
    private static (int Value, string Name) SpecialEffectOf(Appearance appearance) => appearance switch
    {
        Appearance.Flat => (0, "Flat"),
        Appearance.Raised => (1, "Raised"),
        Appearance.ThreeD => (2, "Sunken"),
        Appearance.Etched => (3, "Etched"),
        _ => (6, "Bump"),
    };

    // The Appearance of a value of SpecialEffect, or null for a number that is none.
    internal static Appearance? AppearanceOf(int specialEffect) =>
        Enum.GetValues<Appearance>().Where(appearance => SpecialEffectOf(appearance).Value == specialEffect).Select(appearance => (Appearance?)appearance)
            .FirstOrDefault();

    private static IEnumerable<MemberPort> SpecialEffects(string[] classes, string constant, Appearance[] taken) => classes.Select(c =>
        Member(c, "SpecialEffect", "Appearance", value: new ValuePort(
            taken.ToDictionary(appearance => (object)SpecialEffectOf(appearance).Value, appearance => (object)(int)appearance),
            taken.ToDictionary(appearance => constant + SpecialEffectOf(appearance).Name, appearance => ((int)appearance).ToString(CultureInfo.InvariantCulture)))));

    private static EventPort[] Events()
    {
        const string KeyCode = "KeyCode As MSForms.ReturnInteger, Shift As Integer";
        const string Mouse = "Button As Integer, Shift As Integer, X As Single, Y As Single";
        const string Error = "Number As Integer, Description As MSForms.ReturnString, SCode As Long, Source As String, HelpFile As String, " +
            "HelpContext As Long, CancelDisplay As MSForms.ReturnBoolean";
        const string Scroll = "ActionX As MSForms.fmScrollAction, ActionY As MSForms.fmScrollAction, RequestDx As Single, RequestDy As Single, " +
            "ActualDx As MSForms.ReturnSingle, ActualDy As MSForms.ReturnSingle";
        const string ControlDragOver = "Cancel As MSForms.ReturnBoolean, Data As MSForms.DataObject, X As Single, Y As Single, " +
            "DragState As MSForms.fmDragState, Effect As MSForms.ReturnEffect, Shift As Integer";
        const string ControlDropOrPaste = "Cancel As MSForms.ReturnBoolean, Action As MSForms.fmAction, Data As MSForms.DataObject, " +
            "X As Single, Y As Single, Effect As MSForms.ReturnEffect, Shift As Integer";
        const string ContainerDragOver = "Cancel As MSForms.ReturnBoolean, Control As MSForms.Control, Data As MSForms.DataObject, " +
            "X As Single, Y As Single, State As MSForms.fmDragState, Effect As MSForms.ReturnEffect, Shift As Integer";
        const string ContainerDropOrPaste = "Cancel As MSForms.ReturnBoolean, Control As MSForms.Control, Action As MSForms.fmAction, " +
            "Data As MSForms.DataObject, X As Single, Y As Single, Effect As MSForms.ReturnEffect, Shift As Integer";
        const string Index = "Index As Long, ";

        return
        [
            // Every control's, and a form's where it raises them.
            Event(Extender, "KeyDown", KeyCode),
            Event(Extender, "KeyUp", KeyCode),
            Event(Extender, "KeyPress", "KeyAscii As MSForms.ReturnInteger"),
            Event(Extender, "DblClick", "Cancel As MSForms.ReturnBoolean"),
            Event(Extender, "MouseDown", Mouse, coordinates: true),
            Event(Extender, "MouseMove", Mouse, coordinates: true),
            Event(Extender, "MouseUp", Mouse, coordinates: true),
            Event(Extender, "BeforeDragOver", ControlDragOver, coordinates: true),
            Event(Extender, "BeforeDropOrPaste", ControlDropOrPaste, coordinates: true),
            Event(Extender, "Error", Error),
            Event(Extender, "Enter", "", rdformsName: "GotFocus"),
            Event(Extender, "Exit", "Cancel As MSForms.ReturnBoolean", rdformsName: "Validate", note: PortDiagnostic.ExitPortedToValidate()),

            // The update events: BeforeUpdate asks whether a changed value may be kept, which Validate does; AfterUpdate of a text field
            // comes at the leave, after an accepted change, which Validated says. Excel raises the other controls' AfterUpdate right after the change.
            Event(Extender, "BeforeUpdate", "Cancel As MSForms.ReturnBoolean", rdformsName: "Validate", when: EventCondition.Modified),
            Event(Extender, "AfterUpdate", "", rdformsName: "Changed"),
            Event("TextBox", "AfterUpdate", "", rdformsName: "Validated"),
            Event("ComboBox", "AfterUpdate", "", rdformsName: "Validated"),

            // Where Excel raises a Change, a control raises Changed, once for each change of its value from the user or from code. A pick
            // of a list or a combo is a Change and a Click both there.
            .. ChangedClasses.SelectMany(c => Raised(c, "Change", "Changed", EventCondition.Always)),

            // Click comes once for each change of a CheckBox's or a ToggleButton's value, and of an OptionButton's that the selection makes
            // True: the one the selection clears raises Change only. A list's or a combo's comes where an item is selected: ListIndex of -1
            // raises Change only. A ListBox of a MultiSelect other than 0 raises no Click. The other classes keep their Click, and a
            // MultiPage's and a TabStrip's, which names the page or tab, is not ported.
            .. new[] { "CheckBox", "ToggleButton" }.SelectMany(c => Raised(c, "Click", "Changed", EventCondition.Always)),
            .. Raised("OptionButton", "Click", "Changed", EventCondition.ValueIsTrue),
            .. Raised("ListBox", "Click", "SelectionChanged", EventCondition.ItemSelected, EventSuppression.MultiSelect),
            .. Raised("ComboBox", "Click", "SelectionChanged", EventCondition.ItemSelected),

            // A form's and a Frame's, which name the control they are about.
            .. new[] { "UserForm", "Frame" }.SelectMany(c => new[]
            {
                Event(c, "BeforeDragOver", ContainerDragOver, coordinates: true),
                Event(c, "BeforeDropOrPaste", ContainerDropOrPaste, coordinates: true),
                // Its distances are points there and pixels here: a handler of it is not moved to the new name.
                Event(c, "Scroll", Scroll, coordinates: true, rdformsName: "ViewScroll"),
                Event(c, "AddControl", "Control As MSForms.Control"),
                Event(c, "RemoveControl", "Control As MSForms.Control"),
            }),

            // The VBA designer's event of a UserForm, VB's QueryUnload.
            Event("UserForm", "QueryClose", "Cancel As Integer, CloseMode As Integer", rdformsName: "QueryUnload"),

            // A MultiPage's and a TabStrip's, which name the page or tab first.
            Event("MultiPage", "BeforeDragOver", Index + ContainerDragOver, coordinates: true),
            Event("MultiPage", "BeforeDropOrPaste", Index + ContainerDropOrPaste, coordinates: true),
            Event("MultiPage", "Scroll", Index + Scroll),
            Event("MultiPage", "AddControl", Index + "Control As MSForms.Control"),
            Event("MultiPage", "RemoveControl", Index + "Control As MSForms.Control"),
            Event("MultiPage", "Error", Index + Error),
            Event("TabStrip", "BeforeDragOver", Index + ControlDragOver, coordinates: true),
            Event("TabStrip", "BeforeDropOrPaste", Index + ControlDropOrPaste, coordinates: true),
            .. new[] { "MultiPage", "TabStrip" }.SelectMany(c => new[]
            {
                Event(c, "DblClick", Index + "Cancel As MSForms.ReturnBoolean"),
                Event(c, "MouseDown", Index + Mouse, coordinates: true),
                Event(c, "MouseMove", Index + Mouse, coordinates: true),
                Event(c, "MouseUp", Index + Mouse, coordinates: true),
            }),
        ];
    }

    private static MemberPort Member(string legacyClass, string legacyName, string rdformsName, PortUnit unit = None, ValuePort? value = null) =>
        new(legacyClass, legacyName, rdformsName, unit, value, null);

    private static EventPort Event(string legacyClass, string name, string parameters, bool coordinates = false, string? rdformsName = null,
        PortDiagnostic? note = null, EventCondition when = EventCondition.Always, EventSuppression neverRaisedWhen = EventSuppression.None) =>
        new(legacyClass, name, rdformsName ?? name, PortSignatures.Parse(parameters, RDFormsType), coordinates, note, when, LegacyEventOrder.Of(name),
            neverRaisedWhen);

    // The handler of a legacy event of a class, where FM20's description declares the class to raise it. A Change and a Click take no parameter.
    private static IEnumerable<EventPort> Raised(string legacyClass, string legacyName, string rdformsName, EventCondition when,
        EventSuppression neverRaisedWhen = EventSuppression.None) =>
        RDFormsLibraries.DeclaresEvent(Library, legacyClass, legacyName)
            ? [Event(legacyClass, legacyName, "", rdformsName: rdformsName, when: when, neverRaisedWhen: neverRaisedWhen)]
            : [];

    // A Return* wrapper is its value's type, unwrapped; MSForms' other classes and its enums are RDForms' of their names.
    private static (string Type, bool UnwrapsValue) RDFormsType(string legacyType)
    {
        if (!legacyType.StartsWith(Library + ".", StringComparison.Ordinal))
        {
            return (legacyType, false);
        }

        var name = legacyType[(Library.Length + 1)..];
        foreach (var (wrapper, type) in ReturnWrappers)
        {
            if (name == wrapper)
            {
                return (type, true);
            }
        }

        return ("RDForms." + name, false);
    }
}
