using Avalonia.Platform.Storage;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Dialogs;

// What a CommonDialog asks the system's file dialog for. A Title, a Folder or a SuggestedName is null for the system's own choice; Chosen is one of
// Types, or null where there are none.
internal sealed record FileRequest(bool IsSave, string? Title, string? Folder, string? SuggestedName, IReadOnlyList<FilePickerFileType> Types,
    FilePickerFileType? Chosen, string? DefaultExtension, bool OverwritePrompt);

// The file the user chose: its Path is null where the file has no local path, and its Type where the system does not say which one was chosen.
internal sealed record FileAnswer(string? Path, FilePickerFileType? Type);

// The methods of a CommonDialog that show a dialog.
internal static class CommonDialogs
{
    // Runs one of them. The file is chosen by pick, whose answer is null where the user cancels. The dialog's properties change only once a file is
    // chosen. Every error is the task's.
    internal static async Task<bool> ShowAsync(ComponentInstance dialog, MethodDefinition method, IReadOnlyList<FormValue?> arguments,
        Func<FileRequest, Task<FileAnswer?>> pick)
    {
        MethodArguments.Of(method, arguments);
        if (ReferenceEquals(method, Methods.ShowPrinter))
            throw new FormErrorException(FormError.PrinterError);

        var request = RequestOf(dialog, isSave: ReferenceEquals(method, Methods.ShowSave));
        if (await pick(request).ConfigureAwait(true) is not { } answer)
            return dialog.Get(P.CancelError) ? throw new FormErrorException(FormError.CancelWasSelected) : false;
        if (answer.Path is not { } path)
            throw new FormErrorException(FormError.PathNotFound);

        dialog.Set(P.FileName, path);
        for (var i = 0; i < request.Types.Count; i++)
        {
            if (ReferenceEquals(request.Types[i], answer.Type))
                dialog.Set(P.FilterIndex, (short)(i + 1));
        }
        return true;
    }

    // Asks the system. A window with no file dialog is error 445, so that it does not look like a cancelled one.
    internal static async Task<FileAnswer?> PickAsync(IStorageProvider storage, FileRequest request)
    {
        if (!(request.IsSave ? storage.CanSave : storage.CanOpen))
            throw new FormErrorException(FormError.ObjectDoesntSupportThisAction);

        var folder = request.Folder is { } start ? await storage.TryGetFolderFromPathAsync(start).ConfigureAwait(true) : null;
        var types = request.Types.Count == 0 ? null : request.Types;
        if (request.IsSave)
        {
            var saved = await storage.SaveFilePickerWithResultAsync(new FilePickerSaveOptions
            {
                Title = request.Title,
                SuggestedStartLocation = folder,
                SuggestedFileName = request.SuggestedName,
                FileTypeChoices = types,
                SuggestedFileType = request.Chosen,
                DefaultExtension = request.DefaultExtension,
                ShowOverwritePrompt = request.OverwritePrompt,
            }).ConfigureAwait(true);
            return saved.File is { } file ? new FileAnswer(file.TryGetLocalPath(), saved.SelectedFileType) : null;
        }

        // the system does not say which type of file was chosen in a dialog that opens one.
        var opened = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = request.Title,
            SuggestedStartLocation = folder,
            SuggestedFileName = request.SuggestedName,
            FileTypeFilter = types,
            SuggestedFileType = request.Chosen,
        }).ConfigureAwait(true);
        return opened.Count > 0 ? new FileAnswer(opened[0].TryGetLocalPath(), null) : null;
    }

    private static FileRequest RequestOf(ComponentInstance dialog, bool isSave)
    {
        var fileName = dialog.Get(P.FileName);
        var types = TypesOf(dialog.Get(P.Filter));
        var index = dialog.Get(P.FilterIndex);
        var chosen = types.Count == 0 ? null : types[index >= 1 && index <= types.Count ? index - 1 : 0];
        return new FileRequest(isSave, NullIfEmpty(dialog.Get(P.Caption)), FullPath(Path.GetDirectoryName(fileName)) ?? FullPath(dialog.Get(P.InitDir)),
            NullIfEmpty(Path.GetFileName(fileName)), types, chosen, isSave ? NullIfEmpty(dialog.Get(P.DefaultExt).TrimStart('.')) : null,
            dialog.Get(P.OverwritePrompt));
    }

    // The types of a Filter, "Text|*.txt|Pictures|*.png;*.jpg", each at its position, which FilterIndex counts. A description with no patterns lists
    // every file, but for an empty one that a last | leaves.
    internal static IReadOnlyList<FilePickerFileType> TypesOf(string filter)
    {
        var parts = filter.Split('|');
        var types = new List<FilePickerFileType>();
        for (var i = 0; i < parts.Length; i += 2)
        {
            var isLast = i + 1 == parts.Length;
            if (!isLast || !string.IsNullOrWhiteSpace(parts[i]))
                types.Add(TypeOf(parts[i], isLast ? "" : parts[i + 1]));
        }
        return types;
    }

    // Every file has other names than *.* where the system goes by MIME types or by Apple's identifiers, and Avalonia's own type has them all.
    private static FilePickerFileType TypeOf(string description, string patterns)
    {
        var listed = patterns.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (listed.Length > 0 && !listed.Any(pattern => pattern is "*" or "*.*"))
            return new FilePickerFileType(description) { Patterns = listed };
        var all = FilePickerFileTypes.All;
        return new FilePickerFileType(description)
        {
            Patterns = all.Patterns,
            MimeTypes = all.MimeTypes,
            AppleUniformTypeIdentifiers = all.AppleUniformTypeIdentifiers,
        };
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    // A relative folder has nothing to be relative to: the process's current directory is not the program's to rely on.
    private static string? FullPath(string? folder) => Path.IsPathFullyQualified(folder ?? "") ? folder : null;
}
