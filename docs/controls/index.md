# Controls

`RDCore.Forms.Avalonia` shows a form's components with Avalonia controls. Each control shows one [`ComponentInstance`](../api/RDCore.Forms.Model.ComponentInstance.yml): the component holds the values, and the control follows them. A change from code, made on the component, shows in the control; a change the user makes, such as typing in a TextBox, is written to the component.

## Catalogue

[`RDFormsControls.Create`](../api/RDCore.Forms.Avalonia.Controls.RDFormsControls.yml) makes the control for a component of an RDForms class: the classes Visual Basic 6.0's intrinsic controls and MSForms' controls port to, the ProgressBar, the DataGrid, the StatusBar and the TreeView. It makes none for an [`RDForms.ImageList`](image-list.md) (MSComctlLib's ImageList), which holds pictures for other controls and shows nothing, nor for an [`RDForms.CommonDialog`](common-dialog.md), whose dialogs are the system's.

|Class|Control|Events raised|Page|
|---|---|---|---|
|`RDForms.CommandButton`|[`RDFormsCommandButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsCommandButton.yml)|Click, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Validate|[Buttons](buttons.md)|
|`RDForms.CheckBox`|[`RDFormsCheckBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsCheckBox.yml)|Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Validate, Validated|[Buttons](buttons.md)|
|`RDForms.OptionButton`|[`RDFormsOptionButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsOptionButton.yml)|DblClick, Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Validate, Validated|[Buttons](buttons.md)|
|`RDForms.Label`|[`RDFormsLabel`](../api/RDCore.Forms.Avalonia.Controls.RDFormsLabel.yml)|Changed, Click, DblClick, MouseDown, MouseMove, MouseUp|[Text](text.md)|
|`RDForms.TextBox`|[`RDFormsTextBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsTextBox.yml)|Click, DblClick, Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Validate, Validated|[Text](text.md)|
|`RDForms.ListBox`|[`RDFormsListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsListBox.yml)|Click, DblClick, Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, SelectionChanged, Validate, Validated|[Lists](lists.md)|
|`RDForms.ComboBox`|[`RDFormsComboBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsComboBox.yml)|DblClick, Changed, DropDown, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, SelectionChanged, Validate, Validated|[Lists](lists.md)|
|`RDForms.DataGrid`|[`RDFormsDataGrid`](../api/RDCore.Forms.Avalonia.Controls.RDFormsDataGrid.yml)|DblClick, Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, SelectionChanged, Validate, Validated|[Lists](lists.md#datagrid)|
|`RDForms.DriveListBox`|[`RDFormsDriveListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsDriveListBox.yml)|Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, Validate, Validated|[File system lists](file-lists.md)|
|`RDForms.DirListBox`|[`RDFormsDirListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsDirListBox.yml)|Changed, Click, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Validate, Validated|[File system lists](file-lists.md)|
|`RDForms.FileListBox`|[`RDFormsFileListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsFileListBox.yml)|Click, DblClick, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, PathChange, PatternChange, Validate|[File system lists](file-lists.md)|
|`RDForms.Frame`|[`RDFormsFrame`](../api/RDCore.Forms.Avalonia.Controls.RDFormsFrame.yml)|Click, DblClick, GotFocus, MouseDown, MouseMove, MouseUp, ViewScroll, Validate|[Containers and pictures](containers.md)|
|`RDForms.PictureBox`|[`RDFormsPictureBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsPictureBox.yml)|Changed, Click, DblClick, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Paint, Resize, Validate|[Containers and pictures](containers.md)|
|`RDForms.Image`|[`RDFormsImage`](../api/RDCore.Forms.Avalonia.Controls.RDFormsImage.yml)|Click, DblClick, MouseDown, MouseMove, MouseUp|[Containers and pictures](containers.md)|
|`RDForms.Timer`|[`RDFormsTimer`](../api/RDCore.Forms.Avalonia.Controls.RDFormsTimer.yml)|Timer|[Timers, scroll bars and shapes](timers-scrollbars-shapes.md)|
|`RDForms.ScrollBar`|[`RDFormsScrollBar`](../api/RDCore.Forms.Avalonia.Controls.RDFormsScrollBar.yml)|Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, Scroll, Validate, Validated|[Timers, scroll bars and shapes](timers-scrollbars-shapes.md)|
|`RDForms.ProgressBar`|[`RDFormsProgressBar`](../api/RDCore.Forms.Avalonia.Controls.RDFormsProgressBar.yml)|Changed, MouseDown, MouseMove, MouseUp|[Timers, scroll bars and shapes](timers-scrollbars-shapes.md#progressbar)|
|`RDForms.Shape`|[`RDFormsShape`](../api/RDCore.Forms.Avalonia.Controls.RDFormsShape.yml)|None|[Timers, scroll bars and shapes](timers-scrollbars-shapes.md)|
|`RDForms.Line`|[`RDFormsLine`](../api/RDCore.Forms.Avalonia.Controls.RDFormsLine.yml)|None|[Timers, scroll bars and shapes](timers-scrollbars-shapes.md)|
|`RDForms.Data`|[`RDFormsData`](../api/RDCore.Forms.Avalonia.Controls.RDFormsData.yml)|None|[Data control](data.md)|
|`RDForms.ToggleButton`|[`RDFormsToggleButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsToggleButton.yml)|DblClick, Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, Validate, Validated|[Buttons](buttons.md)|
|`RDForms.SpinButton`|[`RDFormsSpinButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsSpinButton.yml)|Changed, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, SpinDown, SpinUp, Validate, Validated|[Timers, scroll bars and shapes](timers-scrollbars-shapes.md)|
|`RDForms.Menu`|The window's [`RDFormsMenuBar`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsMenuBar.yml)|Click|[Menus](menus.md)|
|`RDForms.MultiPage`|[`RDFormsMultiPage`](../api/RDCore.Forms.Avalonia.Controls.RDFormsMultiPage.yml)|Changed, DblClick, GotFocus, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, SelectionChanged, Validate, Validated|[Containers and pictures](containers.md#multipage)|
|`RDForms.Page`|[`RDFormsPage`](../api/RDCore.Forms.Avalonia.Controls.RDFormsPage.yml)|None; its MultiPage raises its tab's|[Containers and pictures](containers.md#multipage)|
|`RDForms.StatusBar`|[`RDFormsStatusBar`](../api/RDCore.Forms.Avalonia.Controls.RDFormsStatusBar.yml)|DblClick, ItemClick, MouseDown, MouseMove, MouseUp|[StatusBar](status-bar.md)|
|`RDForms.TreeView`|[`RDFormsTreeView`](../api/RDCore.Forms.Avalonia.Controls.RDFormsTreeView.yml)|Changed, DblClick, GotFocus, ItemClick, KeyDown, KeyPress, KeyUp, LostFocus, MouseDown, MouseMove, MouseUp, SelectionChanged, Validate, Validated|[TreeView](tree-view.md)|
|A placed UserControl, such as `Project1.Gauge`|[`RDFormsUserControl`](../api/RDCore.Forms.Avalonia.Controls.RDFormsUserControl.yml)|None of its own; its UserControl's root and controls raise theirs|[UserControls](usercontrols.md)|

A `RDForms.Menu` has no control of its own, and `Create` returns `null` for it: a form's window shows its menus on its [menu bar](menus.md). It returns `null` for a UserControl that is invisible at run time too.

## Showing a form

A [`RDFormsFormWindow`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml) shows a form whose root is a `RDForms.Form`. Its client area is a [`RDFormsFormView`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormView.yml), which holds the form's controls, and scrolls as the form's `ScrollLeft` and `ScrollTop` say ([Scrolling a form or a Frame](containers.md#scrolling-a-form-or-a-frame)). The controls raise their events to the [`IComponentEventSink`](../api/RDCore.Forms.Model.IComponentEventSink.yml) set on the window; a window with no sink raises none.

```csharp
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Import.VB6;
using RDCore.Forms.Model;
using RDCore.SDK.Runtime;

// In a running Avalonia application, where letCoercion is the ILetCoercion of the program.
var form = VB6FormReader.ReadFile("Form1.frm").Form!;
var window = new RDFormsFormWindow(form, letCoercion);
RDFormsControl.SetEventSink(window, new PrintingSink());
window.Show();

sealed class PrintingSink : IComponentEventSink
{
    public void Raise(ComponentInstance source, EventDefinition definition, FormValue[] arguments) =>
        Console.WriteLine($"{source.Name}_{definition.Name}");
}
```

A form has no conversion rules of its own. The window is given the `ILetCoercion` of the program it runs for, an interface of RDCore.SDK, and asks it to convert every value the program gives a member to the type the member needs: the `"1.5"` of a `Move`, or the date in a list's cell. Numbers and dates are read and written by the program's regional settings, not by the machine's.

The sink is called with the component, the event, and its arguments in the order of the event's parameters. A handler's assignment to an argument, such as a `KeyAscii` set to 0, is written back into the array, and the control reads it there.

The window and the controls need an Avalonia application with a theme. A host that has none uses [`RDFormsApplication`](../api/RDCore.Forms.Avalonia.RDFormsApplication.yml): Avalonia's Simple theme, drawn with Skia. It carries the Inter font. Its default font is the system's, and Inter where the system gives none, as on a machine with no font installed. Its `Configure` method returns the application's builder, and the host adds the platform:

```csharp
using Avalonia;
using RDCore.Forms.Avalonia;

// Avalonia's desktop platform, from the Avalonia.Desktop package.
RDFormsApplication.Configure().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
```

`Configure(name)` names the application, which the platform shows where it names one, such as the application menu of macOS. An application its host does not name is `RDForms`.

A host that has an Avalonia application of its own keeps it.

For a program that asks about the screen, as with VB6's `Screen.Width`, a host has [`RDFormsScreen.Primary`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsScreen.yml): the primary screen's whole size in the unit a form's window is placed in, pixels of 1/96 inch. It is called on the UI thread. The `RDForms` library describes the screen to VBA code as the read-only property `Screen`, which gives an `RDForms.Screen`: `Width` and `Height` in pixels, `MousePointer`, and `TwipsPerPixelX` and `TwipsPerPixelY`, which are 15. VB6's own `Screen`, of the `VB` library, measures in twips. The platform that runs the code answers both.

For a program that copies and pastes from its code, a host has [`RDFormsClipboard`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsClipboard.yml): `HasText`, `GetText`, `SetText` and `Clear`. They are called on the UI thread, in an event's handler too, and return once the system has answered, or raise a `TimeoutException` after two seconds or when another program holds the clipboard. On Linux, the thread handles its windows' messages during that wait: a host keeps the events its forms raise meanwhile, and raises them after the call. The `RDForms` library describes the clipboard to VBA code as the read-only property `Clipboard`, which gives an `RDForms.DataObject`; the platform that runs the code answers it, as it answers every other member of the library.

The window follows the root's `Caption`, `Icon`, `Width`, `Height`, `WindowState`, `MaxButton`, `MinButton` and `ShowInTaskbar`. A user who maximises, minimises or restores it sets the root's `WindowState`, `Width` and `Height`, and, except on Linux, one who resizes it sets the last two. An `Icon` is an icon or a cursor; setting it to any other picture is 380. A window with no `Icon` shows the window system's own. The client area shows the root's `Picture` at its size from its top left corner, under the drawing and the controls (see [Pictures](containers.md#pictures)). A `StartUpPosition` of CenterOwner or CenterScreen centres it; Manual and Windows Default leave its place to the window system. The root raises its own events, Resize, Activate, QueryUnload, Unload and its mouse and key events among them: see [Form events](form-events.md).

A program's `Left`, `Top`, `Width` and `Height` of a form are the whole window's, with its title bar, borders and menu bar, as in VB6: setting one moves or sizes the window, and moving or resizing the window changes them. `ScaleWidth` and `ScaleHeight` are the inside. A width or a height is rounded to a whole number of pixels, and the inside is what the frame leaves of it; the property reads back as it was written. The form's file and its model hold the inside's position and size, and a host reads and sets the window's with `ExtentOf` and `SetExtent` of [`RDFormsFormWindow`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml). A form whose `StartUpPosition` is Manual or Windows Default opens where the window system puts it until its code sets `Left` or `Top`.

A form's `WindowState` is 0 (normal), 1 (minimised) or 2 (maximised), as in VB6. The form opens in the state its file or its Load sets, and reads 0 until it is shown. A hidden form reads the state it was hidden in, and one assigned meanwhile applies when it is shown again. A value outside 0 to 2 is error 380. A maximised form reads its window's real place and size. A minimised one reads -32000 pixels for `Left` and `Top`, 160 for `Width` and 28 for `Height` (in VB6's unit, -480000, 2400 and 420 twips), on any system. Its `ScaleWidth` and `ScaleHeight` are 0, or keep their values in a scale of the program's own, and cannot be set (error 380). A size set in Load, before a form opens maximised, is the one it is restored to. A restored form has the place and the size it had before. On Linux, the window manager changes the state after the assignment: the form reads the new one once its events have run, after a `DoEvents` for example.

A program cannot move or size a form that is minimised or maximised: setting `Left`, `Top`, `Width` or `Height`, or calling `Move`, is error 384 and changes nothing.

Code that sizes a form to fit its controls adds the frame to the inside it wants. With `ScaleMode` in the unit of the form's `Width` (pixels on an RDForms form, twips on a VB6 one):

```vb
Me.Width = x + (Me.Width - Me.ScaleWidth)
Me.Height = y + (Me.Height - Me.ScaleHeight)
```

On Linux, RDForms asks the window manager for the place, and the window manager can put the window elsewhere, as a tiling one does: `Left` and `Top` then read where the window is. The frame's size is known once the window is shown. Wayland doesn't let a program place its windows: under Wayland, forms run through XWayland, where the window manager has the last word.

## Theme

A form's `Theme` is an RD-VBA addition: the colours it is drawn in. It is set in the form's document, by a designer, or by code, as `Me.Theme = ThemeDark`, and a change draws the open form again.

|`Theme`|In code|The form is drawn|
|---|---|---|
|`System`|`ThemeSystem` (0)|In the desktop's theme, followed as it changes, and light where the platform says none. In a host that has a theme of its own, in the host's.|
|`Light`|`ThemeLight` (1)|Light, as VB6 shows a form in Windows' light colours.|
|`Dark`|`ThemeDark` (2)|Dark.|

|A form that sets no `Theme`|Reads|Is drawn|
|---|---|---|
|In the format 2026.1|`ThemeSystem`|In the desktop's theme.|
|In an earlier format, or made in code|`ThemeLight`|Light. RD-VBA's `App.KeepSystemTheme` set to True shows it in the desktop's theme.|
|A VB6 form that is not ported|It has no `Theme`.|The same.|

A form that has `Theme` ignores `App.KeepSystemTheme`: one in the format 2026.1, and one of any format whose `Theme` is set. A [port](../import/vb6.md) writes `Theme="Light"`, so that the form looks as before; removing it from a document in the format 2026.1 makes the form follow the desktop.

A `MsgBox` or an `InputBox` has no theme of its own: it takes that of the form it is shown over, which is the active one, and the desktop's where no form of the program is active. A placed UserControl takes its container's.

The host gives each window it makes its value of `App.KeepSystemTheme`, as [`RDFormsFormWindow.KeepSystemTheme`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml).

|What is drawn|Light variant|Dark variant|
|---|---|---|
|A system colour: a `BackColor` or `ForeColor`, a button's face, an edge, the menu bar|Windows 11's default palette, on every platform|WinUI 3's dark theme ([`FormPalette`](../api/RDCore.Forms.Avalonia.Controls.FormPalette.yml))|
|`Highlight`|#0078D7|#0078D7|
|A colour set as RGB|As set|As set|
|The theme's own parts, such as a TextBox's caret or a scroll bar|The theme's light variant|The theme's dark variant|

A control that sets one of `BackColor` and `ForeColor` as RGB and leaves the other a system colour can be unreadable in one variant, such as white text on a white `BackColor` in the dark one. Set both, or neither.

What a drawing statement drew keeps its pixels when the variant changes. A system `MaskColor` is the light palette's under both variants: it names a colour of the picture.

## Placement

|Rule|Behaviour|
|---|---|
|Units|The model holds a control's `Left`, `Top`, `Width` and `Height` in pixels (1/96 inch, 15 twips), whatever its container's `ScaleMode`. A program's code reads them in its own unit: VB6 code in the container's scale (twips in a Frame, and for a form's own) and code made for RDForms in pixels ([`CodeUnits`](../api/RDCore.Forms.Model.CodeUnits.yml)). A form's own, in its code, are the whole window's.|
|Scale|A form, a PictureBox or a UserControl has a scale, in pixels unless its `ScaleMode` says otherwise: its `ScaleWidth` and `ScaleHeight`, the coordinates of its drawing, the `X` and `Y` of its mouse events and the ends of its Lines are in it. A component with no `ScaleMode`, such as a CommandButton or a Frame, has pixels for these. On a VB6 form that is not ported, both are twips: the scale of a component that states none, and the `X` and `Y` of a control with no scale, even where the form is in pixels.|
|Converting|A pixel is 15 twips and 0.75 point. [`Units`](../api/RDCore.Forms.Model.Units.yml) converts a length: `FromTwips` and `FromPoints` give pixels, `ToTwips` and `ToPoints` give the length in twips or points. A length keeps its fractions: 7 twips are 7/15 of a pixel. The `RDForms` library declares a length in pixels, such as `Left`, As Double, where VB and MSForms declare a Single: 1,000 twips are 66.66666666666667 pixels, and a Single would read back 999.9999 twips.|
|Containers|A control placed in a Frame, a PictureBox or a MultiPage's page is shown in it, and a page's controls only while its page is selected. So is one in a [panel](layout.md#panels), on a form in the format 2026.1. A MultiPage holds only pages, and a page is placed only in a MultiPage. A control placed in any other component is not shown.|
|Stacking|On a form in the format [2026.1](../format/index.md#20261), a later control is on top of the earlier ones in its container, whatever their classes. On any other form, the first control in each container is on top, and a windowless control (a Label, an Image, a Shape or a Line) is under every windowed one. [`ZOrder`](methods.md#zorder) moves a control.|
|Tab order|One order across the whole form, by `TabIndex`, the order of `FormDefinition.Controls` deciding a tie. A `TabIndex` past the last place takes the first free place, in the same order.|
|Focus|Tab skips a control that takes no focus (a Label, a Frame, an Image, a Timer, a Shape, a Line or a Data control), one whose `TabStop` is False, and one that is hidden or disabled or in a hidden or disabled container.|

## The RDForms library

The `RDForms` library declares, for each class, the members that an object of it answers. In code that names the class, as `Dim Box As RDForms.TextBox` does, any other name is an error where the code is compiled. Through an `Object` or a `Control`, it is an error when the line runs, 438 for most names. In a form's own code without `Option Explicit`, a bare name that the form does not have is a new variable, as any unknown name is.

On a form in an earlier format, a few names are taken through an `Object` or a `Control` though the class does not declare them: `Default` and `Cancel` of a CommandButton, and `Align` of a PictureBox, a ProgressBar, a Data control and a StatusBar. On a form in the format 2026.1 they are 438, and `DefaultButtonName`, `CancelButtonName` and `Dock` are in their place.

Some classes differ:

- A `Form`, an `MDIForm`, a `UserControl` and a `PropertyPage` take names that they do not declare, as their controls are members of them by their names.
- `Control` holds a control of any class, and takes a name that it does not declare.
- No program can have an object of an `MDIForm`, a `UserControl`, a `PropertyPage` or a `ReturnEffect`: these classes declare all that the legacy libraries and RDForms' model describe for them.

The `VB`, `MSForms` and `MSComctlLib` libraries describe what is not ported, and declare every member that VB6, Microsoft Forms 2.0 and the Windows Common Controls 6.0 do.

## RDForms.Units

The `RDForms` library has a module, `Units`, that converts a length in VBA code. A project reaches it when it references `RDForms` or has an RDForms form. The platform that runs the code computes each result; no form is needed.

|Function|Argument|Result|
|---|---|---|
|`TwipsToPixels`|`Twips`|`Twips / 15`|
|`PixelsToTwips`|`Pixels`|`Pixels * 15`|
|`PointsToPixels`|`Points`|`Points / 0.75`|
|`PixelsToPoints`|`Pixels`|`Pixels * 0.75`|
|`InchesToPixels`|`Inches`|`Inches * 96`|
|`PixelsToInches`|`Pixels`|`Pixels / 96`|

Each takes a `Double` by value and returns a `Double`, not rounded. A pixel is 1/96 inch. A result past what a `Double` holds is error 6, Overflow.

```vb
Me.Width = RDForms.Units.InchesToPixels(4)
```

## Converting from MSForms

[`FormsPortMap.MSForms`](../api/RDCore.Forms.Porting.FormsPortMap.yml) gives the RDForms name of each MSForms class, member, event and constant, for a ported form and its code; [Importing MSForms](../import/msforms.md) reads a form's file with it. Every page of this section lists the names its own controls take. The names of every class:

|MSForms|RDForms|
|---|---|
|`UserForm`|`RDForms.Form`. A handler such as `UserForm_Click` is `Form_Click`.|
|`TextBox`, `MSForms.Control` and each other class|The class of the same name: `RDForms.TextBox`, `RDForms.Control`.|
|`Controls.Add("Forms.TextBox.1")`|`Controls.Add("RDForms.TextBox")`, for each control `Controls.Add` creates.|
|`Left`, `Top`, `Width`, `Height` and `Move`, in points|The same, in pixels. A form's are the whole window's in both.|
|`ControlTipText`|`ToolTipText`.|
|A form's `InsideWidth` and `InsideHeight`, in points|`ScaleWidth` and `ScaleHeight`, the inside, in pixels, the form's scale.|
|`BorderStyle` of a UserForm|`InsideBorderStyle`. The form reads it back, with `BorderColor` and `Appearance` (`SpecialEffect`), and draws no border inside itself.|
|`Repaint` of a UserForm or a Frame|`Refresh`.|
|An `fm` enum, such as `fmBorderStyle`|The RDForms enum without the `fm`: `RDForms.BorderStyle`. A constant, such as `fmBorderStyleSingle`, is its value, `1`.|
|`ReturnInteger`, `ReturnBoolean`, `ReturnString`, `ReturnSingle`|A ByRef `Integer`, `Boolean`, `String` or `Single`. The wrapper's `.Value` is the argument itself.|
|`DataObject`, `ReturnEffect`, `Font`, `NewFont`|`RDForms.DataObject`, `RDForms.ReturnEffect`, `RDForms.Font`.|
|`ThunderDFrame`, the window class of a UserForm|None: a ported form is an RDForms window. A `FindWindow` call that looks for it is RDC40013.|
|A `Check1_Change`, `Option1_Change` or `List1_Change` sub of a VB6 form|No handler: VB6 gives a CheckBox, an OptionButton and a ListBox no Change, so the sub never runs, on a ported form or on one that is not ported.|
|A member of the same name and meaning (`Caption`, `BackColor`, `Enabled`, ...)|The same.|

> [!NOTE]
> **Not implemented.** A form has no `Zoom`, `DrawBuffer` or clipboard and undo members (`Copy`, `Cut`, `Paste`, `UndoAction`, `RedoAction`, `CanPaste`, `CanUndo` and `CanRedo`), and raises no Zoom event. Its BeforeDragOver, BeforeDropOrPaste and Error are declared and never raised.

## A control's container at run time

A program's `Set Control.Container = Frame1` is `FormDefinition.SetContainer(control, container)`. It places the control, with the controls it holds, in the form or in a Frame, a PictureBox or a MultiPage's page of the same form, and a page in a MultiPage, and raises `FormDefinition.ContainerChanged`. A shown form's view moves the control at once. Every control has a `Container` except a Timer (`ComponentClass.HasContainer`); a menu item has none.

|Rule|Behaviour|
|---|---|
|Place|The control keeps its place in pixels in its container's client area. An RDForms form's code reads that place as `Left` and `Top`. A VB6 form that is not ported reads them in the new container's scale: 200, 300 twips in a form is 13.33333, 20 in a PictureBox whose `ScaleMode` is pixels. A Line's ends are given again in the new container's scale.|
|Stacking|On top of the controls of its new container, even where that is the container it was in. On a form in a format before 2026.1, a windowless control stays under the windowed ones.|
|Unchanged|`Visible`, every `TabIndex`, and the removal of a control added at run time.|
|Focus|A control that has the focus and is placed in a Frame or a PictureBox keeps it, and no LostFocus or GotFocus is raised.|
|Order|The control is listed last in its new container, so `FormDefinition.Controls` and a tie of `TabIndex` follow the new order (RDForms' own).|

`SetContainer` refuses with error 425, Invalid object use, and changes nothing, where the container is `Nothing`, holds no controls (a TextBox, a menu item) or none of the control's class (a page outside a MultiPage, another control in one), is the control itself or a control it holds, or is another form or a control of another form.

> [!NOTE]
> **Not implemented.** A control that has the focus keeps it when it is placed back in the form, too. In VB6, a TextBox placed from a Frame back in the form, outside the Frame's area, raised LostFocus and gave the focus to the Frame (observed once).

## Common properties

|Property|Behaviour|
|---|---|
|`Visible`, `Enabled`|Hide or disable the control, and every control it holds. A disabled form takes no input in any of its controls.|
|`Opacity`|RD-VBA addition. How solid the control is drawn: a Single from 0, not seen, to 1, solid, which is the default. See [Opacity](#opacity).|
|`BackColor`, `ForeColor`|A system colour is drawn in the palette of the form's theme variant, light or dark (see [Theme](#theme)). The light one is Windows 11's default palette, on every platform.|
|`Font`|The control's font, held at the size VB6 draws it at: see [Fonts](fonts.md).|
|`ToolTipText`|Shown as the control's tooltip; an empty text shows none.|
|`MousePointer`|The pointer over the control. Custom (99) shows the pointer made from the control's `MouseIcon`, and the arrow where it has none. Default (0) shows the pointer of the control's nearest container whose `MousePointer` is not Default: its Frame or its PictureBox, then the form. Where none has one, the control shows its own, such as a TextBox's I-beam.|
|`MouseIcon`|An icon or a cursor; any other picture, such as a bitmap, is error 380. The pointer made from it is 32 pixels square: the picture's 32-pixel image, or else its first image scaled to 32. An icon points with its centre, and a cursor with its own hot spot, scaled with its image.|
|`ControlSource`, `RowSource`|RD-VBA addition, from MSForms. A TextBox, CheckBox, OptionButton, ListBox, ComboBox or scroll bar has a `ControlSource`, and a ListBox or a ComboBox a `RowSource`: a String, "" by default, that an [MSForms import](../import/msforms.md) sets. It is kept as text and binds and fills nothing.|

### Opacity

**RD-VBA addition.** VB6's controls have no `Opacity`. Every control a running program shows has it: each intrinsic control, a Line and a placed UserControl that is visible at run time. A form, a menu item and a Timer have none.

|Case|Effect|
|---|---|
|0 to 1|The whole control is drawn that solid over what is under it: its background, border, caption and picture, and every control it holds. 0 is not seen, 1 is solid.|
|Outside 0 to 1|Error 380, Invalid property value, and the value is unchanged. A designer refuses it too. A form's file that holds one keeps the line as written.|
|Mouse|A control at 0 still takes the mouse and raises its mouse events. Only `Visible` False stops it taking the mouse.|
|Order|Unchanged: a control at any `Opacity` keeps its place in the stack.|

## Run-time controls

[`FormDefinition.AddControl`](../api/RDCore.Forms.Model.FormDefinition.yml) and `RemoveControl` add and remove controls as a program's `Controls.Add` and `Controls.Remove` do. A shown form's view places and removes the controls at once.

|Rule|Behaviour|
|---|---|
|Class|Named by its ProgID, such as `RDForms.CommandButton`, without regard to case. A menu's or a form's class is refused.|
|Name|Any name that no other control or menu item has, compared without regard to case, even one that starts with a digit, holds a space, is a keyword, or is the form's own name. An empty name is refused, and so is a name of white space only (RDForms' own).|
|Container|The form, or a Frame, a PictureBox or a MultiPage's page of the form. A page's container is a MultiPage, which takes no other control.|
|Defaults|Hidden, at 0, 0, and 80 by 32 pixels (1200 by 480 twips) where the class has an extent. The next `TabIndex` after the form's others. A caption or a text is "".|
|Stacking|On a form in the format 2026.1, on top of the controls already in its container. On any other form, under the windowed ones if it is windowed, and under them all if it is windowless.|
|Order|`FormDefinition.Controls` holds the controls of the form's file depth first, then those added, in the order added, whatever their container. A MultiPage's pages are not among them: [`Pages`](containers.md#multipage) has them.|
|Events|An added control raises its events to the window's sink as the form's other controls do. Adding one raises no event of the form.|
|Renaming|On an RDForms form, a program's assignment of `Name` renames a control it added ([`FormDefinition.RenameControl`](../api/RDCore.Forms.Model.FormDefinition.yml)), as Microsoft Forms 2.0 does: to any name, one taken, one that is not a legal name, or "". The control is then found by its new name only. A control of the form's file, or an element of a control array, keeps its name.|
|Removal|Only a control added at run time, with the controls it holds, and not an element of a control array. The other `TabIndex` values close up. A control that had the focus gives it to the first control of the tab order that takes it (RDForms' own).|

|Error|When|
|---|---|
|711|No VB class has the ProgID.|
|720|The class is a menu's or a form's, or a panel's on a form that is not in the format [2026.1](../format/index.md#20261).|
|382|The `Name` assigned is that of a control of the form's file, or of an element of a control array: *Could not set the Name property. Can not set property at runtime.*|
|721|The container holds no controls, such as a CommandButton, or not that class: a page outside a MultiPage, or another control in one.|
|727|The name is taken.|
|728|The name is empty, or white space only.|
|729|The control to remove was not added at run time, or is an element of a [control array](#control-arrays), even one a program's `Load` added.|
|730|No control has the name to remove, or it was removed already.|
|740|The control to remove holds a control that was not added at run time. Nothing is removed.|
|-2147467262 (&H80004002)|The name to remove is a control array's: *No such interface supported*.|

A ListBox added is snapped to whole rows as it is added, on a form shown or not, as VB6 snaps it: 450 twips are 30 pixels. The form's window snaps it, so a [`FormDefinition`](../api/RDCore.Forms.Model.FormDefinition.yml) that has no [`RDFormsFormWindow`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml) yet keeps its 32 pixels until its window is made.

> [!NOTE]
> **Not implemented.** The `Controls` collection itself, error 735 for a control used after its removal, and the controls of a form's file coming back after Unload and Load belong to the runtime that runs the program.

## For a designer

The model says of each class and property what a visual designer needs to show and set them.

|Member|What it gives|
|---|---|
|[`PropertyDefinition.Editor`](../api/RDCore.Forms.Model.PropertyDefinition.yml)|The kind of editor that sets the property: text, number, choice, colour, font, picture or list. It comes from the property's value type.|
|`PropertyDefinition.Choices`|The values of a choice, and the system colours of a colour, as a document writes them.|
|`PropertyDefinition.RefusalOf`|Why a form document cannot hold a text as the property's value, in the current UI culture; nothing where it can.|
|`PropertyDefinition.Description`, `ComponentInstance.NameDescription` and `IndexDescription`|What a property, a component's name and its index are for, in the current UI culture: English, or French.|
|`PropertyDefinition.Category` and its `Title`|The group a property grid shows the property under, and the group's title in the current UI culture.|
|`PropertyDefinition.RunTimeOnly`|True for a property a designer does not show and a form's file does not hold: `SelStart`, `SelLength` and `SelText`.|
|[`ComponentClass.DefaultEvent`](../api/RDCore.Forms.Model.ComponentClass.yml)|The event whose handler a double click opens: `Load` for a form, `Click` or `Changed` for most controls. Some classes have none.|
|[`ComponentClasses.AddableTo`](../api/RDCore.Forms.Model.ComponentClasses.yml)|The controls to offer for a container: a MultiPage is offered the `Page` alone, and a form, a Frame, a PictureBox or a `Page` every control but the `Page`, the Data control and the four [panels](layout.md#panels).|

`FormDesign`, in `RDCore.Forms.Design`, answers a designer from the text of a form's document:

|Member|What it gives|
|---|---|
|`EmptyForm`|The text of a new form's document: an empty form with a size, and its name as its caption.|
|`PropertiesOf`|The properties of the selected controls, those they share, with their values, descriptions and choices.|
|`EventsOf`|The events of a control or of the form that a handler can be written for, with their parameters. The default one is marked.|
|`Classes`|The toolbox: each class with its label, its group and the size of a new control.|
|`Elements`|Where each control's element is in the text, its place in the tab order, and whether Tab stops at it.|
|`Set`, `Place`, `Add`, `Delete`|The replacements of the text that make the change, or a sentence that says why it is refused. The rest of the text stays as it is. `Set` takes a font as a `FormFont`, or as the document writes it, and a picture as the [path of its file](../format/index.md#pictures-by-path).|
|`SetItems`|The same, for the items of a ListBox or a ComboBox. `PropertiesOf` gives them as the rows of a table, and they come back in their new order. An item keeps what no column shows, such as its icon.|
|`Order`|The same, to bring controls to the front or send them to the back of their container.|
|`Copy`, `Paste`|The elements of controls as a text, and the replacements that add such a text to a container. A control whose name the form has gets the next free one.|

A panel without a name has a number in their place, `DesignControl.OfPanel`: its place among those of the document, from 0. An edit can change it, and says the new one of what it selects.

A page is `DesignControl.OfPage`: its MultiPage, and its place among the pages, from 0. Two MultiPages can have pages of one name, so a page's name alone finds it only where no other page and no control has that name.

[`DesignForm`](../api/RDCore.Forms.Avalonia.Design.DesignForm.yml), in `RDCore.Forms.Avalonia.Design`, draws the form of a document without running its code. It works on the UI thread of an [`RDFormsApplication`](../api/RDCore.Forms.Avalonia.RDFormsApplication.yml), which a process with no screen starts on Avalonia's headless platform.

|Member|What it gives|
|---|---|
|`Read`|Shows a document's text. Where the text holds no form, the last one stays. With a [`FormPictureOpener`](../api/RDCore.Forms.Model.FormPictureOpener.yml), it also shows the [pictures the document names by path](../format/index.md#pictures-by-path). It asks for them only where the text is not the one shown, and after `ForgetPictureFiles`.|
|`ForgetPictureFiles`|Has the next `Read` of the same text ask for its pictures again. A host calls it when a picture file was changed, added or deleted.|
|`ShowPage`|Shows a page of a MultiPage. The document doesn't change.|
|`Draw`|The picture of the form, its menu bar included, at the scale given.|
|`DrawContainer`|The same picture, of the part of one container that shows its controls, without them: a designer shows them elsewhere over it during a drag.|
|`Places`|Where the form, each control and each panel without a name are in the picture, with the cells of each and what decides where it is.|
|`IsDark`|Set to true where the editor is in a dark theme: a form whose [`Theme`](#theme) is `System` is then drawn dark.|
|`Drop`|The slots of a container for the controls that are dragged, or for a new one: where the mouse means each, where the controls land, and where the others go.|
|`Move`, `Add`, `Place`, `Step`|The replacements that put controls in a slot, add one, place and size them, or move them by an arrow key. Places are the picture's.|
|`Arrange`|The replacements that align controls with the last one, give them its size, or make the gaps between them equal.|
|`SetAnchor`|The replacements that hold controls to other sides of their container, where they are. `FormDesign.SetsWithPicture` is true for `Anchor`.|

These answer for the text that is shown, and refuse any other: a slot's number and a place in the picture are good for one text. They don't read the form again.

## Control arrays

Controls that share a name and each have an `Index` are a control array, a [`FormControlArray`](../api/RDCore.Forms.Model.FormControlArray.yml): `FormDefinition.ArrayOf` gives it by name, compared without regard to case, and the same object each time. Menu items are in [menu arrays](menus.md#menu-arrays). A program's `Load` and `Unload` of an element are its `Load` and `Unload`.

```csharp
var buttons = form.ArrayOf("cmdAction")!;
var copy = buttons.Load(3);  // Load cmdAction(3)
buttons.Unload(3);           // Unload cmdAction(3)
```

- `Elements` are in the order of their indexes, whatever the order of the form's file. `Count` is the number of elements loaded, `LBound` the lowest index and `UBound` the highest. A program's `For Each` goes through them in index order.
- `Load` copies the element with the lowest index loaded at the time, with every property set on it but two: the copy is hidden, and its `TabIndex` is the next after the form's others. It goes in the same container, stacked as any [control added at run time](#run-time-controls), and holds none of the controls the element holds. `FormDefinition.Controls` has it after the controls of the form's file, in the order loaded.
- `Unload` takes out an element a program loaded, which `Controls.Remove` does not (729). The other `TabIndex` values close up.

|Statement|Error|
|---|---|
|`Load` of an element that is loaded|360, Object already loaded|
|`Load` with a negative index|341, Invalid control array index|
|`Load` with an index above 32767|6, Overflow|
|`Load` when no element is left to copy|340, Control array element doesn't exist|
|`Unload` of an element of the form's file|362, Can't unload controls created at design time|
|`Unload` of an element that is not loaded|340, Control array element doesn't exist|

A refused `Load` or `Unload` changes nothing.

## Properties set only at design time

Some properties are set only by a designer and a form's file. A running VB6 program can read them and cannot set them: its assignment is error 382. A few it can neither read (error 393) nor set (382). These are the ones RDForms models, as measured in VB6:

|Access from code|Properties|
|---|---|
|Read only|Form and MDIForm: `StartUpPosition`. Form: `ShowInTaskbar`, `MaxButton`, `MinButton`. CommandButton, CheckBox and OptionButton: `ButtonStyle`. ComboBox: `DropDownStyle`. TextBox: `MultiLine`, `ScrollBars`. ListBox and FileListBox: `SelectionMode`. ListBox: `CheckBoxes`. ListBox and ComboBox: `IntegralHeight`. Menu: `WindowList`.|
|Neither read nor set|Menu: `Shortcut`. Timer, ImageList and CommonDialog: `Left`, `Top`. Data: `Negotiate`. DataGrid: `Columns`, which is RDForms' own rule.|

On an RDForms form, a program sets the ones Microsoft Forms 2.0 lets it set: a TextBox's `MultiLine` and `ScrollBars`, a ListBox's `SelectionMode`, `CheckBoxes` and `IntegralHeight`, and a ComboBox's `DropDownStyle`. A Visual Basic 6.0 form, which RDForms renders as its file describes it, keeps VB6's rule for all of them, and its names `Style` for `ButtonStyle`, `DropDownStyle` and `CheckBoxes`, and `MultiSelect` for `SelectionMode`.

The model answers for each class with [`ComponentClass.IsReadOnlyAtRunTime`](../api/RDCore.Forms.Model.ComponentClass.yml) on an RDForms form, `IsReadOnlyAtRunTimeOnAVisualBasic6Form` on a Visual Basic 6.0 form, and `IsNotAvailableAtRunTime`. The `Left` and `Top` of a Timer, an ImageList and a CommonDialog are the same definitions as other controls', and only these classes make them unavailable. The runtime that runs the program refuses an assignment with 382 and a read with 393, by the rule of the form's kind.

## UI Automation

A screen reader or a test tool sees each control as the Win32 control VB6 draws for it, and uses it through the same patterns.

|Control|UI Automation|
|---|---|
|Label|Text, named by its caption.|
|Frame|Group, named by its caption.|
|PictureBox, Image|Image.|
|StatusBar|StatusBar. Each of its items is a Text, named by its caption, or by its tooltip where it has no caption.|
|TreeView|Tree. Each item it shows is a TreeItem, named by its text, with SelectionItem and ExpandCollapse. Selecting an item raises Changed and SelectionChanged, and no ItemClick.|
|ListBox, DirListBox and FileListBox items|SelectionItem. Selecting an item raises the Click a mouse pick raises, once for each change. Selecting the item already selected raises none.|
|ComboBox, DriveListBox|ExpandCollapse. Expanding drops the list and leaves the focus where it is: no item or control takes it, and no Validate, LostFocus or GotFocus is raised. A ComboBox raises DropDown, as it does whenever its list drops. Collapsing gives the focus to no control. A disabled one refuses both.|
|The button of a ComboBox or a DriveListBox|Named "Open" in the user's language ("Ouvrir" in French).|

## Errors

A member that refuses a value throws a [`FormErrorException`](../api/RDCore.Forms.Model.FormErrorException.yml) that holds VB's error number and description, such as 380 for a `SelectedIndex` outside the items.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | CONTROLS | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
