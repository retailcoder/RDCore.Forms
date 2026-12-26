using RDCore.Forms.Libraries;
using RDCore.Forms.Model;
using static RDCore.Forms.Porting.PortUnit;

namespace RDCore.Forms.Porting;

// The port map of VB6's VB library, and of the common control of MSCOMCTL.OCX and COMCTL32.OCX that ports. RDForms takes VB's members and
// values first, so most of VB ports unchanged: the class names take the RDForms library, places convert to DIP, and a few members take the
// RDForms member of their concept.
internal static class VB6PortData
{
    private const string Library = "VB";
    private const string Extender = FormsPortMap.ExtenderClass;

    // The designer roots, the controls and the menu, as the model has them.
    private static readonly string[] Roots = ["Form", "MDIForm", "UserControl", "PropertyPage"];

    private static readonly string[] Controls =
        ["CommandButton", "TextBox", "Label", "CheckBox", "OptionButton", "Frame", "ListBox", "ComboBox", "PictureBox", "Image", "Timer",
         "HScrollBar", "VScrollBar", "Shape", "Line", "DriveListBox", "DirListBox", "FileListBox", "Data"];

    // MSCOMCTL.OCX's ProgressBar, then COMCTL32.OCX's, the 5.0 one, and the ProgID of each.
    private const string ProgressBar = "ProgressBar";

    private static readonly (string Library, string ProgId)[] ProgressBars =
        [(RDFormsLibraries.MSComctlLib, "MSComctlLib.ProgCtrl.2"), ("ComctlLib", "COMCTL.ProgCtrl.1")];

    private static readonly string[] Place = ["Left", "Top", "Width", "Height", "Move"];

    public static FormsPortMap Build() => new(Library, LegacyUnit.Twips, Types(), Members(), Events(),
        progIds: Controls.Select(c => (Library + "." + c, RDFormsClass(c))).Concat(ProgressBars.Select(bar => (bar.ProgId, RDFormsClass(ProgressBar)))),
        handlerObjects: [],
        constants: []);

    private static TypePort[] Types() =>
        [.. Roots.Concat(Controls).Append("Menu").Append(Extender).Append("DataObject")
            .Select(c => new TypePort(Library, c, RDFormsClass(c), TypePortKind.Class, OrientationOf(c))),
         .. ProgressBars.Select(bar => new TypePort(bar.Library, ProgressBar, RDFormsClass(ProgressBar), TypePortKind.Class))];

    // Each class has VB's name but the two scroll bars, which are one RDForms class.
    private static string RDFormsClass(string legacyClass) => "RDForms." + (OrientationOf(legacyClass) is null ? legacyClass : "ScrollBar");

    private static ControlOrientation? OrientationOf(string legacyClass) => legacyClass switch
    {
        "HScrollBar" => ControlOrientation.Horizontal,
        "VScrollBar" => ControlOrientation.Vertical,
        _ => null,
    };

    private static MemberPort[] Members() =>
    [
        // A control's place is in its container's scale; a form's, on the screen, is in twips whatever its ScaleMode.
        // A Line's ends are in its container's scale in RDForms too, so they port unchanged.
        .. Place.Select(m => Member(Extender, m, m, ContainerLength)),
        .. Place.Select(m => Member("Form", m, m, Length)),
        .. Place.Select(m => Member("MDIForm", m, m, Length)),

        // Drag with no argument begins a drag, as vbBeginDrag does. vbCancel and vbEndDrag end one, which only the user does in RDForms.
        Member(Extender, "Drag", "StartDrag", None) with
        {
            DroppedArgument = new ValuePort(
                new Dictionary<object, object> { [1] = 1 },
                new Dictionary<string, string> { ["vbBeginDrag"] = "1" }),
        },

        // The system draws the pointer of a drag.
        Member(Extender, "DragIcon", "DragIcon", None) with { HasNoEffect = true },

        // An Image's Stretch is PictureSizeMode's clip or stretch.
        Member("Image", "Stretch", "PictureSizeMode", None, new ValuePort(
            new Dictionary<object, object> { [false] = 0, [true] = 1 },
            new Dictionary<string, string>())),

        // A CheckBox's Value is True, False or Null in RDForms, as in MSForms.
        Member("CheckBox", "Value", "Value", None, new ValuePort(
            new Dictionary<object, object> { [0] = false, [1] = true, [2] = DBNull.Value },
            new Dictionary<string, string> { ["vbUnchecked"] = "False", ["vbChecked"] = "True", ["vbGrayed"] = "Null" },
            grayedComparesWithIsNull: true)),

        // A ListBox shows check boxes where its Style is 1: RDForms' CheckBoxes, a Boolean.
        Member("ListBox", "Style", "CheckBoxes", None, new ValuePort(
            new Dictionary<object, object> { [0] = false, [1] = true },
            new Dictionary<string, string> { ["vbListBoxStandard"] = "False", ["vbListBoxCheckbox"] = "True" })),

        // A Style is named for what it styles.
        Member("ComboBox", "Style", "DropDownStyle", None),
        .. new[] { "CommandButton", "CheckBox", "OptionButton" }.Select(c => Member(c, "Style", "ButtonStyle", None)),

        // The Alignment of a CheckBox and an OptionButton places the box. A Label's and a TextBox's, which align the text, keep their name.
        .. new[] { "CheckBox", "OptionButton" }.Select(c => Member(c, "Alignment", "CheckAlign", None)),

        // A TextBox's, a ComboBox's and a ListBox's text is its Value, as what the user edits is on every other control.
        .. new[] { "TextBox", "ComboBox", "ListBox" }.Select(c => Member(c, "Text", "Value", None)),

        // A Shape's border and a Line have a line, whose width has the name of the width a surface draws its lines in. A PropertyPage keeps
        // DrawWidth: its RDForms class models no line width.
        .. new[] { "Shape", "Line" }.SelectMany(c => new[]
        {
            Member(c, "BorderStyle", "LineStyle", None),
            Member(c, "BorderWidth", "LineWidth", None),
        }),
        .. new[] { "Form", "PictureBox", "UserControl" }.Select(c => Member(c, "DrawWidth", "LineWidth", None)),
        .. new[] { "ListBox", "FileListBox" }.Select(c => Member(c, "MultiSelect", "SelectionMode", None)),

        // A list's selected item and its number of items have the names a DataGrid's have, whatever it lists.
        .. new[] { "ListBox", "ComboBox", "DriveListBox", "DirListBox", "FileListBox" }.SelectMany(c => new[]
        {
            Member(c, "ListIndex", "SelectedIndex", None),
            Member(c, "ListCount", "ItemCount", None),
        }),

        // A ProgressBar's Orientation is 0 for horizontal and 1 for vertical, the reverse of RDForms' values.
        Member(ProgressBar, "Orientation", "Orientation", None, new ValuePort(
            new Dictionary<object, object> { [0] = 1, [1] = 0 },
            new Dictionary<string, string> { ["ccOrientationHorizontal"] = "1", ["ccOrientationVertical"] = "0" })),

        // RDForms' bar is always smooth: it has no Scrolling.
        Member(ProgressBar, "Scrolling", "Scrolling", None),
    ];

    // The events whose X and Y are in the container's scale, DblClick, whose RDForms handler takes Cancel, as an MSForms one does, those of a
    // drag, whose RDForms handlers take more, and the Change and Click handlers that RDForms hears as Changed and SelectionChanged. Every other
    // event ports unchanged.
    private static EventPort[] Events() =>
    [
        new(Extender, "DblClick", "DblClick", [new ParameterPort("Cancel", LegacyType: null, "Boolean", ByRef: true, UnwrapsValue: false)],
            CoordinatesInLegacyUnit: false, Note: null),
        Event(Extender, "MouseDown", "Button As Integer, Shift As Integer, X As Single, Y As Single") with { NeverRaisedWhen = EventSuppression.AutomaticDrag },
        Event(Extender, "MouseMove", "Button As Integer, Shift As Integer, X As Single, Y As Single"),
        Event(Extender, "MouseUp", "Button As Integer, Shift As Integer, X As Single, Y As Single") with { NeverRaisedWhen = EventSuppression.AutomaticDrag },
        PortSignatures.Drag(Extender, "DragDrop", Model.Events.DragDrop, "Source As Control, X As Single, Y As Single", RDFormsType)
            with { IsOfTheProgramsDragsOnly = true },
        PortSignatures.Drag(Extender, "DragOver", Model.Events.DragOver, "Source As Control, X As Single, Y As Single, State As Integer", RDFormsType)
            with { IsOfTheProgramsDragsOnly = true },
        Event(Extender, "OLEDragDrop", "Data As DataObject, Effect As Long, Button As Integer, Shift As Integer, X As Single, Y As Single"),
        Event(Extender, "OLEDragOver", "Data As DataObject, Effect As Long, Button As Integer, Shift As Integer, X As Single, Y As Single, State As Integer"),
        Event("UserControl", "HitTest", "X As Single, Y As Single, HitResult As Integer"),

        // Where VB6 raises a Change (a text, a scroll bar's value, a label's caption, a picture), a control raises Changed. A ComboBox's
        // Change is its typed or set text, which leaves ListIndex at -1; a pick is its Click, and SelectionChanged follows its Changed.
        .. Controls.Where(c => c != "ComboBox").SelectMany(c => Raised(c, "Change", "Changed", EventCondition.Always)),
        .. Raised("ComboBox", "Change", "Changed", EventCondition.NoItemSelected),
        .. Raised("ComboBox", "Click", "SelectionChanged", EventCondition.ItemSelected),

        // A choice is a Click in VB6 where a control's value changes: a CheckBox's state, an OptionButton selected (the button the selection
        // clears raises Change, which VB6 declares on no OptionButton). A ListBox and a FileListBox, one list control in VB6, raise Click on
        // every click on an item and keep it in RDForms, after the selection's Changed: the handler keeps its name. The other classes keep their Click.
        .. Raised("CheckBox", "Click", "Changed", EventCondition.Always),
        .. Raised("OptionButton", "Click", "Changed", EventCondition.ValueIsTrue),
        .. Controls.Except(["CheckBox", "OptionButton", "ComboBox"]).SelectMany(c => Raised(c, "Click", "Click", EventCondition.Always))
            .Select(click => click with { NeverRaisedWhen = EventSuppression.AutomaticDrag }),

        // RDForms' ProgressBar has no Click.
        new(ProgressBar, "Click", "Click", [], CoordinatesInLegacyUnit: false, Note: null, EventCondition.Always, LegacyEventOrder.Of("Click")),
    ];

    // The handler of a legacy event of a class, where the library's description declares the class to raise it.
    private static IEnumerable<EventPort> Raised(string legacyClass, string legacyName, string rdformsName, EventCondition when) =>
        RDFormsLibraries.DeclaresEvent(Library, legacyClass, legacyName)
            ? [new EventPort(legacyClass, legacyName, rdformsName, [], CoordinatesInLegacyUnit: false, Note: null, when, LegacyEventOrder.Of(legacyName))]
            : [];

    private static MemberPort Member(string legacyClass, string legacyName, string rdformsName, PortUnit unit, ValuePort? value = null) =>
        new(legacyClass, legacyName, rdformsName, unit, value, null);

    private static EventPort Event(string legacyClass, string name, string parameters) =>
        new(legacyClass, name, name, PortSignatures.Parse(parameters, RDFormsType), CoordinatesInLegacyUnit: true, Note: null);

    // VB's own classes in a handler's parameters take the RDForms library.
    private static (string Type, bool UnwrapsValue) RDFormsType(string legacyType) => legacyType switch
    {
        "Control" or "DataObject" => ("RDForms." + legacyType, false),
        _ => (legacyType, false),
    };
}

// The parameters of a handler, from a list such as "KeyCode As MSForms.ReturnInteger, Shift As Integer", and how a handler of a drag ports. RDForms
// passes every event argument ByRef.
internal static class PortSignatures
{
    public static ParameterPort[] Parse(string parameters, Func<string, (string Type, bool UnwrapsValue)> rdformsType) =>
        parameters.Length == 0
            ? []
            : [.. parameters.Split(", ").Select(p =>
            {
                var parts = p.Split(" As ");
                var (type, unwraps) = rdformsType(parts[1]);
                return new ParameterPort(parts[0], parts[1], type, ByRef: true, UnwrapsValue: unwraps);
            })];

    // A handler of a control's DragOver or DragDrop: its parameters are the ones the model's event has, each with the type of the legacy parameter
    // that is its own, if any.
    public static EventPort Drag(string legacyClass, string legacyName, EventDefinition raised, string parameters,
        Func<string, (string Type, bool UnwrapsValue)> rdformsType)
    {
        var declared = Parse(parameters, rdformsType);
        LegacyParameter[] legacy = [.. declared.Select(parameter => LegacyParameterOf(parameter.Name))];
        return new(legacyClass, legacyName, raised.Name,
            [.. raised.Parameters.Select(own => Array.FindIndex(legacy, parameter => parameter.Use == LegacyParameterUse.Kept && parameter.RDFormsName == own.Name) is >= 0 and var at
                ? declared[at] with { Name = own.Name, RDFormsType = own.TypeName }
                : new ParameterPort(own.Name, LegacyType: null, own.TypeName, ByRef: true, UnwrapsValue: false))],
            CoordinatesInLegacyUnit: true, Note: null)
        {
            LegacyParameters = legacy,
            RaisedWhere = Properties.AllowDrop.Name,
        };
    }

    private static LegacyParameter LegacyParameterOf(string name) => name switch
    {
        "State" => new(name, LegacyParameterUse.Kept, "DragState"),
        "Control" => new(name, LegacyParameterUse.None, null),
        "Action" => new(name, LegacyParameterUse.Constant, "fmActionDragDrop"),
        "Index" => new(name, LegacyParameterUse.AtPosition, "IndexAt"),
        "Cancel" => new(name, LegacyParameterUse.AppliesEffect, null),
        _ => new(name, LegacyParameterUse.Kept, name),
    };
}
