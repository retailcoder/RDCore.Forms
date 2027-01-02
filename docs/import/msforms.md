# Importing MSForms (VBA UserForms)
<sup>_Ce document est disponible en [français](msforms.fr.md)_</sup>

`MSFormsFormReader` reads a VBA UserForm, as the VBE exports it, into the form model: the `.frm` file's designer block and the designer data its `OleObjectBlob` cites in the `.frx` file. RDCore.SDK reads the `.frx` file; the reader ports what it holds to RDForms' classes, members and units. It reads only: nothing writes a UserForm.

## Reading

|Method|Reads|
|---|---|
|`ReadFile(path, encoding)`|A `.frm` file, and the `.frx` file its `OleObjectBlob` cites from the same folder, the name compared without regard to case.|
|`Read(text, companion)`|A `.frm` file's text, and the bytes of its `.frx` file, or none.|
|`Read(text, design)`|A `.frm` file's text, and its designer data as RDCore.SDK's `MSFormsReader` read it.|

`ReadFile` reads a file by its byte order mark, or as UTF-8 when its bytes are valid UTF-8, and otherwise as Windows-1252 unless it is given another encoding. A cited name that is a rooted path, or that holds a NUL, is not read.

## The result

A read returns an `MSFormsFormImport`:

|Member|Holds|
|---|---|
|`Form`|The form, an `RDForms.Form`, or `null` when the file holds no UserForm.|
|`ModuleText`, `ModuleLine`|The code after the designer block (its `Attribute` lines included), and the line it starts on.|
|`Diagnostics`|What the import reports: the form's own, then its controls' in the order the form stores them.|

`FormXaml.Write` and `WritePorted` write the form with `Theme="Light"`, so that it looks as it did as a UserForm. See [Theme](../controls/index.md#theme).

## Classes

Each MSForms class reads as the RDForms class the MSForms port map gives it: a `TextBox` is an `RDForms.TextBox`, and a `UserForm` an `RDForms.Form`. A `ScrollBar` is an `RDForms.ScrollBar` with its `Orientation`; with `fmOrientationAuto`, a scroll bar wider than it is tall is horizontal. The controls a Frame or a page holds are placed in it.

## The form read

The form is in the format [2026.1](../format/index.md#20261), with the picture MS-VBA gives the UserForm:

- In each container, the ListBoxes are on top of the Frames and MultiPages, and those on top of the other controls. Among controls of one of these three groups, the one the UserForm stores last is on top.
- The form's `Controls` are in the order the controls were made in, as in MS-VBA. Where the document lists them in another order, each control has a `ControlsIndex`.
- `DefaultButtonName` and `CancelButtonName` name the first button whose `Default` or `Cancel` is True.
- A control sets its font, its colours and its `RightToLeft` only where they are not its container's. A font has the size it is drawn at.

## Values

|MSForms|RDForms|
|---|---|
|`Left`, `Top`, `Width`, `Height`, in points|The same, in pixels (1/96 inch, 0.75 point). The form's size is its client area's, from the `.frm` file's `ClientWidth` and `ClientHeight` in twips (15 a pixel); its code reads the whole window's.|
|`ControlTipText`|`ToolTipText`.|
|A UserForm's `BorderStyle`|`InsideBorderStyle`, which the form reads back and does not draw.|
|`TextAlign`|`Alignment`, with VB's values: left 0, right 1, centre 2.|
|A TextBox's, a ComboBox's and a ListBox's `Text`|`Value`. A TextBox's `Value` keeps its name.|
|A ListBox's `Value`|`SelectedValue`, the [value of the selected item](../controls/lists.md#the-bound-value). A `Value` in the designer file is kept as text: a form's file selects no item.|
|A ComboBox's `Value`|`Value`, its text, from the designer file too.|
|A ComboBox's `Style`|`DropDownStyle`.|
|A CheckBox's and an OptionButton's `Alignment`|`CheckAlign`: `fmAlignmentLeft` (0) is 1, and `fmAlignmentRight` (1) is 0.|
|A CheckBox, an OptionButton or an Image|MSForms' defaults, where the file stores none: a caption that wraps, and an Image that is opaque, has a flat border and does not take its picture's size.|
|A MultiPage's and a TabStrip's `Style` and `Value`|`TabStyle` and `SelectedIndex`.|
|A ListBox's `MultiSelect`|`SelectionMode`, with the same values.|
|A ToggleButton|An `RDForms.ToggleButton`. Its `Value` is True where the form stores 1, and False where it stores 0 or nothing.|
|A SpinButton|An `RDForms.SpinButton`, with its `Value`, `Min`, `Max`, `SmallChange`, `Orientation` and `Delay`.|
|A MultiPage|An `RDForms.MultiPage`. Each of its pages is an `RDForms.Page`, with its tab's `Caption` and the controls it holds; a page fills its MultiPage, so its own size is not kept.|
|A TabStrip|An `RDForms.MultiPage` with an empty page for each of its `Tabs`, in their order: each tab's name, its `Caption` with its `Accelerator`, its `ControlTipText` as `ToolTipText`, its `Tag`, `Enabled` and `Visible`.|
|`Caption` and `Accelerator`|`Caption`, with each literal `&` doubled and a `&` before the first letter that matches the `Accelerator`. A form's caption is kept as it is.|
|`SpecialEffect`|`Appearance`: flat (0) is 0, and sunken (2) is 1 (3D). Raised (1), etched (3) and bump (6) are 2, 3 and 4. A Label and an Image draw them; a TextBox, a ListBox, a ComboBox and a form read them back and draw their border the same. A TextBox, a Label or an Image with any effect but flat takes `BorderStyle` 1, as MSForms draws the effect where `BorderStyle` is 0. A Frame is drawn etched.|
|An Image's `PictureSizeMode`|Kept: Clip, Stretch and Zoom.|
|`Picture`, `MouseIcon`|The picture's bytes. A CommandButton with a picture is graphical (`ButtonStyle` 1), as MSForms always shows its picture.|
|`BackColor`, `ForeColor`, `Font`, `MousePointer`, `Enabled`, `Visible`, `TabIndex`, `TabStop`, `Tag` and the members of the same name|Copied.|
|`ColumnCount` and `ColumnWidths` of a list with more than one column, or with a width|`Columns`, named `Column1`, `Column2` and so on. A width of 0 hides a column, and columns with no width share what the others leave. A `ColumnCount` of -1 is reported, and kept as text.|
|`BoundColumn`, `TextColumn` of such a list|`ValueMember` and `DisplayMember`: `Column2` for 2. A `TextColumn` of -1 gives none. 0, the row's index, is reported, and kept as text.|
|`ControlSource`, `RowSource`|Kept as text, on the same members. Nothing resolves them, and each one is reported.|

A value is set only where it differs from the RDForms class's default.

> [!NOTE]
> **Not implemented.** A metafile picture is kept and not drawn. `Zoom` and `IMEMode` are not implemented: a form or a control that sets one other than its default keeps it as text, with a diagnostic.

## What is kept, reported and left out

A read does not throw on what a file holds. A property the model does not have is kept as an `UnmodelledProperty`. It is reported as `UnmodelledProperty`, once for each property of a form or a control, when MSForms declares it for the class, or for `Control`, and its value is not what the Forms designer gives a new one. In the designer block, every line kept is reported, except `TypeInfoVer`, which is the VBE's own, and `ShowModal`, which `rdc port` applies to the form's `Show`.

The designer's values, which are not always the file format's defaults (a new ComboBox stores `MatchEntry` 1, where the format's default is 2), are:

|Default|Properties|
|---|---|
|False|`ColumnHeads`, `Locked`, `PictureTiling`, `TripleState`.|
|True|`AutoWordSelect`, `HideSelection`, `IntegralHeight`, `ProportionalThumb`, `SelectionMargin`, `WordWrap`.|
|0|`BorderStyle`, `Cycle`, `PictureSizeMode`, `ListStyle`, `EnterFieldBehavior`, `DragBehavior`, `TransitionEffect`, `TransitionPeriod`, `ScrollBars`, `ScrollLeft`, `ScrollTop`, `ScrollWidth`, `ScrollHeight`, `IMEMode`, `VerticalScrollBarSide`.|
|1|`Alignment`, `BoundColumn`, `ColumnCount`, `DropButtonStyle`.|
|Other|`PictureAlignment` 2, `ShowDropButtonWhen` 2, `KeepScrollBarsVisible` 3, `PicturePosition` 7, `Delay` 50, `Zoom` 100, `TextColumn` -1, `GroupName` empty, a Frame's `BorderColor` `&H80000012&`.|

A property this table does not name is reported when the designer data stores it. A Page's `ScrollWidth` and `ScrollHeight` are reported only when the data stores them.

|Diagnostic|Severity|What the reader does|
|---|---|---|
|`NoDesignerBlock`, `NotAUserForm`|Error|No form.|
|`MalformedLine`|Warning|The line is left out.|
|`MissingCompanion`, `UnreadableDesignerData`|Warning|The form is read from its designer block alone, with no controls.|
|`UnmodelledClass`|Information|The control is kept as an `UnmodelledComponent`, with no text: its designer data is binary. The controls it holds are left out.|
|`InvalidValue`|Warning|A value the RDForms property cannot hold, such as a colour outside the OLE colours, or a designer block's `Caption`, `StartUpPosition`, `Tag` or client rectangle that cannot be read, is kept as text.|
|`ValueNotPorted`|Warning|A value with no RDForms equivalent, such as a Frame's raised `SpecialEffect`, or a CheckBox's or an OptionButton's picture, is kept as text.|
|`NotImplemented`|Warning|A `Zoom` or an `IMEMode` other than its default is kept as text.|
|`MetafilePicture`|Warning|The picture is kept and not drawn.|
|`AcceleratorNotInCaption`|Warning|The caption has no access key.|
|`UnmodelledProperty`|Warning|A property RDForms does not have is kept as text and has no effect.|
|`UnresolvedDataSource`|Warning|The `ControlSource` or `RowSource` is kept as text. Its `Port` is the port diagnostic RDC40007.|

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](vb6.fr.md) • [IMPORT](vb6.md) | [CONTROLS](../controls/index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)
