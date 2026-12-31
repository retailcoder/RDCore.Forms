# Lists

ListBox, ComboBox and [DataGrid](#datagrid). A ListBox's and a ComboBox's items are the component's `Items`: a [`ListItem`](../api/RDCore.Forms.Model.ListItem.yml) for each, with its text, its value, its name, its tag and its icon. The behaviour below was measured with VB6, except for `Items`, `SelectedItem` and `SelectedValue`, item icons, a combo's completion and the DataGrid, which are RDForms' own.

A ComboBox of an RDForms form has no Click: a choice raises Changed, then SelectionChanged, once. A ListBox raises Click as well, on every click on an item, the selected one included, after the Changed and the SelectionChanged that the click causes, so that a Click handler reads the new `SelectedIndex`. Each ComboBox Click below is the one a VB6 form that is not ported hears, from the same control, in the order given. Such a form hears a choice as that Click alone, with no Change, and a ListBox's Click once for each click. It hears nothing for `RemoveItem` or `Clear`, even where the selected item goes.

## Items

Both controls have the same members for their items:

|Member|Behaviour|Error|
|---|---|---|
|`AddItem(item, index)`|Adds an item, at the end where no index is given. Its value is its text, and it has no icon.|5 for an index outside 0 to `ItemCount`.|
|`RemoveItem(index)`|Removes an item, with its value and its icon.|5 for an index outside the items.|
|`Clear()`|Removes every item.||
|`GetItemData`, `SetItemData`|An item's value as a Long, and 0 for an item that was given none.|381 for an index outside the items. On `GetItemData`, 13 for a value that is not a number, 94 for `Null` and 6 past a Long.|
|`GetItemIcon`, `SetItemIcon`|An item's icon, the bytes of a picture file.|381 for an index outside the items; 481 for a picture that is refused (see [Pictures](containers.md#pictures)).|
|`ItemCount`|The number of items.||
|`SelectedIndex`|The selected item, or -1 for none. Setting it raises Click when it moves the selection.|380 for a value outside -1 to `ItemCount` - 1.|
|`SelectedValue`|The selected item's value: see [The bound value](#the-bound-value).|380 for a value no item has; 13 for an object or an array.|
|`NewIndex`|The index of the item the last `AddItem` added, and -1 where none was added. After a `RemoveItem`, a `Clear` or new `Items` of the component with other texts, it is -1 again.||
|`GetList`, `SetList`|An item's text. `GetList` gives "" for an index outside the items. `SetList` keeps the value the item was given, its icon and its selection. Where the item is the selected one, a combo's edit box takes its new text, as a choice of the item puts it there, and the combo raises Changed. Otherwise it raises nothing.|381 for an index outside the items, on `SetList`.|

New `Items` of the component replace the list's items and clear its selection. Where they have the texts the list shows, in their order, such as items with another value, tag, name or icon, the selection and `NewIndex` stay and nothing is raised.

`NewIndex` after a `RemoveItem`, a `Clear` or new `Items`, `GetList` and `SetList` follow RDForms' own rules.

A program on an RDForms form reads `SelectedIndex` and `ItemCount`, both Longs. The controls' .NET members of the same two are `ListIndex` and `ListCount`.

## A program's calls

A program's code reaches a list's members by name through the form's window, as it does a [method](methods.md): `RDFormsFormWindow.Invoke` runs `AddItem`, `RemoveItem` and `Clear`, and reads a property; `RDFormsFormWindow.Assign` assigns one. Each is a [`MethodDefinition`](../api/RDCore.Forms.Model.MethodDefinition.yml) of the class, shared from [`Methods`](../api/RDCore.Forms.Model.Methods.yml). A property's definition has a `Value`: the type it holds.

```csharp
// cboPlayer.AddItem "Human", then cboPlayer.SelectedIndex = 0 and x = cboPlayer.List(0) in an RDForms form's code.
var combo = form.Components.First(c => c.Name == "cboPlayer");
window.Invoke(combo, Methods.AddItem, [FormValue.FromString("Human")]);
window.Assign(combo, Methods.SelectedIndex, [], FormValue.FromLong(0));
var x = window.Invoke(combo, Methods.List, [FormValue.FromInteger(0)]).AsString();
```

|Member|Kind|ListBox|ComboBox|
|---|---|---|---|
|`AddItem Item, [Index]`|Method|yes|yes|
|`RemoveItem Index`|Method|yes|yes|
|`Clear`|Method|yes|yes|
|`List(Index)` As String|Property|yes|yes|
|`ItemData(Index)` As Long|Property|yes|yes|
|`ItemIcon(Index)`, an object|Property, RD-VBA addition|yes|yes|
|`Items`, an object|Read-only property, RD-VBA addition|yes|yes|
|`SelectedItem`, an object|Read-only property, RD-VBA addition|yes|yes|
|`SelectedValue` As Variant|Property, RD-VBA addition|yes|yes|
|`Selected(Index)` As Boolean|Property|yes|no|
|`SelectedIndex` As Long|Property|yes|yes|
|`ItemCount` As Long|Read-only property|yes|yes|
|`NewIndex` As Integer|Read-only property|yes|yes|
|`SelCount` As Integer|Read-only property|yes|no|
|`Value` As String|Property|yes|yes|
|`TopIndex` As Integer|Property|yes|yes|
|`DropDown`|Method|no|yes|
|`TextLength`, `LineCount` As Long|Read-only properties|no|yes|

|Rule|Behaviour|
|---|---|
|Index|An Integer, rounded half to even. Null is error 94, and a number past an Integer's range error 6.|
|Arguments|`List` without its index is error 449, and with two arguments error 450.|
|Read-only|An assignment is error 383, "'ItemCount' property is read-only" for `ItemCount`. A value of the wrong type is error 13 first, except for `Items` and `SelectedItem`, where any value is error 383.|
|`Value`|The default member. A ListBox's and a Dropdown List's is the selected item's text, and setting it selects the first item whose whole text it is (383 on a Dropdown List where none has it). Another combo's is its edit box's: see [ComboBox](#combobox). A Visual Basic 6.0 form that is not ported keeps VB6's `Text`.|
|`ItemData`|The item's value as a Long: 0 for an item that was given none, error 13 for a value that is not a number and error 94 for `Null`.|
|`ItemIcon`|An object (`FormValue.FromObject`): the bytes of the item's picture file, or `Nothing` for none. Assigning anything else is error 13, and a picture that is refused error 481 (see [Item icons](#item-icons)).|
|`Column`|Error 438: VB6's ListBox has no `Column`, which is an MSForms ListBox's.|
|`TopIndex`|Error 380 outside 0 to `ItemCount` - 1: see [TopIndex](#topindex).|
|`DropDown`|Opens the list and raises DropDown. It does nothing where the list is open, on a Simple Combo, on a combo that is locked, and while its form is not shown. As in MS-VBA, a combo that is disabled opens its list, and one that is hidden raises DropDown, with no list to show.|
|`TextLength`, `LineCount`|The number of characters of the combo's text, and 1.|

The index and argument rules follow RDForms' own rules, as a method's do. A ListBox or ComboBox that `Controls.Add` adds takes the same members as one of the form's file.

## Items as objects

**RD-VBA addition.** On an RDForms form, a ListBox's and a ComboBox's `Items` gives their items as objects, and `SelectedItem` the item at `SelectedIndex`.

```vb
List1.AddItem "Oak"
List1.AddItem "Pine"
List1.Items(1).Tag = "evergreen"
List1.SelectedIndex = 1
Debug.Print List1.SelectedItem.Text; " "; List1.SelectedItem.Tag   ' Pine evergreen
```

|Member|Behaviour|
|---|---|
|`Items(Index)`|An item, by its index from 0 or by its name, without regard to case. No such item is error 381.|
|`Items.Count`|The number of items, a Long.|
|`For Each` over `Items`|Each item, in the list's order.|
|`SelectedItem`|The item at `SelectedIndex`, or `Nothing` where that is -1. On a multi-select list it is the item with the focus, selected or not.|

|Member of an item|Behaviour|
|---|---|
|`Text` As String, read-only|What the list shows. `List(Index)` sets it.|
|`Value` As Variant|What the item stands for, of the type it was given, or its text where it was given none. An object or an array is error 13. See [The bound value](#the-bound-value).|
|`Name` As String|The name `Items` finds the item by, "" by default. A name another item of the list has, without regard to case, is error 5; any number of items have none.|
|`Tag` As String|What the program keeps on the item, "" by default.|
|`Icon`, a picture|The item's icon, or `Nothing`: the one `ItemIcon(Index)` gives. See [Item icons](#item-icons).|
|`Index` As Long, read-only|The item's place in the list, from 0.|

`Items` has no `Add`, `Remove` or `Clear`: the list's `AddItem`, `RemoveItem` and `Clear` add and remove items. An item stays the same object as others are added or removed around it. Another `Value`, `Tag`, `Name` or `Icon` keeps the list's selection and raises no event.

A .NET host reads the items with [`ListItems.Of`](../api/RDCore.Forms.Model.ListItems.yml) and changes one with its `Replace`:

```csharp
var items = ListItems.Of(form.Find("List1")!);
items.Replace(1, items[1] with { Tag = "evergreen" });
```

## The bound value

**RD-VBA addition.** On an RDForms form, each item of a ListBox or ComboBox has a `Value`, such as the number of the record it shows, and `SelectedValue` is the selected item's:

```vb
Private Sub Form_Load()
    cboTree.AddItem "Oak"
    cboTree.Items(0).Value = 12
    cboTree.AddItem "Pine"
    cboTree.Items(1).Value = 15

    cboTree.SelectedValue = 15       ' selects Pine
    Debug.Print cboTree.Value        ' Pine: the text
End Sub

Private Sub cboTree_SelectionChanged()
    If IsNull(cboTree.SelectedValue) Then Exit Sub   ' no item is selected
    Debug.Print "Tree number"; cboTree.SelectedValue
End Sub
```

The value belongs to the item and stays with it as the list is sorted or other items are removed. It keeps its type: a Long, a Date, a String or a Decimal is read as it was given.

|`SelectedValue`|Behaviour|
|---|---|
|Read, where `SelectedIndex` is -1|`Null`. A ComboBox's text typed or set by code selects no item, even where an item has that text: its `Value` is the text.|
|Read, on a multi-select list|The value of the item with the focus, selected or not, as `SelectedItem`.|
|Set to an item's value|Selects the item, as `SelectedIndex` does, with the same events. On a multi-select list it moves the focus to the item, leaves the selected items as they are and raises Click only.|
|Set to a value two items have|Keeps the item at `SelectedIndex` where it has the value, and else takes the first.|
|Set to a value no item has|Error 380, and nothing changes.|
|Set to `Null`, `Empty` or ""|Where an item's value is "", takes that item. Otherwise selects no item. On a multi-select list it takes the focus off the items, so that `SelectedIndex` is -1, and the selected items stay selected.|

Two values are the same where their texts are, without regard to case: `SelectedValue = "12"` finds the Long 12.

VB6's `ItemData(Index)` is the item's `Value` as a Long. `ItemData(0) = 12` sets it, and an item that was given no value has an `ItemData` of 0. A VB6 form that is not ported has `ItemData`, and neither `Value` nor `SelectedValue`.

## Columns

**RD-VBA addition.** A ListBox and a ComboBox show several columns where the form's file gives them `Columns`:

```xml
<ComboBox Name="cboWood" ValueMember="Id" DisplayMember="Wood" Width="160" Height="24">
  <ComboBox.Columns>
    <Column Name="Id" />
    <Column Name="Wood" Width="120" />
    <Column Name="Price" Width="60" Alignment="RightJustify" />
  </ComboBox.Columns>
</ComboBox>
```

|Property|Behaviour|
|---|---|
|`Columns`|The columns, set in the form's file only. A column with no `Width` is hidden. With no `Columns`, the list shows its items' texts.|
|`ValueMember` As String|The name of the column whose cell is an item's `Value`, so that `SelectedValue` gives it. Assigning the item's `Value` assigns the cell. With "", the default, an item has the value it was given, or its text.|
|`DisplayMember` As String|The name of the column whose cell is an item's `Text`: what a closed ComboBox shows, and what typing finds. With "", the default, it is the first column that has a width.|

Both names are compared without regard to case, and a name no column has is the same as "".

|Part|What shows|
|---|---|
|A row|Its cells, each in its column. A row can have fewer cells than there are columns.|
|A ListBox narrower than its columns|It scrolls sideways.|
|A ComboBox's open list|It is as wide as its columns, and never narrower than the ComboBox.|
|An item's icon|It is drawn before the first cell that shows.|
|A screen reader|Reads the cells that show, in order. A hidden cell is not read out.|

`AddItem`, and `List(Index)` when it is assigned, give a row's first cell, whether its column shows or not. The form's file holds no other cell: the `Text` of an item in it is its row's first cell.

A .NET host gives a row its cells with the item's `Cells`:

```csharp
var items = ListItems.Of(form.Find("cboWood")!);
items.Replace(0, items[0] with { Cells = [FormValue.FromLong(12), FormValue.FromString("Oak"), FormValue.FromDouble(4.5)] });
```

> [!NOTE]
> **Not implemented.** A program of an RDForms form reaches no cell but a row's first. A list draws no headers: the `Caption` of its columns is kept and not shown.

### A UserForm that is not ported

A host that runs a UserForm without porting it gives its code MSForms' members. [`FormsPortMap.HostedMemberOf`](../api/RDCore.Forms.Porting.FormsPortMap.yml) gives the definitions that the form's window takes:

|Member|Behaviour|
|---|---|
|`ColumnCount`|The number of columns shown. -1 shows as many as the widest row has.|
|`ColumnWidths`|Widths separated by semicolons, in points or with `pt`, `in` or `cm`. 0 hides a column. Columns with no width share what the others leave, and take 72 points at least. A comma separates too, where it is not the decimal separator.|
|`BoundColumn`|The column of `Value`, from 1. With 0, `Value` is the row's index.|
|`TextColumn`|The column of `Text`, from 1. With -1, it is the first column that shows. With 0, `Text` is the row's index. A column past the last is error 380.|
|`ColumnHeads`|Kept. No header is drawn.|
|`List(row, column)`, `Column(column, row)`|A cell. Assigned, it keeps the value's text: `12` reads back as "12", and `Null` is a type mismatch. One never given reads `Null`. A list filled by `AddItem` has 10 columns, and one given an array has the array's. A row outside the list is error 381. A column outside it is error -2147024809 when read, and 380 when assigned.|
|`Column(column)`|The selected row's cell, or error 381 with no row selected. An empty list gives `Null`.|
|`List` and `Column`, with no argument|The whole list, as a two-dimensional array from 0. Assigning an array replaces the rows, and their cells keep the array's types. The selected index stays where the new rows have it: a ListBox then raises Changed, SelectionChanged and Click, and a ComboBox raises Changed only where that changes its text. A multi-select ListBox selects none. An array of one dimension is one column to `List`, and one row to `Column`.|
|`AddItem`|Adds a row. With no argument, its first cell is `Null`.|
|`Value` of a ListBox, or of a ComboBox bound to a column it does not show|The selected row's cell of the bound column, or `Null`. Assigning it selects the first row whose cell is that text; a value no row has is error 380, and the selection stays. `Null`, `Empty` and "" select none.|
|`Value` of a ComboBox bound to the column it shows|Its text. Assigning it selects the first row that has it, without regard to case, and it keeps the case it was assigned in. A value no row has becomes the text, and in a Dropdown List is error 380.|
|`Text`|The selected row's cell of the text column. Assigning it selects the first row that has it, without regard to case. A text no row has is error 380, except in a ComboBox that takes text, where it becomes the text.|
|`Value` of a multi-select ListBox|`Null`. Assigning it changes nothing.|

`Value` finds a cell that is a String only: after `List = Array(5, 10)`, no row has the value 10. A number assigned to a cell is its text, so `Value` finds it: after `List(0, 1) = 12` and `BoundColumn = 2`, both 12 and "12" select row 0.

## Sorted

A ListBox or ComboBox whose file sets `Sorted` to True keeps its items sorted by their text, as VB6's does. A program reads `Sorted`, and an assignment is error 382, "'Sorted' property cannot be set at run time".

|Call|Where the item goes|
|---|---|
|`AddItem item`|In order. Items are compared without regard to case, in the user's regional settings, with their hyphens and apostrophes left out: `10` sorts before `9`, and `a-c` after `ab`. Items left equal are ordered by those marks, as in `coop`, `coop-`, `co-op`, `-coop`. The list is searched by halves from its middle item, and an item equal to another, such as `APPLE` to `apple`, takes the place of the first equal item the search reaches.|
|`AddItem item, index`|At `index`, in order or not. A later `AddItem` searches the list as it is.|
|`List(index) = text`|The item's text changes in place, and the list is not sorted again.|

The items of the form's file are sorted by their text in the same way as the form opens, whatever their order in the file, and those that are equal keep the file's.

An item keeps its value, its name, its tag and its icon as items go in before it, and the selected item stays selected, with no Click.

## TopIndex

`TopIndex` is the item in the list's top row, from 0. A ListBox shows the rows its height takes, a Simple Combo's list the rows under its edit box, and a Dropdown Combo's and a Dropdown List's list `ListRows`, 8 by default. The top is at most the item in the top row where the last item fills the last row: with 30 items and 10 rows, 20.

|Case|Behaviour|
|---|---|
|`TopIndex` set|Takes 0 to `ItemCount` - 1, and 0 on an empty ListBox; anything else is error 380, and every value on an empty combo. A value past the last top shows the last rows. Scroll is raised where the list scrolls, and not where the top does not move.|
|A ListBox's `SelectedIndex`, `SelectedValue` and `Value`|Bring the item they select into view: at the top row from above, at the last row from below, and not at all where it is in view. `Value` does so where the item is selected already. No Scroll.|
|A combo's selection set|`SelectedIndex`, `SelectedValue`, a Dropdown List's `Value`, an `AddItem` at or before the selected item, and `SetList` of any item put the selected item at the top row, or item 0 where none is selected. No Scroll.|
|A key that moves the selection|Brings the item into view, in both controls, and raises Scroll after its Click where the list scrolls. A ListBox's character typed does the same (RDForms' own).|
|Items added and removed|Otherwise leave the top where it is, the last top at most. `Clear` makes it 0.|
|The user's scroll bar|Moves the top and raises Scroll once the list has scrolled. The list ends its scroll on a whole row (RDForms' own).|
|The mouse wheel|Moves the top and raises no Scroll.|
|A dropped list opened or closed|A Dropdown Combo's and a Dropdown List's list opens and closes with the selected item at the top row, or item 0 where none is selected. A Dropdown Combo opened with none selected raises Scroll where its top moves; closing raises none. A Dropdown Combo's list narrowed by typing shows its matches from its first row: see [Completion](#completion).|

## Item icons

**RD-VBA addition.** An item's icon is drawn before its text, scaled to fit a square as tall as the text. Where any item has an icon, every item's text starts after that square, so that the text lines up. An icon is any picture a [PictureBox can draw](containers.md#pictures); a metafile icon is not drawn.

```csharp
var list = new RDFormsListBox(new ComponentInstance(ComponentClasses.ListBox, "List1"));
list.AddItem("Open");
list.SetItemIcon(0, File.ReadAllBytes("open.png"));
```

## ListBox

[`RDFormsListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsListBox.yml)

|Case|Behaviour|
|---|---|
|A left press on an item|Selects it at once; the selection follows the pointer over the items while the button is held. Click is raised at the release, before MouseUp, whether or not the selection changed and wherever the release lands.|
|A press below the items, a right or middle press|Selects nothing and raises no Click.|
|Navigation keys|Up and Left move one item back, Down and Right one item on, Home and End to the first and the last item. PageUp and PageDown move as many items as the list shows whole, less one, so that PageDown from the top reaches the last item shown whole. The same for every `SelectionMode`.|
|Changed|Raised as the selection changes, whatever changes it: at the press, at each item a drag reaches, before the Click of a key or of code, and where the selected item goes. `RemoveItem` of it raises Click too, as Excel's does, and `Clear` doesn't. VB6's ListBox has none.|
|SelectionChanged|After each Changed: a list's value is its selection.|
|A key or code that moves the selection|Raises Changed, with `SelectedIndex` already the new value. Setting it again, a key that can go no further, and another change to the items raise none. A key's Click comes before its KeyUp: see [A control's key events](form-events.md#a-controls-key-events).|
|A character typed|Where `SelectionMode` is Single, selects the next item that starts with it, after the selected one and from the top again past the last, without regard to case. That is `MatchEntry`'s `FirstLetter`, a ListBox's default. `Complete` adds the characters up into a word, as a Dropdown List does: see [Completion](#completion). `None` selects nothing.|
|`GetSelected`, `SetSelected`|Read and set an item's selection; 381 for an index outside the items. `SetSelected` raises Changed when it changes something.|
|`SelCount`|The number of items selected.|
|`Value`|The text of the item at `SelectedIndex`, or "". `SetText` selects the first item whose whole text it is, without regard to case. It raises Changed where the selection moves, and Click always; on a multi-select list it raises Click and changes nothing.|
|Scroll|Raised where the list scrolls: see [TopIndex](#topindex).|

### SelectionMode

With a `SelectionMode` of Multiple or Extended, `SelectedIndex` is the item with the focus, 0 from the start, and the selection is a set of items apart from it.

On an RDForms form, a program can set `SelectionMode` (see [Properties set only at design time](index.md#properties-set-only-at-design-time)). The list then selects as one made with the new value, and keeps its items. The item at `SelectedIndex` stays selected where it was. To Single, no other item stays selected. From Single, the selected item takes the focus, or the first item where none is selected.

|SelectionMode|Mouse|Keys|
|---|---|---|
|Multiple|A press toggles the item, whatever the modifiers.|The navigation keys move only the focus; Space toggles.|
|Extended|A press selects the item alone, Ctrl+press toggles it, and Shift+press selects from the anchor (the last item pressed or reached without Shift). A drag selects from the anchor.|A navigation key selects the item it reaches alone; with Shift, from the anchor (RDForms' own for the keys other than Up and Down). Space changes nothing.|

Every key such a list takes raises Click, whether or not anything changed: at the first or the last item too. The other keys change nothing and raise no Click (RDForms' own).

### Height

A ListBox's rows are a line of its font high, as a [Simple Combo's](#simple-combo) are, in a border of 2 pixels on each side. The height it is given, from the form or from code, is first rounded to whole pixels.

- Where `IntegralHeight` is True, its default, the list is its border and as many whole rows as fit, and at least one: 67 pixels become 56, and 13 become 17.
- Where it is False, the list takes the height it is given.
- Where `IntegralHeight` is True, a font from code snaps the height to the new rows: 69 pixels at MS Sans Serif 8 are 64 at 12.
- `Height` keeps the height given where it rounds to the pixels the list takes, and reads those pixels otherwise: 82.4 stays 82.4, drawn as 82 pixels.

## ComboBox

[`RDFormsComboBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsComboBox.yml)

|DropDownStyle|Behaviour|
|---|---|
|Dropdown Combo|The component's `Value` is the edit box's. Typing sets it; `Value` from code selects no item; choosing an item puts its text in the box. The edit box shows text only, with no icon.|
|Simple Combo|The edit box, as a Dropdown Combo's, with its list always shown under it and no button: see [Simple Combo](#simple-combo).|
|Dropdown List|No edit box. `Value` is the selected item's text. `SetText` selects the first item whose whole text it is, without regard to case, and raises Click; it throws 383 where no item has that text. The box draws the selected item's icon. Characters typed select an item: see [Completion](#completion).|

On an RDForms form, a program can set `DropDownStyle` (see [Properties set only at design time](index.md#properties-set-only-at-design-time)). The combo then works as one made with the new style, keeping its items and its selection, and its text where it has an edit box before and after. An edit box it gains takes the selected item's text, or "" with none. The change raises no event.

|Event|Raised|
|---|---|
|Click|For every pick of an item by the mouse, the one already selected too; for every arrow key that moves the selection, the list open or closed; for a Dropdown List's character that selects another item; for Enter on a Dropdown Combo's highlighted item; and for `SelectedIndex` from code when it moves.|
|Changed|As the combo's text or its selected item changes, by typing, by a choice or by code, once for each change. A choice's comes before its Click. VB6's comes from the edit box's text only, never from choosing an item.|
|SelectionChanged|After the Changed, as the selected item changes: by a choice, by code, or as a text typed or set from code leaves none selected. VB6's ComboBox has none.|
|DropDown|As the list opens.|
|Scroll|Where the list scrolls: see [TopIndex](#topindex).|
|GotFocus, LostFocus|Once as the combo is entered and left, whether the combo or its edit box has the focus.|
|KeyDown, KeyPress, KeyUp|For the keys of the combo, its edit box and its open list. The form raises its own for them only where its `KeyPreview` is True. A key's Click, Changed or DropDown comes before its KeyUp. Alt+Down raises KeyDown 18, KeyDown 40, DropDown, KeyUp 40, then KeyUp 18. A `KeyCode` of 0 left by KeyDown stops the key: see [A control's key events](form-events.md#a-controls-key-events).|

### Selection

`SelStart`, `SelLength` and `SelText` are the edit box's selection, with a single-line TextBox's rules: see [Selection](text.md#selection). A Dropdown List has no edit box, and reading or setting any of them is 380.

|Case|Behaviour|
|---|---|
|`SelectedIndex` from code|The edit box takes the item's text with nothing selected, even where the item's text is the text already in the box, the caret before the first character, then Click is raised: its handler reads a `SelStart` and a `SelLength` of 0.|
|`SelText` set over a chosen item|The combo selects no item, `SelectedIndex` -1, and raises its Changed, even where the text does not change.|
|`Value` from code, the same text|The selection and `SelectedIndex` stay as they are.|

### Dropped list

A Dropdown Combo's and a Dropdown List's list drops under the combo, as wide as the combo whatever its items, or as its `ListWidth` where that is not 0. It shows a row of a line of the combo's font for each item, `ListRows` at most (0 is 8 rows, as the default), with a scroll bar where it has more, and one row where it has none, in a border of a pixel on each side: 8 rows are 106 pixels high at MS Sans Serif 8, and 162 at MS Sans Serif 12. Where it opens and how it scrolls: see [TopIndex](#topindex).

### Simple Combo

The list is under the edit box, in a border of 2 pixels on each side, and scrolls where its items do not fit. Its rows are a line of the combo's font high, and the edit box is a row and 8 pixels high: 13 and 21 pixels at the default font, MS Sans Serif 8, and 20 and 28 at MS Sans Serif 12.

The height the combo is given is first rounded to whole pixels. Then:

|Case|`IntegralHeight` True (the default)|`IntegralHeight` False|
|---|---|---|
|A height more than the edit box's|The edit box, the list's border and as many whole rows as fit: 67 pixels become 64. Where no row fits, the edit box alone.|The height given. Where the list would be no more than its border, the edit box alone.|
|A height of the edit box's or less, from the form|The edit box alone.|The edit box alone.|
|A height of the edit box's or less, from code|Ignored: the combo keeps its size.|Ignored.|
|A font from code|The edit box and the rows take the font, the list keeps its pixels, and the height snaps to the new rows.|The edit box takes the font, and the list keeps its pixels.|

`Height` keeps the height given where it rounds to the pixels the combo takes, and reads those pixels otherwise: 76.6 stays 76.6, drawn as 77 pixels.

MS Sans Serif's rows are VB6's at each size it is drawn at, its line height in [Fonts](fonts.md). Another font's rows are RDForms' own: the line as RDForms draws it, rounded up to a whole pixel. VB6 takes them from the font's hinting, so they can differ from VB6's by a pixel or more.

|Input|Raised|
|---|---|
|A press on an item|Click, and the edit box takes the item's text, selected. The item already selected is picked again, with another Click. A Changed comes before the Click where the item is another.|
|A press below the items|The last item is picked, with Click.|
|A double click on an item|One Click, then DblClick.|
|A press on the list of a combo without the focus|The item is selected first: the LostFocus of the control that loses the focus, then the combo's GotFocus, read the combo's new `SelectedIndex` and its `Value` from before the pick. Then Click, with the item's text. The focus is left in the edit box.|
|Typing|Changed. No item is selected.|
|Up and Down|Changed, as in the other styles.|
|F4 and Alt+Down|Nothing: the list never drops, and there is no DropDown.|

### A combo's members from MSForms

These members come from MSForms. Their effect follows its documentation, and was not measured.

|Member|Behaviour|
|---|---|
|`ListWidth`|The width of the list that drops, in pixels. 0, the default, is the combo's width.|
|`MaxLength`|The most characters typed in the edit box, 0 for no limit. A `Value` from code and an item chosen are whole.|
|`AutoTab`|True: typing the last character `MaxLength` allows moves the focus to the next control in the tab order.|
|`MatchFound`|Read-only: whether the text is an item's, without regard to case.|
|`MatchRequired`|True: the focus stays in the combo while its text is no item's, as where its Validate is cancelled, and a `SetFocus` elsewhere raises an error. It can leave with an empty text, and to a control whose `CausesValidation` is False.|
|`Alignment`|The side the text of the edit box and of the items is on.|
|`AutoSize`|True: a Dropdown Combo and a Dropdown List take the width of their text and the height of a line as the text or the `Font` changes. A Simple Combo takes the width only.|
|`BackStyle`|Opaque by default. Transparent paints no `BackColor`.|
|`BorderStyle`, `BorderColor`|None draws no border. The colour is that of the border where `Appearance` is Flat. `Appearance` reads back Raised, Etched and Bump, which draw nothing of their own.|

A ListBox has `Alignment`, `BorderStyle` and `BorderColor` too, and a `Locked` one keeps its selection: the pointer, the keys and typing change nothing and raise no Click, and code still does.

### Locked

A `Locked` combo keeps out the user, not code. Its edit box takes no typing, its list does not drop, and neither the keys nor the pointer pick an item. It still raises its key events, and code's `Value` and `SelectedIndex` set it as they do any combo. These rules are RDForms' own, not measured with VB6.

### Completion

**RD-VBA addition.** Where a combo's `MatchEntry` is `Complete`, its default, typing completes an item's text as RD-VBA's code completion completes a name. What is typed matches an item, without regard to case:

- by its start: `mu` matches `MultiPlayer`;
- or by its humps, each part of what is typed starting the next one, from the first hump: `MP` and `MuPl` match `MultiPlayer`, `Pl` does not. A hump starts at the first letter, at a capital after a lowercase letter or a digit, at the last capital of a run that a lowercase letter follows (`IOError` is `IO`, `Error`), at a run of digits (`Win32Api` is `Win`, `32`, `Api`), and after an underscore.

An item matched by its start is a better match than one matched by its humps; between two equal matches, the first in the list is better.

|DropDownStyle|Typing|
|---|---|
|Dropdown Combo|Opens the list on the items the text matches, best first, and highlights the best. Up and Down move the highlight; Enter chooses the highlighted item, as a click does, and raises Click. Until then the text stays what was typed, and no item is selected. Where no item matches, the list closes.|
|Dropdown List|The characters typed add up into a word, which selects its best match and raises Click. A character that no item matches with the word starts a new word, which selects the next item it matches after the selected one, as a ListBox's character does. The word starts again after any other change of the selection.|
|Simple Combo|No completion: the text stays what was typed, and the list shows every item.|

The other values of `MatchEntry`, which has the names and the numbers of MSForms' `fmMatchEntry`:

|DropDownStyle|`FirstLetter`, 0|`None`, 2|
|---|---|---|
|Dropdown Combo|The list opens on the items that start with the text's first character, in their order.|The list does not open, and the text stays what was typed.|
|Dropdown List|A character selects the next item that starts with it, as in a ListBox.|A character selects nothing.|

## DataGrid

[`RDFormsDataGrid`](../api/RDCore.Forms.Avalonia.Controls.RDFormsDataGrid.yml)

**RD-VBA addition.** A table of texts. A program assigns its rows to `ItemsSource`, and the form's file gives its columns:

```xml
<DataGrid Name="Grid1" Width="240" Height="120" GridLines="True">
  <DataGrid.Columns>
    <Column Name="colWood" Caption="Wood" Width="120" />
    <Column Name="colPrice" Caption="Price" Alignment="RightJustify" Width="80" />
  </DataGrid.Columns>
</DataGrid>
```

|Member|Behaviour|Error|
|---|---|---|
|`ItemsSource`|The rows: a two-dimensional array, its rows, then its columns, with any lower bounds. `Nothing` or `Empty` clears the grid. Assigning it replaces every row and selects none.|380 for any other value, which leaves the rows as they are.|
|`SelectedIndex` As Long|The selected row, from 0, or -1 for none. Setting it brings the row into view.|380 outside -1 to `ItemCount` - 1.|
|`ItemCount` As Long|The number of rows, read-only.|383 when assigned.|
|`Columns`|The columns, set in the form's file only. A name is optional, and two columns can't share one.||
|`GridLines`|Draws a line at the right edge of each column.||
|`HideColumnHeaders`|Hides the row of captions along the top.||

A host gives and takes `ItemsSource` through [the form's window](#a-programs-calls) as an object, a .NET `string[,]` of the cells' texts:

```csharp
window.Assign(grid, Methods.ItemsSource, [], FormValue.FromObject(new[,] { { "Oak", "12.5" }, { "Pine", "7" } }));
```

|Case|Behaviour|
|---|---|
|Columns|Each shows the source's column at the same position, `Width` DIP wide (1/96 inch). With no `Width`, a column is 0 wide and not seen. A column past the source's is empty, and a source's column past the last one is not shown.|
|No `Columns`|Every column of the source is shown, all of equal width, with no header.|
|A left press on a row|Selects it. A right or middle press selects nothing.|
|Up, Down, Home, End, PageUp, PageDown|Move the selection, as in a [ListBox](#listbox).|
|Left, Right|Scroll sideways, and leave the selection.|
|Changed, then SelectionChanged|Raised once each time the selected row changes, by the user or by code, and when `ItemsSource` is assigned while a row is selected. Selecting the same row again raises none. There is no Click.|

## Converting from MSForms

The names an MSForms ListBox and ComboBox take in RDForms (see [Converting from MSForms](index.md#converting-from-msforms)):

|MSForms|RDForms|
|---|---|
|`TextAlign`|`Alignment`, with VB's values: `fmTextAlignLeft` (1) is 0, `fmTextAlignCenter` (2) is 2, and `fmTextAlignRight` (3) is 1.|
|`ListWidth`, in points|`ListWidth`, in pixels.|
|`SpecialEffect`|`Appearance`.|
|`BorderStyle`, `fmBorderStyleNone` and `fmBorderStyleSingle`|`BorderStyle`, 0 and 1.|
|A ListBox's `ListStyle`, `fmListStylePlain` (0) and `fmListStyleOption` (1)|`CheckBoxes`, False and True.|
|`Text`|`Value`.|
|A ListBox's `Value`, the bound column of the selected row|`SelectedValue`: see [The bound value](#the-bound-value). After `List = Array(5, 10)`, MSForms finds no row for `Value = 10`, a number among texts; `SelectedValue = 10` selects the row.|
|A ComboBox's `Value`|`Value`, its text.|
|A ComboBox's `Style`|`DropDownStyle`, with the same values.|
|A ListBox's `MultiSelect`|`SelectionMode`, with the same values: 0 is Single, 1 Multiple and 2 Extended.|
|`ListIndex`|`SelectedIndex`, a Long.|
|`ListCount`|`ItemCount`, a Long.|
|`List` and the other members of the same name|The same.|

> [!NOTE]
> **Not implemented.** A ListBox with `CheckBoxes` True draws no check boxes. A ListBox and a ComboBox have no `IMEMode`, and a ComboBox no `Copy`, `Cut`, `Paste` or `CanPaste`. Their BeforeDragOver, BeforeDropOrPaste and Error are declared and never raised.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
