namespace RDCore.Forms.Porting;

/// <summary>
/// What becomes of a parameter of a legacy event handler in the RDForms handler: a <see cref="LegacyParameter.Use"/>.
/// </summary>
public enum LegacyParameterUse
{
    /// <summary>
    /// The RDForms handler has the parameter, under the name <see cref="LegacyParameter.RDFormsName"/>: VB6's <c>State</c> is <c>DragState</c>.
    /// </summary>
    Kept,

    /// <summary>
    /// RDForms has nothing for it, as for the <c>Control</c> of a UserForm's <c>BeforeDragOver</c>.
    /// </summary>
    None,

    /// <summary>
    /// It has one value wherever RDForms raises the event: the constant <see cref="LegacyParameter.RDFormsName"/>. The <c>Action</c> of
    /// <c>BeforeDropOrPaste</c> is <c>fmActionDragDrop</c>, as RDForms raises no event for a paste.
    /// </summary>
    Constant,

    /// <summary>
    /// It is what the control's method <see cref="LegacyParameter.RDFormsName"/> returns for the handler's <c>X</c> and <c>Y</c>: the <c>Index</c> of a
    /// TabStrip's <c>BeforeDragOver</c> is <c>IndexAt(X, Y)</c>.
    /// </summary>
    AtPosition,

    /// <summary>
    /// A <c>True</c> given to it has the library do what the handler's <c>Effect</c> says, which RDForms always does: the <c>Cancel</c> of
    /// <c>BeforeDragOver</c>. Where the handler leaves it <c>False</c>, the legacy control does with the drag what it does by itself.
    /// </summary>
    AppliesEffect,
}

/// <summary>
/// One parameter of a legacy event handler, at its place among the handler's, and what stands for it in the RDForms handler.
/// </summary>
/// <param name="Name">The parameter's name, as the legacy library declares it. Code can name its own otherwise.</param>
/// <param name="Use">What becomes of it.</param>
/// <param name="RDFormsName">
/// The RDForms parameter, constant or method that stands for it, as <paramref name="Use"/> says, or <see langword="null"/> where there is none.
/// </param>
/// <seealso cref="EventPort.LegacyParameters"/>
public sealed record LegacyParameter(string Name, LegacyParameterUse Use, string? RDFormsName);
