# StatusBar

An `RDForms.StatusBar` shows a row of items, such as a message and a position, at the bottom of a form. [`RDFormsStatusBar`](../api/RDCore.Forms.Avalonia.Controls.RDFormsStatusBar.yml) is its control. A form's file can hold its items, and a program can add them:

```vb
Status1.Items.Add "message", "Ready"
Status1.Items("message").Spring = True
Status1.Items.Add "row", "Row 1"
```

```vb
Private Sub Status1_ItemClick(ByVal Item As RDForms.StatusBarItem)
    If Item.Name = "row" Then Item.Caption = "Row 2"
End Sub
```

## The bar

|Member|Behaviour|
|---|---|
|`Items`|The items, in their order: see [Items](#items). Read-only (383).|
|`Caption`|A text shown over all the items, such as a menu item's description. Empty, which is the default, the items are shown again.|
|`Dock`|The edge the bar is docked to: the bottom by default. See [Dock](layout.md#dock), and [A StatusBar and a grid](layout.md#a-statusbar-and-a-grid). In a document that is not in the format [2026.1](../format/index.md#20261), it is written `Align`, and the bar is docked as an [aligned PictureBox](containers.md#an-aligned-picturebox) is.|

It also has `Font`, `Enabled`, `MousePointer`, `MouseIcon`, `ToolTipText`, and the members of every control. It takes no focus, and it has no default member.

## Items

`Items` has the same members as a TabStrip's `Tabs`, and its errors are a list's.

|Member|Behaviour|
|---|---|
|`Count`|How many items there are.|
|`Item(Index)`|The item at an index from 0, or of a name, without regard to case. It is the default member: `Items("row")`. No such item is error 381.|
|`Add([Name], [Caption], [Index])`|Adds an item, last or at `Index`, and returns it. An item with no `Caption` given shows its name. An index outside the items is error 381, and a name another item has is error 5.|
|`Remove(Index)`|Removes the item at an index or of a name. No such item is error 381.|
|`Clear`|Removes every item.|

`For Each` gives the items in their order. An item stays the same object as others are added or removed around it.

An item has:

|Member|Type|Default|Meaning|
|---|---|---|---|
|`Name`|String|""|What `Items` finds the item by. A name another item has is error 5.|
|`Caption`|String|""|The text it shows, as it is: a `&` marks no access key.|
|`ToolTipText`|String|""|Its tooltip. Empty, the bar's own is shown.|
|`Tag`|String|""|A program's own text.|
|`Icon`|Picture|`Nothing`|A picture shown before its text. A picture that is refused is error 481 (see [Pictures](containers.md#pictures)).|
|`Enabled`|Boolean|True|False dims it, and a click on it raises no ItemClick.|
|`Visible`|Boolean|True|A hidden item takes no room, and keeps its index.|
|`Width`|Double|96|Its width in pixels. A negative one is error 380.|
|`AutoSize`|Boolean|False|True makes it as wide as its icon and text, whatever its `Width`.|
|`Spring`|Boolean|False|True gives it a share of the width the other items leave, whatever its `Width` and `AutoSize`. The items that are `Spring` share it equally.|
|`Alignment`|Integer|0|Where its icon and text are: 0 at the left, 1 at the right, 2 in the centre. Any other value is error 380.|
|`Index`|Long||Its place among the items, from 0. Read-only.|

A .NET host reads the items with [`StatusBarItems.Of`](../api/RDCore.Forms.Model.StatusBarItems.yml), and changes one with its `Replace`:

```csharp
using RDCore.Forms.Model;

var items = StatusBarItems.Of(form.Find("Status1")!);
items.Replace(1, items[1] with { Caption = "Row 2" });
```

## Events

|Event|Raised|
|---|---|
|ItemClick(Item)|After MouseUp, for a click of the left button on an enabled item. A press and a release on two items raise none, and neither does the `Caption` over the items.|
|DblClick|For a double click. Its first click raises ItemClick, and its second does not.|
|MouseDown, MouseMove, MouseUp|As on any control.|

> [!NOTE]
> **Not implemented.** The importers do not read the StatusBar of a Visual Basic 6.0 form (MSCOMCTL.OCX): it is kept as an `UnmodelledComponent`.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)
