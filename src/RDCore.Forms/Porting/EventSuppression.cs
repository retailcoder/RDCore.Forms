using RDCore.Forms.Model;

namespace RDCore.Forms.Porting;

/// <summary>
/// Where the legacy control never raised an event, so that a handler written for it never ran. A tool that ports handlers does not run
/// a handler for the RDForms event that stands for the legacy one where this holds: the RDForms control raises the event where the
/// legacy control raised none.
/// </summary>
/// <seealso cref="EventPort.NeverRaisedWhen"/>
public enum EventSuppression
{
    /// <summary>
    /// The legacy control raised the event wherever its class declares it. Nothing is suppressed.
    /// </summary>
    None,

    /// <summary>
    /// The legacy control never raised the event where its <c>MultiSelect</c> is not <c>None</c> (0): an MSForms ListBox raises no
    /// Click then, and the RDForms ListBox raises Click on every click on an item.
    /// </summary>
    MultiSelect,

    /// <summary>
    /// The legacy control never raised the event where its <c>DragMode</c> is <c>Automatic</c> (1): a press on such a VB6 control starts a drag, and
    /// raises no MouseDown, MouseUp or Click. RDForms drags the control once the pointer has moved, and a press without a move is a click.
    /// </summary>
    AutomaticDrag,
}

/// <summary>
/// Reads an <see cref="EventSuppression"/> against a component of a form.
/// </summary>
public static class EventSuppressionExtensions
{
    /// <summary>
    /// Whether the suppression holds of the component: whether the legacy control that the component stands for never raised the event,
    /// so that a handler of it never ran.
    /// </summary>
    /// <remarks>
    /// <see cref="EventSuppression.MultiSelect"/> is set on one row of the MSForms port map, a ListBox's Click, and on no row of the VB6
    /// port map. The test reads the component's own <c>SelectionMode</c>, as the form's file has it: a ListBox that does not set it has
    /// <c>Single</c>, so that the suppression does not hold. A component whose class has no <c>SelectionMode</c>, such as a TextBox, is
    /// never one it holds of. <see cref="EventSuppression.AutomaticDrag"/> is set on rows of the VB6 port map only, and reads the component's
    /// <c>DragMode</c>, which a <c>.frm</c> file gives it where <see cref="RDCore.Forms.Import.VB6.VB6ImportOptions.PortsDragMode"/> is set. Code
    /// that sets either property is not read.
    /// </remarks>
    /// <param name="suppression">The row's <see cref="EventPort.NeverRaisedWhen"/>.</param>
    /// <param name="component">The component the handler is for, such as a ListBox of the form.</param>
    /// <returns>
    /// <see langword="false"/> for <see cref="EventSuppression.None"/>. For <see cref="EventSuppression.MultiSelect"/>,
    /// <see langword="true"/> where the component's class has a <c>SelectionMode</c> and it is <c>Multiple</c> or <c>Extended</c>,
    /// <see langword="false"/> where it is <c>Single</c> or the class has none. For <see cref="EventSuppression.AutomaticDrag"/>,
    /// <see langword="true"/> where the class has a <c>DragMode</c> and it is <c>Automatic</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    public static bool Holds(this EventSuppression suppression, ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return suppression switch
        {
            EventSuppression.MultiSelect => component.Class.Has(Properties.SelectionMode)
                && component.Get(Properties.SelectionMode) != SelectionMode.Single,
            EventSuppression.AutomaticDrag => component.Class.Has(Properties.DragMode)
                && component.Get(Properties.DragMode) == DragMode.Automatic,
            _ => false,
        };
    }
}
