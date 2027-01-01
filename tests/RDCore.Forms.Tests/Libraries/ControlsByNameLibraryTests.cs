using RDCore.Forms.Libraries;
using RDCore.SDK.Runtime.Libraries;

namespace RDCore.Forms.Tests.Libraries;

// Which members of the shipped descriptions say that they give an object's controls by name (MemberDescription.GivesControlsByName).
[TestClass]
public sealed class ControlsByNameLibraryTests
{
    // VB and MSForms come from their files. RDForms' classes are copies of theirs, each member with what it states, and its MultiPage's Pages too: a page of an
    // RDForms form is one of the form's controls. Exact lists: a member that loses the fact, and one that gains it, both fail. Each form's hidden _Default is
    // the member that Form1!Text1 goes through; MSForms' default member is Controls itself.
    [TestMethod]
    [DataRow("VB",
        "Form._Default Form.Controls MDIForm._Default MDIForm.Controls UserControl._Default UserControl.Controls "
        + "PropertyPage._Default PropertyPage.Controls UserDocument._Default UserDocument.Controls")]
    [DataRow("MSForms",
        "UserForm.Controls Frame.Controls Page.Controls UserForm2.Controls Frame2.Controls")]
    [DataRow("RDForms",
        "Form._Default Form.Controls MDIForm._Default MDIForm.Controls UserControl._Default UserControl.Controls "
        + "PropertyPage._Default PropertyPage.Controls Frame.Controls MultiPage.Pages Page.Controls "
        + "StackPanel.Controls WrapPanel.Controls DockPanel.Controls GridPanel.Controls")]
    public void TheMembersThatGiveControlsByName_AreTheseAndNoOthers(string name, string expected)
    {
        Assert.IsTrue(RDFormsLibraries.Instance.TryGet(name, out var library));

        var stated = library.Classes.Select(declared => (declared.Name, declared.Members))
            .Concat(library.Modules.Select(declared => (declared.Name, declared.Members)))
            .SelectMany(owner => owner.Members.Where(member => member.GivesControlsByName).Select(member => $"{owner.Name}.{member.Name}"));

        CollectionAssert.AreEquivalent(expected.Split(' '), stated.ToArray());
    }
}
