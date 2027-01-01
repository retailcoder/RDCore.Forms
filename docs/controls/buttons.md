# Buttons

CommandButton, CheckBox, OptionButton and ToggleButton. Each draws its `Caption` with its access key: a single `&` marks the character after it, and `&&` shows one `&`.

The behaviour of the CommandButton, the CheckBox and the OptionButton was measured with VB6. VB6 has no ToggleButton, which comes from MSForms: see [ToggleButton](#togglebutton).

## CommandButton

[`RDFormsCommandButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsCommandButton.yml)

- Click comes before MouseUp.
- An arrow key moves the focus to the previous or next control in its container, and raises no key event.
- Space raises KeyDown, KeyPress and KeyUp, then Click: see [A control's key events](form-events.md#a-controls-key-events).
- Enter on the button raises its Click and no key event.
- The form's `DefaultButtonName` names the button Enter clicks, and its `CancelButtonName` the button Esc clicks, from any control of the form: see [Enter and Esc](form-events.md#enter-and-esc). A form file in the former format can say the same with `Default` True and `Cancel` True on the buttons. Code that names the class of a CommandButton sets the form's two names.
- The button Enter clicks has the default look: the default button while no CommandButton has the focus, and the focused CommandButton otherwise.
- `Value` True from code raises Click before the statement returns, with no focus or mouse event, even where the button is disabled or hidden, or its form is disabled, hidden, or loaded and never shown. Click reads `Value` True, and it is False again after. `Value` False does nothing. Setting `Value` True in Click raises Click again, inside the first.

These are RDForms' own, not measured with VB6:

- The look is a border two pixels wide in the system's `Highlight` colour, set on the button itself, so a style does not override it.
- The button with the look has the `:default` pseudo-class, which a host's style can select.
- A default button that is hidden or disabled takes no Enter, so it has no look.

A Standard CommandButton does not paint its `BackColor`: its face is the system's `ButtonFace` colour, pressed or not, in the palette of the form's theme variant (see [Theme](index.md#theme)). See [ButtonStyle Graphical](#buttonstyle-graphical) for its `Picture`.

VB6's CommandButton has none of these members, which come from MSForms. By default, the button looks and behaves as VB6's does. See also [The caption's room](#the-captions-room).

|Member|Behaviour|
|---|---|
|`ForeColor`|The caption's colour, the system's `ButtonText` by default.|
|`BackStyle` Transparent|The button paints no face, so what is behind it shows. Opaque is the default.|
|`TakeFocusOnClick` False|A click raises the button's Click and leaves the focus where it is, so the control that has the focus raises no Validate or LostFocus. The Tab key and `SetFocus` still move the focus to the button. True is the default.|
|`Locked`|No effect: a CommandButton has no value for the user to change.|

## CheckBox

[`RDFormsCheckBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsCheckBox.yml)

|Case|Behaviour|
|---|---|
|`Value`|True, False, or Null for a grayed box. It is the default member, so `If Check1 = True` reads it. A Visual Basic 6.0 form that is not ported keeps VB6's 0, 1 and 2.|
|A click|Clears a checked or grayed box, and checks a cleared one.|
|`Value` from code|Shows in the box.|
|Changed|Raised when `Value` changes, by a click or by code, and only then. It comes before MouseUp. There is no Click: a VB6 form that is not ported hears a Click, and no Change.|
|An arrow key|Moves the focus to the previous or next control in its container, and changes no `Value`.|
|The pointer|The whole rectangle takes it, whatever part of it the theme draws.|
|`CheckAlign`|Places the box: see [CheckAlign](#checkalign).|
|`Locked` True|A click leaves `Value` as it is, and raises no Changed. The mouse and key events are raised.|
|`BackStyle` Transparent|Paints no `BackColor`, which a Standard CheckBox paints in its box only, and a Graphical one on its whole face. Opaque is the default.|
|`Alignment`, `AutoSize`, `WordWrap`|See [The caption's room](#the-captions-room).|

## OptionButton

[`RDFormsOptionButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsOptionButton.yml)

The option buttons in one container with the same `GroupName` are a group: selecting one clears the others. The ones with no `GroupName`, the default, are a group too. The same name in two containers is two groups. Names compare without regard to case, and a program can set one while the form is open: the button then belongs to its new group, and no `Value` changes. MSForms' `GroupName` ports to it. VB6 has none.

|Case|Behaviour|
|---|---|
|`Value` set to False from code on the selected button|The group is left with none selected.|
|Changed|Raised as a button becomes selected or cleared: by a click, by the focus, or by code. Selecting the selected one again raises nothing. There is no Click: a VB6 form that is not ported hears a Click as a button becomes selected, and nothing as one is cleared.|
|The focus, by the keyboard or from code|Selects the button before its GotFocus. Its Changed comes after the GotFocus.|
|Tab|A group is one tab stop: its selected button, or each button where none is selected.|
|An arrow key|Moves the focus to the previous or next control in its container, and selects a button it lands on.|
|A double click|The second press raises MouseDown, then DblClick.|
|The pointer|The whole rectangle takes it, whatever part of it the theme draws.|
|`CheckAlign`|Places the circle: see [CheckAlign](#checkalign).|
|`Locked` True|Neither a click nor the focus selects the button. The mouse and key events are raised. Selecting another button of the group still clears it.|
|`BackStyle` Transparent|Paints no background. Opaque is the default.|
|`Alignment`, `AutoSize`, `WordWrap`|See [The caption's room](#the-captions-room).|

## ToggleButton

[`RDFormsToggleButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsToggleButton.yml)

A push button that stays down once clicked. Its `Value` is True while it is down, False while it is up, and Null where it is neither; a Null button is drawn up.

|Case|Behaviour|
|---|---|
|A click|Puts an up button down, and a down one up. With `TripleState` True, a click on a down button makes it Null, and a click on a Null one puts it up.|
|`Value` from code|Shows in the button. Null comes only from code or the form's file where `TripleState` is False.|
|Changed|Raised when `Value` changes, by a click or by code, and only then. It comes before MouseUp. There is no Click: a VB6 form that is not ported hears a Click, and no Change.|
|`Locked` True|A click leaves `Value` as it is, and raises no Changed.|
|A double click|The second press raises MouseDown, then DblClick.|
|An arrow key|Moves the focus to the previous or next control in its container.|
|Space|Raises KeyDown, KeyPress and KeyUp, then clicks the button.|
|`Alignment`, `AutoSize`, `WordWrap`|See [The caption's room](#the-captions-room).|
|`BackStyle` Transparent|Paints no background, whatever `BackColor` says. While the button is down, the theme's colour shows.|

Its behaviour is RDForms' own, not measured with MSForms.

### Picture

A ToggleButton with a `Picture` draws it with its caption as an MSForms ToggleButton does, measured in Excel:

- The picture and the caption make one block, centred inside the button, 4 pixels from its edge. `PicturePosition` places the picture as it places a Label's (see [A Label's picture](text.md#picture)), one pixel from the caption, and is AboveCenter by default.
- The caption takes 4 pixels more across and down than its text: the text is at the left of that room, 2 pixels from its top. An empty caption takes its room too, so a picture beside it is off the centre.
- A picture larger than the inside of the button is shrunk to it, across and down separately.
- The colour of a bitmap's lower-left pixel is transparent.
- While the button is down, the picture and the caption are drawn one pixel right and down. RDForms' own, not measured: the same while a press holds it.
- A ToggleButton with no `Picture` shows its caption alone, centred.

## The caption's room

These members come from MSForms. Their effect is RDForms' own, not measured with MSForms.

|Member|Default|Behaviour|
|---|---|---|
|`WordWrap`|True on a ToggleButton, False on the others|True: a line of the caption wider than its room wraps. False: each line stays whole.|
|`Alignment`|Center on a CommandButton and a ToggleButton, LeftJustify on the others|The side of its room the caption is on. In a ToggleButton that shows a picture, the picture and the caption stay a centred block, and `Alignment` only aligns the caption's lines with each other. A Graphical CommandButton, CheckBox or OptionButton centres its caption under its picture.|
|`AutoSize`|False|True: the control takes the size of its caption, with its box, its circle or its picture. Where `WordWrap` is True, it keeps its `Width` and only its `Height` changes.|

An AutoSize control is fitted as a program sets its `AutoSize`, `Caption`, `Font`, `WordWrap`, `Picture` or `PicturePosition`. Its `Left` and `Top` stay. It keeps the size its form's file gives it until then, and a size a program gives it afterwards. On a form in the format 2026.1, a `Width` or a `Height` that the document doesn't write is fitted as the form loads, unless its `Anchor` or its `Dock` gives it. Where they give the `Width` and `WordWrap` is True, a `Height` that isn't written follows each change of the `Width`, until a program sets it.

## CheckAlign

A CheckBox and an OptionButton have a `CheckAlign` (VB6's `Alignment`), which a program can set at any time.

|CheckAlign|Look|
|---|---|
|0, the default|The box, or the circle, on the left of the caption.|
|1|The box, or the circle, at the control's right edge, with the caption on its left.|

A click anywhere on the control, the caption included, works on either side. A Graphical control has no box and ignores `CheckAlign`.

## ButtonStyle Graphical

A CommandButton, a CheckBox and an OptionButton have a `ButtonStyle` (VB6's `Style`): Standard, the default, or Graphical. It is set at design time; RDForms reads it as the control is made and ignores a later change.

|ButtonStyle|Look|
|---|---|
|Standard|The control shows its caption only. Its `Picture` is not drawn.|
|Graphical|A push button, in its `BackColor`. The caption is at the bottom and the `Picture` is centred above it, or centred in the button where there is no caption. A CheckBox or an OptionButton keeps its behaviour, and is drawn as a push button.|

A Graphical button is down while it is pressed, and a Graphical CheckBox or OptionButton is also down while it is checked or selected. A Null CheckBox is drawn as a cleared one.

|State|Picture|
|---|---|
|Up|`Picture`|
|Down|`DownPicture` where there is one, otherwise `Picture`. The picture and the caption are drawn one pixel right and down.|
|Disabled|`DisabledPicture` where there is one, otherwise `Picture`, greyed. The caption is greyed.|

A picture is drawn at its size in pixels. A greyed `Picture` or caption is drawn at half its opacity, and a disabled button keeps its `BackColor`: this look is RDForms' own, not measured with VB6.

### PicturePosition

A CommandButton's `PicturePosition` is an RD-VBA addition: VB6's CommandButton has none. A Graphical CommandButton whose `PicturePosition` is set, by a program or by the form's file, lays out its picture and its caption as an MSForms CommandButton does, which is the layout of a ToggleButton's [Picture](#picture). Set to its default, 7 (`AboveCenter`), it takes that layout too.

A Graphical CommandButton whose `PicturePosition` is not set keeps VB6's layout, so a VB6 form draws as VB6 does. Its `DownPicture`, its `DisabledPicture` and its [MaskColor](#maskcolor) apply in either layout. A CheckBox and an OptionButton have no `PicturePosition`.

### MaskColor

Where `UseMaskColor` is True, a picture's pixels of the `MaskColor` show the button's face, in its `BackColor`. By default `MaskColor` is silver (`&H00C0C0C0&`) and `UseMaskColor` is False.

|Case|Behaviour|
|---|---|
|A pixel of a colour near the `MaskColor`|Drawn: only the exact colour is left out.|
|A system colour as the `MaskColor`|The colour it stands for is left out.|
|`DownPicture` and `DisabledPicture`|Masked as the `Picture` is.|
|A bitmap, a GIF or a JPEG|Masked.|
|An icon or a cursor|Drawn whole, whatever `UseMaskColor` says.|
|`MaskColor` or `UseMaskColor` set at run time|The button is drawn again with the new value.|

These are RDForms' own, not measured with VB6:

- A PNG, which VB6 does not load, is masked as a bitmap: only its opaque pixels of the `MaskColor` are left out, and a pixel of that colour that is half transparent is blended over the face.
- A `Picture` greyed while the button is disabled keeps its masked pixels out: they show the face.

## Converting from MSForms

The names an MSForms button takes in RDForms (see [Converting from MSForms](index.md#converting-from-msforms)):

|MSForms|RDForms|
|---|---|
|`Accelerator` of a CommandButton, a CheckBox, an OptionButton or a ToggleButton|A `&` before the access key's letter in `Caption`. An assignment of `Accelerator` from code is RDC40001.|
|`Alignment` of a CheckBox or an OptionButton|`CheckAlign`, with VB's values: `fmAlignmentLeft` (0) is 1, and `fmAlignmentRight` (1) is 0. MSForms names the caption's side, `CheckAlign` the box's.|
|`Alignment` of a ToggleButton|None: a ToggleButton has no box.|
|`TextAlign` of a CheckBox, an OptionButton or a ToggleButton|`Alignment`, with VB's values: left 0, right 1, centre 2.|
|`WordWrap` of a CheckBox or an OptionButton|`WordWrap`, which is True where the form's file stores none.|
|`Value`, `Locked`, `Picture` and the other members of the same name|The same. An OptionButton has no `TripleState`, and a CheckBox and an OptionButton have no `PicturePosition`.|
|A CommandButton's `PicturePosition`|Always set: the file's value, or 7 (`AboveCenter`) where the file stores none, so the button keeps MSForms' layout (see [PicturePosition](#pictureposition)).|

> [!NOTE]
> **Not implemented.** A button's BeforeDragOver, BeforeDropOrPaste and Error are declared and never raised.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
