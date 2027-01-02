# Importing VB6 forms
<sup>_Ce document est disponible en [français](vb6.fr.md)_</sup>

[`VB6FormReader`](../api/RDCore.Forms.Import.VB6.VB6FormReader.yml) reads the designer files of a Visual Basic 6.0 project into the form model: forms (`.frm`), user controls (`.ctl`) and property pages (`.pag`), with the companion binary files they cite (`.frx`, `.ctx`, `.pgx`). It reads only: nothing writes a designer file.

## Reading

|Method|Reads|
|---|---|
|`ReadFile(path, options)`|A designer file, and each companion file it cites, from the designer file's folder, the name compared without regard to case.|
|`Read(text, companion, options)`|A designer file's text, and the bytes of its companion file, or none.|

`ReadFile` reads a file by its byte order mark, or as UTF-8 when its bytes are valid UTF-8. Any other file, and the text in a companion file, is Windows-1252 unless [`VB6ImportOptions.Encoding`](../api/RDCore.Forms.Import.VB6.VB6ImportOptions.yml) says otherwise.

A class of VB6's `VB` library reads as the RDForms class of the same name: `Begin VB.TextBox Text1` is an `RDForms.TextBox`. An `HScrollBar` and a `VScrollBar` are an `RDForms.ScrollBar`, with an `Orientation` of 1 (horizontal) and 0 (vertical).

MSComctlLib's ImageList (MSCOMCTL.OCX) reads as an `RDForms.ImageList`: `Begin MSComctlLib.ImageList ImageList1`. Its `Images` bag becomes its `ListImages`: each `ListImage` bag's picture, read from the companion, with its `Key` as its `Name` and its `Object.Tag` as its `Tag`. A `Key` another picture has, without regard to case, is reported and kept as an `UnmodelledProperty`, and the picture has no `Name`. An `Images` bag with any part the reader cannot read is reported, and kept whole as an `UnmodelledProperty`; the ImageList then has no pictures.

A ProgressBar of MSComctlLib or of ComctlLib (COMCTL32.OCX) reads as an `RDForms.ProgressBar`. Its `Orientation` of 0 (horizontal) is 1 in RDForms, and its 1 (vertical) is 0. Its `Scrolling` is kept as an `UnmodelledProperty`: RDForms' bar is always smooth. The other classes of the two libraries are kept as text.

The project's own UserControls that a form places, such as `Begin Project1.Gauge Gauge1`, are read as components when `VB6ImportOptions.Classes` holds their classes: see [UserControls](../controls/usercontrols.md). Without them, each one is kept as text.

`ReadFile` reads a companion only from the designer file's folder. A cited name that is a rooted path, such as a network path, is not read, and neither is a name that holds a NUL: each is reported as a missing companion.

## The result

A read returns a [`VB6FormImport`](../api/RDCore.Forms.Import.VB6.VB6FormImport.yml):

|Member|Holds|
|---|---|
|`Form`|The form, or `null` when the file holds none.|
|`ModuleText`, `ModuleLine`|The code after the designer half (its `Attribute` lines included), and the line it starts on.|
|`UnmodelledHeader`|The header lines that name no control library the form lists, as they were read.|
|`UnmodelledRoot`|A root block that is not a form's, kept as text.|
|`Diagnostics`|What the import reports, in the order of the lines it is about.|

`FormXaml.Write` and `WritePorted` write the form with `Theme="Light"`, so that it looks as it did in VB6. A VB6 form that is not ported has no `Theme` and is light. See [Theme](../controls/index.md#theme).

## What is kept, reported and left out

A read does not throw on what a file holds. It keeps what the model cannot hold as text, and reports it:

|Diagnostic|Severity|What the reader does|
|---|---|---|
|`NoDesignerBlock`|Error|No form.|
|`NotAFormRoot`|Error|No form. The root block is kept as text (`UnmodelledRoot`), and the header lines are left out.|
|`NamelessComponent`|Warning (Error for the root)|The block is kept as text.|
|`NestingTooDeep`|Warning|A block nested deeper than 2,500 (`MaxNestingDepth`, the root included) is kept as text, with its contents.|
|`MalformedLine`|Warning|The line is left out.|
|`UnbalancedBlock`|Warning|A `BeginProperty` left open ends at the `End` of its block; a `Begin` left open ends with the file.|
|`UnmatchedEnd`|Warning|An `EndProperty` that closes nothing is left out.|
|`InvalidValue`|Warning|The property is kept as an `UnmodelledProperty`: a value it cannot hold, a number outside its type's range, or an `Index` that is not a number from 0 to 32767.|
|`MissingCompanion`, `MissingRecord`|Warning|The property stays at its default, and its citation is kept as an `UnmodelledProperty`.|
|`MisplacedComponent`|Warning|A component placed in one that cannot hold it is placed in the nearest enclosing container that can, at its written position; a control written inside a Timer is placed at the Timer's `Left` and `Top` added to its own instead, as VB6 places it.|
|`UnmodelledClass`|Information|The component is kept as an `UnmodelledComponent`, with its text.|
|`UnmodelledProperty`|Warning|A property or a property bag that VB6 declares for the class and the model does not have, such as a form's `ControlBox`, is kept as an `UnmodelledProperty` and has no effect.|
|`UnreadLibraryReference`, `UnmodelledHeaderLine`|Information|The header line is kept in `UnmodelledHeader`.|

A property or a property bag the model does not have is kept as an `UnmodelledProperty`. It is reported as `UnmodelledProperty` when VB6 declares it as a property of the class, once for each property of a component, with the value the file writes; a property bag is reported without its value. What only the designer writes, such as `_ExtentX` or `LockControls`, is not reported, and neither is the root's `LinkTopic`, which VB6 writes in every form. VB6 leaves a default out of the file, so such a line is reported even when it writes the default. The `VERSION` line is left out. A property a block sets twice has the value of its last line.

## Positions and fonts

A file holds a control's position and size in twips, whatever its container's `ScaleMode`, and they are read as pixels, at 15 twips a pixel. The root's own position and size are its client area's, read the same way; the form's code reads the whole window's. A Line's ends are read as the file holds them, in its container's scale: twips, unless the container (a form, a UserControl, a PropertyPage or a PictureBox) has a `ScaleMode` of its own.

A `ScaleMode` of twips is VB6's default, which its files leave out. The form read has `ScaleMode` Twip on each such component, and a ported form keeps it, so its drawing measures as before. Written as an [RDForms document](../format/index.md), the ends of a Line in a Frame are in pixels.

A control that writes no `Font`, on a form that writes one, takes a copy of the form's font.

## Ported to an RDForms document

`FormXaml.WritePorted` writes the form in the format [2026.1](../format/index.md#20261), with the picture the VB6 form has:

- Each container's controls are in the order from the bottom one to the top one, the windowless ones first. With `ControlsOrder="FrontToBack"`, the form's `Controls` are in the VB6 file's order. Where an aligned box, or a windowless control that the file has before one with a window, makes the port write the controls in another order, each control has a [`ControlsIndex`](../format/index.md#20261) that keeps its place.
- A PictureBox aligned to an edge of the form is docked there with `Dock`, at the same place.
- `DefaultButtonName` and `CancelButtonName` name the button whose `Default` or `Cancel` is True: where the file says it of two, the later one, as in VB6.
- A control writes its font, its colours and its `RightToLeft` only where they are not its container's.
- A control that is over one aligned box and under another can be drawn over or under both, as no order of the document keeps the two.

Where the form's code sets a control's `Align`, or the font, the colours or the `RightToLeft` of the form or another container, give `WritePorted` a [`PortedFormCode`](../api/RDCore.Forms.Porting.PortedFormCode.yml) that says so.

## Change and Click handlers

[`FormsPortMap.VB6`](../api/RDCore.Forms.Porting.FormsPortMap.yml) gives the RDForms event that a ported form hears in place of each Change and Click handler of a VB6 control. A VB6 form that is not ported hears VB6's own events under VB6's names ([Changed](../controls/form-events.md#changed)).

|VB6|RDForms|
|---|---|
|`Change()` of a TextBox, a Label, a PictureBox, a scroll bar, a DriveListBox or a DirListBox|`Changed()`: one for each change of the value, from the user or from code.|
|`Change()` of a ComboBox|`Changed()`, where `SelectedIndex` is -1: VB6 raises it for a text typed or set, which leaves no item selected, and a pick is a Click. It also comes where `RemoveItem` or `Clear` takes the selected item's text away: VB6 raises no Change there, so a ported `Combo1_Change` runs where VB6's did not.|
|`Click()` of a CheckBox|`Changed()`, which comes once for each change of the value, as Click does.|
|`Click()` of an OptionButton|`Changed()`, where `Value` is True: the button that the selection clears raises no Click.|
|`Click()` of a ListBox or a FileListBox|`Click()`, unchanged: the control raises it on every click on an item, the selected one included, after the `Changed` and `SelectionChanged` that the click causes. A ported `List1_Click` also runs where `RemoveItem` takes the selected item: VB6 raises no Click there.|
|`Click()` of a ComboBox|`SelectionChanged()`, where `SelectedIndex` is not -1: a text typed raises `SelectionChanged` when it leaves no item selected, and VB6 raises no Click there.|
|`Click()` of any other control, a DirListBox included|`Click()`.|
|`Check1_Change()`, `Option1_Change()` and `List1_Change()`|No RDForms event: VB6 gives a CheckBox, an OptionButton and a ListBox no Change, so the handler never runs.|

## Renamed properties

A VB6 form that is not ported keeps VB6's names. RDForms' own names, which the reader reads these properties into, have the same values.

|VB6|RDForms|
|---|---|
|A TextBox's, a ComboBox's and a ListBox's `Text`|`Value`.|
|A ComboBox's `Style`|`DropDownStyle`.|
|A CommandButton's, a CheckBox's and an OptionButton's `Style`|`ButtonStyle`.|
|A CheckBox's and an OptionButton's `Alignment`|`CheckAlign`.|
|The `Align` of a PictureBox, a Data control and a ProgressBar|`Dock`, with the same numbers, once the form is ported.|
|A Shape's and a Line's `BorderStyle` and `BorderWidth`|`LineStyle` and `LineWidth`.|
|A form's, a PictureBox's and a UserControl's `DrawWidth`|`LineWidth`.|
|A ListBox's and a ComboBox's `ItemData`|Each item's `Value`, a Long: 0 included, where one item of the list has another number. Where every number is 0, an item's `Value` is its text.|
|A ListBox's `Columns`|None: RDForms' ListBox has no such number, and the reader keeps it as an `UnmodelledProperty`.|
|The `ListIndex` and `ListCount` of a ListBox, a ComboBox, a DriveListBox, a DirListBox and a FileListBox|`SelectedIndex` and `ItemCount`, both Longs.|
|A ListBox's and a FileListBox's `MultiSelect`|`SelectionMode`: Single, Multiple and Extended are 0, 1 and 2.|

## Differences from VB6

The fixtures in the tests were built and run under VB6, and the tests assert what VB6 read from them.

|Case|VB6 reads|The reader keeps|
|---|---|---|
|A user-scale Line's ends, written `0 0 100 50`|`-0.0124842 0 100.0125 50`|The written values.|
|A form's `ScaleWidth`, written `8000`|`7995`, its window's client width|The written value. In the form's window, where its `ScaleMode` is a unit, it reads the client width ([the scale](../controls/drawing.md#the-scale)).|

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](vb6.fr.md) • IMPORT | [CONTROLS](../controls/index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
