namespace RDCore.Forms.Porting;

/// <summary>
/// How a legacy event handler ports to RDForms: the event's RDForms name and the handler's RDForms parameters.
/// </summary>
/// <param name="LegacyClass">
/// The legacy class that raises the event, without the library, such as <c>TextBox</c>. An event every control raises with the
/// same parameters is on <see cref="FormsPortMap.ExtenderClass"/>.
/// </param>
/// <param name="LegacyName">The event's legacy name, such as <c>Exit</c>.</param>
/// <param name="RDFormsName">The RDForms event the handler is renamed to, such as <c>Validate</c>. It is <paramref name="LegacyName"/> for an event that keeps its name.</param>
/// <param name="Parameters">
/// The RDForms handler's parameters, in order, each with its legacy and its RDForms declaration. A parameter the legacy handler does not
/// declare (<see cref="ParameterPort.IsAdded"/>) follows the ones it does, but where <see cref="LegacyParameters"/> says which those are.
/// </param>
/// <param name="CoordinatesInLegacyUnit">
/// Whether the event's <c>X</c> and <c>Y</c>, or the distances of a form's or a Frame's <c>Scroll</c>, are in the legacy unit: <see cref="FormsPortMap.LegacyUnit"/> for MSForms, the
/// container's scale for VB6. RDForms raises them in twips, and a form's own in its scale. Where the legacy code expects another
/// unit, as MSForms code expects points, the code port converts <c>X</c> and <c>Y</c> where the handler reads them. It leaves a handler
/// that does anything else with them, and one of a <c>Scroll</c>, as it is, with a warning.
/// </param>
/// <param name="Note">
/// What the code port reports at each handler it ports, where RDForms raises the event differently, or <see langword="null"/>.
/// </param>
/// <param name="When">
/// The condition under which the RDForms event stands for the legacy event, <see cref="EventCondition.Always"/> where every raise does.
/// Where it is not, the code port calls the legacy handler from a handler of the RDForms event that tests the condition.
/// </param>
/// <param name="LegacyOrder">
/// The position of the legacy event among the legacy events that can land on one RDForms event, in the order Excel raises them:
/// 1 for Change, 2 for Click, 3 for BeforeUpdate, 4 for AfterUpdate and 5 for Exit; VB6 raises Change, then Click. A tool that calls the
/// legacy handlers from the RDForms event's handler calls them in ascending order. The numbers compare only among the events of one
/// control that land on one RDForms event. It is 0 for any other legacy event, whether or not it shares its RDForms event with
/// another. A row of one of the five carries its number even where no other row lands on the same RDForms event.
/// </param>
/// <param name="NeverRaisedWhen">
/// Where the legacy control never raised the event, so that a handler written for it never ran and a consumer must not run one for it,
/// <see cref="EventSuppression.None"/> where it always did. Read it against a component with <see cref="EventSuppressionExtensions.Holds"/>.
/// </param>
public sealed record EventPort(string LegacyClass, string LegacyName, string RDFormsName, IReadOnlyList<ParameterPort> Parameters,
    bool CoordinatesInLegacyUnit, PortDiagnostic? Note, EventCondition When = EventCondition.Always, int LegacyOrder = 0,
    EventSuppression NeverRaisedWhen = EventSuppression.None)
{
    /// <summary>
    /// Whether the event's RDForms name differs from its legacy name, compared without regard to case.
    /// </summary>
    public bool IsRenamed => !string.Equals(LegacyName, RDFormsName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The legacy handler's parameters, in its order, where the RDForms handler does not have them all, or has others between them, as a
    /// <c>DragDrop</c> handler does. Empty where the legacy handler's are the <see cref="Parameters"/> that are not
    /// <see cref="ParameterPort.IsAdded"/>.
    /// </summary>
    public IReadOnlyList<LegacyParameter> LegacyParameters { get; init; } = [];

    /// <summary>
    /// The Boolean property of a component that must be <c>True</c> for RDForms to raise the event on it, such as <c>AllowDrop</c>, or
    /// <see langword="null"/> where there is none. The legacy library has no such property: a port of a handler sets it.
    /// </summary>
    public string? RaisedWhere { get; init; }

    /// <summary>
    /// Whether the legacy library raises the event only for a drag that started in the program, so that its <c>Source</c> is always a control, as
    /// VB6's <c>DragDrop</c> is. RDForms raises <c>DragDrop</c> for a drag from another program too, with a <c>Source</c> of <c>Nothing</c>.
    /// </summary>
    public bool IsOfTheProgramsDragsOnly { get; init; }

    /// <summary>
    /// Whether the legacy control raises the event for text the user pastes into it too, as an MSForms TextBox and ComboBox raise
    /// <c>BeforeDropOrPaste</c>. RDForms raises none for a paste, so in RDForms a handler that refuses or changes a paste does neither. A UserForm and a Frame,
    /// where only a program pastes, and every control the user pastes nothing into have <see langword="false"/>.
    /// </summary>
    public bool IsRaisedByAPaste { get; init; }
}
