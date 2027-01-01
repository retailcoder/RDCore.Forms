# The RDForms document

An RDForms document holds one form as a constrained XAML dialect: XML whose elements are the form's components, named for their classes, and whose attributes are the properties they set. [`FormXaml`](../api/RDCore.Forms.Xaml.FormXaml.yml) reads a document into the model and writes the model as a document.

In a project, a form is two files of one base name in one folder: its code, `Form1.rdform`, which keeps its `Attribute VB_*` lines, and its document, `Form1.xaml`. [`FormXamlDocumentReader`](../api/RDCore.Forms.Xaml.FormXamlDocumentReader.yml) reads the document for the platform, which declares the form's controls to its code.

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="Form1" Caption="Orders" Width="320" Height="240">
  <Form.Font>
    <Font Name="Tahoma" Size="8.25" />
  </Form.Font>
  <Frame Name="Frame1" Caption="Ship by" Left="8" Top="8" Width="160" Height="80">
    <OptionButton Name="optShip" Index="0" Caption="&amp;Air" Value="True" Left="8" Top="16" Width="120" Height="20" />
    <OptionButton Name="optShip" Index="1" Caption="&amp;Sea" Left="8" Top="40" Width="120" Height="20" />
  </Frame>
  <ListBox Name="lstItems" Left="176" Top="8" Width="134" Height="80">
    <ListBox.Items>
      <ListItem Text="Alpha" Name="alpha" Value="1" />
      <ListItem Text="Beta" Value="20" Icon="R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==" />
    </ListBox.Items>
  </ListBox>
  <CommandButton Name="cmdOK" Caption="OK" Left="232" Top="192" Width="81" Height="33" />
</Form>
```

## Elements

Every element is in the namespace of the document's format, here the one of 2026.1 (see [Versions](#versions)).

|Element|Is|Holds|
|---|---|---|
|`Form`, `MDIForm`, `UserControl`, `PropertyPage`|The root: the form itself. Only the root has the former format's `FormatVersion`.|The form's components, and its property elements.|
|A control class, such as `CommandButton` or `Frame`|A component of that class of [`ComponentClasses`](../api/RDCore.Forms.Model.ComponentClasses.yml).|The components placed in it, where its class is a container, and its property elements.|
|`Menu`|A menu item.|Its submenu's items.|
|`UnmodelledComponent`|A component the model does not have, such as an ActiveX control, kept as text: its `TypeName`, its `Name`, and its text as the element's content.|Text.|

A component that its parent cannot hold, such as a control written in a CommandButton, is placed in the nearest enclosing component that can.

## Attributes

|Attribute|Value|
|---|---|
|`FormatVersion`|In a former document, the format's version, on the root: 2. See [Version 1](#version-1).|
|`Name`|The component's name. Every component has one, but for a [panel](#panels), which can do without.|
|`Index`|The component's index in its control array, from 0 to 32767.|
|A property, such as `Caption`|The value of a property the component's class has, compared without regard to case. A property the component does not set is left out, and has its class's default, or in [2026.1](#20261) its container's value or its class's usual size.|

|Value type|Written as|Example|
|---|---|---|
|String|The text.|`Caption="&amp;OK"`|
|Boolean|`True` or `False`.|`Enabled="False"`|
|Boolean or Null, a ToggleButton's `Value`|`True`, `False` or `Null`.|`Value="Null"`|
|Number|Invariant digits, with `.` for decimals.|`Left="120"`, `Size="8.25"`|
|Enumeration|The member's name; a number is read too.|`BorderStyle="FixedSingle"`|
|Colour|A system colour by its name, or `#RRGGBB`.|`BackColor="ButtonFace"`, `ForeColor="#1234AB"`|
|Picture|The bytes of its file, in base64, or in [2026.1](#pictures-by-path) the path of the file.|`Picture="iVBORw0KGgo..."`, `Icon="assets/app.ico"`|

Positions and sizes are as in the model: a control's `Left`, `Top`, `Width` and `Height` in pixels (1/96 inch) whatever its container's `ScaleMode`, and a Line's ends in its container's scale, which is pixels unless the container has a `ScaleMode` of its own. The root's are its inside's.

## Property elements

A property element is named for its component's element and the property, such as `ListBox.Items`.

|Element|Holds|
|---|---|
|`<Class>.Font`|One `Font` element: `Name` and `Size`, and where they differ from the default, `Weight` (400 normal, 700 bold), `Italic`, `Underline`, `Strikethrough` and `Charset`. In [2026.1](#20261), each of the seven can be left out.|
|`<Class>.Items`|One `ListItem` for each item of a ListBox or ComboBox: its `Text`, and its `Name`, `Tag`, `Value` and `Icon` where it has them. A `Value` written exactly as a Long is one, such as `12`, and any other is a String, such as `007`. An item with no `Value` has its `Text` for one, and an item with no `Icon` has none. A `Name` another item has, without regard to case, is kept as text, and the item has none.|
|`StatusBar.Items`|One `StatusBarItem` for each item of a StatusBar: its `Caption`, and its `Name`, `ToolTipText`, `Tag`, `Icon`, `Enabled`, `Visible`, `Width`, `AutoSize`, `Spring` and `Alignment` where they differ from an item's default. A `Name` another item has, without regard to case, is kept as text, and the item has none.|
|`TreeView.Items`|One `TreeItem` for each item of a TreeView, and in it one for each item under it, up to 2,500 deep: its `Text`, and its `Name`, `Tag`, `Value` and `Expanded` where they differ from an item's default. Its `Value` is written as a ListItem's is. A `Name` another item of the tree has, without regard to case, is kept as text, and the item has none.|
|`ImageList.ListImages`|One `ListImage` for each picture of an ImageList: its `Picture`, and its `Name` and `Tag` where it has them. A `ListImage` with no picture is kept as text. A `Name` another one has, without regard to case, is kept as text, and the picture has none.|
|`<Class>.Columns`|One `Column` for each column of a DataGrid, a ListBox or a ComboBox, with its `Name`, `Caption`, `Alignment`, `Width` and `Tag` where it has them. A column with another column's `Name` is kept as text.|
|`<Root>.ControlLibraries`|One `ControlLibrary` for each control library the form lists: its `Id`, `Version` and `FileName`.|
|`<Class>.UnmodelledProperties`|One `UnmodelledProperty` for each property the model does not have: its `Name` and `Text`.|
|`<Class>.<Property>`|Any other property's value as text, such as a caption of several lines.|

## What a document cannot hold

A document is read as data. It holds no code and names no handlers, and only the elements above are read: an Avalonia or WPF element, a markup extension, an `x:Class` or any other code-behind is not part of the format. The code behind a form handles its events by name, as in VB.

## Reading

[`FormXaml.Read`](../api/RDCore.Forms.Xaml.FormXaml.yml) reads a document's text, and `ReadFile` a file. A read does not throw on what a document holds: it keeps what the model cannot hold as text, and reports it in [`FormXamlRead.Diagnostics`](../api/RDCore.Forms.Xaml.FormXamlRead.yml).

|Diagnostic|Severity|What the reader does|
|---|---|---|
|`MalformedDocument`|Error|No form: the document is not well-formed XML, declares a DTD, or is longer than 67,108,864 characters.|
|`NotAForm`|Error|No form: the root element is not a root class in the format's namespace.|
|`NamelessComponent`|Warning (Error for the root)|The component is kept as an `UnmodelledComponent`.|
|`NestingTooDeep`|Warning|A component nested deeper than 2,500 (the root included) is kept as an `UnmodelledComponent`, with its contents.|
|`MisplacedComponent`|Warning|The component is placed in the nearest enclosing component that can hold it.|
|`UnplaceableComponent`|Warning|The component is kept as an `UnmodelledComponent`, with its contents: nothing it is written in can hold it, as with a Page outside a MultiPage.|
|`UnknownProperty`|Warning|The value is kept as an `UnmodelledProperty`.|
|`InvalidValue`|Warning|The value is kept as an `UnmodelledProperty`: one its property's type cannot hold, a picture that is neither base64 nor a path or is larger than 16 MiB, or an `Index` outside 0 to 32767.|
|`PictureNotRead`|Warning|The form has no picture there, and the document keeps its path: see [Pictures by path](#pictures-by-path).|
|`LaterFormat`|Error|No form: the document is in a later format than this version reads. Nothing else is reported.|
|`ReservedForLaterVersion`|Error|No form: a 2026.1 document uses something that needs a later version of RDForms. The first one is named, with its line, and nothing else is reported.|
|`NewerFormatVersion`|Information|The document is read anyway.|
|`UnmodelledElement`|Information|An element the format does not have in its place is kept as an `UnmodelledComponent`, with its XML as its text.|

A document's own XML is read safely: a DTD is refused, and nothing outside the document is read.

## Writing

`FormXaml.Write` returns a form's document, indented; `WriteFile` writes it to a file as UTF-8 with an XML declaration. `WritePorted` is `Write` for a form a port has read: each place and size in pixels is rounded to the nearest whole one, a half down, and a size above 0 is at least 1. A `ScaleWidth`, the ends of a Line in another scale than pixels and the size of a font keep their fractions. Given a [`PortedFormCode`](../api/RDCore.Forms.Porting.PortedFormCode.yml), it allows for what the form's code does: the controls whose `Align` the code sets, and the font, the colours and the `RightToLeft` it sets on the form or on another container, which the controls in it would otherwise follow. A document written and read again holds the same form, except for the type of the `Value` of a list's or a tree's item: it is written as text, and read back as a Long where that text is exactly a Long's, and as a String otherwise. Line breaks and tabs in a string are written so that they are read back as they were. A character XML 1.0 does not allow, such as a NUL, is written as a character reference, which `Read` reads back and another XML reader may refuse.

## Versions

The namespace of the root is the document's format. A document with a later year or number in its namespace is not shown: "This version of RDForms reads formats up to 2026.1."

|Namespace|Format|
|---|---|
|`https://rubberduckvba.ca/schemas/2026.1/rdforms`|2026.1. It has no `FormatVersion`.|
|`https://rubberduckvba.ca/schemas/rdforms`|The former one, version 1 or 2.|

A form is written in the format it was read in, and one that a program makes in code in the former one. A designer's new form and a ported form are in the format 2026.1. A ported form is written with `Theme="Light"`.

### 2026.1

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="Form1" Caption="Orders" Width="480" Height="320">
  <CommandButton Name="cmdOK" Caption="OK" Left="8" Top="8" />
</Form>
```

In each container, a later control is on top of the earlier ones, whatever their classes: a `Label` written after a `CommandButton` covers it. In a former document, the first control is on top, and a `Label`, an `Image`, a `Shape` or a `Line` is under every other control.

`ControlsOrder="FrontToBack"` on the root changes the order of the form's `Controls`, and no picture. In each container, the last control is then listed first, before the controls it holds. Menu items and pages are listed after the controls, in the document's order, and controls that code adds come last. Without it, `Controls` has the document's order. It suits a form whose code expects the control on top first, as in a VB6 form.

A form that sets no `Theme` follows the desktop: `Theme` is `System`. In a former document, it is `Light`. See [Theme](../controls/index.md#theme).

`ControlsIndex` on a control is its place in the form's `Controls`: only a ported form whose order differs from the document's has it, and nobody needs to write it.

A control that does not set one of these properties has its container's value, in the document and in code. Where the container does not set it either, the next container's counts, up to the form. In a former document, it has its class's default.

|Property|Taken from the container by|
|---|---|
|`Font`, each part on its own|Every control that shows text, and the panels|
|`BackColor`, `ForeColor`|`Label`, `CheckBox`, `OptionButton`, `Frame`, `PictureBox`, `MultiPage`, the panels; not from an `MDIForm`|
|`RightToLeft`|`Label`, `CheckBox`, `OptionButton`, `ListBox`, `ComboBox`, `Data`|

`<Font Weight="700" />` is the container's font in bold, and `Weight="400"` is a normal font on a bold form. A value that is written, or set by code, is the control's own, even where it is the same as the container's. `Label1.Font.Bold = True` sets the weight alone, and `Set Label1.Font = NewFont` sets every part.

A control with no `Width` or no `Height` has its class's usual one. In a former document, it is 0.

|Class|Usual size|Class|Usual size|
|---|---|---|---|
|`Label`, `TextBox`, `ComboBox`|96 x 24|`DataGrid`|240 x 120|
|`CommandButton`, `ToggleButton`|96 x 32|`TreeView`|160 x 160|
|`CheckBox`, `OptionButton`|144 x 24|`DriveListBox`, `Data`|160 x 24|
|`ListBox`, `PictureBox`, `Image`|96 x 96|`DirListBox`, `FileListBox`|160 x 120|
|`Frame`|288 x 192|`Shape`|96 x 64|
|`MultiPage`|240 x 160|`StatusBar`|240 x 24|
|`ScrollBar`|17 x 85, or 85 x 17 when `Horizontal`|`SpinButton`|17 x 34, or 34 x 17 when `Horizontal`|
|`ProgressBar`|160 x 24, or 24 x 160 when `Vertical`|`Form`, `MDIForm`, `UserControl`, `PropertyPage`|480 x 320|
|`StackPanel`, `WrapPanel`|288 x 192|`DockPanel`, `GridPanel`|288 x 192|

The root names the buttons that Enter and Esc click in `DefaultButtonName` and `CancelButtonName` (see [Enter and Esc](../controls/form-events.md#enter-and-esc)), such as `DefaultButtonName="cmdOK"`. A CommandButton has no `Default` or `Cancel` attribute in this format.

A button or a box takes its caption's side from `Alignment`, and its box's side from `CheckAlign`. With `AutoSize="True"`, a `Width` or a `Height` that isn't written is fitted to the caption as the form loads: see [The caption's room](../controls/buttons.md#the-captions-room). So is a label's: see [AutoSize](../controls/text.md#autosize).

These are reserved for a later version of RDForms, and a form that uses one is not shown:

- the attributes `ViewModel` and `BindingContext`;
- a value that starts with `{`. For a text that really does, write `{}` before it: `Caption="{}{draft}"` shows `{draft}`.

The [former names](#former-names) are read in former documents only.

#### Panels

A panel places the controls it holds.

|Element|Places its controls|Its own attributes|
|---|---|---|
|`StackPanel`|One after the other, in the document's order|`Orientation` (`Vertical`), `Spacing`, `Padding`|
|`WrapPanel`|The same, starting a new line where one is full. A line is as high as its highest control|`Orientation` (`Horizontal`), `Spacing`, `Padding`|
|`DockPanel`|On its edges, by their `Dock`, and the others as on a form|`Padding`|
|`GridPanel`|In cells, by their `GridRow` and `GridColumn`, from 0|`RowHeights`, `ColumnWidths`, `Padding`|

- `RowHeights` and `ColumnWidths` are numbers of pixels, `Auto` and `*`, with commas between them: `ColumnWidths="96, Auto, 2*, *"`. An `Auto` one is as large as its largest control asks for, and `*` is a share of the rest. A `GridRow` or a `GridColumn` past the last one is the last one.
- `Left` and `Top` count from the corner of the cell, or of the panel that has no cells, inside its `Padding`.
- A `StackPanel` and a `WrapPanel` read a control's `Anchor` across the line only, and no `Left`, `Top` or `Dock`. Code that sets `Left` or `Top` there gets error 387. They hold no `Line`.
- A hidden control takes no room.

For examples, and which panel to take, see [Layout](../controls/layout.md).

A panel without a `Name` only arranges controls, and code never sees it. The controls in it belong to the form or the container around it: that is their `Container`. `Left` and `Top` still count from the panel, or from the cell the control is in. A panel that code hides, colours or adds controls to needs a name, and is then the `Container` of the controls in it.

The first `GridPanel` without a name directly in a form, a UserControl, a PropertyPage, a Frame, a PictureBox or a page is that container's own area, where it has `Anchor="Left, Top, Right, Bottom"` and nothing else than `RowHeights`, `ColumnWidths` and `Padding`. It gives the container its rows, its columns and its padding. A control beside it is read as if it were in it, and a control that code adds to the container goes in it.

#### Pictures by path

A picture can be a file of the project, named by its path from the project's folder:

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="MainForm" Icon="assets/app.ico">
  <Image Name="imgLogo" Picture="assets/logo.png" />
</Form>
```

A value with a `.` in it is a path, and any other value is base64. A path can be written wherever a picture can: `Icon`, `Picture` and `MouseIcon`, and the pictures of an ImageList, a list and a StatusBar. Keep the files in a folder named `assets`, and write `/` between the folders.

A form can come from somebody else, and opening it must not read the rest of your computer or contact another machine. So a path names a file inside the project's folder, and these are refused:

- a path that starts with `/` or `\`, which a network path does, or that has a `:`, such as `C:\logo.png` or a web address;
- a path with `..` in it;
- the name of a device, such as `NUL.png`;
- a link that leads to another machine.

Upper and lower case can differ from the file's name, unless two files differ only by that and neither is written exactly so.

Where the path is refused, or the file is missing, damaged, larger than 16 MiB or no picture, the form opens without that picture. The document keeps the path, and a `PictureNotRead` warning names the control, the property and the path. An `Icon` or a `MouseIcon` must be an `.ico` or a `.cur` file.

##### For a host

RDForms opens no picture file itself. `FormXaml.Read(text)` and `ReadFile` keep the paths, show no picture for them and report nothing. To show them, a host gives `FormXaml.Read` or [`DesignForm.Read`](../controls/index.md#for-a-designer) a [`FormPictureOpener`](../api/RDCore.Forms.Model.FormPictureOpener.yml). It is asked for each path, once per reading, and returns the bytes of the file, or `null`. With `null`, its `problem` is the sentence to report, which names the path; no sentence, no report. It must not throw.

`ProjectFilePaths`, in RDCore.SDK, applies the rules above:

```csharp
using System.IO.Abstractions;
using RDCore.Forms.Xaml;
using RDCore.SDK.Workspace;
using RDCore.SDK.Workspace.Pictures;

static FormXamlRead ReadForm(string folder, string file)
{
    var fileSystem = new FileSystem();
    return FormXaml.Read(fileSystem.File.ReadAllText(file), OpenPicture);

    byte[]? OpenPicture(string path, out string? problem)
    {
        problem = null;
        if (ProjectFilePaths.FileOf(fileSystem, folder, path, out var refused) is not { } picture)
        {
            problem = ProjectFilePaths.MessageOf(refused!.Value, folder, path);
            return null;
        }

        try
        {
            // An empty picture is reported as one that is damaged or too large.
            return fileSystem.FileInfo.New(picture).Length > PictureHeader.MaxBytes ? [] : fileSystem.File.ReadAllBytes(picture);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            problem = $"'{path}' cannot be read: {exception.Message}";
            return null;
        }
    }
}
```

### Version 2

The former format's version is 2. A document of a later version is read anyway, with a `NewerFormatVersion` report, and what this version does not know is reported as it is met.

### Version 1

RDCore.Forms 0.3 and earlier write version 1. A form, a PictureBox, a UserControl or a PropertyPage that states no `ScaleMode` is in twips in a version 1 document, and in pixels in a version 2 document. So are the ends of a Line in a Frame or in a page, which have no `ScaleMode`.

A version 1 document is read with nothing reported. The form it gives has `ScaleMode="Twip"` on each of those components that stated none, and the ends of each Line in a Frame or in a page in pixels. It is written as version 2 with those values, so the form looks the same and its code draws and measures as before.

To put such a form in pixels, remove `ScaleMode="Twip"` from its document. Then divide by 15, in the document, the ends of the Lines that the form and its PictureBoxes hold, and, in the code, the lengths in their scales, such as the coordinates of drawing methods.

In a document of either version, a control's place and size are in pixels, and so are the `X` and `Y` of its mouse events. The mouse events of a form and of a PictureBox are the exception: theirs are in its own scale.

### Former names

A document RDCore.Forms 0.2 wrote has a list's items as `<ListBox.List>`, one `Item` each with `Text`, `ItemData` and `ItemIcon`. It is read as the same items, with nothing reported, and is written with `<ListBox.Items>`. RDCore.Forms 0.2 does not read a list's items in a document written with `<ListBox.Items>`.

An `ItemData` in a document that RDCore.Forms 0.3 or earlier wrote is read as the item's `Value`, with nothing reported, and is written as `Value`. Such a document leaves out an `ItemData` of 0: where one item of the list has another number, the items with none have the `Value` 0.

A TextBox's or a ComboBox's `Text` in a document that RDCore.Forms 0.3 or earlier wrote is read as its `Value`, with nothing reported, and is written as `Value`.

The `Key` of a `ListImage` in a document that RDCore.Forms 0.3 or earlier wrote is read as its `Name`, with nothing reported, and is written as `Name`. RDCore.Forms 0.3 does not read a `ListImage`'s `Name`.

A `TabStrip` in a document that RDCore.Forms 0.6 or earlier wrote, in any format, is read as a `MultiPage` with an empty `Page` for each `Tab` of its `TabStrip.Tabs`, with nothing reported, and is written as one. A `TabStrip` with no `TabStrip.Tabs` has the pages `Tab1` and `Tab2`. A designer writes the `MultiPage` with the first change made to the form.

A document that RDCore.Forms 0.3 or earlier wrote can use the former names below. Each is read as the current one, with nothing reported, and is written with the current name. Where an element has both, the current name wins.

|Element|Former name|Current name|
|---|---|---|
|`ComboBox`|`Style`|`DropDownStyle`|
|`CommandButton`, `CheckBox`, `OptionButton`|`Style`|`ButtonStyle`|
|`CheckBox`, `OptionButton`|`Alignment`, a number. A name, such as `RightJustify`, is their `Alignment`, the side of the caption.|`CheckAlign`|
|`MultiPage`|`Style`, `Value`|`TabStyle`, `SelectedIndex`|
|`Shape`, `Line`|`BorderStyle`, `BorderWidth`|`LineStyle`, `LineWidth`|
|`Form`, `PictureBox`, `UserControl`|`DrawWidth`|`LineWidth`|
|`ListBox`, `FileListBox`|`MultiSelect`: `None`, `Simple`, `Extended`|`SelectionMode`: `Single`, `Multiple`, `Extended`|

An `HScrollBar` or a `VScrollBar` element of such a document is read as a `ScrollBar` with a horizontal or a vertical `Orientation`.

## Implementation

|Type|Role|
|---|---|
|[`FormXaml`](../api/RDCore.Forms.Xaml.FormXaml.yml)|Reads and writes documents.|
|[`FormXamlRead`](../api/RDCore.Forms.Xaml.FormXamlRead.yml)|The form a read returns, its format version, and its diagnostics.|
|[`FormXamlDiagnostic`](../api/RDCore.Forms.Xaml.FormXamlDiagnostic.yml)|One thing a read reports: its kind, severity, line and message.|

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](../controls/index.md) | FORMAT | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
