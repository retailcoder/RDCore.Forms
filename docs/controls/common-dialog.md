# CommonDialog

An `RDForms.CommonDialog` shows the system's dialogs that choose a file. It is placed on a form and shows nothing itself. Its window runs its methods: [`RDFormsFormWindow.ShowCommonDialogAsync`](../api/RDCore.Forms.Avalonia.Rendering.RDFormsFormWindow.yml).

```vb
CommonDialog1.Filter = "Text (*.txt)|*.txt|All files|*.*"
If CommonDialog1.ShowOpen Then
    Text1.Value = CommonDialog1.FileName
End If
```

## Methods

|Method|Behaviour|
|---|---|
|`ShowOpen`|Chooses a file to open. True once `FileName` is the file chosen, and False where the user cancels.|
|`ShowSave`|Chooses the file to save to, with the same result.|
|`ShowPrinter`|Error 482, "Printer error": RDForms has no printer dialog.|

A dialog that is cancelled changes no property. The CommonDialog neither reads nor writes the file.

## Properties

|Property|Type|Default|Meaning|
|---|---|---|---|
|`FileName`|String|""|The file the dialog starts with. Once a file is chosen, its full path.|
|`FileTitle`|String||The name in `FileName`, without its folder. Read-only (383).|
|`Filter`|String|""|The types of file: a description and its patterns for each, separated by `\|`, with `;` between two patterns. Empty, every file is listed.|
|`FilterIndex`|Integer|1|The position in `Filter`, from 1, of the type the dialog starts with. A position that `Filter` does not have is the first type.|
|`InitDir`|String|""|The folder the dialog starts in, where `FileName` has none. A folder that is not a full path, or that does not exist, is ignored.|
|`DefaultExt`|String|""|For `ShowSave`, the extension added to a name typed without one, such as `txt`.|
|`Caption`|String|""|The dialog's title. Empty, the system's own.|
|`OverwritePrompt`|Boolean|True|For `ShowSave`, whether the dialog asks before it accepts the name of an existing file.|
|`CancelError`|Boolean|False|Whether a cancelled dialog is error 32755, "Cancel was selected.", as code written for Visual Basic 6.0 can expect.|

## Errors

|Error|Raised for|
|---|---|
|32755|A cancelled dialog, where `CancelError` is True.|
|76|A chosen file with no path on this machine, such as one on a phone.|
|445|A system with no file dialog. It is an error so that it does not look like a cancelled dialog.|
|450|An argument.|

## What the system decides

The dialog is the one of the system the program runs on, and each system takes the properties in its own way.

- After `ShowSave`, `FilterIndex` is the position of the type the user chose, where the system tells it. After `ShowOpen` it does not change.
- `InitDir`, the name in `FileName` and `Caption` are suggestions, which a system can ignore.
- `DefaultExt` and `OverwritePrompt` depend on the system's own dialog.

## While the dialog is open

The call waits until the user closes the dialog, and the thread that shows the forms stays free. Code cannot close the dialog: a program that is stopped while one is open waits until the user closes it, or until its process ends.

> [!NOTE]
> **Not implemented.** `ShowColor`, `ShowFont` and the choice of several files at once. The importers do not read the CommonDialog of a Visual Basic 6.0 form (COMDLG32.OCX): it is kept as an `UnmodelledComponent`.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
