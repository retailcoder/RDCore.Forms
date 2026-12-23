namespace RDCore.Forms.Porting;

/// <summary>
/// When an RDForms event stands for the legacy event a handler was written for. A tool that ports the handler tests the condition in
/// the RDForms event's handler, and calls the legacy handler only where it holds. A condition is what tells apart two legacy events
/// that land on one RDForms event, as a VB6 ComboBox's Change and Click do on <c>Changed</c> and <c>SelectionChanged</c>.
/// </summary>
/// <remarks>
/// Each condition reads one member of the control that raised the event, named here as the legacy libraries name it: <c>Value</c>,
/// <c>ListIndex</c> or <c>Modified</c>. A tool that writes the test takes the member's RDForms name from
/// <see cref="FormsPortMap.MemberOf(string, string)"/> of the control's legacy class, so that the test follows a rename of the member.
/// </remarks>
/// <seealso cref="EventPort.When"/>
public enum EventCondition
{
    /// <summary>
    /// Every raise of the RDForms event stands for the legacy event. The handler needs no test.
    /// </summary>
    Always,

    /// <summary>
    /// The event stands for the legacy event where the control's <c>Value</c> is True, as an OptionButton's Click does: the button that
    /// the selection clears raises Changed only.
    /// </summary>
    ValueIsTrue,

    /// <summary>
    /// The event stands for the legacy event where the control's <c>ListIndex</c> is not -1: an item is selected.
    /// </summary>
    ItemSelected,

    /// <summary>
    /// The event stands for the legacy event where the control's <c>ListIndex</c> is -1: no item is selected, as where a ComboBox's text
    /// was typed or set.
    /// </summary>
    NoItemSelected,

    /// <summary>
    /// The event stands for the legacy event where the control's <c>Modified</c> is True: its value changed since it took the focus.
    /// </summary>
    Modified,
}
