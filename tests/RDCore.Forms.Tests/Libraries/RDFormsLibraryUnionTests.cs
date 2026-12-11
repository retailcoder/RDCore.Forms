using RDCore.Forms.Libraries;
using RDCore.Forms.Porting;
using RDCore.SDK.Runtime.Libraries;

namespace RDCore.Forms.Tests.Libraries;

// The RDForms library is a union of VB's members, MSForms' under the port's names, and the model's. A concept the two libraries name differently and
// the ports do not rename is declared twice on one class. The pairs are read from the port data: each member row that renames.
[TestClass]
public sealed class RDFormsLibraryUnionTests
{
    // A pair one class declares both names of (any class that has both, where Class is null), and what the two names have in common.
    private sealed record Pair(string? Class, string First, string Second, string Concept);

    private static readonly Pair[] KnownExceptions =
    [
        new("ListBox", "Value", "Text", "the selection, named Value in MSForms and Text in VB"),
        new("MultiPage", "Value", "SelectedItem", "the current page, as an index and as the page"),
        new("Image", "Stretch", "PictureSizeMode", "whether the picture is stretched to the control, a Boolean in VB and a mode in MSForms"),
        new(null, "Appearance", "SpecialEffect", "the flat or raised edge, VB's Appearance and MSForms' SpecialEffect"),
    ];

    private static IEnumerable<string> ClassesOf(FormsPortMap map, string legacyClass) =>
        map.TypeOf(legacyClass) is { Kind: TypePortKind.Class } port
            ? (port.ByOrientation is { } byOrientation ? new[] { byOrientation.Horizontal, byOrientation.Vertical } : [port.RDFormsName])
                .Select(name => name[(name.IndexOf('.') + 1)..])
            : [];

    // Each pair of names a rename row of the port data gives, for the RDForms classes it applies to (every class, for the extender's).
    private static IEnumerable<(string Class, string First, string Second)> Pairs(LibraryDescription rdforms)
    {
        foreach (var map in new[] { FormsPortMap.VB6, FormsPortMap.MSForms })
        {
            foreach (var member in map.Members.Where(member => member.IsRenamed))
            {
                var classes = member.LegacyClass == FormsPortMap.ExtenderClass
                    ? rdforms.Classes.Select(declared => declared.Name)
                    : ClassesOf(map, member.LegacyClass);
                foreach (var name in classes)
                    yield return (name, member.LegacyName, member.RDFormsName);
            }
        }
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
    public void NoClassOfTheLibrary_DeclaresTwoNamesOfOneConcept_ButTheKnownExceptions()
    {
        var rdforms = RDForms();
        var unlisted = Pairs(rdforms).Where(pair => Has(rdforms, pair.Class, pair.First) && Has(rdforms, pair.Class, pair.Second))
            .Where(pair => !KnownExceptions.Any(known => (known.Class is null || known.Class == pair.Class)
                && known.First == pair.First && known.Second == pair.Second))
            .Select(pair => $"{pair.Class}.{pair.First}/{pair.Second}").Distinct().Order();

        Assert.AreEqual("", string.Join(", ", unlisted), "Port one name to the other in the port map, so the class declares one.");
    }

    [TestMethod]
    public void EveryKnownException_IsStillDeclaredTwiceByTheLibrary()
    {
        var rdforms = RDForms();

        foreach (var known in KnownExceptions)
            Assert.IsTrue(rdforms.Classes.Any(declared => (known.Class is null || declared.Name == known.Class)
                    && Has(rdforms, declared.Name, known.First) && Has(rdforms, declared.Name, known.Second)),
                $"No class declares both {known.First} and {known.Second} ({known.Concept}) any more: delete the exception.");
    }
}
