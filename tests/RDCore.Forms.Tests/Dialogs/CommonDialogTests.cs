using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Dialogs;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Dialogs;

// A CommonDialog's ShowOpen, ShowSave and ShowPrinter as a program's code calls them on the form's window, with a function in the place of the
// system's file dialog. No test opens a dialog, or reads a file or a folder.
[TestClass]
public sealed class CommonDialogTests
{
    private static readonly string Folder = OperatingSystem.IsWindows() ? @"C:\Ducky" : "/Ducky";
    private static readonly string Chosen = Path.Combine(Folder, "notes.txt");
    private const string TwoTypes = "Text (*.txt)|*.txt|Pictures|*.png; *.jpg";

    // CommonDialog1 in Frame1 of a form, and what the system's dialog is asked, which answers with answer.
    private static (RDFormsFormWindow Window, ComponentInstance Dialog, List<FileRequest> Asked) Open(Func<FileRequest, Task<FileAnswer?>> answer)
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        var frame = new ComponentInstance(ComponentClasses.Frame, "Frame1").Set(P.Width, 100d).Set(P.Height, 100d);
        frame.SetContainer(root);
        var dialog = new ComponentInstance(ComponentClasses.CommonDialog, "CommonDialog1");
        dialog.SetContainer(frame);
        var asked = new List<FileRequest>();
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance)
        {
            PickFile = request =>
            {
                asked.Add(request);
                return answer(request);
            },
        };
        return (window, dialog, asked);
    }

    private static Func<FileRequest, Task<FileAnswer?>> Choosing(string? path, int type = 0) =>
        request => Task.FromResult<FileAnswer?>(new FileAnswer(path, type == 0 ? null : request.Types[type - 1]));

    private static Task<FileAnswer?> Cancelling(FileRequest request) => Task.FromResult<FileAnswer?>(null);

    // What the call returns, or the number of the error it fails with.
    private static object Answer(Task<bool> call)
    {
        Assert.IsTrue(call.IsCompleted, "the call is still waiting");
        return call.Exception is { InnerException: var failure } ? ((FormErrorException)failure!).Error.Number : UI.ResultOf(call);
    }

    private static FileRequest RequestOf(MethodDefinition method, Action<ComponentInstance> set) => UI.Run(() =>
    {
        var (window, dialog, asked) = Open(Cancelling);
        set(dialog);
        Answer(window.ShowCommonDialogAsync(dialog, method, []));
        return asked.Single();
    });

    private static string Written(IEnumerable<FilePickerFileType> types) =>
        string.Join(" / ", types.Select(type => $"{type.Name}: {string.Join(",", type.Patterns!)}"));

    [TestMethod]
    [DataRow("ShowOpen")]
    [DataRow("ShowSave")]
    public void AFileChosen_IsTrue_AndTheFileNameAndTheFileTitleAreItsOwn(string method)
    {
        var (answer, fileName, title) = UI.Run(() =>
        {
            var (window, dialog, _) = Open(Choosing(Chosen));
            var result = Answer(window.ShowCommonDialogAsync(dialog, dialog.Class.Method(method)!, []));
            return (result, dialog.Get(P.FileName), window.Invoke(dialog, Methods.FileTitle, []));
        });

        Assert.AreEqual(true, answer);
        Assert.AreEqual(Chosen, fileName);
        Assert.AreEqual(FormValue.FromString("notes.txt"), title);
    }

    [TestMethod]
    [DataRow("ShowOpen", false, DisplayName = "ShowOpen")]
    [DataRow("ShowSave", false, DisplayName = "ShowSave")]
    [DataRow("ShowOpen", true, DisplayName = "ShowOpen, CancelError")]
    [DataRow("ShowSave", true, DisplayName = "ShowSave, CancelError")]
    public void ACancelledDialog_IsFalse_OrError32755WhereCancelErrorIsTrue_AndChangesNothing(string method, bool cancelError)
    {
        var (answer, fileName, index) = UI.Run(() =>
        {
            var (window, dialog, _) = Open(Cancelling);
            dialog.Set(P.CancelError, cancelError).Set(P.FileName, "before.txt").Set(P.Filter, TwoTypes).Set(P.FilterIndex, (short)2);
            var result = Answer(window.ShowCommonDialogAsync(dialog, dialog.Class.Method(method)!, []));
            return (result, dialog.Get(P.FileName), dialog.Get(P.FilterIndex));
        });

        Assert.AreEqual(cancelError ? 32755 : (object)false, answer);
        Assert.AreEqual("before.txt", fileName);
        Assert.AreEqual((short)2, index);
    }

    [TestMethod]
    public void AFileWithNoLocalPath_IsError76_AndChangesNothing()
    {
        var (answer, fileName, index) = UI.Run(() =>
        {
            var (window, dialog, _) = Open(Choosing(null, type: 2));
            dialog.Set(P.FileName, "before.txt").Set(P.Filter, TwoTypes);
            return (Answer(window.ShowCommonDialogAsync(dialog, Methods.ShowSave, [])), dialog.Get(P.FileName), dialog.Get(P.FilterIndex));
        });

        Assert.AreEqual(76, answer);
        Assert.AreEqual("before.txt", fileName);
        Assert.AreEqual((short)1, index);
    }

    [TestMethod]
    [DataRow(2, 2, DisplayName = "the system names the type chosen")]
    [DataRow(0, 1, DisplayName = "the system names none")]
    public void AfterASave_FilterIndexIsTheTypeChosen_WhereTheSystemTellsIt(int type, int expected)
    {
        var index = UI.Run(() =>
        {
            var (window, dialog, _) = Open(Choosing(Chosen, type));
            dialog.Set(P.Filter, TwoTypes);
            Answer(window.ShowCommonDialogAsync(dialog, Methods.ShowSave, []));
            return dialog.Get(P.FilterIndex);
        });

        Assert.AreEqual((short)expected, index);
    }

    [TestMethod]
    [DataRow("", "", DisplayName = "no filter")]
    [DataRow(TwoTypes, "Text (*.txt): *.txt / Pictures: *.png,*.jpg", DisplayName = "two types")]
    [DataRow("Text|*.txt|", "Text: *.txt", DisplayName = "a | at the end")]
    [DataRow("|*.a|B|*.b", ": *.a / B: *.b", DisplayName = "an empty description keeps its position")]
    public void TheFilter_IsReadInPairs(string filter, string expected) => Assert.AreEqual(expected, Written(CommonDialogs.TypesOf(filter)));

    [TestMethod]
    [DataRow("All|*.*", DisplayName = "*.*")]
    [DataRow("All|*", DisplayName = "*")]
    [DataRow("All|*.txt;*.*", DisplayName = "*.* among others")]
    [DataRow("All|", DisplayName = "no pattern")]
    [DataRow("All", DisplayName = "a description alone")]
    public void ATypeOfEveryFile_ListsThemOnEverySystem(string filter)
    {
        var type = CommonDialogs.TypesOf(filter).Single();

        Assert.AreEqual("All", type.Name);
        Assert.AreSame(FilePickerFileTypes.All.Patterns, type.Patterns);
        Assert.AreSame(FilePickerFileTypes.All.MimeTypes, type.MimeTypes);
        Assert.AreSame(FilePickerFileTypes.All.AppleUniformTypeIdentifiers, type.AppleUniformTypeIdentifiers);
    }

    [TestMethod]
    [DataRow((short)1, "Text (*.txt)")]
    [DataRow((short)2, "Pictures")]
    [DataRow((short)3, "Text (*.txt)")]
    [DataRow((short)0, "Text (*.txt)")]
    [DataRow((short)-1, "Text (*.txt)")]
    public void TheDialog_StartsWithTheTypeAtFilterIndex_OrTheFirst(short index, string expected) =>
        Assert.AreEqual(expected, RequestOf(Methods.ShowOpen, dialog => dialog.Set(P.Filter, TwoTypes).Set(P.FilterIndex, index)).Chosen!.Name);

    [TestMethod]
    public void ADialogWithNothingSet_LeavesTheSystemItsOwnChoices_AndAsksBeforeItOverwrites()
    {
        var request = RequestOf(Methods.ShowSave, _ => { });

        Assert.IsEmpty(request.Types);
        Assert.AreEqual(new FileRequest(true, null, null, null, request.Types, null, null, true), request);
    }

    [TestMethod]
    public void WhatTheProgramSet_IsWhatTheDialogIsAskedFor()
    {
        static void Set(ComponentInstance dialog) =>
            dialog.Set(P.Caption, "Quack").Set(P.InitDir, Folder).Set(P.FileName, "notes.txt").Set(P.DefaultExt, ".txt").Set(P.OverwritePrompt, false);

        var save = RequestOf(Methods.ShowSave, Set);
        var open = RequestOf(Methods.ShowOpen, Set);

        Assert.AreEqual(new FileRequest(true, "Quack", Folder, "notes.txt", save.Types, null, "txt", false), save);
        Assert.AreEqual(new FileRequest(false, "Quack", Folder, "notes.txt", open.Types, null, null, false), open);
    }

    [TestMethod]
    public void TheFolderOfFileName_ComesBeforeInitDir_AndARelativeFolderIsIgnored()
    {
        var own = RequestOf(Methods.ShowOpen, dialog => dialog.Set(P.FileName, Chosen).Set(P.InitDir, Path.Combine(Folder, "Other")));
        var relative = RequestOf(Methods.ShowOpen, dialog => dialog.Set(P.FileName, Path.Combine("sub", "a.txt")).Set(P.InitDir, "sub"));

        Assert.AreEqual((Folder, "notes.txt"), (own.Folder, own.SuggestedName));
        Assert.AreEqual(((string?)null, "a.txt"), (relative.Folder, relative.SuggestedName));
    }

    // The thread that shows the forms is free: the call returns while the dialog is open.
    [TestMethod]
    public void TheCall_WaitsForTheUser_AndTheThreadDoesNot()
    {
        var (waited, before, answer, after) = UI.Run(() =>
        {
            var user = new TaskCompletionSource<FileAnswer?>();
            var (window, dialog, _) = Open(_ => user.Task);
            var call = window.ShowCommonDialogAsync(dialog, Methods.ShowOpen, []);
            var (pending, unchanged) = (!call.IsCompleted, dialog.Get(P.FileName));
            user.SetResult(new FileAnswer(Chosen, null));
            Dispatcher.UIThread.RunJobs();
            return (pending, unchanged, Answer(call), dialog.Get(P.FileName));
        });

        Assert.IsTrue(waited);
        Assert.AreEqual("", before);
        Assert.AreEqual(true, answer);
        Assert.AreEqual(Chosen, after);
    }

    [TestMethod]
    public void ShowPrinterAndAnArgument_AreErrors_AndShowNoDialog()
    {
        var (printer, argument, asked) = UI.Run(() =>
        {
            var (window, dialog, requests) = Open(Choosing(Chosen));
            return (Answer(window.ShowCommonDialogAsync(dialog, Methods.ShowPrinter, [])),
                Answer(window.ShowCommonDialogAsync(dialog, Methods.ShowOpen, [FormValue.FromString("a")])), requests.Count);
        });

        Assert.AreEqual(482, printer);
        Assert.AreEqual(450, argument);
        Assert.AreEqual(0, asked);
    }

    // The headless platform has no file dialog. An answer of False would look like a cancelled one.
    [TestMethod]
    [DataRow("ShowOpen")]
    [DataRow("ShowSave")]
    public void AWindowWithNoFileDialog_IsError445(string method) => Assert.AreEqual(445, UI.Run(() =>
    {
        var (window, dialog, _) = Open(Cancelling);
        window.PickFile = null;
        return Answer(window.ShowCommonDialogAsync(dialog, dialog.Class.Method(method)!, []));
    }));

    [TestMethod]
    public void FileTitle_IsReadOnly()
    {
        var error = Assert.ThrowsExactly<FormErrorException>(() => UI.Run(() =>
        {
            var (window, dialog, _) = Open(Cancelling);
            window.Assign(dialog, Methods.FileTitle, [], FormValue.FromString("a"));
        }));

        Assert.AreEqual(383, error.Error.Number);
    }

    [TestMethod]
    public void AComponentOfAnotherForm_AnotherClassOrAnotherMethod_IsRefused() => UI.Run(() =>
    {
        var (window, dialog, _) = Open(Cancelling);
        var (_, other, _) = Open(Cancelling);

        Assert.AreEqual("dialog", Assert.ThrowsExactly<ArgumentException>(() => { _ = window.ShowCommonDialogAsync(other, Methods.ShowOpen, []); }).ParamName);
        Assert.AreEqual("dialog", Assert.ThrowsExactly<ArgumentException>(() => { _ = window.ShowCommonDialogAsync(window.Root, Methods.ShowOpen, []); }).ParamName);
        Assert.AreEqual("method", Assert.ThrowsExactly<ArgumentException>(() => { _ = window.ShowCommonDialogAsync(dialog, Methods.FileTitle, []); }).ParamName);
    });
}
