namespace RDCore.Forms.Model;

/// <summary>
/// The format of a form, which says what its document means: the order of its elements, the size of a control that states none, and what a control
/// takes from its container.
/// </summary>
/// <remarks>
/// Every form runs on the same component classes. What differs between forms asks this, and nothing else reads a document's namespace again.
/// </remarks>
public enum FormFormat
{
    /// <summary>
    /// The format before 2026.1, version 1 or 2 of <see cref="Xaml.FormXaml.Namespace"/>. A UserForm that is not ported follows it too, and so does a
    /// form made in code. In each container, an earlier control is on top of the later ones, and a windowless one is under every windowed one.
    /// </summary>
    Former,

    /// <summary>
    /// A VB6 form that is not ported: it has no document, and runs as VB6 runs it.
    /// </summary>
    VB6,

    /// <summary>
    /// The format 2026.1, of <see cref="Xaml.FormXaml.Namespace2026_1"/>. In each container, a later control is on top of the earlier ones, whatever
    /// their classes.
    /// </summary>
    V2026_1,
}
