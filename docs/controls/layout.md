# Layout
<sup>_Ce document est disponible en [français](layout.fr.md)_</sup>

In MS-VBA, a control stays at its `Left` and `Top`, and code in the form's `Resize` moves it. In RDForms, the form places its controls itself: each control says which sides it holds to, or a panel arranges the controls in it. Neither takes any code.

All of this is for a form in the format [2026.1](../format/index.md#20261). Lengths are in pixels.

|To get|Use|
|---|---|
|A control that stays where it is|`Left` and `Top`, as in MS-VBA|
|A button that stays in the corner, or a box that grows with the form|[`Anchor` and `Margin`](#anchor-and-margin)|
|A toolbar or a status bar along a whole edge|[`Dock`](#dock)|
|A form that gets no smaller than its controls|[`MinWidth` and `MinHeight`](#the-size-of-the-form)|
|A row of buttons, labels beside their boxes, and other groups|[A panel](#panels)|

## Anchor and Margin

`Anchor` names the sides of the form that a control holds to. `Margin` says how far from them it is.

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="NotesForm" Caption="Notes" Width="480" Height="320">
  <TextBox Name="txtNotes" MultiLine="True" Anchor="Left, Top, Right, Bottom" Margin="8, 8, 8, 60" />
  <CommandButton Name="cmdOK" Caption="OK" Anchor="Right, Bottom" Margin="0, 0, 20, 20" />
</Form>
```

|The inside of the form|`txtNotes`|`cmdOK`|
|---|---|---|
|480 x 320|At 8, 8, and 464 x 252|At 364, 268|
|600 x 400|At 8, 8, and 584 x 332|At 484, 348|

|`Anchor`|As the form is resized, the control|
|---|---|
|`Left, Top`, the default|Stays where it is.|
|`Right`|Keeps its width and its distance from the right side.|
|`Left, Right`|Keeps both distances: it gets wider or narrower.|
|`None`|Keeps its centre at the same distance from the middle. With no `Left`, it is centred.|

`Top` and `Bottom` work the same way for the height. A Frame, a PictureBox or a page is to its controls what the form is here.

`Margin` is one number for four equal distances, such as `Margin="8"`, or all four, in the order left, top, right, bottom. For each side the control holds to, write the distance in `Margin` and leave out `Left` and `Top`:

- A `Left` that is written wins over the margin's left distance. It also wins over the right one on a control held to the right alone.
- On a control held to both sides, a `Width` that is written wins over the right distance.

## Dock

A docked control takes a whole edge of the form, and keeps its own thickness.

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="EditorForm" Caption="Editor" Width="480" Height="320">
  <PictureBox Name="picTools" Dock="Top" Height="40" />
  <StatusBar Name="StatusBar1" />
  <TextBox Name="txtNotes" MultiLine="True" Anchor="Left, Top, Right, Bottom" />
</Form>
```

`Dock` is `None`, `Top`, `Bottom`, `Left` or `Right`. A StatusBar is docked to the bottom unless it says otherwise, and any other control is not docked.

- The first docked control of the document is the outermost. Here, the toolbar is above everything else.
- What the docked controls leave is the room of the others. `txtNotes` holds to the four sides of that room, so it fills it: it is at 0, 40, and 480 x 256. Hide the toolbar, and it takes its place.
- A docked control does not move a control that has a `Left` and a `Top`: one at 0, 0 is behind the toolbar, or over it. Use `Margin` to keep a control beside its docked neighbours.
- `Anchor` and `Margin` of a docked control are kept and have no effect.

Any control that has a place and a size can be docked, in any container but a [StackPanel or a WrapPanel](#stackpanel). `Dock` has the numbers of VB6's `Align`, which an RDForms form does not have. For a VB6 form that is not ported, see [An aligned PictureBox](containers.md#an-aligned-picturebox).

## The size of the form

`MinWidth`, `MinHeight`, `MaxWidth` and `MaxHeight` of a form stop the user and the code alike. With 0, the default, there is no limit. Code that asks for a size past a limit gets the limit, without an error.

In the document, they measure the inside of the form, as its `Width` and `Height` do there. In code, all of them measure the whole window. This keeps a form from getting smaller than it opens:

```vb
Private Sub Form_Load()
    Me.MinWidth = Me.Width
    Me.MinHeight = Me.Height
End Sub
```

## Resize

`Form_Resize` is raised once for each change of the form's size, after the layout: every control is in its final place, and nothing moves afterwards to undo what the handler does. Most forms don't need one. For the whole order, see [The order of the layout and Resize](form-events.md#the-order-of-the-layout-and-resize).

## Panels

A panel is a container that places the controls in it. It draws nothing unless it has a `BackColor`, and can be in another panel.

|Panel|Places its controls|Take it for|
|---|---|---|
|[`StackPanel`](#stackpanel)|One after the other, down or across|A row of buttons, a column of check boxes|
|[`WrapPanel`](#wrappanel)|The same, with a new line where one is full|Many small controls in a width that changes|
|[`DockPanel`](#dockpanel)|On its edges, by their `Dock`|Bars around the rest of a form|
|[`GridPanel`](#gridpanel)|In rows and columns|Labels beside their boxes|

- A panel has `Anchor`, `Margin`, `Dock`, `Width` and `Height`, as a control has. It does not take the size of what is in it: without a size, it is 288 x 192. What goes past its edge is not shown.
- `Padding` is the distance inside its edge, written as a `Margin`. `Spacing`, of a StackPanel and a WrapPanel, is the distance between two controls.
- A control that is hidden takes no room, and the others close up.

### StackPanel

Two buttons that stay in the corner of their form, 8 pixels apart:

```xml
<StackPanel Orientation="Horizontal" Spacing="8" Width="200" Height="32" Anchor="Right, Bottom" Margin="0, 0, 12, 12">
  <CommandButton Name="cmdOK" Caption="OK" />
  <CommandButton Name="cmdCancel" Caption="Cancel" />
</StackPanel>
```

`Orientation` is `Vertical` by default: from top to bottom. The order is the document's. The panel reads a control's `Anchor` across the stack only: in a vertical one, `Anchor="Left, Right"` makes a control as wide as the panel, and `Anchor="None"` centres it. `Left`, `Top` and `Dock` of a control have no effect there.

### WrapPanel

```xml
<WrapPanel Spacing="8" Padding="8" Height="88" Anchor="Left, Top, Right">
  <CheckBox Name="chkOpen" Caption="Open" Width="96" />
  <CheckBox Name="chkPaid" Caption="Paid" Width="96" />
  <CheckBox Name="chkLate" Caption="Late" Width="96" />
  <CheckBox Name="chkClosed" Caption="Closed" Width="96" />
</WrapPanel>
```

On a form 480 wide, the four boxes are on one line. On a form 320 wide, the fourth starts a second line. A line is as high as its highest control. The panel's own height does not change, so leave room for the lines it can need.

### DockPanel

It works as a form with docked controls does (see [Dock](#dock)), for a part of a form, or around a grid.

### GridPanel

`ColumnWidths` and `RowHeights` list the columns and the rows, with commas between them:

|Written|The column is|
|---|---|
|`96`|96 pixels wide.|
|`Auto`|As wide as its largest control, with its margins.|
|`*`|What the others leave. Two `*` share it equally, and `2*` takes two shares.|

`GridColumn` and `GridRow` of a control name its cell, from 0, which is the default. In its cell, a control is placed by its `Anchor` and its `Margin`, as on a form. To fill the width of the cell, it needs `Anchor="Left, Top, Right"`. A cell can hold several controls, or a panel.

### A StatusBar and a grid

On a form that has rows, or in a grid, the last row ends where a StatusBar at the bottom starts, and takes the bar's place while the bar is hidden. Any other docked control is in no cell either, and lies over the rows and columns at its edge. To keep it beside them, put it and the grid in a DockPanel, the docked control first.

### A panel without a name

A panel in a document often has no `Name`, and that is normal. It only arranges controls, and your code never sees it: it is not in `Controls`, and the controls in it belong to the form or the Frame around it, which is their `Container`. It has no colour, font, `Visible` or `Enabled` of its own.

Give the panel a name when your code has to hide it, colour it or add controls to it. It is then the `Container` of the controls in it.

## A data entry form

Two boxes for a name and a city, a box for notes that takes the height that is left, two buttons and a status bar:

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="CustomerForm" Caption="Customer" Width="400" Height="300" MinWidth="320" MinHeight="240" DefaultButtonName="cmdOK" CancelButtonName="cmdCancel">
  <DockPanel Anchor="Left, Top, Right, Bottom">
    <StatusBar Name="StatusBar1">
      <StatusBar.Items>
        <StatusBarItem Name="message" Caption="Ready" Spring="True" />
      </StatusBar.Items>
    </StatusBar>
    <GridPanel Anchor="Left, Top, Right, Bottom" Padding="12" ColumnWidths="Auto, *" RowHeights="Auto, Auto, *, Auto">
      <Label Name="lblName" Caption="Name" Width="56" Margin="0, 4, 8, 0" />
      <TextBox Name="txtName" GridColumn="1" Anchor="Left, Top, Right" Margin="0, 0, 0, 8" />
      <Label Name="lblCity" Caption="City" Width="56" GridRow="1" Margin="0, 4, 8, 0" />
      <TextBox Name="txtCity" GridRow="1" GridColumn="1" Anchor="Left, Top, Right" Margin="0, 0, 0, 8" />
      <Label Name="lblNotes" Caption="Notes" Width="56" GridRow="2" Margin="0, 4, 8, 0" />
      <TextBox Name="txtNotes" GridRow="2" GridColumn="1" MultiLine="True" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 0, 12" />
      <StackPanel GridRow="3" GridColumn="1" Orientation="Horizontal" Spacing="8" Width="200" Height="32" Anchor="Top, Right">
        <CommandButton Name="cmdOK" Caption="OK" />
        <CommandButton Name="cmdCancel" Caption="Cancel" />
      </StackPanel>
    </GridPanel>
  </DockPanel>
</Form>
```

|The inside of the form|The three boxes are|`txtNotes` is|The buttons|
|---|---|---|---|
|400 x 300|312 wide|144 high|At the right, 12 pixels above the bar|
|600 x 450|512 wide|294 high|The same|

None of the code is about the layout:

```vb
Private Sub cmdOK_Click()
    If Len(txtName.Value) = 0 Then
        StatusBar1.Items("message").Caption = "Enter a name."
        txtName.SetFocus
        Exit Sub
    End If
    Me.Hide
End Sub

Private Sub cmdCancel_Click()
    Unload Me
End Sub
```

## Moving a control from code

`Left`, `Top`, `Width` and `Height` always read where the control is. **`Left` and `Top` count from the corner of what directly holds the control:** the form, the Frame, the panel inside its `Padding`, or the cell of the grid. That holds for a panel without a name too. In the form above, `lblName.Left` and `txtName.Left` are both 0, in two columns: the same `Left` doesn't line up two controls of different cells.

|The control is|`Left`, `Top`|`Width`, `Height`|
|---|---|---|
|On a form, or in a Frame, a PictureBox, a page, a DockPanel or a GridPanel|Set|Set|
|In a StackPanel or a WrapPanel|Error 387|Set|
|Docked to the top or the bottom|`Left` is error 387, and `Top` changes nothing|`Width` is error 387, and `Height` is set|
|Docked to the left or the right|`Top` is error 387, and `Left` changes nothing|`Height` is error 387, and `Width` is set|

```vb
cmdOK.Left = 100                            ' The button goes there, and keeps its distance from there
cmdOK.Width = 120                           ' Held to the right, it grows to the left
cmdOK.Anchor = AnchorRight + AnchorBottom   ' Nothing moves until the form is resized
cmdOK.Margin.Right = 20                     ' The button goes to 20 pixels from the right side
txtCity.GridRow = 2                         ' The box goes to another cell
StatusBar1.Dock = DockTop
```

- A control that code moves holds to its sides from its new place.
- `cmdOK.Margin = 8` sets the four distances, and so does `cmdOK.Margin = "0, 0, 20, 20"`.
- On a control whose `Left` is in the document or was set by code, the left distance of `Margin` has no effect, and the same goes for `Top`. Code that sets `Anchor`, `Dock` or `Container` sets neither.
- Without such a `Left`, a control that holds to the left reads in `Margin` how far it is from that side, and the same goes for `Top`. `cmdOK.Margin = 2` moves a control that has neither to 2 pixels from each side it holds to.
- `Set cmdOK.Container = Frame1` keeps the control's `Left`, `Top` and size, which then count from the Frame. In a StackPanel, the control goes last.
- `StackPanel1.Controls.Add` adds a control at the end of a panel that has a name. In a GridPanel, it goes to the first cell.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
