# TreeView

An `RDForms.TreeView` shows a list of items that have items under them, such as folders. [`RDFormsTreeView`](../api/RDCore.Forms.Avalonia.Controls.RDFormsTreeView.yml) is its control. A form's file can hold its items, and a program can add them:

```vb
Dim Fruit As RDForms.TreeItem
Set Fruit = Tree1.Items.Add("fruit", "Fruit")
Fruit.Items.Add "apple", "Apple"
Fruit.Items.Add "pear", "Pear"
Fruit.Expanded = True
```

```vb
Private Sub Tree1_ItemClick(ByVal Item As RDForms.TreeItem)
    Label1.Caption = Item.FullPath
End Sub
```

## The tree

|Member|Behaviour|
|---|---|
|`Items`|The items that are under no other, in their order: see [Items](#items). Read-only (383).|
|`FindItem(Name)`|The item of a name, wherever it is in the tree, without regard to case. No such item is error 381.|
|`SelectedItem`|The selected item, or `Nothing`. `Set` to an item, it expands the items above it and scrolls to it. An item the tree does not have is error 380, and anything but an item is error 13. `Nothing` selects none.|
|`SelectedValue`|The selected item's `Value`, or `Null` where none is selected. Set, it selects the first item of the whole tree that has the value, as [a list's](lists.md#the-bound-value) does. A value no item has is error 380.|
|`PathSeparator`|What `FullPath` puts between two texts: `\` by default.|

It also has `BorderStyle`, `Appearance`, `BackColor`, `ForeColor`, `Font`, and the members of every control that takes the focus. It has no default member.

## Items

The `Items` of the tree and the `Items` of an item have the same members.

|Member|Behaviour|
|---|---|
|`Count`|How many items there are, without those under them.|
|`Item(Index)`|The item at an index from 0, or of a name, without regard to case. It is the default member: `Items("fruit")`. No such item among these is error 381.|
|`Add([Name], [Text], [Index])`|Adds an item, last or at `Index`, and returns it. An item with no `Text` given shows its name. An index outside the items is error 381, and a name another item of the tree has is error 5.|
|`Remove(Index)`|Removes the item at an index or of a name, with all those under it. No such item is error 381.|
|`Clear`|Removes every item, with all those under them.|

`For Each` gives the items in their order. An item stays the same object as others are added or removed around it. The `Items` of an item that was removed are empty, and adding one is error 381.

An item has:

|Member|Type|Default|Meaning|
|---|---|---|---|
|`Name`|String|""|What `Items` and `FindItem` find the item by. A name another item of the tree has is error 5.|
|`Text`|String|""|The text it shows.|
|`Value`|Variant|Its `Text`|What it stands for, such as a key. An object or an array is error 13.|
|`Tag`|String|""|A program's own text.|
|`Expanded`|Boolean|False|Whether the items under it are shown.|
|`Items`|TreeItems||The items under it. Read-only.|
|`Parent`|TreeItem||The item it is under, or `Nothing`. Read-only.|
|`FullPath`|String||The texts of the items above it, then its own, with the tree's `PathSeparator` between them. Read-only.|
|`Index`|Long||Its place among the items beside it, from 0. Read-only.|
|`EnsureVisible`|||A method: expands the items above it and scrolls to it, and does not select it.|

A .NET host reads the items with [`TreeItems.Of`](../api/RDCore.Forms.Model.TreeItems.yml), and changes one with its `Replace`:

```csharp
using RDCore.Forms.Model;

var items = TreeItems.Of(form.Find("Tree1")!);
var fruit = items.FindItem("fruit");
items.Replace(items.IndexOf(fruit), fruit with { Expanded = true });
TreeItems.Of(items.Component, fruit).Add("plum", "Plum");
```

## The mouse and the keys

|Input|Behaviour|
|---|---|
|A left press on an item|Selects it.|
|A press on an item's arrow|Expands or collapses it, and selects nothing.|
|A double click on an item|Expands or collapses it, after DblClick.|
|Up, Down, Home, End, Page Up, Page Down|Move the selection over the items shown.|
|Right|Expands the selected item, or selects the first item under it.|
|Left|Collapses the selected item, or selects the one it is under.|
|A character|Selects the next item shown whose text starts with it, without regard to case.|

Collapsing an item above the selected one selects the item collapsed. Where the selected item is removed, none is selected.

## Events

|Event|Raised|
|---|---|
|ItemClick(Item)|After MouseUp, for a click of the left button on an item. A press and a release on two items raise none, and neither does an arrow or a key.|
|Changed, SelectionChanged|Once each time another item is selected, or none, by the user or by code.|
|DblClick|For a double click. Its first click raises ItemClick, and its second does not.|
|The other events|Those of every control that takes the focus: see the [catalogue](index.md#catalogue).|

> [!NOTE]
> **Not implemented.** Pictures, check boxes, sorting, and events for an item that expands or collapses. The importers do not read the TreeView of a Visual Basic 6.0 form (MSCOMCTL.OCX): it is kept as an `UnmodelledComponent`.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)
