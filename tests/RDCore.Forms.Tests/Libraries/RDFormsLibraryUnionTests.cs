using RDCore.Forms.Libraries;
using RDCore.Forms.Porting;
using RDCore.SDK.Runtime.Libraries;

namespace RDCore.Forms.Tests.Libraries;

// The RDForms library is a union of VB's members, MSForms' under the port's names, and the model's. A concept the ports name differently in the two
// libraries and do not rename is declared twice on one class. The pairs are read from the port data: a member row that renames, and a SameConcept.
[TestClass]
public sealed class RDFormsLibraryUnionTests
{
    // A pair on a class (any class where Class is null) that a ruling of the author's has not settled: audit 2026-12-10, section 24.
    private sealed record Awaiting(string? Class, string First, string Second, string Concept);

    private static readonly Awaiting[] KnownExceptions =
    [
        // Awaits the author's ruling, audit concept 1: Text and Value on a ListBox.
        new("ListBox", "Value", "Text", "1"),
        // Awaits the author's ruling, audit concept 2: MultiPage's Value and SelectedItem.
        new("MultiPage", "Value", "SelectedItem", "2"),
        // Awaits the author's ruling, audit concept 12: an Image's Stretch and PictureSizeMode.
        new("Image", "Stretch", "PictureSizeMode", "12"),
        // Awaits the author's ruling, audit concept 13: Appearance and SpecialEffect, on every control that has both.
        new(null, "Appearance", "SpecialEffect", "13"),
    ];

    private static IEnumerable<string> ClassesOf(FormsPortMap map, string legacyClass) =>
        legacyClass == FormsPortMap.ExtenderClass ? [] : map.TypeOf(legacyClass) is { Kind: TypePortKind.Class } port
            ? (port.ByOrientation is { } byOrientation ? new[] { byOrientation.Horizontal, byOrientation.Vertical } : [port.RDFormsName])
                .Select(name => name[(name.IndexOf('.') + 1)..])
            : [];

    // Each pair of names the port data says is one concept, for the RDForms classes it applies to (every class, for the extender's).
    private static IEnumerable<(string Class, string First, string Second)> Pairs(LibraryDescription rdforms)
    {
        foreach (var map in new[] { FormsPortMap.VB6, FormsPortMap.MSForms })
        {
            var named = map.Members.Where(member => member.IsRenamed).Select(member => (member.LegacyClass, member.LegacyName, member.RDFormsName))
                .Concat(map.SameConcepts.Select(same => (same.LegacyClass, same.Member, same.OtherName)));
            foreach (var (legacyClass, first, second) in named)
            {
                var classes = legacyClass == FormsPortMap.ExtenderClass ? rdforms.Classes.Select(declared => declared.Name) : ClassesOf(map, legacyClass);
                foreach (var name in classes)
                    yield return (name, first, second);
            }
        }
    }

    // The pairs of the port data that one class of the library declares both of.
    private static List<string> Found(LibraryDescription rdforms)
    {
        bool Has(string className, string member) => rdforms.Classes.FirstOrDefault(declared => declared.Name == className) is { } found
            && found.Members.Any(declared => string.Equals(declared.Name, member, StringComparison.OrdinalIgnoreCase));
        return [.. Pairs(rdforms).Where(pair => Has(pair.Class, pair.First) && Has(pair.Class, pair.Second))
            .Select(pair => $"{pair.Class}.{pair.First}/{pair.Second}").Distinct().Order()];
    }

    private static LibraryDescription RDForms()
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet(RDFormsLibraries.RDForms, out var rdforms));
        return rdforms;
    }

    [TestMethod]
    public void NoClassOfTheLibrary_DeclaresTwoMembersOfOneConcept_ButTheOnesAwaitingARuling()
    {
        var unsettled = Found(RDForms()).Where(pair =>
            !KnownExceptions.Any(known => (known.Class is null || pair.StartsWith(known.Class + ".")) && pair.EndsWith($".{known.First}/{known.Second}")));

        Assert.AreEqual("", string.Join(", ", unsettled), "Port one name to the other in the port map, or ask the author which name wins.");
    }

    [TestMethod]
    public void EveryKnownException_IsStillAPairTheLibraryDeclares()
    {
        var found = Found(RDForms());

        foreach (var known in KnownExceptions)
            Assert.IsTrue(found.Any(pair => (known.Class is null || pair.StartsWith(known.Class + ".")) && pair.EndsWith($".{known.First}/{known.Second}")),
                $"Concept {known.Concept}: {known.Class}.{known.First}/{known.Second} is settled or gone: delete the exception.");
    }
}
