namespace RDCore.Forms.Porting;

/// <summary>
/// Where the legacy control never raised an event, so that a handler written for it never ran. The port leaves such a handler as it is:
/// the RDForms event that stands for the legacy one would run it where the legacy control did not.
/// </summary>
/// <seealso cref="EventPort.NeverRaisedWhen"/>
public enum EventSuppression
{
    /// <summary>
    /// The legacy control raised the event wherever it is a legacy event of the class.
    /// </summary>
    None,

    /// <summary>
    /// The legacy control never raised the event where its <c>MultiSelect</c> is not <c>None</c> (0): an MSForms ListBox raises no
    /// Click then, and the RDForms ListBox raises Click on every click on an item.
    /// </summary>
    MultiSelect,
}
