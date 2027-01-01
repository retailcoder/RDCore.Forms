namespace RDCore.Forms.Model;

/// <summary>
/// The methods of the <c>VB</c> library's classes that RDForms runs: each definition is shared by every class that has the method.
/// </summary>
public static class Methods
{
    /// <summary>
    /// <c>SetFocus</c>: gives the focus to a control, or activates a form.
    /// </summary>
    public static readonly MethodDefinition SetFocus = new("SetFocus");

    /// <summary>
    /// <c>Move Left, [Top], [Width], [Height]</c>: sets a component's position and size in one call.
    /// </summary>
    public static readonly MethodDefinition Move = new("Move",
        new MethodParameter("Left", "Double"), new MethodParameter("Top", "Variant", IsOptional: true),
        new MethodParameter("Width", "Variant", IsOptional: true), new MethodParameter("Height", "Variant", IsOptional: true));

    /// <summary>
    /// <c>ZOrder [Position]</c>: brings a control to the front of its container's controls, or a form in front of the program's others, or sends it
    /// to the back. On a form in a format before 2026.1, a windowless control and a windowed one each stay in their own plane.
    /// </summary>
    public static readonly MethodDefinition ZOrder = new("ZOrder", new MethodParameter("Position", "Variant", IsOptional: true));

    /// <summary>
    /// <c>Parent</c>, a read-only property: what holds a control, a page or a menu item directly, such as a form or a Frame. In a VB6 form's
    /// code it is the form, whatever holds the control. The window gives it as an object (<see cref="FormValue.FromObject"/>): a
    /// <see cref="ComponentInstance"/>.
    /// </summary>
    public static readonly MethodDefinition Parent = new("Parent") { Value = new MethodParameter("Parent", "Object"), IsReadOnly = true };

    /// <summary>
    /// <c>ActiveControl</c>, a read-only property: the control of a form that has the focus, or had it last, or <c>Nothing</c>. A Frame's and a
    /// page's is that control where it is in them, at any depth, or else <c>Nothing</c>. The window gives it as an object
    /// (<see cref="FormValue.FromObject"/>): a <see cref="ComponentInstance"/>.
    /// </summary>
    public static readonly MethodDefinition ActiveControl = new("ActiveControl")
    {
        Value = new MethodParameter("ActiveControl", "Control"),
        IsReadOnly = true,
    };

    /// <summary>
    /// <c>Controls</c>, a read-only property: the controls a Frame or a page holds, at any depth. The window gives it as an object
    /// (<see cref="FormValue.FromObject"/>): a <see cref="ContainerControls"/>.
    /// </summary>
    public static readonly MethodDefinition Controls = new("Controls") { Value = new MethodParameter("Controls", "Controls"), IsReadOnly = true };

    /// <summary>
    /// <c>Count</c>, a read-only property: the number of controls and menu items of a form, as its <c>Controls</c> collection counts them.
    /// </summary>
    public static readonly MethodDefinition Count = new("Count") { Value = new MethodParameter("Count", "Integer"), IsReadOnly = true };

    /// <summary>
    /// <c>ValidateControls</c>: raises the Validate of a form's <c>ActiveControl</c> as if the focus left the form.
    /// </summary>
    public static readonly MethodDefinition ValidateControls = new("ValidateControls");

    /// <summary>
    /// <c>WindowState</c>, a property: whether a form's window is minimised or maximised, a <see cref="Model.WindowState"/>'s number. The window
    /// answers it: 0 until the form is shown, and while the form is hidden, the state it was hidden in.
    /// </summary>
    public static readonly MethodDefinition WindowState = new("WindowState") { Value = new MethodParameter("WindowState", "Integer") };

    /// <summary>
    /// <c>Refresh</c>: draws a component and its contents again.
    /// </summary>
    public static readonly MethodDefinition Refresh = new("Refresh");

    /// <summary>
    /// <c>ShowOpen</c>: shows a CommonDialog's dialog that chooses a file to open, and returns whether the user chose one.
    /// </summary>
    public static readonly MethodDefinition ShowOpen = new("ShowOpen") { ReturnType = "Boolean" };

    /// <summary>
    /// <c>ShowSave</c>: shows a CommonDialog's dialog that chooses the file to save to, and returns whether the user chose one.
    /// </summary>
    public static readonly MethodDefinition ShowSave = new("ShowSave") { ReturnType = "Boolean" };

    /// <summary>
    /// <c>ShowPrinter</c>: error 482, as RDForms has no printer dialog.
    /// </summary>
    public static readonly MethodDefinition ShowPrinter = new("ShowPrinter");

    /// <summary>
    /// <c>FileTitle</c>, a read-only property: the name of a CommonDialog's <see cref="Properties.FileName"/>, without its folder.
    /// </summary>
    public static readonly MethodDefinition FileTitle = new("FileTitle") { Value = new MethodParameter("FileTitle", "String"), IsReadOnly = true };

    /// <summary>
    /// <c>UpdateRecord</c>: writes the values of a Data control's bound controls to its current record.
    /// </summary>
    public static readonly MethodDefinition UpdateRecord = new("UpdateRecord");

    /// <summary>
    /// <c>UpdateControls</c>: gives a Data control's bound controls the values of its current record again.
    /// </summary>
    public static readonly MethodDefinition UpdateControls = new("UpdateControls");

    /// <summary>
    /// <c>AddItem Item, [Index]</c>: adds an item to a ListBox or ComboBox, at the end where no index is given.
    /// </summary>
    public static readonly MethodDefinition AddItem = new("AddItem",
        new MethodParameter("Item", "String"), new MethodParameter("Index", "Variant", IsOptional: true));

    /// <summary>
    /// <c>RemoveItem Index</c>: removes an item from a ListBox or ComboBox.
    /// </summary>
    public static readonly MethodDefinition RemoveItem = new("RemoveItem", new MethodParameter("Index", "Integer"));

    /// <summary>
    /// <c>Clear</c>: removes every item of a ListBox or ComboBox.
    /// </summary>
    public static readonly MethodDefinition Clear = new("Clear");

    /// <summary>
    /// <c>List(Index)</c>, a property: the text of an item of a ListBox or ComboBox.
    /// </summary>
    public static readonly MethodDefinition List = new("List", new MethodParameter("Index", "Integer"))
    {
        Value = new MethodParameter("List", "String"),
    };

    /// <summary>
    /// <c>ItemData(Index)</c>, a property: the <see cref="TextItem.Value"/> of an item of a ListBox or ComboBox as a Long, 0 where the item
    /// was given none.
    /// </summary>
    public static readonly MethodDefinition ItemData = new("ItemData", new MethodParameter("Index", "Integer"))
    {
        Value = new MethodParameter("ItemData", "Long"),
    };

    /// <summary>
    /// <c>ItemIcon(Index)</c>, a property, an RD-VBA addition: the picture drawn before an item of a ListBox or ComboBox, or <c>Nothing</c>.
    /// The window gives and takes it as an object (<see cref="FormValue.FromObject"/>): the bytes of the picture's file, or
    /// <see langword="null"/> for none.
    /// </summary>
    public static readonly MethodDefinition ItemIcon = new("ItemIcon", new MethodParameter("Index", "Integer"))
    {
        Value = new MethodParameter("ItemIcon", "Picture"),
    };

    /// <summary>
    /// <c>Items</c>, a read-only property, an RD-VBA addition: the items of a ListBox or ComboBox. The window gives it as an object
    /// (<see cref="FormValue.FromObject"/>): the component's <see cref="ListItems"/>.
    /// </summary>
    public static readonly MethodDefinition Items = new("Items") { Value = new MethodParameter("Items", "ListItems"), IsReadOnly = true };

    /// <summary>
    /// <c>Items</c>, a read-only property: the items of a StatusBar. The window gives it as an object (<see cref="FormValue.FromObject"/>):
    /// the component's <see cref="Model.StatusBarItems"/>.
    /// </summary>
    public static readonly MethodDefinition StatusBarItems = new("Items") { Value = new MethodParameter("Items", "StatusBarItems"), IsReadOnly = true };

    /// <summary>
    /// <c>Items</c>, a read-only property: the items of a TreeView that are under no other. The window gives it as an object
    /// (<see cref="FormValue.FromObject"/>): the component's <see cref="Model.TreeItems"/>.
    /// </summary>
    public static readonly MethodDefinition TreeItems = new("Items") { Value = new MethodParameter("Items", "TreeItems"), IsReadOnly = true };

    /// <summary>
    /// <c>FindItem(Name)</c>: the item of a TreeView that has the name, compared without regard to case, wherever it is in the tree, or error 381
    /// where none has. The window gives it as an object (<see cref="FormValue.FromObject"/>): a <see cref="TreeItem"/>.
    /// </summary>
    public static readonly MethodDefinition FindItem = new("FindItem", new MethodParameter("Name", "String")) { ReturnType = "TreeItem" };

    /// <summary>
    /// <c>SelectedItem</c>, a property: the selected item of a TreeView, or <c>Nothing</c>. Assigning an item selects it and brings it into view,
    /// and <c>Nothing</c> selects none. The window gives and takes it as an object (<see cref="FormValue.FromObject"/>): a <see cref="TreeItem"/>.
    /// </summary>
    public static readonly MethodDefinition SelectedTreeItem = new("SelectedItem") { Value = new MethodParameter("SelectedItem", "TreeItem") };

    /// <summary>
    /// <c>ListImages</c>, a read-only property: the pictures of an ImageList. The window gives it as an object
    /// (<see cref="FormValue.FromObject"/>): the component's <see cref="Model.ListImages"/>.
    /// </summary>
    public static readonly MethodDefinition ListImages = new("ListImages") { Value = new MethodParameter("ListImages", "ListImages"), IsReadOnly = true };

    /// <summary>
    /// <c>Tabs</c>, a read-only property: the tabs of a TabStrip. The window gives it as an object (<see cref="FormValue.FromObject"/>): the
    /// component's <see cref="Model.Tabs"/>.
    /// </summary>
    public static readonly MethodDefinition Tabs = new("Tabs") { Value = new MethodParameter("Tabs", "Tabs"), IsReadOnly = true };

    /// <summary>
    /// <c>SelectedItem</c>, a read-only property: the tab of a TabStrip at its <c>SelectedIndex</c>, or <c>Nothing</c> where that is -1. The window
    /// gives it as an object (<see cref="FormValue.FromObject"/>): a <see cref="Tab"/>.
    /// </summary>
    public static readonly MethodDefinition SelectedTab = new("SelectedItem") { Value = new MethodParameter("SelectedItem", "Tab"), IsReadOnly = true };

    /// <summary>
    /// <c>Pages</c>, a read-only property: the pages of a MultiPage. The window gives it as an object (<see cref="FormValue.FromObject"/>): a
    /// <see cref="Model.Pages"/>.
    /// </summary>
    public static readonly MethodDefinition Pages = new("Pages") { Value = new MethodParameter("Pages", "Pages"), IsReadOnly = true };

    /// <summary>
    /// <c>SelectedItem</c>, a read-only property: the page of a MultiPage at its <c>SelectedIndex</c>, or <c>Nothing</c> where that is -1. The window
    /// gives it as an object (<see cref="FormValue.FromObject"/>): a <see cref="ComponentInstance"/>.
    /// </summary>
    public static readonly MethodDefinition SelectedPage = new("SelectedItem") { Value = new MethodParameter("SelectedItem", "Page"), IsReadOnly = true };

    /// <summary>
    /// <c>Index</c>, a property: the place of a page among its MultiPage's pages, from 0. An assignment moves the page there
    /// (<see cref="Model.Pages.Move"/>).
    /// </summary>
    public static readonly MethodDefinition PageIndex = new("Index") { Value = new MethodParameter("Index", "Long") };

    /// <summary>
    /// <c>SelectedItem</c>, a read-only property, an RD-VBA addition: the item of a ListBox or ComboBox at its <c>SelectedIndex</c>, or
    /// <c>Nothing</c> where that is -1. The window gives it as an object (<see cref="FormValue.FromObject"/>): a <see cref="ListItem"/>.
    /// </summary>
    public static readonly MethodDefinition SelectedItem = new("SelectedItem")
    {
        Value = new MethodParameter("SelectedItem", "ListItem"),
        IsReadOnly = true,
    };

    /// <summary>
    /// <c>SelectedValue</c>, a property, an RD-VBA addition: the <see cref="TextItem.Value"/> of the item of a ListBox or ComboBox at its
    /// <c>SelectedIndex</c>, of the type the item was given, or <c>Null</c> where that is -1. Assigning a value selects the item that has it, and on a
    /// multi-select ListBox moves the focus to it. A TreeView's is the same, of its selected item, and looks for a value in the whole tree.
    /// </summary>
    public static readonly MethodDefinition SelectedValue = new("SelectedValue") { Value = new MethodParameter("SelectedValue", "Variant") };

    /// <summary>
    /// <c>Selected(Index)</c>, a property: whether an item of a ListBox, or a file of a FileListBox, is selected.
    /// </summary>
    public static readonly MethodDefinition Selected = new("Selected", new MethodParameter("Index", "Integer"))
    {
        Value = new MethodParameter("Selected", "Boolean"),
    };

    /// <summary>
    /// <c>ItemsSource</c>, a property: the rows of a DataGrid, a ListBox or a ComboBox. A program assigns an array of two dimensions, the rows, then the
    /// columns, and <c>Nothing</c> or <c>Empty</c> for no rows. The window takes and gives the array as an object (<see cref="FormValue.FromObject"/>),
    /// which the host makes from the program's values: a <see cref="string"/> array of the cells' texts for a DataGrid, and an array of
    /// <see cref="FormValue"/>, each cell of the type it has, for a ListBox and a ComboBox (<see cref="ListItem.Cells"/>).
    /// </summary>
    public static readonly MethodDefinition ItemsSource = new("ItemsSource") { Value = new MethodParameter("ItemsSource", "Variant") };

    /// <summary>
    /// <c>SelectedIndex</c>, a property: the selected item of a ListBox or ComboBox, the selected row of a DataGrid, or the chosen drive or file of a
    /// DriveListBox or FileListBox, from 0, or -1 for none. A DirListBox's is a folder its <c>Path</c> holds, from 0, -1 for <c>Path</c> itself, -2
    /// for the folder above it, and so on up to the root.
    /// </summary>
    public static readonly MethodDefinition SelectedIndex = new("SelectedIndex") { Value = new MethodParameter("SelectedIndex", "Long") };

    /// <summary>
    /// <c>ItemCount</c>, a read-only property: the number of items of a ListBox or ComboBox, of rows of a DataGrid, of drives of a DriveListBox, of
    /// files of a FileListBox, or of folders the <c>Path</c> of a DirListBox holds.
    /// </summary>
    public static readonly MethodDefinition ItemCount = new("ItemCount") { Value = new MethodParameter("ItemCount", "Long"), IsReadOnly = true };

    /// <summary>
    /// <c>TopIndex</c>, a property: the item in the top row of a ListBox's or ComboBox's list, from 0.
    /// </summary>
    public static readonly MethodDefinition TopIndex = new("TopIndex") { Value = new MethodParameter("TopIndex", "Integer") };

    /// <summary>
    /// <c>NewIndex</c>, a read-only property: the index of the item a ListBox's or ComboBox's last <c>AddItem</c> added.
    /// </summary>
    public static readonly MethodDefinition NewIndex = new("NewIndex") { Value = new MethodParameter("NewIndex", "Integer"), IsReadOnly = true };

    /// <summary>
    /// <c>Modified</c>, a read-only property: whether the control's value has changed since the control took the focus, and its
    /// <see cref="Events.Validated"/> has not been raised for it since. It is False for a control that has no focus.
    /// </summary>
    public static readonly MethodDefinition Modified = new("Modified") { Value = new MethodParameter("Modified", "Boolean"), IsReadOnly = true };

    /// <summary>
    /// <c>DropDown</c>: opens the list of a ComboBox. It does nothing where the list is open, on a Simple Combo, whose list always shows, on a
    /// combo that is locked, and while its form is not shown. A combo that is disabled opens its list, and
    /// one that is hidden raises DropDown, with no list to show.
    /// </summary>
    public static readonly MethodDefinition DropDown = new("DropDown");

    /// <summary>
    /// <c>MatchFound</c>, a read-only property: whether the text of a ComboBox is that of one of its items, without regard to case.
    /// </summary>
    public static readonly MethodDefinition MatchFound = new("MatchFound") { Value = new MethodParameter("MatchFound", "Boolean"), IsReadOnly = true };

    /// <summary>
    /// <c>ClientLeft</c>, a read-only property: the left of the area a TabStrip's tabs leave, from the TabStrip's left, in pixels.
    /// </summary>
    public static readonly MethodDefinition ClientLeft = new("ClientLeft") { Value = new MethodParameter("ClientLeft", "Double"), IsReadOnly = true };

    /// <summary>
    /// <c>ClientTop</c>, a read-only property: the top of the area a TabStrip's tabs leave, from the TabStrip's top, in pixels.
    /// </summary>
    public static readonly MethodDefinition ClientTop = new("ClientTop") { Value = new MethodParameter("ClientTop", "Double"), IsReadOnly = true };

    /// <summary>
    /// <c>ClientWidth</c>, a read-only property: the width of the area a TabStrip's tabs leave, in pixels.
    /// </summary>
    public static readonly MethodDefinition ClientWidth = new("ClientWidth") { Value = new MethodParameter("ClientWidth", "Double"), IsReadOnly = true };

    /// <summary>
    /// <c>ClientHeight</c>, a read-only property: the height of the area a TabStrip's tabs leave, in pixels.
    /// </summary>
    public static readonly MethodDefinition ClientHeight = new("ClientHeight") { Value = new MethodParameter("ClientHeight", "Double"), IsReadOnly = true };

    /// <summary>
    /// <c>TextLength</c>, a read-only property: the number of characters of a TextBox's or a ComboBox's text. A new line is two, CR and LF.
    /// </summary>
    public static readonly MethodDefinition TextLength = new("TextLength") { Value = new MethodParameter("TextLength", "Long"), IsReadOnly = true };

    /// <summary>
    /// <c>LineCount</c>, a read-only property: the number of lines a TextBox's text takes, the ones it wraps included, or 1 for a ComboBox and
    /// for a TextBox that is not multi-line. An empty text is one line, and one that ends with a new line has an empty line after it.
    /// </summary>
    public static readonly MethodDefinition LineCount = new("LineCount") { Value = new MethodParameter("LineCount", "Long"), IsReadOnly = true };

    /// <summary>
    /// <c>SelCount</c>, a read-only property: the number of items of a ListBox that are selected.
    /// </summary>
    public static readonly MethodDefinition SelCount = new("SelCount") { Value = new MethodParameter("SelCount", "Integer"), IsReadOnly = true };

    /// <summary>
    /// <c>Value</c>, a property: the text of a ListBox's selected item, or a ComboBox's text. A ComboBox whose style is not Dropdown List
    /// keeps its text in the model as well (<see cref="Properties.TextValue"/>).
    /// </summary>
    public static readonly MethodDefinition ListValue = new("Value") { Value = new MethodParameter("Value", "String") };

    /// <summary>
    /// <c>List(Index)</c>, a read-only property: a drive of a DriveListBox as it shows, the full path of a folder of a DirListBox, or the name of a
    /// file of a FileListBox. A DirListBox's index is its <c>SelectedIndex</c>'s, so that <c>List(-1)</c> is its <c>Path</c>.
    /// </summary>
    public static readonly MethodDefinition ReadOnlyList = new("List", new MethodParameter("Index", "Integer"))
    {
        Value = new MethodParameter("List", "String"),
        IsReadOnly = true,
    };

    /// <summary>
    /// <c>Drive</c>, a property: the chosen drive of a DriveListBox, as it shows.
    /// </summary>
    public static readonly MethodDefinition Drive = new("Drive") { Value = new MethodParameter("Drive", "String") };

    /// <summary>
    /// <c>Path</c>, a property: the folder a DirListBox shows, or whose files a FileListBox lists.
    /// </summary>
    public static readonly MethodDefinition Path = new("Path") { Value = new MethodParameter("Path", "String") };

    /// <summary>
    /// <c>FileName</c>, a property: the name of the selected file of a FileListBox, or "" for none. It is assigned a file's name or a pattern, with
    /// or without a folder.
    /// </summary>
    public static readonly MethodDefinition FileName = new("FileName") { Value = new MethodParameter("FileName", "String") };

    /// <summary>
    /// <c>TextWidth(Str)</c>: the width of a text's longest line in a form's or a PictureBox's <c>Font</c>, a Single in the component's scale.
    /// </summary>
    public static readonly MethodDefinition TextWidth = new("TextWidth", new MethodParameter("Str", "String"));

    /// <summary>
    /// <c>TextHeight(Str)</c>: the height of a text's lines in a form's or a PictureBox's <c>Font</c>, a Single in the component's scale.
    /// </summary>
    public static readonly MethodDefinition TextHeight = new("TextHeight", new MethodParameter("Str", "String"));

    /// <summary>
    /// <c>ScaleX(Width, [FromScale], [ToScale])</c>: a width in one scale, as a Single in another. A scale is a <see cref="ScaleMode"/>'s number, 0
    /// for the component's own scale, or 8 for himetric, 0.01 mm. <c>FromScale</c> left out is himetric, and <c>ToScale</c> the component's own scale.
    /// </summary>
    public static readonly MethodDefinition ScaleX = new("ScaleX", new MethodParameter("Width", "Single"),
        new MethodParameter("FromScale", "Variant", IsOptional: true), new MethodParameter("ToScale", "Variant", IsOptional: true));

    /// <summary>
    /// <c>ScaleY(Height, [FromScale], [ToScale])</c>: a height in one scale, as a Single in another. The scales are <see cref="ScaleX"/>'s.
    /// </summary>
    public static readonly MethodDefinition ScaleY = new("ScaleY", new MethodParameter("Height", "Single"),
        new MethodParameter("FromScale", "Variant", IsOptional: true), new MethodParameter("ToScale", "Variant", IsOptional: true));
}
