# File system lists

DriveListBox lists the drives, DirListBox the folders and FileListBox the files of a folder. They read them from the [`IFileSystem`](https://github.com/TestableIO/System.IO.Abstractions) a host gives [`RDFormsFormWindow`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml), [`RDFormsFormView`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormView.yml) or [`RDFormsControls.Create`](../api/RDCore.Forms.Avalonia.Controls.RDFormsControls.yml), and start in that file system's current directory. Without one, they read the machine's file system, from the process's current directory.

```csharp
using System.IO.Abstractions;

var window = new RDFormsFormWindow(form, new FileSystem());
```

The behaviour below was measured with VB6, except where a row says it is RDForms' own.

A program on an RDForms form reads the three controls' `SelectedIndex`, `ItemCount` and `List(Index)`, as a [ListBox](lists.md)'s. The controls' .NET members of the same three are `ListIndex`, `ListCount` and `GetList`. A VB6 form that is not ported keeps VB6's `ListIndex` and `ListCount`: see [A program's calls](#a-programs-calls).

## DriveListBox

[`RDFormsDriveListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsDriveListBox.yml), a drop-down list. It raises Changed, GotFocus, LostFocus, KeyDown, KeyPress and KeyUp.

|Member|Behaviour|Error|
|---|---|---|
|Items|One per drive: its letter in lower case and a colon, then its volume label in brackets, such as `c: [Windows]`. A drive without a label shows its letter alone, and a drive without a letter, as on Linux and macOS, shows its root's path, such as `/` (RDForms' own).||
|`Drive`|The chosen drive, as it shows, or "" where none is chosen; at first, the drive of the current directory. It is set to a letter, alone or followed by a colon and anything, such as `c`, `c:` or `C:\Windows`; a drive without a letter is set to a path on it (RDForms' own). The same drive again raises nothing. Another drive raises Changed (RDForms' own, except from none).|380 for "", 68 for no drive of the list.|
|`SelectedIndex`, `ItemCount`, `List(Index)`|The chosen drive's index, the number of drives, and a drive as it shows (RDForms' own). A `SelectedIndex` of -1 chooses no drive and raises Changed; -1 again raises nothing.|381 for a `SelectedIndex` below -1 or past the drives.|
|`Refresh()`|Reads the drives again, keeping the chosen one. With none chosen, it chooses the first and raises Changed.||

## DirListBox

[`RDFormsDirListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsDirListBox.yml). It raises Changed, Click, GotFocus, LostFocus, KeyDown, KeyPress, KeyUp, MouseDown, MouseMove and MouseUp, and no DblClick.

|Member|Behaviour|Error|
|---|---|---|
|Items|The folders from the root down to `Path`, then the folders `Path` holds, as their names are on disk, sorted without regard to case. A hidden folder is left out.||
|`List(Index)`|A folder's full path: 0 to `ItemCount` - 1 for the folders `Path` holds, -1 for `Path` itself, -2 for the folder above it, and so on up to the root. "" for an index of no folder (RDForms' own).||
|`Path`|The folder shown, without a separator at its end, in the case it was given; the folders above it keep that case. A relative path is taken from the list's own `Path`, so `..` goes up one folder. Setting another folder makes `SelectedIndex` -1 and raises Changed; the same folder again raises nothing.|76 for a folder that does not exist.|
|`ItemCount`|The number of folders `Path` holds.||
|`SelectedIndex`|The selected folder, -1 for `Path`. Setting it raises Click and leaves `Path` as it is.|381 for no folder of the list.|
|`Refresh()`|Reads the folders `Path` holds again.||

A press, a key or a typed character selects a folder and raises Click as on a [ListBox](lists.md#listbox), and a double click on a folder makes it the `Path`, which raises Changed, with no Click for the second release (RDForms' own).

`Dir1.Path = Drive1.Drive` and `File1.Path = Drive1.Drive` go to the file system's current directory where it is on that drive, and to the drive's root where it is not (RDForms' own).

## FileListBox

[`RDFormsFileListBox`](../api/RDCore.Forms.Avalonia.Controls.RDFormsFileListBox.yml). It raises Click, DblClick, GotFocus, LostFocus, KeyDown, KeyPress, KeyUp, MouseDown, MouseMove, MouseUp, PathChange and PatternChange.

|Member|Behaviour|Error|
|---|---|---|
|Items|The names of the files in `Path` that match `Pattern`, as they are on disk, sorted without regard to case. A hidden file is listed only while `Hidden` is True, and a system file only while `System` is True. `Archive`, `Normal` and `ReadOnly` leave the list as it is.||
|`Pattern`|One or more patterns separated by semicolons, such as `*.txt;*.bas`; a file that matches any of them is listed. `*` stands for any characters and `?` for one, without regard to case; `*` and `*.*` also match a name with no extension. Setting it raises PatternChange. Setting the same pattern again raises nothing (RDForms' own).||
|`Path`|The folder, read without a separator at its end. Setting another folder lists its files, selects none, and raises PathChange. A relative path is taken from the list's own `Path`, and the same folder again raises nothing (RDForms' own).|76 for a folder that does not exist.|
|`FileName`|The selected file's name, or "". A file's name becomes the `Pattern`, which lists that file alone, and selects it; it reads back as the name is on disk. A pattern, with `*` or `?`, becomes the `Pattern` and selects nothing. A name with a folder sets `Path` first, which raises PathChange, then PatternChange. A file's name then raises DblClick; the same file again raises nothing. Where only the folder changes, the DblClick is RDForms' own. No Click.|53 for a file that does not exist; 76 for a folder that does not exist.|
|`SelectedIndex`|The selected file, or -1 for none. Setting it raises Click when it moves the selection. See [SelectionMode](#selectionmode) for a multi-select list.|381 for a value outside -1 to `ItemCount` - 1.|
|`Selected(Index)`|Whether a file is selected; .NET's `GetSelected` and `SetSelected`. Setting it raises Click when it changes something. On a single-select list it moves the selection, and clearing the selected file leaves none.|381 for an index outside the files.|
|`ItemCount`, `List(Index)`|The number of files, and a file's name. `List` gives "" outside the list (RDForms' own).||
|`Refresh()`|Reads the folder again, and selects no file. A file made or removed on disk shows only then, or when `Path`, `Pattern`, `Hidden` or `System` changes.||

A press or a key selects a file and raises Click as on a [ListBox](lists.md#listbox), and a double click raises Click, then DblClick. A typed character selects a file as on a ListBox (RDForms' own).

### SelectionMode

With a `SelectionMode` of Multiple or Extended, a FileListBox selects files as a [ListBox with that `SelectionMode`](lists.md#selectionmode) does. `SelectedIndex` is the file with the focus, which is the first file each time the files are listed, and `FileName` is that file's name, selected or not. A press with Ctrl or Shift follows the ListBox's rules (RDForms' own).

|Statement|Effect|
|---|---|
|`SelectedIndex = -1`|Raises Click and changes nothing, also when no file is listed.|
|`SelectedIndex` set to its own value|Does nothing.|
|`SelectedIndex` set to any other value|Raises error 381.|
|`FileName` set to a file|Gives the file the focus and selects nothing.|
|`Selected(Index) = True`|Adds the file and gives it the focus, and raises Click; on a selected file, does nothing.|
|`Selected(Index) = False`|Removes the file and leaves the focus where it is, and raises Click; on a file not selected, does nothing.|

## A program's calls

```vb
Private Sub Drive1_Changed()
    Dir1.Path = Drive1.Drive
End Sub

Private Sub Dir1_Changed()
    File1.Path = Dir1.Path
End Sub
```

No list follows another by itself: these handlers of an RDForms form move the folders to the drive chosen, and the files to the folder. Where the drive has no disk, `Dir1.Path` is an error that the handler can trap.

|Member|On|Read and set|A VB6 form that is not ported|
|---|---|---|---|
|`Drive` As String|DriveListBox, its default member|both|`Drive`|
|`Path` As String|DirListBox, its default member, and FileListBox|both|`Path`|
|`FileName` As String|FileListBox, its default member|both|`FileName`|
|`Pattern` As String, `Archive`, `Hidden`, `Normal`, `ReadOnly`, `System` As Boolean|FileListBox|both|The same names|
|`SelectionMode` As Integer|FileListBox|read|`MultiSelect`|
|`SelectedIndex` As Long|all three|both|`ListIndex` As Integer|
|`ItemCount` As Long|all three|read|`ListCount` As Integer|
|`List(Index)` As String|all three|read|`List`|
|`Selected(Index)` As Boolean|FileListBox|both|`Selected`|
|`IndexAt(X, Y)` As Long|FileListBox|a method: see [Drag and drop](drag-and-drop.md#lists)|None|
|`Refresh`|all three|a method|`Refresh`|

Setting `ItemCount` or `List` is error 383. The items of these lists are text, so they have no `Items`, `SelectedItem` or `SelectedValue`. A `Path` that no folder can have, such as one with a null character, is error 76 (RDForms' own).

On Linux and macOS a drive is its root's path, such as `/`, and `Path` takes and gives that system's paths.

> [!NOTE]
> **Not implemented.** `TopIndex` is error 438.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
