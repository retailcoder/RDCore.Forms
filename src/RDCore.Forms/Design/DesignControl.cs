namespace RDCore.Forms.Design;

/// <summary>
/// The name of a control in a form's document, as a designer names it, or the number of a panel without a name.
/// </summary>
/// <param name="Name">The control's name; empty for a panel without one.</param>
/// <param name="Index">Its index in its control array; <see langword="null"/> outside one.</param>
public sealed record DesignControl(string Name, int? Index)
{
    /// <summary>
    /// For a panel without a name, its number among those of the document, from 0 in the order the document writes them; <see langword="null"/> for a
    /// control that has a name.
    /// </summary>
    /// <remarks>
    /// The number is good for one text only. The panel that is the own area of a form, a Frame or a PictureBox is not counted, as the form or the control
    /// stands for it; the own area of a page is.
    /// </remarks>
    public int? Panel { get; init; }

    /// <summary>
    /// A panel without a name.
    /// </summary>
    /// <param name="number">Its number (<see cref="Panel"/>).</param>
    /// <returns>The panel, as a designer names it.</returns>
    public static DesignControl OfPanel(int number) => new("", null) { Panel = number };
}
