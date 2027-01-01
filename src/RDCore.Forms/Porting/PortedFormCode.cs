using RDCore.Forms.Model;

namespace RDCore.Forms.Porting;

/// <summary>
/// What the code of a VB6 form or a UserForm does to the form that its document has to allow for, so that the ported form looks the same once the code runs.
/// </summary>
/// <remarks>
/// <see cref="Xaml.FormXaml.WritePorted(FormDefinition, PortedFormCode)"/> reads it. The port of the code finds it: RDForms reads no code.
/// </remarks>
public sealed class PortedFormCode
{
    /// <summary>
    /// The controls placed on the form itself whose <c>Align</c> the code sets. VB6 docks a box to the top or the bottom outside those on the left and the
    /// right, whenever code aligns it, and a document docks its controls in its own order: a box in this list that its file aligns to no edge is written
    /// between the two.
    /// </summary>
    public IReadOnlyCollection<ComponentInstance> AlignedControls { get; init; } = [];

    /// <summary>
    /// The properties the code sets on the form or on another container: its <c>Font</c>, or a part of it, its <c>BackColor</c>, its <c>ForeColor</c> or its
    /// <c>RightToLeft</c>. A control has these from its container where it does not set them, and code of VB6 or Microsoft Forms changes the container
    /// alone. So each control that would follow the change is written with the value it has. Any other property is ignored.
    /// </summary>
    public IReadOnlyCollection<(ComponentInstance Container, PropertyDefinition Property)> AssignedProperties { get; init; } = [];
}
