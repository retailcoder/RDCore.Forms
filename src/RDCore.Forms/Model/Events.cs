// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

namespace RDCore.Forms.Model;

/// <summary>
/// The events of RDForms' forms and controls, with their parameters as a handler declares them. An argument the handler can change,
/// such as a <c>Cancel</c>, is a value of its own type, which the handler assigns.
/// </summary>
public static class Events
{
    private static readonly EventParameter KeyCode = new("KeyCode", "Integer");
    private static readonly EventParameter Shift = new("Shift", "Integer");
    private static readonly EventParameter Cancel = new("Cancel", "Boolean");
    private static readonly EventParameter DroppedControl = new("Control", "RDForms.Control");
    private static readonly EventParameter Data = new("Data", "RDForms.DataObject");
    private static readonly EventParameter Effect = new("Effect", "RDForms.ReturnEffect");
    private static readonly EventParameter Action = new("Action", "RDForms.fmAction");
    private static readonly EventParameter Button = new("Button", "Integer");
    private static readonly EventParameter X = new("X", "Single");
    private static readonly EventParameter Y = new("Y", "Single");

    /// <summary>
    /// The user activated the component, by the mouse, a key, an access key, Enter or Esc: a CommandButton, a menu item, a Label, an
    /// Image, a Frame, a PictureBox or the form. Code never raises it on them. A control that has a value raises <see cref="Changed"/> in its
    /// place, for the user and for code alike, except a TextBox and the lists below. A TextBox raises Click after its
    /// <see cref="MouseUp"/>, on any release of a press on it, and neither a key nor code raises it. A double click's
    /// second release raises none, nor does a right click. A ListBox and a FileListBox raise Click
    /// as well, on every click on an item, the selected one included, and where a key or code moves the selection, after the
    /// <see cref="Changed"/> and the <see cref="SelectionChanged"/> that it causes. A DirListBox raises it as a
    /// ListBox does: on a press on an item, and where a key or code moves the selection.
    /// </summary>
    public static readonly EventDefinition Click = new("Click");

    /// <summary>
    /// The user double-clicked the component. A handler that sets <c>Cancel</c> to <see langword="true"/> says it handled the double
    /// click, as an MSForms handler's does; a Visual Basic 6.0 form's handler takes no <c>Cancel</c>.
    /// </summary>
    public static readonly EventDefinition DblClick = new("DblClick", Cancel);

    /// <summary>
    /// The user clicked an item of a StatusBar. <c>Item</c> is an object (<see cref="FormValue.FromObject"/>): its <see cref="StatusBarItem"/>.
    /// </summary>
    public static readonly EventDefinition StatusBarItemClick = new("ItemClick", new EventParameter("Item", "RDForms.StatusBarItem", IsByVal: true));

    /// <summary>
    /// The user clicked an item of a TreeView. <c>Item</c> is an object (<see cref="FormValue.FromObject"/>): its <see cref="TreeItem"/>.
    /// </summary>
    public static readonly EventDefinition TreeItemClick = new("ItemClick", new EventParameter("Item", "RDForms.TreeItem", IsByVal: true));

    /// <summary>
    /// The component received the focus: a control, or a form none of whose controls can take it.
    /// </summary>
    public static readonly EventDefinition GotFocus = new("GotFocus");

    /// <summary>
    /// The component lost the focus.
    /// </summary>
    public static readonly EventDefinition LostFocus = new("LostFocus");

    /// <summary>
    /// A key went down.
    /// </summary>
    public static readonly EventDefinition KeyDown = new("KeyDown", KeyCode, Shift);

    /// <summary>
    /// A key produced a character, which the handler can change, or cancel by setting it to 0.
    /// </summary>
    public static readonly EventDefinition KeyPress = new("KeyPress", new EventParameter("KeyAscii", "Integer"));

    /// <summary>
    /// A key went up.
    /// </summary>
    public static readonly EventDefinition KeyUp = new("KeyUp", KeyCode, Shift);

    /// <summary>
    /// A mouse button went down over the component.
    /// </summary>
    public static readonly EventDefinition MouseDown = new("MouseDown", Button, Shift, X, Y);

    /// <summary>
    /// The mouse moved over the component.
    /// </summary>
    public static readonly EventDefinition MouseMove = new("MouseMove", Button, Shift, X, Y);

    /// <summary>
    /// A mouse button went up over the component.
    /// </summary>
    public static readonly EventDefinition MouseUp = new("MouseUp", Button, Shift, X, Y);

    /// <summary>
    /// A control's value has changed, and the control's properties show it, whoever changed it: the user, code, a handler or an option
    /// group. A TextBox's or ComboBox's value is its text; a CheckBox's, an OptionButton's, a ToggleButton's, a SpinButton's, a ProgressBar's or a
    /// scroll bar's, its <c>Value</c>; a list's or a tab control's, its selection; a DirListBox's, its <c>Path</c>; a DriveListBox's, its
    /// <c>Drive</c>. Raised once per change, and not where the value is set to the one it has. A scroll bar raises it as the thumb is
    /// released, and <see cref="Scroll"/> as it is dragged. It takes no <c>Cancel</c>: <see cref="Validate"/> asks whether the focus may
    /// leave.
    /// </summary>
    public static readonly EventDefinition Changed = new("Changed");

    /// <summary>
    /// A FileListBox's <c>Path</c> changed.
    /// </summary>
    public static readonly EventDefinition PathChange = new("PathChange");

    /// <summary>
    /// A FileListBox's <c>Pattern</c> changed.
    /// </summary>
    public static readonly EventDefinition PatternChange = new("PatternChange");

    /// <summary>
    /// A scroll bar's thumb was dragged to a new value. The Changed comes once the thumb is released, where the value is not the one
    /// the drag started at. A ListBox's and a ComboBox's Scroll is raised where its list scrolls, as its <c>TopIndex</c> says.
    /// </summary>
    public static readonly EventDefinition Scroll = new("Scroll");

    /// <summary>
    /// A ComboBox's list is about to drop down.
    /// </summary>
    public static readonly EventDefinition DropDown = new("DropDown");

    /// <summary>
    /// A Timer's interval elapsed.
    /// </summary>
    public static readonly EventDefinition Timer = new("Timer");

    /// <summary>
    /// A form was loaded.
    /// </summary>
    public static readonly EventDefinition Load = new("Load");

    /// <summary>
    /// A form or a UserControl was resized.
    /// </summary>
    public static readonly EventDefinition Resize = new("Resize");

    /// <summary>
    /// A form became the program's active form.
    /// </summary>
    public static readonly EventDefinition Activate = new("Activate");

    /// <summary>
    /// A form stopped being the program's active form, as another of its forms became active.
    /// </summary>
    public static readonly EventDefinition Deactivate = new("Deactivate");

    /// <summary>
    /// A form is about to unload. A handler that sets <c>Cancel</c> to a value other than 0 keeps it loaded. <c>UnloadMode</c> says
    /// why it unloads: 0 for its close box, 1 for an <c>Unload</c> statement, 2 for Windows ending its session, 3 for the Task
    /// Manager, 4 for its MDI form closing, and 5 for its owner closing.
    /// </summary>
    public static readonly EventDefinition QueryUnload = new("QueryUnload",
        new EventParameter("Cancel", "Integer"), new EventParameter("UnloadMode", "Integer"));

    /// <summary>
    /// A form is unloading, after its QueryUnload. A handler that sets <c>Cancel</c> to a value other than 0 keeps it loaded.
    /// </summary>
    public static readonly EventDefinition Unload = new("Unload", new EventParameter("Cancel", "Integer"));

    /// <summary>
    /// The user pressed an access key of a UserControl.
    /// </summary>
    public static readonly EventDefinition AccessKeyPress = new("AccessKeyPress", new EventParameter("KeyAscii", "Integer")) { IsRaised = false };

    /// <summary>
    /// An ambient property of a UserControl's container changed.
    /// </summary>
    public static readonly EventDefinition AmbientChanged = new("AmbientChanged", new EventParameter("PropertyName", "String")) { IsRaised = false };

    /// <summary>
    /// An asynchronous read of a UserControl finished.
    /// </summary>
    public static readonly EventDefinition AsyncReadComplete = new("AsyncReadComplete", new EventParameter("AsyncProp", "AsyncProperty")) { IsRaised = false };

    /// <summary>
    /// An asynchronous read of a UserControl progressed.
    /// </summary>
    public static readonly EventDefinition AsyncReadProgress = new("AsyncReadProgress", new EventParameter("AsyncProp", "AsyncProperty")) { IsRaised = false };

    /// <summary>
    /// A drag ended over the component.
    /// </summary>
    public static readonly EventDefinition DragDrop = new("DragDrop", new EventParameter("Source", "Control"), X, Y) { IsRaised = false };

    /// <summary>
    /// A drag moved over the component.
    /// </summary>
    public static readonly EventDefinition DragOver = new("DragOver", new EventParameter("Source", "Control"), X, Y, new EventParameter("State", "Integer")) { IsRaised = false };

    /// <summary>
    /// The focus entered a UserControl or one of its controls.
    /// </summary>
    public static readonly EventDefinition EnterFocus = new("EnterFocus") { IsRaised = false };

    /// <summary>
    /// The focus left a UserControl and its controls.
    /// </summary>
    public static readonly EventDefinition ExitFocus = new("ExitFocus") { IsRaised = false };

    /// <summary>
    /// A data-source UserControl is asked for a data member.
    /// </summary>
    public static readonly EventDefinition GetDataMember = new("GetDataMember", new EventParameter("DataMember", "String"), new EventParameter("Data", "Object")) { IsRaised = false };

    /// <summary>
    /// A UserControl was hidden.
    /// </summary>
    public static readonly EventDefinition Hide = new("Hide") { IsRaised = false };

    /// <summary>
    /// A windowless UserControl is asked whether a point hits it.
    /// </summary>
    public static readonly EventDefinition HitTest = new("HitTest", X, Y, new EventParameter("HitResult", "Integer")) { IsRaised = false };

    /// <summary>
    /// A form, a UserControl or a PropertyPage was created.
    /// </summary>
    public static readonly EventDefinition Initialize = new("Initialize");

    /// <summary>
    /// A UserControl placed for the first time sets its properties' defaults.
    /// </summary>
    public static readonly EventDefinition InitProperties = new("InitProperties") { IsRaised = false };

    /// <summary>
    /// An OLE drag from the component finished.
    /// </summary>
    public static readonly EventDefinition OLECompleteDrag = new("OLECompleteDrag", new EventParameter("Effect", "Long")) { IsRaised = false };

    /// <summary>
    /// An OLE drag was dropped on the component.
    /// </summary>
    public static readonly EventDefinition OLEDragDrop = new("OLEDragDrop", new EventParameter("Data", "DataObject"), new EventParameter("Effect", "Long"), Button, Shift, X, Y) { IsRaised = false };

    /// <summary>
    /// An OLE drag moved over the component.
    /// </summary>
    public static readonly EventDefinition OLEDragOver = new("OLEDragOver", new EventParameter("Data", "DataObject"), new EventParameter("Effect", "Long"), Button, Shift, X, Y, new EventParameter("State", "Integer")) { IsRaised = false };

    /// <summary>
    /// An OLE drag from the component asks which pointer to show.
    /// </summary>
    public static readonly EventDefinition OLEGiveFeedback = new("OLEGiveFeedback", new EventParameter("Effect", "Long"), new EventParameter("DefaultCursors", "Boolean")) { IsRaised = false };

    /// <summary>
    /// An OLE drop target asks the component for data it did not supply when the drag started.
    /// </summary>
    public static readonly EventDefinition OLESetData = new("OLESetData", new EventParameter("Data", "DataObject"), new EventParameter("DataFormat", "Integer")) { IsRaised = false };

    /// <summary>
    /// An OLE drag from the component started.
    /// </summary>
    public static readonly EventDefinition OLEStartDrag = new("OLEStartDrag", new EventParameter("Data", "DataObject"), new EventParameter("AllowedEffects", "Long")) { IsRaised = false };

    /// <summary>
    /// The component must be redrawn.
    /// </summary>
    public static readonly EventDefinition Paint = new("Paint");

    /// <summary>
    /// A UserControl reads its saved properties.
    /// </summary>
    public static readonly EventDefinition ReadProperties = new("ReadProperties", new EventParameter("PropBag", "PropertyBag")) { IsRaised = false };

    /// <summary>
    /// A UserControl was shown.
    /// </summary>
    public static readonly EventDefinition Show = new("Show") { IsRaised = false };

    /// <summary>
    /// A form, a UserControl or a PropertyPage is about to be destroyed.
    /// </summary>
    public static readonly EventDefinition Terminate = new("Terminate");

    /// <summary>
    /// A UserControl saves its properties.
    /// </summary>
    public static readonly EventDefinition WriteProperties = new("WriteProperties", new EventParameter("PropBag", "PropertyBag")) { IsRaised = false };

    /// <summary>
    /// A PropertyPage applies its changes to the selected controls.
    /// </summary>
    public static readonly EventDefinition ApplyChanges = new("ApplyChanges") { IsRaised = false };

    /// <summary>
    /// A PropertyPage is asked to edit one property.
    /// </summary>
    public static readonly EventDefinition EditProperty = new("EditProperty", new EventParameter("PropertyName", "String")) { IsRaised = false };

    /// <summary>
    /// The selection changed: the selected item of a ListBox or a ComboBox, by the user, from code or as the items change, or the
    /// selected page or tab of a MultiPage or a TabStrip, raised after the <see cref="Changed"/> it causes; or the controls a
    /// PropertyPage edits. Clicking the item already selected raises neither. A VB6 form that is not ported hears it from a PropertyPage
    /// only, and hears the Click VB6 raises for an item of a list or a combo chosen.
    /// </summary>
    public static readonly EventDefinition SelectionChanged = new("SelectionChanged");

    /// <summary>
    /// A Data control is about to leave its current record, for the reason <c>Action</c> gives; <c>Save</c> says whether a bound
    /// control's data changed.
    /// </summary>
    public static readonly EventDefinition DataValidate = new("Validate", new EventParameter("Action", "Integer"), new EventParameter("Save", "Integer")) { IsRaised = false };

    /// <summary>
    /// A Data control met a data access error while no code of the program was running. The handler's <c>Response</c> says whether
    /// the error's message is shown.
    /// </summary>
    public static readonly EventDefinition DataError = new("Error", new EventParameter("DataErr", "Integer"), new EventParameter("Response", "Integer")) { IsRaised = false };

    /// <summary>
    /// Another of a Data control's records became current.
    /// </summary>
    public static readonly EventDefinition Reposition = new("Reposition") { IsRaised = false };

    // The page or tab a MultiPage's or a TabStrip's event is about, from 0; -1 where it is about none. Declared before the events that
    // take it, as the class's fields are set in their order.
    private static readonly EventParameter Index = new("Index", "Long");

    /// <summary>
    /// The user clicked a MultiPage's or a TabStrip's tab, or chose it with the keyboard. <c>Index</c> is the tab's. No class declares it:
    /// the control raises it, after <see cref="Changed"/>, for a program that hears the legacy events of a Visual Basic 6.0 form that is not
    /// ported, and an RDForms form's program has <see cref="Changed"/> alone.
    /// </summary>
    public static readonly EventDefinition TabClick = new("Click", Index);

    /// <summary>
    /// The user double-clicked a MultiPage's or a TabStrip's tab. <c>Index</c> is the tab's; a handler that sets <c>Cancel</c> to
    /// <see langword="true"/> says it handled the double click.
    /// </summary>
    public static readonly EventDefinition TabDblClick = new("DblClick", Index, new EventParameter("Cancel", "Boolean"));

    /// <summary>
    /// The user pressed a mouse button over a MultiPage or a TabStrip. <c>Index</c> is the tab under the pointer's, or -1 over none.
    /// </summary>
    public static readonly EventDefinition TabMouseDown = new("MouseDown", Index, Button, Shift, X, Y);

    /// <summary>
    /// The user moved the pointer over a MultiPage or a TabStrip. <c>Index</c> is the tab under the pointer's, or -1 over none.
    /// </summary>
    public static readonly EventDefinition TabMouseMove = new("MouseMove", Index, Button, Shift, X, Y);

    /// <summary>
    /// The user released a mouse button over a MultiPage or a TabStrip. <c>Index</c> is the tab under the pointer's, or -1 over none.
    /// </summary>
    public static readonly EventDefinition TabMouseUp = new("MouseUp", Index, Button, Shift, X, Y);

    /// <summary>
    /// A page of a MultiPage changed size, or a control on it moved. <c>Index</c> is the page's.
    /// </summary>
    public static readonly EventDefinition PageLayout = new("Layout", Index) { IsRaised = false };

    /// <summary>
    /// A control was added to a page of a MultiPage. <c>Index</c> is the page's.
    /// </summary>
    public static readonly EventDefinition PageAddControl = new("AddControl", Index, DroppedControl) { IsRaised = false };

    /// <summary>
    /// A control was taken off a page of a MultiPage. <c>Index</c> is the page's.
    /// </summary>
    public static readonly EventDefinition PageRemoveControl = new("RemoveControl", Index, DroppedControl) { IsRaised = false };

    /// <summary>
    /// The user clicked a SpinButton's up or right arrow, or holds it down. The value moves toward its <c>Max</c> after the event,
    /// and its Changed follows where the value changed.
    /// </summary>
    public static readonly EventDefinition SpinUp = new("SpinUp");

    /// <summary>
    /// The user clicked a SpinButton's down or left arrow, or holds it down. The value moves toward its <c>Min</c> after the event,
    /// and its Changed follows where the value changed.
    /// </summary>
    public static readonly EventDefinition SpinDown = new("SpinDown");

    /// <summary>
    /// A form or a Frame scrolled, named <c>ViewScroll</c>: MSForms' <c>Scroll</c> of the two. <c>ActionX</c> and <c>ActionY</c> say what scrolled it across and down
    /// (<see cref="ScrollAction"/>), <c>RequestDx</c> and <c>RequestDy</c> how far it was asked to scroll, and <c>ActualDx</c> and
    /// <c>ActualDy</c> how far it scrolled, in pixels, to the right and down.
    /// </summary>
    public static readonly EventDefinition ViewScroll = new("ViewScroll",
        new EventParameter("ActionX", "RDForms.fmScrollAction"), new EventParameter("ActionY", "RDForms.fmScrollAction"),
        new EventParameter("RequestDx", "Single"), new EventParameter("RequestDy", "Single"), new EventParameter("ActualDx", "Single"), new EventParameter("ActualDy", "Single"));

    /// <summary>
    /// The user is leaving a control for another control of its form whose <c>CausesValidation</c> is True: is its value acceptable? A
    /// handler that sets <c>Cancel</c> to True keeps the focus on the control, and the control raises no LostFocus. It is asked whether or
    /// not the value changed, so that a required field can refuse an empty one. A Frame the focus leaves is asked too, after the controls
    /// it holds, the innermost Frame first.
    /// </summary>
    public static readonly EventDefinition Validate = new("Validate", Cancel);

    /// <summary>
    /// A value that changed while its control had the focus has been accepted: the control's <see cref="Validate"/> allowed the focus to
    /// leave, or was not asked. Raised once for the move, before the control's LostFocus, and not for a value set while the control had
    /// no focus. The control's <c>Modified</c> is False again by then.
    /// </summary>
    public static readonly EventDefinition Validated = new("Validated");

    /// <summary>
    /// Something is dragged over a control. Declared and not raised: RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition BeforeDragOver = new("BeforeDragOver",
        Cancel, Data, X, Y, new EventParameter("DragState", "RDForms.fmDragState"), Effect, Shift) { IsRaised = false };

    /// <summary>
    /// Something is dragged over a form, a Frame or a control in it, which <c>Control</c> names. Declared and not raised: RDForms does
    /// not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition ContainerBeforeDragOver = new("BeforeDragOver",
        Cancel, DroppedControl, Data, X, Y, new EventParameter("State", "RDForms.fmDragState"), Effect, Shift) { IsRaised = false };

    /// <summary>
    /// Something is about to be dropped or pasted on a control. Declared and not raised: RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition BeforeDropOrPaste = new("BeforeDropOrPaste", Cancel, Action, Data, X, Y, Effect, Shift) { IsRaised = false };

    /// <summary>
    /// Something is about to be dropped or pasted on a form, a Frame or a control in it, which <c>Control</c> names. Declared and not
    /// raised: RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition ContainerBeforeDropOrPaste = new("BeforeDropOrPaste",
        Cancel, DroppedControl, Action, Data, X, Y, Effect, Shift) { IsRaised = false };

    /// <summary>
    /// A control met an error it cannot return to code, such as one while it draws. A handler that sets <c>CancelDisplay</c> to True
    /// keeps the error's message from being shown. Declared and not raised.
    /// </summary>
    public static readonly EventDefinition Error = new("Error",
        new EventParameter("Number", "Integer"), new EventParameter("Description", "String"), new EventParameter("SCode", "Long"),
        new EventParameter("Source", "String"), new EventParameter("HelpFile", "String"), new EventParameter("HelpContext", "Long"),
        new EventParameter("CancelDisplay", "Boolean")) { IsRaised = false };

    /// <summary>
    /// Something is dragged over a TabStrip. <c>Index</c> is the tab under the pointer's, or -1 over none. Declared and not raised:
    /// RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition TabBeforeDragOver = new("BeforeDragOver", [Index, .. BeforeDragOver.Parameters]) { IsRaised = false };

    /// <summary>
    /// Something is about to be dropped or pasted on a TabStrip. <c>Index</c> is the tab under the pointer's, or -1 over none. Declared
    /// and not raised: RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition TabBeforeDropOrPaste = new("BeforeDropOrPaste", [Index, .. BeforeDropOrPaste.Parameters]) { IsRaised = false };

    /// <summary>
    /// Something is dragged over a page of a MultiPage or a control on it, which <c>Control</c> names. <c>Index</c> is the page's.
    /// Declared and not raised: RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition PageBeforeDragOver = new("BeforeDragOver", [Index, .. ContainerBeforeDragOver.Parameters]) { IsRaised = false };

    /// <summary>
    /// Something is about to be dropped or pasted on a page of a MultiPage or a control on it, which <c>Control</c> names. <c>Index</c>
    /// is the page's. Declared and not raised: RDForms does not implement drag and drop.
    /// </summary>
    public static readonly EventDefinition PageBeforeDropOrPaste = new("BeforeDropOrPaste", [Index, .. ContainerBeforeDropOrPaste.Parameters]) { IsRaised = false };

    /// <summary>
    /// A MultiPage met an error it cannot return to code. <c>Index</c> is the page's; a handler that sets <c>CancelDisplay</c> to True
    /// keeps the error's message from being shown. Declared and not raised.
    /// </summary>
    public static readonly EventDefinition PageError = new("Error", [Index, .. Error.Parameters]) { IsRaised = false };
}
