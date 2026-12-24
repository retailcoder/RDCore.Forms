# ImageList

An `RDForms.ImageList` holds pictures. A form does not show it, and it has no control. A form's file can hold its pictures, and a program can add them:

```vb
ImageList1.ListImages.Add "open", LoadPicture("open.bmp")
Set Picture1.Picture = ImageList1.ListImages("open").Picture
```

## The ImageList

|Member|Behaviour|
|---|---|
|`ListImages`|The pictures, in their order: see [ListImages](#listimages). Read-only (383).|
|`ImageWidth`, `ImageHeight`|The size of the pictures in pixels, as the form's file gives it: 0 by default.|
|`MaskColor`, `UseMaskColor`|The colour left out of the pictures, silver by default, and whether it is: True by default.|
|`BackColor`|The window colour by default.|

It also has `Tag`. It raises no event, and it has no default member. No control draws the pictures by itself, so the size and the colours are kept and change nothing that is shown.

## ListImages

`ListImages` has the same members as a [StatusBar's `Items`](status-bar.md#items), and the same errors.

|Member|Behaviour|
|---|---|
|`Count`|How many pictures there are.|
|`Item(Index)`|The item at an index from 0, or of a name, without regard to case. It is the default member: `ListImages("open")`. No such item is error 381.|
|`Add([Name], [Picture], [Index])`|Adds a picture, last or at `Index`, and returns its item. No picture, or one that is refused, is error 481 (see [Pictures](containers.md#pictures)). An index outside the items is error 381, and a name another item has is error 5.|
|`Remove(Index)`|Removes the item at an index or of a name. No such item is error 381.|
|`Clear`|Removes every item.|

`For Each` gives the items in their order. An item stays the same object as others are added or removed around it.

An item, a `ListImage`, has:

|Member|Type|Default|Meaning|
|---|---|---|---|
|`Name`|String|""|What `ListImages` finds the item by. A name another item has is error 5.|
|`Tag`|String|""|A program's own text.|
|`Picture`|Picture||The picture. `Nothing`, or a picture that is refused, is error 481.|
|`Index`|Long||Its place among the items, from 0. Read-only.|

In Visual Basic 6.0, an item's `Name` is its `Key`, the indexes start at 1, and `Add` takes the index first: `Add([Index], [Key], [Picture])`.

A .NET host reads the items with [`ListImages.Of`](../api/RDCore.Forms.Model.ListImages.yml), and changes one with its `Replace`:

```csharp
using RDCore.Forms.Model;

var images = ListImages.Of(form.Find("ImageList1")!);
images.Replace(0, images[0] with { Name = "open" });
```

> [!NOTE]
> **Not implemented.** A program can read the `Picture` of an item only where it gave the item that picture. Reading one that the form's file holds is an error.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)
