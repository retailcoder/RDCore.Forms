# Drag and drop

To have a control take a drop, set its `AllowDrop` to True and write its `DragDrop` handler. To have a control dragged, set its `DragMode` to Automatic, or call its `StartDrag`, and give it its data in a `DragStart` handler.

```vb
Private Sub Form_Load()
    Text1.AllowDrop = True
End Sub

Private Sub Text1_DragDrop(Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, _
                           Effect As RDForms.fmDropEffect, Shift As Integer)
    If Data.Files.Count > 0 Then Text1.Value = Data.Files.Item(1) Else Text1.Value = Data.GetText
End Sub
```

The user drags a control onto another one, or its text out to another program, and drags text and files from other programs onto a form, such as a file from Windows Explorer. The control under the pointer raises DragOver during the drag, and DragDrop at the drop. A dragged control raises DragStart, then DragEnd once the drag is over.

> [!NOTE]
> **Not implemented.** A program cannot drag files out to another program. A list does not scroll while the pointer is near its edge during a drag, and shows no line where an item would go. On Linux, drags stay inside the program: a form takes nothing dragged from another program, and gives nothing to one.

## Dragging a control

```vb
Private Sub Form_Load()
    Label1.DragMode = vbAutomatic
End Sub

Private Sub Label1_DragStart(Data As RDForms.DataObject, AllowedEffects As RDForms.fmDropEffect, Cancel As Boolean)
    Data.SetText Label1.Caption
    AllowedEffects = fmDropEffectCopy
End Sub

Private Sub Label1_DragEnd(Effect As RDForms.fmDropEffect)
    If Effect = fmDropEffectNone Then Debug.Print "Dropped nowhere"
End Sub
```

|`DragMode`|The control is dragged|
|---|---|
|0 (`vbManual`), the default|Where code calls its `StartDrag`.|
|1 (`vbAutomatic`)|Also where the user presses the left button on it and moves the pointer 4 pixels, across or down. A shorter move is a click. A press on a control inside it, or on its scroll bar, does not drag it.|

A TextBox whose `DragMode` is Automatic is dragged by its selected text. A press anywhere else in it selects text as usual, and so does any press in one with a `PasswordChar`. A ListBox, a FileListBox and a DirListBox are dragged by an item: see [Lists](#lists).

`StartDrag` takes no argument and returns at once. The drag starts when the form's handlers have returned, and only if the mouse button is still down on the form by then: otherwise nothing happens, and no event is raised. A handler that loops with `DoEvents` holds the drag back until it ends. One press starts one drag at most.

|Event|Argument|Value|
|---|---|---|
|DragStart|`Data`|The [`RDForms.DataObject`](index.md#dataobject) the drag carries, for the handler to fill. Where the `DragMode` is Automatic, it holds the selected text of a TextBox, or the selected items of a ListBox, a FileListBox or a DirListBox. It is empty for any other control.|
||`AllowedEffects`|What a drop can do: 3 (`fmDropEffectCopyOrMove`), unless the handler changes it.|
||`Cancel`|True starts no drag. The control raises no DragEnd, and the press can still be a click.|
|DragEnd|`Effect`|What the drop did: 1 for a copy, 2 for a move, and 0 where nothing took the drag.|

Each DragStart that is not cancelled has one DragEnd, whether the user drops the control, presses Esc or drops it where nothing takes it. A form that unloads during its own drag raises it too, with an `Effect` of 0. So does a form that a DragStart handler hides, disables or unloads: that drag does not start. No control raises a MouseUp or a Click for that press, also where the user presses Esc and then releases the button.

RDForms removes nothing after a move: the DragEnd handler does, where `Effect` is `fmDropEffectMove`. Another program is given the text of `Data` in the text format. The system draws the pointer, and a control's `DragIcon` is kept and not shown.

## Lists

A ListBox whose `DragMode` is Automatic is dragged by its selected items. `Data` holds their texts, one per line, from the top of the list. A FileListBox gives its files' names, and a DirListBox its folder's name as it shows it, without the path.

|The left button|On a list whose `DragMode` is Automatic|
|---|---|
|Pressed on an item that is not selected|Selects as on any [ListBox](lists.md#listbox). A drag with Shift held takes the whole range.|
|Pressed on a selected item|Leaves the selection as it is, so that a drag takes every selected item, with Ctrl or Shift held too.|
|Released after that press, with no drag|Does what the press does on any ListBox: an Extended list selects the item alone, a Multiple one clears it. Changed, SelectionChanged and Click are raised as often as on any ListBox.|
|Moved while held|Drags the items. The selection does not follow the pointer.|
|Pressed below the items|Drags nothing.|

`IndexAt(X, Y)` of a ListBox, a FileListBox, a TabStrip or a MultiPage is the index of the item or the tab at a point, a Long from 0, or -1 where there is none. `X` and `Y` are those of the control's MouseMove, DragOver and DragDrop. A ComboBox, a DataGrid, a DirListBox and a TreeView have no `IndexAt`: a call is error 438.

With this code, the user reorders a list by dragging one of its items, and `IndexAt` says where the item goes:

```vb
Private Sub Form_Load()
    lstTasks.DragMode = vbAutomatic
    lstTasks.AllowDrop = True
End Sub

Private Sub lstTasks_DragDrop(Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, _
                              Effect As RDForms.fmDropEffect, Shift As Integer)
    Dim target As Long
    If Not Source Is lstTasks Then Exit Sub
    target = lstTasks.IndexAt(X, Y)
    If target < 0 Then target = lstTasks.ItemCount - 1
    lstTasks.RemoveItem lstTasks.SelectedIndex
    lstTasks.AddItem Data.GetText, target
End Sub
```

The item that the code adds is a new one: it does not have the value, the icon or the selection of the item removed.

## AllowDrop

A form, a UserControl, a page of a MultiPage and every control that is drawn and can be clicked have an `AllowDrop`, False by default, and a `DragMode`, a `DragIcon`, a `StartDrag` and the events. A Timer, a menu item, a Line, a Shape, an ImageList and a CommonDialog have none of them, and neither does an MDI form. A placed UserControl has no `AllowDrop`, and its `DragMode` and `DragIcon` do nothing: the UserControl's code sets the UserControl's own `AllowDrop` and `DragMode`, and each control inside it has its own.

|Under the pointer|Raises the events|
|---|---|
|A control whose `AllowDrop` is True|The control, and nothing that holds it.|
|A control whose `AllowDrop` is False|The nearest of its containers whose `AllowDrop` is True: its Frame, its PictureBox, its page, then the form.|
|A disabled control|Its container, as for the mouse.|
|Nothing whose `AllowDrop` is True|None. The pointer shows that nothing can be dropped there.|

## The events of a drop

```vb
Private Sub Text1_DragOver(Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, _
                           DragState As RDForms.fmDragState, Effect As RDForms.fmDropEffect, Shift As Integer)
Private Sub Text1_DragDrop(Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, _
                           Effect As RDForms.fmDropEffect, Shift As Integer)
```

|Argument|Value|
|---|---|
|`Source`|The control dragged, or `Nothing` where the drag comes from another program.|
|`Data`|An [`RDForms.DataObject`](index.md#dataobject), the same one for the whole drag: the one the control's DragStart filled, or the text and the files' paths another program drags.|
|`X`, `Y`|The pointer's place on the control, as its MouseMove gives it.|
|`DragState`|0 (`fmDragStateEnter`) as the drag enters the control, 2 (`fmDragStateOver`) as it moves over it, and 1 (`fmDragStateLeave`) as it leaves.|
|`Effect`|What a drop does. See [Effect](#effect).|
|`Shift`|The keys held: 1 for Shift, 2 for Ctrl and 4 for Alt, added up.|

DragOver is raised where the pointer moved to another pixel or `Shift` changed. A drop ends the drag: the control raises its DragDrop, and no DragOver with a `DragState` of 1. While the handler of a DragOver runs, a `MsgBox` in it for example, no other DragOver is raised, and a drop still raises DragDrop.

## Effect

|Constant|Value|A drop|
|---|---|---|
|`fmDropEffectNone`|0|Is refused.|
|`fmDropEffectCopy`|1|Copies the data.|
|`fmDropEffectMove`|2|Moves the data: where the drag comes from deletes its own.|
|`fmDropEffectCopyOrMove`|3|Is the one `Effect` arrived with.|

`Effect` arrives filled in, except in a DragOver with a `DragState` of 1, where it is 0. A drag inside the program is a move, or a copy while Ctrl is held, and a drag from another program is a copy. Where the source allows only one of the two, it is that one. A form that handles DragDrop alone takes the drop. A DragOver handler that sets `Effect` to None refuses the drop there, and so does one that sets an effect the source does not allow: DragDrop is not raised.

In DragDrop, `Effect` is what the last DragOver left. The one the DragDrop handler leaves is the `Effect` of the control's DragEnd, or what the other program is told, so a handler that could not use the data sets it to None.

```vb
Private Sub Text1_DragOver(Source As RDForms.Control, Data As RDForms.DataObject, X As Single, Y As Single, _
                           DragState As RDForms.fmDragState, Effect As RDForms.fmDropEffect, Shift As Integer)
    If Data.Files.Count <> 1 Then Effect = fmDropEffectNone
End Sub
```

## The data

For a drag from another program, `Data` holds a copy of the text, in the text format, and in `Files` the full path of each file and folder. RDForms opens none of them. A program can keep `Data` after the drop, in a module's variable for example. An item with no file on the disk, such as an attachment dragged from a mail program, has no path and is absent from `Files`.

The other program waits while a handler runs. A handler with a long loop or a `MsgBox` keeps it waiting: a DragDrop handler can keep `Data`, and a Timer do the work after it.

## Old events

|Legacy|RDForms|
|---|---|
|MSForms' BeforeDragOver and BeforeDropOrPaste|DragOver and DragDrop, with other arguments. RDForms has no event for a paste.|
|`Cancel = True` in BeforeDragOver or BeforeDropOrPaste|Nothing: RDForms always does what `Effect` says.|
|VB6's DragOver and DragDrop|The same names, with other arguments. VB6 raises them for the program's own drags alone, where `Source` is never `Nothing`.|
|VB6's `Drag`, with no argument or with `vbBeginDrag`|The control's `StartDrag`. Only the user ends a drag: `vbCancel` and `vbEndDrag` have no equivalent.|
|VB6's `DragMode`|`DragMode`. Where it is Automatic, a press without a move is a click, which VB6 does not raise.|
|MSForms' `StartDrag` of a DataObject|The control's `StartDrag`, and a DragStart handler that fills `Data`.|
|VB6's OLE events|DragStart, DragOver, DragDrop and DragEnd.|
|The `Index` of MSForms' BeforeDragOver and BeforeDropOrPaste, on a TabStrip and a MultiPage|`IndexAt(X, Y)`.|

`rdc port` rewrites the handlers of MSForms' BeforeDragOver and BeforeDropOrPaste and of VB6's DragOver and DragDrop, and calls of VB6's `Drag`. It sets the control's `AllowDrop`, and warns about what it leaves as it is. It does not rewrite VB6's OLE events yet.

A VB6 form that is not ported raises none of these events, and the `DragMode` in its file does nothing.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)
