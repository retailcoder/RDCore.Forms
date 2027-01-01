# Timers, scroll bars and shapes

A Timer raises an event at an interval, a scroll bar and a SpinButton set a value, a ProgressBar shows one, and a Shape and a Line draw figures. The Line's drawing and the scroll bar's focus, drag and keys were measured with VB6.

## Timer

[`RDFormsTimer`](../api/RDCore.Forms.Avalonia.Controls.RDFormsTimer.yml) draws nothing and takes no focus.

- It raises Timer every `Interval` milliseconds while it is on a shown form, its own `Enabled` is True and its `Interval` is more than 0.
- A new value for `Enabled` or `Interval` begins a new interval. Stopping it drops a tick still waiting to be raised.
- A tick lands on the system timer's tick, as a VB6 Timer's does: on Windows, about every 15.6 milliseconds.
- A tick is raised on the UI thread after input and rendering.
- As in VB6, a Timer never raises its event inside that event, even under `DoEvents`, and no tick is queued. The interval runs from the handler's return, also for an `Interval` set inside the handler.

The interval is counted on the system's clock. [`RDFormsControl.SetTimeProvider`](../api/RDCore.Forms.Avalonia.Controls.RDFormsControl.yml) sets another `TimeProvider` on a window, for the Timers and the [ProgressBars](#progressbar) on it.

## ScrollBar

[`RDFormsScrollBar`](../api/RDCore.Forms.Avalonia.Controls.RDFormsScrollBar.yml) shows a scroll bar, horizontal or vertical. VB6's HScrollBar and VScrollBar are a ScrollBar with an `Orientation` of 1 (horizontal) and 0 (vertical).

- `Orientation` is Horizontal, Vertical or Auto, the default. An Auto bar is horizontal where it is wider than it is tall, and vertical otherwise; it turns when its size changes from one to the other.
- The component's `Value` is the bar's. Moving the thumb sets it, to a whole number, and a change from code moves the thumb.
- Its arrows move it by `SmallChange`, and a click on its track by `LargeChange`. Each raises Changed, and so does a change from code.
- Dragging the thumb raises Scroll at each whole number it reaches, and no Changed. Released, it raises one Changed.
- `Min` is at its left or top end and `Max` at its right or bottom end, so a `Min` greater than `Max` runs it the other way.
- It takes the focus, and raises GotFocus and LostFocus.
- With the focus, the arrow keys move it by `SmallChange` and Page Up and Page Down by `LargeChange`: Left, Up and Page Up toward `Min`, and the others toward `Max`. Home takes it to the lower of `Min` and `Max`, and End to the higher. Each raises Changed where the value changes; a move stops at the end.
- It raises KeyDown, KeyPress and KeyUp, the form's first where its `KeyPreview` is True. KeyDown comes before the key moves it, and KeyUp after. A `KeyCode` of 0 left by the form's KeyDown or its own cancels the key: the bar does not move, and KeyUp is still raised.

RDForms' own, not measured with VB6: a thumb released where it started raises no Changed.

## ProgressBar

[`RDFormsProgressBar`](../api/RDCore.Forms.Avalonia.Controls.RDFormsProgressBar.yml) shows how far a program is. It fills as its `Value` goes from `Min` to `Max`.

```vb
Dim i As Long
ProgressBar1.Max = 100000
For i = 1 To 100000
    ' The work goes here.
    ProgressBar1.Value = i
Next
```

A form draws nothing while a program computes, until `DoEvents` or the end of the program. The ProgressBar is the exception: setting its `Value` draws everything that waits to be drawn on the program's forms, such as a Label's new `Caption`. It handles no key, no click and no Timer. Items added to a TreeView still wait for `DoEvents` or the end of the program. The forms are drawn so, all together, some 30 times a second at most, so a loop can set every `Value`.

|Property|Default|Meaning|
|---|---|---|
|`Value`|0|A Double from `Min` to `Max`. Any other value is error 380. It is the default member.|
|`Min`, `Max`|0 and 100|Doubles. Setting one does not change `Value`: a bar whose `Value` is then outside them is empty or full. With a `Min` greater than `Max`, the bar fills as `Value` goes down. With both the same, it is empty.|
|`Orientation`|Auto|As a ScrollBar's. A horizontal bar fills from the left, and a vertical one from the bottom.|
|`Dock`|None|[Docks](layout.md#dock) the bar to an edge. It is `Align` in a document that is not in the format [2026.1](../format/index.md#20261) and in the code of a VB6 form that is not ported, where the bar is docked as [an aligned PictureBox](containers.md#an-aligned-picturebox).|
|`BorderStyle`, `Appearance`|None, 3-D|A single border is a sunken edge when 3-D, and one pixel wide when flat.|

It raises Changed when its `Value` changes. It has no Click, and does not take the focus.

A .NET host that keeps the UI thread waiting while a program runs calls [`RDFormsFormWindow.DrawProgress`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml), and calls it again after the time it returns. Otherwise the last `Value` of a loop can stay undrawn until the UI thread handles its events again.

RDForms' own, not measured with VB6: what a `Min` or a `Max` past `Value` does.

## SpinButton

[`RDFormsSpinButton`](../api/RDCore.Forms.Avalonia.Controls.RDFormsSpinButton.yml) is two arrows that move a value, from MSForms. `Value`, `Min`, `Max` and `SmallChange` are Longs.

|Case|Behaviour|
|---|---|
|The up or right arrow|Raises SpinUp, then moves `Value` by `SmallChange` toward `Max`.|
|The down or left arrow|Raises SpinDown, then moves `Value` by `SmallChange` toward `Min`.|
|A move past `Min` or `Max`|Stops at the end. An arrow at the end still raises its SpinUp or SpinDown.|
|`Min` greater than `Max`|The arrows move `Value` the other way.|
|Changed|Raised when `Value` changes, by an arrow or by code, and only then.|
|An arrow held down|Repeats. The second move comes five times `Delay` milliseconds after the press, and the others every `Delay` milliseconds (50 by default).|
|`Orientation`|Vertical puts the arrows one above the other, and Horizontal side by side, the down arrow on the left. Auto, the default, puts them side by side where the control is wider than it is tall.|
|The focus|It takes it, and raises GotFocus and LostFocus, KeyDown, KeyPress and KeyUp. The Up and Right keys spin it up, and the Down and Left keys down.|

Its behaviour is RDForms' own, not measured with MSForms. The arrows are drawn in its `ForeColor` on its `BackColor`.

## Shape

[`RDFormsShape`](../api/RDCore.Forms.Avalonia.Controls.RDFormsShape.yml) is windowless and takes no input: a click on it is a click on what is under it.

|Property|Drawn|
|---|---|
|`Shape`|A rectangle or an oval fills the control. A square, a rounded square or a circle is as wide as the control's shorter side, centred. A rounded figure's corners have a radius of a tenth of its shorter side.|
|`BackStyle`, `BackColor`|Opaque fills the figure with `BackColor`, under its fill.|
|`FillStyle`, `FillColor`|Solid fills the figure. A line style draws one-pixel lines eight pixels apart, from the control's top left corner.|
|`LineStyle`, `BorderColor`, `LineWidth`|The border is drawn inside the control, `LineWidth` pixels wide. A one-pixel border is dashed as GDI dashes it; a wider one is solid. Inside Solid draws as Solid, and Transparent draws no border.|

## Line

[`RDFormsLine`](../api/RDCore.Forms.Avalonia.Controls.RDFormsLine.yml) draws a line pixel for pixel as VB6 draws it. It is windowless and takes no input.

- `X1`, `Y1`, `X2` and `Y2` are in the container's scale: the form's or a PictureBox's `ScaleMode`, and pixels in a Frame (twips on a VB6 form that is not ported). A user scale's unit is the container's inside over its `ScaleWidth` and `ScaleHeight`, in single precision, from `ScaleLeft` and `ScaleTop`.
- Each end is held as whole twips, rounded half to even, and drawn on the nearest pixel. The line follows its ends and its container's scale as they change.
- A one-pixel line covers every pixel from its first end up to its second, the second left out. Its `LineStyle` dashes it from the first end: Dash is 18 pixels on and 6 off, and Dot 3 and 3.
- A wider line is solid whatever its `LineStyle`, and covers both ends. Across, it covers `LineWidth` rows centred on the end's row, the extra one above where the width is even. A vertical line covers as many columns, the extra one to the left.
- Inside Solid draws as Solid, and Transparent draws nothing. Every `DrawMode` draws as Copy Pen (13).

## Converting from MSForms

The names an MSForms ScrollBar and SpinButton take in RDForms (see [Converting from MSForms](index.md#converting-from-msforms)):

|MSForms|RDForms|
|---|---|
|`ScrollBar`|`RDForms.ScrollBar`, with its members of the same name.|
|`SpinButton`|`RDForms.SpinButton`, with its members of the same name.|
|`Value`, `Min`, `Max`, `SmallChange`, `LargeChange` and the other members of the same name|The same.|

> [!NOTE]
> **Not implemented.** A scroll bar's and a SpinButton's BeforeDragOver, BeforeDropOrPaste and Error are declared and never raised.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
