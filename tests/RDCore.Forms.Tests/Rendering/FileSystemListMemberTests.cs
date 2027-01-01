using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A DriveListBox's, a DirListBox's and a FileListBox's members, as a program's code reaches them on the form's window: by name, on the
// component's class. A name the class does not have is error 438, as the host answers it.
[TestClass]
public sealed class FileSystemListMemberTests
{
    private static readonly string Root = OperatingSystem.IsWindows() ? @"C:\tree" : "/tree";

    private static readonly string DriveRoot = Path.GetPathRoot(Root)!;

    private static string In(params string[] parts) => Path.Combine([Root, .. parts]);

    private static MockFileSystem Tree() => new(new Dictionary<string, MockFileData>
    {
        [In("a.txt")] = new(""),
        [In("b.bas")] = new(""),
        [In("c.txt")] = new(""),
        [In("SubOne", "x.bas")] = new(""),
    }, Root);

    // A shown form with Drive1, Dir1 and File1, over a file system of the test's own.
    private sealed class Program
    {
        private readonly FormDefinition form;

        public Program(MockFileSystem files, SelectionMode mode = SelectionMode.Single)
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            new ComponentInstance(ComponentClasses.DriveListBox, "Drive1").Set(P.Width, 120d).Set(P.Height, 21d).SetContainer(root);
            new ComponentInstance(ComponentClasses.DirListBox, "Dir1").Set(P.Width, 120d).Set(P.Height, 90d).SetContainer(root);
            new ComponentInstance(ComponentClasses.FileListBox, "File1").Set(P.Width, 120d).Set(P.Height, 90d).Set(P.SelectionMode, mode)
                .SetContainer(root);
            form = new FormDefinition(root);
            IFileSystem shown = OperatingSystem.IsWindows() ? files : new RootDrives(files);
            Window = new RDFormsFormWindow(form, TestLetCoercion.Instance, shown);
            RDFormsControl.SetEventSink(Window, Sink);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            Sink.Raised.Clear();
        }

        public RDFormsFormWindow Window { get; }

        public RecordingSink Sink { get; } = new();

        public FormValue Get(string control, string member, params FormValue?[] arguments) =>
            Window.Invoke(form.Find(control)!, Member(control, member), arguments);

        public void Let(string control, string member, FormValue value, params FormValue?[] arguments) =>
            Window.Assign(form.Find(control)!, Member(control, member), arguments, value);

        private MethodDefinition Member(string control, string member) =>
            form.Find(control)!.Class.Method(member) ?? throw new FormErrorException(FormError.ObjectDoesntSupportPropertyOrMethod);
    }

    private static int ErrorOf(Action call)
    {
        try
        {
            call();
            return 0;
        }
        catch (FormErrorException e)
        {
            return e.Error.Number;
        }
    }

    private static T Run<T>(Func<Program, T> test, SelectionMode mode = SelectionMode.Single) => UI.Run(() =>
    {
        var program = new Program(Tree(), mode);
        var result = test(program);
        program.Window.Close();
        return result;
    });

    private static FormValue S(string text) => FormValue.FromString(text);

    private static FormValue I(int value) => FormValue.FromInteger((short)value);

    // Dir1.Path = "SubOne": File1.Path = Dir1.Path: File1.FileName = "x.bas"
    [TestMethod]
    public void PathAndFileName_AreReadAndAssigned_AndNoOtherListFollows()
    {
        var (atFirst, dir, fileMeanwhile, file, before, fileName) = Run(program =>
        {
            var atFirst = program.Get("Dir1", "Path").AsString();
            program.Let("Dir1", "Path", S("SubOne"));
            var dir = program.Get("Dir1", "Path");
            var fileMeanwhile = program.Get("File1", "Path").AsString();
            program.Let("File1", "Path", dir);
            var before = program.Get("File1", "FileName").AsString();
            program.Let("File1", "FileName", S("x.bas"));
            return (atFirst, dir.AsString(), fileMeanwhile, program.Get("File1", "Path").AsString(), before, program.Get("File1", "FileName").AsString());
        });

        Assert.AreEqual(Root, atFirst);
        Assert.AreEqual(In("SubOne"), dir);
        Assert.AreEqual(Root, fileMeanwhile);
        Assert.AreEqual(In("SubOne"), file);
        Assert.AreEqual("", before);
        Assert.AreEqual("x.bas", fileName);
    }

    // Drive1.Drive = "d:", and Private Sub Drive1_Changed(): Dir1.Path = Drive1.Drive: End Sub
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Drive_ChoosesADrive_AndItsHandlerMovesTheDirListBox()
    {
        var (alone, drive, path, raised) = UI.Run(() =>
        {
            var files = Tree();
            files.AddDrive(@"D:\", new MockDriveData { VolumeLabel = "Data" });
            files.AddFile(@"D:\data\d.txt", new MockFileData(""));
            var program = new Program(files);
            program.Let("Drive1", "Drive", S("d:"));
            var alone = program.Get("Dir1", "Path").AsString();
            program.Let("Drive1", "Drive", S("c:"));
            program.Sink.Raised.Clear();
            program.Sink.Handler = (source, _, _) =>
            {
                if (source.Name == "Drive1")
                    program.Let("Dir1", "Path", program.Get("Drive1", "Drive"));
            };
            program.Let("Drive1", "Drive", S("d:"));
            var result = (alone, program.Get("Drive1", "Drive").AsString(), program.Get("Dir1", "Path").AsString(), program.Sink.Raised.ToList());
            program.Sink.Handler = null;
            program.Window.Close();
            return result;
        });

        Assert.AreEqual(Root, alone);
        Assert.AreEqual("d: [Data]", drive);
        Assert.AreEqual(@"D:\", path);
        Expect.Lines(["Drive1.Changed", "Dir1.Changed"], raised);
    }

    [TestMethod]
    public void AFileListBoxsItems_AreCountedReadAndSelectedByIndex()
    {
        var (count, none, items, name, index) = Run(program =>
        {
            var count = program.Get("File1", "ItemCount");
            var none = program.Get("File1", "SelectedIndex");
            var items = new[] { 0, 1, 2, 3 }.Select(i => program.Get("File1", "List", I(i)).AsString()).ToList();
            program.Let("File1", "SelectedIndex", FormValue.FromLong(1));
            return (count, none, items, program.Get("File1", "FileName").AsString(), program.Get("File1", "SelectedIndex"));
        });

        Assert.AreEqual(FormValue.FromLong(3), count);
        Assert.AreEqual(FormValue.FromLong(-1), none);
        Expect.Lines(["a.txt", "b.bas", "c.txt", ""], items);
        Assert.AreEqual("b.bas", name);
        Assert.AreEqual(FormValue.FromLong(1), index);
    }

    [TestMethod]
    public void ADirListBoxsIndexes_AreItsSubfolders_AndBelow0ItsPathAndTheFoldersAboveIt()
    {
        var (count, index, items, above, path) = Run(program =>
        {
            var count = program.Get("Dir1", "ItemCount");
            var index = program.Get("Dir1", "SelectedIndex");
            var items = new[] { 0, -1, -2, -3 }.Select(i => program.Get("Dir1", "List", I(i)).AsString()).ToList();
            program.Let("Dir1", "SelectedIndex", FormValue.FromLong(-2));
            return (count, index, items, program.Get("Dir1", "SelectedIndex"), program.Get("Dir1", "Path").AsString());
        });

        Assert.AreEqual(FormValue.FromLong(1), count);
        Assert.AreEqual(FormValue.FromLong(-1), index);
        Expect.Lines([In("SubOne"), Root, DriveRoot, ""], items);
        Assert.AreEqual(FormValue.FromLong(-2), above);
        Assert.AreEqual(Root, path);
    }

    [TestMethod]
    public void ADriveListBoxsList_HasTheChosenDrive_AndASelectedIndexOfMinus1ChoosesNone()
    {
        var (drive, listed, past, none, index) = Run(program =>
        {
            var drive = program.Get("Drive1", "Drive").AsString();
            var listed = program.Get("Drive1", "List", I(program.Get("Drive1", "SelectedIndex").AsLong())).AsString();
            var past = program.Get("Drive1", "List", I(program.Get("Drive1", "ItemCount").AsLong())).AsString();
            program.Let("Drive1", "SelectedIndex", FormValue.FromLong(-1));
            return (drive, listed, past, program.Get("Drive1", "Drive").AsString(), program.Get("Drive1", "SelectedIndex"));
        });

        Assert.AreNotEqual("", drive);
        Assert.AreEqual(drive, listed);
        Assert.AreEqual("", past);
        Assert.AreEqual("", none);
        Assert.AreEqual(FormValue.FromLong(-1), index);
    }

    [TestMethod]
    public void Selected_ReadsAndSelectsTheFilesOfAMultiSelectList()
    {
        var (selected, outside) = Run(program =>
        {
            program.Let("File1", "Selected", FormValue.FromBoolean(true), I(0));
            program.Let("File1", "Selected", FormValue.FromBoolean(true), I(2));
            return (string.Join(" ", new[] { 0, 1, 2 }.Select(i => program.Get("File1", "Selected", I(i)).AsBoolean())),
                ErrorOf(() => program.Get("File1", "Selected", I(3))));
        }, SelectionMode.Multiple);

        Assert.AreEqual("True False True", selected);
        Assert.AreEqual(381, outside);
    }

    [TestMethod]
    [DataRow("Drive1", "Drive", "", 380)]
    [DataRow("Drive1", "Drive", "z:", 68)]
    [DataRow("Dir1", "Path", "nothere", 76)]
    [DataRow("File1", "Path", "nothere", 76)]
    [DataRow("File1", "FileName", "nothere.txt", 53)]
    public void ANameOfNothing_IsTheControlsError(string control, string member, string value, int number) =>
        Assert.AreEqual(number, Run(program => ErrorOf(() => program.Let(control, member, S(value)))));

    [TestMethod]
    [DataRow("Drive1")]
    [DataRow("Dir1")]
    [DataRow("File1")]
    public void AnIndexOfNoItemIs381_AndItemCountAndListAreReadOnly(string control)
    {
        var (index, count, list) = Run(program => (
            ErrorOf(() => program.Let(control, "SelectedIndex", FormValue.FromLong(99))),
            ErrorOf(() => program.Let(control, "ItemCount", FormValue.FromLong(1))),
            ErrorOf(() => program.Let(control, "List", S("x"), I(0)))));

        Assert.AreEqual((381, 383, 383), (index, count, list));
    }

    [TestMethod]
    public void Refresh_ReadsTheFilesAndTheFoldersAgain()
    {
        var log = UI.Run(() =>
        {
            var files = Tree();
            var program = new Program(files);
            files.AddFile(In("d.txt"), new MockFileData(""));
            files.AddDirectory(In("SubTwo"));
            string Counts() => $"{program.Get("File1", "ItemCount").AsLong()} {program.Get("Dir1", "ItemCount").AsLong()}";
            List<string> log = [Counts()];
            program.Get("File1", M.Refresh.Name);
            log.Add(Counts());
            program.Get("Dir1", M.Refresh.Name);
            log.Add(Counts());
            program.Window.Close();
            return log;
        });

        Expect.Lines(["3 1", "4 1", "4 2"], log);
    }
}
