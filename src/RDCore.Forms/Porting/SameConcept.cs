namespace RDCore.Forms.Porting;

/// <summary>
/// Two members of one legacy class that name one concept in the two libraries RDForms joins, which the port keeps as they are, so the
/// RDForms class has both: MSForms' <c>ListBox.Value</c> is the selection VB's <c>ListBox.Text</c> names. A member renamed by a
/// <see cref="MemberPort"/> is the same kind of pair and is not listed here.
/// </summary>
/// <remarks>
/// A pair here awaits a ruling on which name RDForms keeps. Until then the library holds both, and the library's union test names the pair.
/// </remarks>
/// <param name="LegacyClass">The legacy class, without the library, such as <c>ListBox</c>.</param>
/// <param name="Member">The member of the legacy class, such as <c>Value</c>.</param>
/// <param name="OtherName">The other library's name for the concept, such as <c>Text</c>.</param>
public sealed record SameConcept(string LegacyClass, string Member, string OtherName);
