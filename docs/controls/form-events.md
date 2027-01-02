# Form events

A [`RDFormsFormWindow`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml) raises its root's own events to the window's sink, in the order VB6 raises them (measured with VB6).

Initialize, Load and Terminate are the program's: the window raises none of them. A program raises Initialize and Load before it shows the window.

## Showing and resizing

|Situation|Raised|
|---|---|
|The window is shown for the first time|Resize, inside `Show`, then Activate. It is raised whatever the size, even one a Resize was raised for before the window was shown.|
|The root's `Width` or `Height` changes|One Resize for each change, inside the assignment; one for a `Move` that sets both. A size the root already has raises nothing.|
|The user resizes the window, or on Windows snaps it|The root's `Width` and `Height` take the size of the inside, in whole pixels, and one Resize is raised for both. The form's code reads the whole window's.|
|The window is minimised, maximised or restored, by the user or by an assignment to `WindowState`|One Resize. In its handler, `WindowState` is the new state, and the size the new one. In a minimised form, `ScaleWidth` and `ScaleHeight` are 0, or keep their values in a scale of the program's own. An assignment to a shown form raises it before it returns, except on Linux.|
|`WindowState` is assigned the state the form has|Nothing.|
|The window is shown again after `Hide`|No Resize, unless `WindowState` was assigned another state meanwhile.|

The root raises Resize for a change of size whether its window is shown, hidden, or not shown yet (a form that is loaded and not shown), as in VB6. With `AutoRedraw` False, Paint follows Resize as the window is shown and as its client area grows: see [Drawing](drawing.md).

> [!NOTE]
> **Not implemented.** On Linux, a window the user resizes or snaps leaves the root's `Width` and `Height` as they are and raises no Resize.

### The order of the layout and Resize

On a form in the format [2026.1](../format/index.md#20261), a new size does this, in order:

1. Every control is put in its final place, as its [`Anchor`, its `Dock` or its panel](layout.md) says.
2. The form raises its Resize, once. Its handler reads final places, and nothing moves afterwards to undo what it does.
3. Each PictureBox whose size changed raises its own Resize, once, in the document's order, whatever container it is in.

|Also|Resize|
|---|---|
|The form is shown for the first time|The form's, then that of each docked PictureBox, the top and bottom ones first, although no size changes.|
|Code sizes a docked PictureBox|Each other PictureBox whose size that changes, then its own.|
|The form is minimised|The form's alone.|

On any other form, a VB6 form included, the form's Resize comes before its [aligned boxes](containers.md#an-aligned-picturebox) move, as in VB6. This handler puts a button, 32 high, above a StatusBar, 24 high, in a form that goes from 320 to 400 high:

```vb
Private Sub Form_Resize()
    cmdOK.Top = StatusBar1.Top - cmdOK.Height - 8
End Sub
```

In 2026.1, `StatusBar1.Top` is already 376, and the button goes to 336. On a VB6 form, in pixels, it is still 296, and the button goes to 256.

## Activation

|Situation|Raised|
|---|---|
|The window is shown for the first time|Activate, then GotFocus on the first control of the tab order that can take the focus.|
|Another of the program's form windows becomes active|On the form that was active, LostFocus on its focused control, then Deactivate; then, on the new one, Activate, then GotFocus on its control.|
|The window is shown again after `Hide`, and no other of the program's form windows became active meanwhile|Activate alone, at each `Show`, as MS-VBA raises it. VB6 raises nothing here for a program's only visible form.|
|Another application, or another program's form window in the same process, takes the activation and gives it back|Nothing. Each program has its own active form.|
|A window whose root is disabled is shown|No Activate: it is shown without being activated. Once the root is enabled, the window raises it as it is activated.|
|The window is shown minimised|Activate. The GotFocus is raised when the window is restored, after its Resize.|
|The active form is minimised, then restored, and no other of the program's form windows becomes active meanwhile|No LostFocus and no GotFocus.|

Each form keeps the control that last had the focus on it: that control takes the focus again, with a GotFocus, when the form is activated again. A form with no control that can take the focus raises its own GotFocus after its Activate, and its own LostFocus before its Deactivate. That LostFocus was not measured with VB6: its place before the Deactivate is RDForms' own.

## Leaving a control

As the focus moves from a control of the active form to another of its controls, by the keyboard, the mouse or `SetFocus`, the control it leaves raises these events in order:

1. Validate, where the control that takes the focus has `CausesValidation` True, the default. It is raised whether or not the value changed, so that a required field can refuse an empty value. Then each Frame the focus leaves raises its own Validate, the innermost first: see [Frames](#frames).
2. Validated, where the control's value changed since it took the focus: see [Validated](#validated).
3. LostFocus, then the other control's GotFocus.

A handler that sets `Cancel` to True, in Validate, keeps the focus on the control: nothing else is raised after it, and the next move asks again. A Validate, Validated or LostFocus handler that calls `SetFocus` sends the move to that control, and the one it was going to is never entered. A handler that also cancels keeps the focus where it is. Each event is raised once for a move, and the `SetFocus` that began the move gets no error. A handler that closes the form ends the move, and nothing more is raised.

The order is RDForms' own: Excel's MSForms raises BeforeUpdate, AfterUpdate and Exit, and RDForms has Validate and Validated in their place, as WinForms has Validating and Validated.

### Validated

Validated says that a value that changed while its control had the focus has been accepted: the control's Validate allowed the move, or was not asked. A TextBox or a ComboBox raises it as the focus leaves, a CheckBox or a list as the focus leaves it too: there is one moment for every control, and the value is read as the user left it. A value set while the control has no focus raises none, such as a TextBox a form fills in its Load.

`Modified` is True while the control's value has changed since it took the focus, and it is False again once Validated has been raised. It is read-only.

### Changed

Every control with a value raises Changed when its value has changed, and the control's properties show it, whatever changed it: the user, the program, a handler, or the group of an OptionButton. A list's value is its selection. A scroll bar's Changed comes at the thumb's release, after a drag's Scroll events. It is raised once per change, and not where a value is set to the one it has. It has no `Cancel`: Validate is where a form refuses a value. A CheckBox, an OptionButton, a ToggleButton, a ComboBox, a DataGrid and a MultiPage raise no Click: Changed tells of a change by the user's click and by code alike. A ListBox and a FileListBox raise Click as well, on every click on an item, the selected one included, after the Changed and SelectionChanged that the click causes: a click on the selected item raises Click alone.

A ListBox, a ComboBox, a DataGrid and a MultiPage also raise SelectionChanged, after the Changed, when their selected item, row or page changes. A ComboBox raises it too where a text typed or set from code leaves no item selected. A CheckBox, an OptionButton and a ToggleButton raise Changed only. A Label raises Changed as its `Caption` changes, and a PictureBox as its `Picture` changes.

A VB6 form that is not ported hears the events VB6 raises, under VB6's names, from the same controls, and no other:

- A choice is a Click alone: an item of a ListBox or a ComboBox, by the user or by `SelectedIndex`, a CheckBox's `Value`, an OptionButton selected. A press dragged over a list's items is one Click, at the release.
- Change is raised for a TextBox's text, for a ComboBox's text typed or set by `Value` or `SelText`, which leave `SelectedIndex` at -1, where its style has an edit box, and for a scroll bar's `Value`, a DriveListBox's `Drive`, a DirListBox's `Path`, a Label's `Caption` and a PictureBox's `Picture`.
- A CheckBox, an OptionButton and a ListBox raise no Change, as in VB6: a `Check1_Change` sub never runs.
- `RemoveItem` and `Clear` on a ListBox or a ComboBox raise nothing, even where the selected item goes.
- Validated and SelectionChanged, which VB6's controls do not have, are not raised, nor a Frame's GotFocus and Validate, a CommandButton's Validate or a form's ViewScroll.

### SetFocus

The control that has the focus raises its Validate in the call, and the focus moves after the call returns. Where a handler cancels, `SetFocus` is error -2147467259, "Unspecified error", and the focus stays on the control. A second `SetFocus` before the focus has moved finishes the first move, then starts its own, as Excel's does: the control in between takes the focus, raises its Validate and loses the focus.

A form's [`ValidateControls`](methods.md#validatecontrols) raises the same Validate and Validated with the focus staying where it is.

### Frames

A Frame raises GotFocus as the focus enters it, then the inner control raises its own. As the focus leaves it for a control outside, the field is asked Validate first, then each Frame it is in, the innermost first. `ActiveControl` is the field the focus is in, not the Frame. A move between two controls of the same Frame raises the controls' events only. Where the Frame checks its fields together, its Validate is the place for it:

```vb
Private Sub txtZip_Validate(Cancel As Boolean)
    If Len(txtZip.Value) = 0 Then Cancel = True
End Sub

Private Sub fraDates_Validate(Cancel As Boolean)
    If CDate(txtEnd.Value) < CDate(txtStart.Value) Then Cancel = True
End Sub
```

> [!NOTE]
> **Not implemented.** BeforeDragOver, BeforeDropOrPaste and Error are declared on the controls and containers MSForms gives them, with `RDForms.DataObject` and `RDForms.ReturnEffect` arguments, and never raised. A MultiPage's three take the page's `Index` first.

## Unloading

|Situation|Raised|
|---|---|
|The user clicks the close box|QueryUnload with an `UnloadMode` of 0, then Unload.|
|[`Unload`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml) is called, as VB's `Unload` statement|QueryUnload with an `UnloadMode` of 1, then Unload. It returns whether the form unloaded.|
|`Close` is called, as VB's `End` closes a form|Nothing.|
|`Unload` is called from the root's own QueryUnload or Unload|Nothing: it returns False and the unload goes on.|

A handler that sets `Cancel` to a value other than 0, in QueryUnload or in Unload, keeps the window open. A window closed for its owner closing raises them with an `UnloadMode` of 5, and one closed as Windows ends its session with 2.

A host whose program raises QueryUnload and Unload itself sets the window's `UnloadRequestHandler`. The user's close then raises nothing and leaves the window open: the handler gets the `UnloadMode`, and the host closes the window with `Close` once the program has unloaded the form.

## Click

|RDForms control|Click|Why|
|---|---|---|
|Form, CommandButton, Menu|Yes|Activating it does a thing.|
|Label, Image, Frame, PictureBox|Yes|A Caption or a Picture is not a value that the user sets.|
|TextBox|Yes|On the release of a press on the box, after MouseUp, but not for the right button.|
|ListBox, FileListBox, DirListBox|Yes|The user clicks an item of the list.|
|DriveListBox, ComboBox|No|A choice raises Changed, and a ComboBox's SelectionChanged.|
|CheckBox, OptionButton, ToggleButton|No|A choice raises Changed.|
|MultiPage, DataGrid|No|A choice raises Changed and SelectionChanged.|
|ScrollBar, SpinButton, ProgressBar|No|A new value raises Changed.|
|TreeView, StatusBar|No|A click on an item raises ItemClick.|
|Page, Data, Timer, ImageList, CommonDialog, Shape, Line|No|Nothing to click, or no such event in VB6 or Microsoft Forms.|

A VB6 form that is not ported hears the Click that VB6 raises, from a CheckBox, an OptionButton or a ComboBox too: see [Changed](#changed).

## Mouse

A press on none of the form's controls is the root's.

- It raises MouseDown, MouseMove and MouseUp. `X` and `Y` are in the root's scale: its `ScaleMode`, from its `ScaleLeft` and `ScaleTop`.
- Click comes after MouseUp, for the right and middle buttons too, where the release is over the form again, wherever the press was.
- A release over a control, or outside the window, raises the root's MouseUp and no Click.
- A double click's second press raises DblClick in place of its MouseDown, and its release raises MouseUp and no Click.

## Keyboard

|Focus|Raised on the root|
|---|---|
|On none of the form's controls|KeyDown, KeyPress and KeyUp, for every key.|
|On a control, with the root's `KeyPreview` False|Nothing.|
|On a control, with the root's `KeyPreview` True|Each key event, before the control's.|

With `KeyPreview` True, the root's handlers decide what the control raises:

- A `KeyCode` the root's KeyDown sets to 0 raises no KeyDown on the control, and the key still does what it does, except on a scroll bar, which it does not move. Another code is not passed on: the control's KeyDown has the key's own code.
- The control's KeyPress has the `KeyAscii` the root's KeyPress left, and 0 raises none and types nothing.
- The control's KeyUp has the key's own code.

The root's KeyPress follows the TextBox's rules: a character raises it with its code (see [A control's key events](#a-controls-key-events)), Backspace is 8 and Ctrl+A is 1.

## A control's key events

The TextBox, CommandButton, CheckBox, OptionButton, ListBox, ComboBox and ScrollBar raise their own KeyDown, KeyPress and KeyUp, in the order measured with VB6: KeyDown, KeyPress for a key that types a character, then what the key does, then KeyUp. With `KeyPreview` True, each of the root's events comes just before the control's.

|Key|Raised|
|---|---|
|Space on a CommandButton|KeyDown, KeyPress 32 and KeyUp, then Click.|
|Space on a CheckBox|KeyDown, KeyPress 32 and KeyUp, with the Changed in the key.|
|Space on the selected OptionButton|KeyDown, KeyPress 32 and KeyUp, and no Click.|
|An arrow on a CommandButton, a CheckBox or an OptionButton|No key event, not even the root's: the focus moves. The control that takes the focus raises its KeyUp alone, except a CommandButton, a CheckBox or an OptionButton, which raises none.|
|An arrow in a ListBox or a ComboBox|KeyDown, the Changed of the selection, then KeyUp.|
|A character in a ListBox or a ComboBox|KeyDown, KeyPress, the Changed of the selection or of the text, then KeyUp.|
|An arrow, Page Up, Page Down, Home or End on a scroll bar|KeyDown, the Changed where the value moves, then KeyUp.|
|Tab or Shift+Tab|KeyDown 9, then the focus moves, and the control that has it then raises KeyUp 9. No KeyPress. Where the KeyDown handler moves the focus itself, with `SetFocus`, Tab moves it no further.|
|Enter or Esc that no button takes|KeyDown, KeyPress 13 or 27, then KeyUp. Enter on a CheckBox or an OptionButton changes no `Value`.|
|Ctrl+Enter|KeyDown, KeyPress 10, then KeyUp. No button takes it.|

A control's KeyPress follows the TextBox's rules: a `KeyAscii` of 0 types nothing, and another code is taken in place of the character. The code is the one `AscW` gives: 233 for `é`, 8364 for `€`, and a negative number for a character past U+7FFF. A character of two UTF-16 code units, such as an emoji, raises no KeyPress.

A `KeyCode` the control's own KeyDown sets to 0 stops the key: it does nothing and raises no KeyPress, and KeyUp is still raised. A character typed with AltGr, such as `@` on a French keyboard, raises no KeyDown for its key. A [menu shortcut](menus.md) is chosen before the control's KeyDown. For the root's KeyDown, see [Keyboard](#keyboard).

A PictureBox raises its own key events too, by rules that are RDForms' own: see [PictureBox](containers.md#picturebox).

### On a VB6 form that isn't ported

Three things are as in VB6 instead:

- Tab and Shift+Tab raise no key event: the focus moves.
- Enter and Esc raise no KeyDown on the control where a default or a cancel button takes them.
- `KeyAscii` is the character's code in the ANSI code page, which `Asc` gives and `Chr$` takes: 233 for `é` and 128 for `€` in Windows-1252. A character that the page only has a similar one for is typed as that one: `ą` is 97 and types `a`. One that it has nothing like raises no KeyPress and is typed as it is.

## Enter and Esc

A form names its default button in `DefaultButtonName` and its cancel button in `CancelButtonName`, such as `DefaultButtonName="cmdSave"`, or `cmdSave(1)` for an element of a control array. Enter clicks the default button and Esc the cancel button from any control of the form, except that a focused CommandButton takes Enter itself and a ComboBox's open list keeps both keys.

- An empty name, which a form has unless it sets one, means no button.
- A name that no button of the form has is reported as the document is read, and no button is clicked. A program that assigns one gets error 380, and the name stays.
- A UserControl whose `DefaultCancel` is True can be named.
- A program that renames a button it added with `Controls.Add` renames it in these properties too.

A form in the former format can say it on its buttons instead: where it sets no `DefaultButtonName`, it reads the name of the first CommandButton whose `Default` is True, and `CancelButtonName` the one whose `Cancel` is True. A VB6 form that is not ported has `Default` and `Cancel` only. As in VB6, one button at a time has each of them: code that sets one to True on a button makes it False on the button that had it, and one button can have both. A form in the format 2026.1 has neither: `Default="True"` is an unknown attribute there.

> [!NOTE]
> **Not implemented.** Enter and Esc raise nothing on a placed UserControl that is named.

|Key|Raised|
|---|---|
|Enter, with a default button|KeyDown 13 on the control that has the focus, then the default button's Click. No KeyPress and no KeyUp.|
|Esc, with a cancel button|KeyDown 27 on the control that has the focus, a CommandButton included, then the cancel button's Click. No KeyPress and no KeyUp.|
|The same, where that KeyDown sets `KeyCode` to 0|KeyDown, then KeyUp as the key goes up. No button is clicked.|
|Enter on a focused CommandButton|Its own Click, and no key event, whether or not the form has a default button.|
|Enter or Esc in a ComboBox's open list|KeyDown and KeyPress on the combo, and the list closes. No button is clicked. The KeyUp is raised only where the form has no default button, for Enter, or no cancel button, for Esc.|
|Enter or Esc on a form with no controls|The root's KeyDown, KeyPress 13 or 27, and KeyUp.|

In the first four cases, the root raises no key event, with `KeyPreview` True too.

To move to the next box on Enter in a form that has a default button, set `KeyCode` to 0 in the box's KeyDown:

```vb
Private Sub Text1_KeyDown(KeyCode As Integer, Shift As Integer)
    If KeyCode = vbKeyReturn Then
        KeyCode = 0
        Text2.SetFocus
    End If
End Sub
```

Where a VB6 form's file has `Default` or `Cancel` True on two buttons, the later one in the file has it, as in VB6. Where a form file in the former format does, the first one takes the key. A default or cancel button that is hidden or disabled takes no key, as in VB6: Enter and Esc go to the focused control as other keys do.

What a character typed in a ListBox selects is on the [Lists](lists.md) page.

## Converting from MSForms

The handlers of an MSForms form and its controls take these names and parameters in RDForms (see [Converting from MSForms](index.md#converting-from-msforms)):

|MSForms|RDForms|
|---|---|
|`UserForm_Initialize`, `UserForm_Activate` and the form's other handlers|`Form_Initialize`, `Form_Activate`, and so on.|
|`UserForm_QueryClose(Cancel As Integer, CloseMode As Integer)`|`Form_QueryUnload`, its parameters as declared.|
|`Enter()`|`GotFocus()`.|
|`Exit(ByVal Cancel As MSForms.ReturnBoolean)`|`Validate(Cancel As Boolean)`. Validate is raised only where the control that takes the focus has `CausesValidation` True: RDC40008 marks each Exit handler ported.|
|`Change()` of a TextBox, a ListBox, a ComboBox, a CheckBox, an OptionButton, a ToggleButton, a scroll bar, a SpinButton, a MultiPage or a TabStrip|`Changed()`: one for each change of the value, from the user or from code. A ComboBox's and a ListBox's raise it for a pick too.|
|`Click()` of a CheckBox or a ToggleButton|`Changed()`, which comes once for each change of the value, as Click does.|
|`Click()` of an OptionButton|`Changed()`, where `Value` is True: the button that the selection clears raises Change and no Click.|
|`Click()` of a ListBox or a ComboBox|`SelectionChanged()`, where `SelectedIndex` is not -1: a `SelectedIndex` of -1 raises Change and no Click. A ListBox whose `MultiSelect` is not None raises no Click in Excel, so its handler never ran. The map marks the row (`EventPort.NeverRaisedWhen`) so that a handler of it is not run for `SelectionChanged`.|
|`BeforeUpdate(ByVal Cancel As MSForms.ReturnBoolean)`|`Validate(Cancel As Boolean)`, where `Modified` is True.|
|`AfterUpdate()` of a TextBox or a ComboBox|`Validated()`: it comes as the focus leaves, after a change that `Validate` allowed.|
|`AfterUpdate()` of another control|`Changed()`, which comes right after the change.|
|`Click(Index As Long)` of a MultiPage or a TabStrip|Not ported: `Changed` and `SelectionChanged` have no `Index`.|
|Several of these handlers of one control that land on one RDForms event|Excel raises Change, Click, BeforeUpdate, AfterUpdate, then Exit. `EventPort.LegacyOrder` is the event's place in that order, 1 to 5, and 0 for any other event. VB6 raises Change, then Click, which are 1 and 2.|
|`DblClick(ByVal Cancel As MSForms.ReturnBoolean)`|`DblClick(Cancel As Boolean)`.|
|`KeyPress(ByVal KeyAscii As MSForms.ReturnInteger)`, and KeyDown's and KeyUp's `KeyCode`|`KeyAscii As Integer`, `KeyCode As Integer`.|
|MouseDown, MouseMove and MouseUp, `X` and `Y` in points|The same, `X` and `Y` in pixels (0.75 point each), and a form's own in its scale.|
|BeforeDragOver, BeforeDropOrPaste and Error|The same, with `RDForms.DataObject`, `RDForms.ReturnEffect`, `RDForms.fmDragState` and `RDForms.fmAction`, and ByRef values for the Return* wrappers.|

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
