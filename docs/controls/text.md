# Text

Label and TextBox. The behaviour below was measured with VB6.

## Label

[`RDFormsLabel`](../api/RDCore.Forms.Avalonia.Controls.RDFormsLabel.yml) is windowless: it takes no focus, and on a form in a format before 2026.1 it is under every windowed control in its container.

|Property|Behaviour|
|---|---|
|`Caption`, `UseMnemonic`|Where `UseMnemonic` is set, a single `&` marks an access key; otherwise every `&` is drawn.|
|`Alignment`, `WordWrap`|Align the caption. It wraps at the label's width, except where `AutoSize` is set and `WordWrap` is not: that caption stays on one line.|
|`BackStyle`, `BackColor`|Transparent paints no background. While the label is transparent, a running program's `BackColor` assignment is dropped, with no error: the property reads back the colour it had, and making the label opaque shows that colour. A form's file sets it all the same.|
|`BorderStyle`, `Appearance`|A single border is one pixel when Flat, and two pixels otherwise: sunken when ThreeD, or Raised, Etched or Bump, MSForms' other edges.|
|`Picture`, `PicturePosition`|RD-VBA addition: a picture laid out against the caption, as MSForms' Label lays it out. See [Picture](#picture).|

It raises MouseUp before Click, and Click only where the release is over the label again. It raises Changed as its `Caption` changes, and none where the caption is set to the one it has.

A disabled Label, by its own `Enabled` or a container's, draws its caption in the grey text colour, whatever its `ForeColor`. Its background stays. For a disabled container, this is RDForms' own, not measured with VB6.

### AutoSize

A Label whose `AutoSize` is set fits itself to its caption, in its `Font` and inside its border, in whole pixels. It keeps the size its form's file gives it until a program changes one of these:

|Set|Fits the label|
|---|---|
|`Caption`|To another caption, whether or not the form is shown. The same caption again does not.|
|`AutoSize` True|Always, even where it was True.|
|`Font`, `BorderStyle`, `WordWrap`|To another value.|
|`Width`|Where `WordWrap` is set.|
|`Height`, `Alignment`, `UseMnemonic`|Never.|

- Without `WordWrap`, the label is as wide as the caption's `TextWidth` and as high as its `TextHeight`: its longest line, and its lines. An access key's `&` is not counted; with `UseMnemonic` False it is. An empty caption is a space wide and a line high.
- With `WordWrap`, the label keeps its width and grows down to its lines. A word stays on a line where the line through it fits the width, and a line's width counts the spaces after its last word. A line wider than the label, or a word wider than it, widens the label to that line.
- A fit takes `Left`, `Top` and the width to whole pixels. A fit from a `Width` set keeps the width as set where the lines fit it.
- The label keeps its left edge, its right edge where `Alignment` is right, or its centre where it is centred.
- A `Height` set by a program, or a `Width` without `WordWrap`, stays until the next fit.

On a form in the format [2026.1](../format/index.md#20261), a label is also fitted as the form loads:

- A `Width` or a `Height` that the document doesn't write is fitted to the caption.
- Where `WordWrap` is set and the `Anchor` or the `Dock` gives the label its width, its height is that of its lines at that width, whatever `Height` the document writes.
- A height that the `Anchor` or the `Dock` gives stays.

### Picture

A Label's `Picture` and `PicturePosition` are an RD-VBA addition: VB6's Label has neither. They follow MSForms' Label, as measured in Excel.

- The picture and the caption make one block, centred in the label. A block larger than the label starts at its edge.
- `PicturePosition` takes MSForms' values, 0 to 12. The first word places the picture, the second aligns the caption with it. The default is 7, `AboveCenter`.

|`PicturePosition`|Layout|
|---|---|
|0 to 5, `LeftTop` to `RightBottom`|The picture beside the caption, one pixel from it, their tops, centres or bottoms aligned.|
|6 to 11, `AboveLeft` to `BelowRight`|The picture above or below the caption, one pixel from it, their left edges, centres or right edges aligned.|
|12, `Center`|The caption over the picture, both centred.|

- `Alignment` aligns the caption's lines within the block and leaves the block where it is.
- A picture larger than the room it has is shrunk on that axis alone. Beside the caption, its width leaves the caption room; above or below the caption, its height does not, and the caption is clipped.
- The colour of a BMP's lower-left pixel is transparent, so a BMP of one colour draws nothing. A GIF keeps its own transparent colour and is drawn whole otherwise. RDForms also draws a JPEG, a PNG or an icon as it is.
- The space between picture and caption follows RDForms' text measurement, so the caption can be a pixel from where MSForms puts it.

> [!NOTE]
> **Not implemented.** `AutoSize` does not fit a Label to its picture: it fits the caption alone.

## TextBox

[`RDFormsTextBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsTextBox.yml)

|Case|Behaviour|
|---|---|
|`Value`|The box's text, and its default member. Typing sets it, and a change from code shows in the box. A Visual Basic 6.0 form that is not ported keeps VB6's `Text`.|
|Changed|Raised from the component's `Value`, whichever way it changed, and only when it changed.|
|A character typed|A KeyPress first, with its `KeyAscii`. A handler that sets it to 0 cancels the character; one that sets another code types that character instead. Backspace is 8, and Ctrl+A is 1. The codes are those of `AscW`: see [A control's key events](form-events.md#a-controls-key-events).|
|The form's `KeyPreview`|True raises the form's KeyDown, KeyPress and KeyUp before the box's: see [Form events](form-events.md#keyboard).|
|`KeyCode` set to 0 in KeyDown|The key does nothing: see [A control's key events](form-events.md#a-controls-key-events).|
|`Locked`|The text cannot be edited.|
|`Alignment`|Aligns the text left, right or centre.|
|`BorderStyle`|None draws no border.|
|The mouse|MouseUp comes before Click. Each release of a press on the box raises Click, wherever it lands, except a double click's second and a right click's (the right click's is what RDForms does, not measured with VB6). No key and no code raises it: see [Click](form-events.md#click).|
|`MultiLine`|A multi-line box types a new line, CR LF, for Enter and for Ctrl+Enter, after their KeyPress (13 and 10). A single-line box types nothing for either, and shows a CR LF its `Value` holds as it is.|
|`EnterKeyBehavior`|True, the default, is the row above. Where it is False, Enter raises its KeyPress and moves the focus to the next control in the tab order, in a single-line box and in a multi-line one, and Ctrl+Enter still types a multi-line box's new line. A KeyPress handler that sets `KeyAscii` to 0 keeps the focus in the box. MSForms' default is False, which the import of a UserForm writes.|
|`TextLength`, `LineCount`|The number of characters of the text, a new line being two, and the number of lines it takes, the ones the box wraps included. An empty text is one line, and one that ends with a new line has an empty line after it. A single-line box has one line. Both are read-only (383). A ComboBox has them too, always with one line.|
|`ScrollBars`|A multi-line box wraps its lines unless it has a horizontal scroll bar or its `WordWrap` is False. A single-line box has no scroll bar, whatever its `ScrollBars`.|
|`MultiLine` and `ScrollBars` from code|On a Visual Basic 6.0 form, only a designer and a form's file set them: VB refuses a program's late-bound assignment with 382, and early-bound code that assigns them does not compile. On an RDForms form, a program sets them, as Microsoft Forms 2.0 lets it, and the box shows them as a box made with them does.|
|`PasswordChar`|One character, or "" for none; a longer value is 380. The box shows that character in place of each character of its text, in a multi-line box too, and `Value` is the text typed.|
|`AutoTab`|False by default. True: typing the last character `MaxLength` allows moves the focus to the next control in the tab order, after the Changed. A text from code moves nothing.|
|`TabKeyBehavior`|False by default: Tab moves the focus. True: in a multi-line box, Tab raises KeyPress 9 and types a tab, and Shift+Tab still moves the focus.|
|`AutoSize`|False by default. True: a single-line box takes the size of its text, as the text, `Font`, `PasswordChar` or `AutoSize` changes. A multi-line box keeps its `Width` and takes the height of its lines, or is one letter wide where it has no text. A form's file keeps the size it gives.|
|`BackStyle`|Opaque by default. Transparent paints no `BackColor`.|
|`BorderColor`|The colour of the border where `Appearance` is Flat.|
|`MaxLength`|0 to 65535, with 0 for no limit; another value is 380. A character typed into a full box is a KeyPress, and changes nothing. A `Value` set from code is cut to the limit, with one Changed.|
|A text longer than `MaxLength`|A lower `MaxLength` keeps it, and so does a form's file that holds it, until the `Value` is set again.|
|A default button|In a multi-line box, the form's default button takes Enter, as in a single-line one, and Ctrl+Enter types a new line (RDForms' own). The box's KeyDown comes first, and keeps the key from the button with a `KeyCode` of 0: see [Enter and Esc](form-events.md#enter-and-esc).|

### Selection

`SelStart`, `SelLength` and `SelText` are the box's selection. A program reads and sets them on a loaded form as on a shown one, and reads back a selection the user makes. The component holds them, with or without a control to show them, and only a running program sets them ([`PropertyDefinition.RunTimeOnly`](../api/RDCore.Forms.Model.PropertyDefinition.yml)): a form's file does not hold them.

|Member|Behaviour|
|---|---|
|`SelStart`|Where the selection starts, or the caret's place: 0 is before the first character. It takes 0 to 65535, a value past the end of the text being its end; another value is 380. Setting it selects nothing.|
|`SelLength`|The number of characters selected from `SelStart`. It takes 0 to 65535, a value past the end of the text selecting up to it; another value is 380.|
|`SelText`|The selected text, "" where nothing is selected. Setting it puts the text in place of the selection, or at the caret, and leaves the caret after it with nothing selected. Where the box has a `MaxLength`, what does not fit is left out. A `Locked` box takes it too.|
|Changed from `SelText`|A single-line box raises one Changed, even where the text does not change, and none where nothing is selected and a text other than "" does not fit at all. A multi-line box raises one Changed as it deletes the selection, where there is one, and one as it inserts the text, where some of it fits.|
|`Value` from code|A different text selects nothing, the caret before the first character. The same text keeps the selection, with no Changed.|
|A new line|`SelStart` and `SelLength` count its CR and its LF, and a selection can start or end between them. The box shows the caret at the nearest place it can.|

## Converting from MSForms

The names an MSForms Label and TextBox take in RDForms (see [Converting from MSForms](index.md#converting-from-msforms)):

|MSForms|RDForms|
|---|---|
|`Accelerator` of a Label|A `&` before the access key's letter in `Caption`. An assignment of `Accelerator` from code is RDC40001.|
|`SpecialEffect`|`Appearance`. A TextBox reads back Raised, Etched and Bump, and draws the same border for each.|
|`TextAlign` of a Label or a TextBox|`Alignment`, with VB's values: `fmTextAlignLeft` (1) is 0, `fmTextAlignCenter` (2) is 2, and `fmTextAlignRight` (3) is 1.|
|`Text` or `Value` of a TextBox|`Value`.|
|`BorderStyle`, `fmBorderStyleNone` and `fmBorderStyleSingle`|`BorderStyle`, 0 and 1.|
|`MultiLine`, `SelStart`, `SelLength`, `SelText`, `PasswordChar` and the other members of the same name|The same.|

> [!NOTE]
> **Not implemented.** A TextBox has no `IMEMode` and no `Copy`, `Cut`, `Paste` or `CanPaste`. A Label's and a TextBox's BeforeDragOver, BeforeDropOrPaste and Error are declared and never raised.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
