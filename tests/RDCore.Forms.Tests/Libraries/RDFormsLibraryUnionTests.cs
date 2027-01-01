using RDCore.Forms.Libraries;
using RDCore.Forms.Porting;
using RDCore.SDK.Runtime.Libraries;

namespace RDCore.Forms.Tests.Libraries;

// The RDForms library is a union of VB's members, MSForms' under the port's names, and the model's. A concept the two libraries name differently and
// the ports do not rename is declared twice on one class. The pairs are read from the port data: each member row that renames.
[TestClass]
public sealed class RDFormsLibraryUnionTests
{
    private static IEnumerable<string> ClassesOf(FormsPortMap map, string legacyClass) =>
        map.TypeOf(legacyClass) is { Kind: TypePortKind.Class } port
            ? [port.RDFormsName[(port.RDFormsName.IndexOf('.') + 1)..]]
            : [];

    // The rename rows of the port data, each with the RDForms classes it applies to (every class, for the extender's).
    private static IEnumerable<(MemberPort Row, IEnumerable<string> Classes)> PortRows(LibraryDescription rdforms) =>
        new[] { FormsPortMap.VB6, FormsPortMap.MSForms }.SelectMany(map => map.Members.Select(member =>
            (member, member.LegacyClass == FormsPortMap.ExtenderClass
                ? rdforms.Classes.Select(declared => declared.Name)
                : ClassesOf(map, member.LegacyClass))));

    // The pairs a class of the library declares both names of, for the rows that rename: the detection the guard and the fixture test run. A legacy
    // name that another row gives the class as an RDForms name is no pair's: a ListBox's Value is its text, which MSForms names Text, while MSForms'
    // Value of a ListBox is SelectedValue. A Form's BorderStyle and InsideBorderStyle are not a pair: VB's is the frame of its window, and MSForms' the
    // border inside it.
    private static List<(string Class, string First, string Second)> Declared(LibraryDescription rdforms,
        IEnumerable<(MemberPort Row, IEnumerable<string> Classes)> rows)
    {
        var pairs = rows.Where(row => row.Row.IsRenamed)
            .SelectMany(row => row.Classes.Select(name => (Class: name, First: row.Row.LegacyName, Second: row.Row.RDFormsName))).ToList();
        var given = pairs.Select(pair => $"{pair.Class}.{pair.Second}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. pairs.Where(pair => pair is not ("Form", "BorderStyle", "InsideBorderStyle") && !given.Contains($"{pair.Class}.{pair.First}")
            && Has(rdforms, pair.Class, pair.First) && Has(rdforms, pair.Class, pair.Second))];
    }

    private static bool Has(LibraryDescription rdforms, string className, string member) =>
        rdforms.Classes.FirstOrDefault(declared => declared.Name == className) is { } found
        && found.Members.Any(declared => string.Equals(declared.Name, member, StringComparison.OrdinalIgnoreCase));

    private static LibraryDescription RDForms()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet(RDFormsLibraries.RDForms, out var rdforms));
        return rdforms;
    }

    [TestMethod]
    public void NoClassOfTheLibrary_DeclaresTwoNamesOfOneConcept()
    {
        var rdforms = RDForms();
        var twice = Declared(rdforms, PortRows(rdforms))
            .Select(pair => $"{pair.Class}.{pair.First}/{pair.Second}").Distinct().Order();

        Assert.AreEqual("", string.Join(", ", twice), "Port one name to the other in the port map, so the class declares one.");
    }

    [TestMethod]
    public void ARenameRow_WhoseTwoNamesAClassDeclares_IsFound_AndARowThatKeepsItsName_OrRenamesANameTheClassWasGiven_IsNot()
    {
        static MemberDescription Property(string name) => new() { Name = name, Kind = MemberKind.PropertyGet, Type = "Long" };
        var fixture = new LibraryDescription
        {
            Name = "Fixture",
            Classes = [new ClassDescription { Name = "Widget", Members = [Property("Old"), Property("New"), Property("Same"), Property("Newest")] }],
        };
        IEnumerable<string> widget = ["Widget"];
        var rows = new (MemberPort, IEnumerable<string>)[]
        {
            (new MemberPort("Gadget", "Old", "New", PortUnit.None, null, null), widget),
            (new MemberPort("Gadget", "Same", "Same", PortUnit.None, null, null), widget),
            (new MemberPort("Gadget", "New", "Newest", PortUnit.None, null, null), widget),
        };

        CollectionAssert.AreEqual(new[] { ("Widget", "Old", "New") }, Declared(fixture, rows));
    }
}
