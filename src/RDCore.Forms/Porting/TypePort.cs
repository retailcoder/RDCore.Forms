using RDCore.Forms.Model;

namespace RDCore.Forms.Porting;

/// <summary>
/// What a legacy type name stands for: a <see cref="TypePort.Kind"/>.
/// </summary>
public enum TypePortKind
{
    /// <summary>
    /// A class: a form, a control, a collection or a helper object. An <c>As</c>, <c>TypeOf ... Is</c>, <c>New</c> or
    /// <c>Implements</c> reference to it is rewritten to the RDForms class.
    /// </summary>
    Class,

    /// <summary>
    /// An enum. RDForms declares it by its name, with its members: a reference to it is rewritten to the RDForms enum, and its members
    /// port unchanged.
    /// </summary>
    Enum,

    /// <summary>
    /// A wrapper an event passes a value in, such as MSForms' <c>ReturnInteger</c>. A parameter of that type becomes a ByRef
    /// parameter of the RDForms type, and <c>x.Value</c> on it becomes <c>x</c>.
    /// </summary>
    Parameter,
}

/// <summary>
/// How a legacy type name ports to RDForms: <c>MSForms.TextBox</c> to <c>RDForms.TextBox</c>, or <c>MSForms.ReturnInteger</c> to
/// <c>Integer</c>.
/// </summary>
/// <param name="LegacyLibrary">The legacy library the type is in, such as <c>VB</c> or <c>MSForms</c>.</param>
/// <param name="LegacyName">The type's name in that library, without the library, such as <c>TextBox</c>.</param>
/// <param name="RDFormsName">
/// The RDForms type a reference to it is rewritten to, such as <c>RDForms.TextBox</c>, or an intrinsic type such as <c>Integer</c>
/// for a <see cref="TypePortKind.Parameter"/>.
/// </param>
/// <param name="Kind">What the legacy name stands for.</param>
/// <param name="Orientation">
/// For a legacy class that is an RDForms class of one orientation, the <c>Orientation</c> its controls take: VB6's <c>HScrollBar</c> is a
/// horizontal <c>RDForms.ScrollBar</c>, and its <c>VScrollBar</c> a vertical one. <see langword="null"/> for any other type.
/// </param>
public sealed record TypePort(string LegacyLibrary, string LegacyName, string RDFormsName, TypePortKind Kind,
    ControlOrientation? Orientation = null);
