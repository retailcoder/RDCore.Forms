using RDCore.Forms.Model;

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

/// <summary>
/// Reads an <see cref="EventSuppression"/> against a component of a form.
/// </summary>
public static class EventSuppressionExtensions
{
    /// <summary>
    /// Whether the legacy control that the component stands for never raised the event, which a handler of it then never ran.
    /// </summary>
    /// <param name="suppression">The row's <see cref="EventPort.NeverRaisedWhen"/>.</param>
    /// <param name="component">The component the handler is for, such as a ListBox of the form.</param>
    /// <returns>
    /// <see langword="false"/> for <see cref="EventSuppression.None"/>. For <see cref="EventSuppression.MultiSelect"/>,
    /// <see langword="true"/> where the component has a <c>MultiSelect</c> that is not <c>None</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    public static bool Holds(this EventSuppression suppression, ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return suppression == EventSuppression.MultiSelect && component.Class.Has(Properties.MultiSelect)
            && component.Get(Properties.MultiSelect) != ListBoxMultiSelect.None;
    }
}
