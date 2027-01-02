namespace RDCore.Forms.Design;

/// <summary>
/// What a designer calls a control in a form's document: its name, the number of a panel without a name, or a MultiPage's name and the number of a page.
/// </summary>
/// <param name="Name">The control's name; empty for a panel without one, and the MultiPage's for a page.</param>
/// <param name="Index">The index in its control array of the control that has the name; <see langword="null"/> outside one.</param>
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
    /// For a page of a MultiPage, its number among the pages, from 0; <see langword="null"/> for anything else.
    /// </summary>
    /// <remarks>
    /// <see cref="Name"/> and <see cref="Index"/> are its MultiPage's. Two MultiPages can have pages of one name, and so can a page and a control, so a
    /// page's own name finds it only where no other page and no control has that name. The number is good for one text only.
    /// </remarks>
    public int? Page { get; init; }

    /// <summary>
    /// A panel without a name.
    /// </summary>
    /// <param name="number">Its number (<see cref="Panel"/>).</param>
    /// <returns>The panel, as a designer names it.</returns>
    public static DesignControl OfPanel(int number) => new("", null) { Panel = number };

    /// <summary>
    /// A page of a MultiPage.
    /// </summary>
    /// <param name="multiPage">The MultiPage.</param>
    /// <param name="page">The page's number (<see cref="Page"/>).</param>
    /// <returns>The page, as a designer names it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="multiPage"/> is <see langword="null"/>.</exception>
    public static DesignControl OfPage(DesignControl multiPage, int page)
    {
        ArgumentNullException.ThrowIfNull(multiPage);
        return multiPage with { Page = page };
    }
}
