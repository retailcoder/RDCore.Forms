using RDCore.Forms.Libraries;
using RDCore.SDK.Runtime.Libraries;

namespace RDCore.Forms.Tests.Libraries;

// What an object of each class of the RDForms library answers is in Fixtures/RDFormsAnswers.txt: each member with the ways a program uses it (get, let, set,
// call), from the answers of a form's objects to every name that the libraries and the model have. Error 438 is no answer; any other error is one.
// A member that the model gains is added there once an object answers it.
[TestClass]
public sealed class LibraryAnswersTests
{
    // No program has an object of these: no form is hosted on the roots, and no event gives a ReturnEffect.
    private static readonly string[] WithNoObject = ["MDIForm", "UserControl", "PropertyPage", "ReturnEffect"];

    private const string AnyControl = "Control";

    private static LibraryDescription Library => RDFormsLibraries.Instance.TryGet(RDFormsLibraries.RDForms, out var library) ? library : throw new InvalidOperationException();

    private static IEnumerable<string> UsesOf(ClassDescription declared) => declared.Members.Select(member => $"{declared.Name}.{member.Name} " + member.Kind switch
    {
        MemberKind.PropertyGet => "get",
        MemberKind.PropertyLet => "let",
        MemberKind.PropertySet => "set",
        _ => "call",
    });

    // The answers, a use each: "TextBox.Value get let" is two.
    private static string[] Answers()
    {
        using var stream = typeof(LibraryAnswersTests).Assembly.GetManifestResourceStream(typeof(LibraryAnswersTests), "Fixtures.RDFormsAnswers.txt")!;
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' '))
            .SelectMany(line => line[1..].Select(use => $"{line[0]} {use}"))];
    }

    private static string Lines(IEnumerable<string> uses) => string.Join('\n', uses.Order(StringComparer.Ordinal));

    [TestMethod]
    public void WhatARDFormsClassDeclares_IsWhatItsObjectAnswers()
    {
        var answered = Answers();
        var declared = Library.Classes.Where(declared => !WithNoObject.Contains(declared.Name) && declared.Name != AnyControl).SelectMany(UsesOf).ToArray();

        Assert.AreEqual("", Lines(declared.Except(answered)), "Declared, and answered by no object.");
        Assert.AreEqual("", Lines(answered.Except(declared)), "Answered by an object, and not declared.");
    }

    // A variable of the class Control holds a control of any class.
    [TestMethod]
    public void WhatControlDeclares_IsAnsweredByAControl()
    {
        static string Use(string line) => line[line.IndexOf('.')..];
        var answered = Answers().Select(Use).ToHashSet();

        Assert.AreEqual("", Lines(UsesOf(Library.Classes.Single(declared => declared.Name == AnyControl)).Where(use => !answered.Contains(Use(use)))));
    }

    // The names of a root's controls are members of its object, and a Control is whatever control it holds.
    [TestMethod]
    public void OnlyARootAndAControl_TakeANameTheyDoNotDeclare() =>
        CollectionAssert.AreEquivalent(new[] { "Form", "MDIForm", "UserControl", "PropertyPage", AnyControl },
            Library.Classes.Where(declared => declared.IsExtensible).Select(declared => declared.Name).ToArray());
}
