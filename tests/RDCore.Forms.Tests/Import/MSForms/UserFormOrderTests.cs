using RDCore.Forms.Import.MSForms;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using RDCore.SDK.Forms;
using C = RDCore.Forms.Model.ComponentClasses;

namespace RDCore.Forms.Tests.Import.MSForms;

// What is on top of what, and what For Each goes through, as measured in MS-VBA: each .frx in Fixtures/Stacking is the companion of a form whose AAA was made
// before its BBB, that overlaps it.
[TestClass]
public sealed class UserFormOrderTests
{
    private const string Text = "VERSION 5.00\r\nBegin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} F \r\n   ClientHeight = 3015\r\n   ClientWidth = 4560\r\nEnd\r\n";

    private static MSFormsDesign Design(string name)
    {
        var assembly = typeof(UserFormOrderTests).Assembly;
        using var stream = assembly.GetManifestResourceStream(
            assembly.GetManifestResourceNames().Single(resource => resource.EndsWith($".Stacking.{name}.frx", StringComparison.Ordinal)))!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return MSFormsReader.Read(buffer.ToArray());
    }

    private static FormDefinition Ported(MSFormsDesign design)
    {
        var read = FormXaml.Read(FormXaml.WritePorted(MSFormsFormReader.Read(Text, design, FormFormat.V2026_1).Form!));
        Assert.IsEmpty(read.Diagnostics);
        return read.Form!;
    }

    private static string Names(IEnumerable<ComponentInstance> components) => string.Join(" ", components);

    // stacked goes from the control at the back to the one on top.
    [TestMethod]
    [DataRow("U1", "AAA BBB", "AAA BBB", DisplayName = "U1: two buttons")]
    [DataRow("U2", "BBB AAA", "AAA BBB", DisplayName = "U2: AAA was brought to the front")]
    [DataRow("U5a", "BBB AAA", "AAA BBB", DisplayName = "U5: a ListBox made before a Label")]
    [DataRow("U5d", "AAA BBB", "AAA BBB", DisplayName = "U5: a ListBox made after a Label, which was brought to the front")]
    [DataRow("U7a", "AAA BBB OUT1 OUT2 Holder", "AAA BBB Holder INN1 OUT1 INN2 OUT2", DisplayName = "U7: a Frame's controls and the form's, made in turns")]
    [DataRow("U7b", "OUT2 BBB OUT1 AAA Holder", "AAA BBB Holder INN1 OUT1 INN2 OUT2", DisplayName = "U7: the same, after ZOrder")]
    public void AUserForm_IsStackedAndListed_AsInMSVBA(string name, string stacked, string listed)
    {
        var ported = Ported(Design(name));

        Assert.AreEqual(stacked, Names(ported.Root.Contents));
        Assert.AreEqual(listed, Names(ported.Controls));
    }

    [TestMethod]
    public void OnlyAFormWhoseControlsGoInAnotherOrderThanItsElements_NumbersThem()
    {
        static string DocumentOf(string name) => FormXaml.WritePorted(MSFormsFormReader.Read(Text, Design(name), FormFormat.V2026_1).Form!);

        Assert.DoesNotContain("Controls", DocumentOf("U1"));
        var numbered = DocumentOf("U2");
        Assert.Contains("ControlsIndex=\"1\"", numbered);
        Assert.DoesNotContain("ControlsOrder", numbered);
    }

    // The Frames and the MultiPages are one layer, under the ListBoxes, in a Frame as on the form.
    [TestMethod]
    public void TheThreeLayers_GoInTheStoredOrder()
    {
        var design = Design("U1");
        var button = design.Form.Children[0];
        MSFormsControl Made(string name, int id, MSFormsControlKind kind, params MSFormsControl[] children) =>
            button with { Name = name, Id = id, Kind = kind, Children = children };
        MSFormsControl[] Mixed(string prefix, int id) =>
        [
            Made(prefix + "List1", id, MSFormsControlKind.ListBox), Made(prefix + "Pages", id + 1, MSFormsControlKind.MultiPage),
            Made(prefix + "Text", id + 2, MSFormsControlKind.TextBox), Made(prefix + "Frame", id + 3, MSFormsControlKind.Frame),
            Made(prefix + "List2", id + 4, MSFormsControlKind.ListBox), Made(prefix + "Label", id + 5, MSFormsControlKind.Label),
        ];
        var mixed = Mixed("", 20);
        mixed[3] = mixed[3] with { Children = Mixed("in", 1) };

        var ported = Ported(new MSFormsDesign(design.Form with { Children = mixed }));

        Assert.AreEqual("Text Label Pages Frame List1 List2", Names(ported.Root.Contents));
        Assert.AreEqual("inText inLabel inPages inFrame inList1 inList2", Names(ported.Find("Frame")!.Contents));
        Assert.AreEqual("inList1 inPages inText inFrame inList2 inLabel List1 Pages Text Frame List2 Label", Names(ported.Controls));
    }

    // A TabStrip is in the layer of a TextBox, whatever it is read as: it stays under what was made after it, and a program's Controls has no tab of it.
    [TestMethod]
    public void ATabStrip_StaysUnderTheControlsMadeAfterIt()
    {
        var design = Design("U1");
        var button = design.Form.Children[0];
        MSFormsControl Made(string name, int id, MSFormsControlKind kind) => button with { Name = name, Id = id, Kind = kind, Children = [] };

        var ported = Ported(new MSFormsDesign(design.Form with
        {
            Children =
            [
                Made("Frame", 20, MSFormsControlKind.Frame), Made("Under", 21, MSFormsControlKind.Label), Made("Strip", 22, MSFormsControlKind.TabStrip),
                Made("Text", 23, MSFormsControlKind.TextBox), Made("Button", 24, MSFormsControlKind.CommandButton),
            ],
        }));

        Assert.AreEqual("Under Strip Text Button Frame", Names(ported.Root.Contents));
        Assert.AreEqual("Frame Under Strip Text Button", Names(ported.Controls));
        Assert.AreSame(C.MultiPage, ported.Find("Strip")!.Class);
    }

    // A control of a class that RDForms has not is kept over the one that it was over.
    [TestMethod]
    public void AControlKeptAsText_StaysOverTheSameControl()
    {
        var design = Design("U5a");
        var (list, label) = (design.Form.Children[0], design.Form.Children[1]);
        var other = label with { Name = "Kept", Kind = MSFormsControlKind.Other, ClassId = Guid.Empty, Id = 9 };

        var form = MSFormsFormReader.Read(Text, new MSFormsDesign(design.Form with { Children = [list, other, label] }), FormFormat.V2026_1).Form!;

        Assert.AreEqual("BBB AAA", Names(form.Root.Contents));
        Assert.AreEqual(2, form.Root.UnmodelledContents.Single().Position);
    }
}
