using Avalonia;
using RDCore.Forms.Design;

namespace RDCore.Forms.Avalonia.Design;

/// <summary>
/// Where the form, or one of its controls, is in a design picture, in device-independent pixels from the picture's top left corner.
/// </summary>
/// <param name="Name">The control's name; <see langword="null"/> for the form itself.</param>
/// <param name="Index">Its index in its control array, or <see langword="null"/>.</param>
/// <param name="ClassName">Its class, such as <c>TextBox</c>.</param>
/// <param name="Bounds">
/// Where it is. The form's is its client area, below its menu bar. A Line's is the rectangle its two ends make, so a level line's has no height
/// and an upright one's no width.
/// </param>
/// <param name="IsShown">Whether it is in the picture: <see langword="false"/> on a page that is not the selected one.</param>
/// <param name="Failure">Why the control could not be made and a box stands for it, or <see langword="null"/>.</param>
/// <param name="Parent">The control that holds it; <see langword="null"/> where the form does.</param>
/// <param name="Page">The page of <paramref name="Parent"/> it is on, from 0, or <see langword="null"/>.</param>
/// <param name="Inside">Where a child at <c>Left</c> 0, <c>Top</c> 0 is; for a control that holds none, its own corner.</param>
/// <param name="Pages">The captions of a MultiPage's pages; empty for every other control.</param>
/// <param name="SelectedPage">The MultiPage's page shown, from 0, or <see langword="null"/>.</param>
public sealed record DesignPlace(string? Name, int? Index, string ClassName, Rect Bounds, bool IsShown, string? Failure,
    DesignControl? Parent, int? Page, Point Inside, IReadOnlyList<string> Pages, int? SelectedPage)
{
    /// <summary>
    /// For a control that holds others, the part of the picture they can show in: inside its border, below its caption, on its page beside its tabs,
    /// and no more of it than the containers around it show. It is empty where they show none of it. <see langword="null"/> for a control that holds
    /// none, and for the form, whose <see cref="Bounds"/> are that part.
    /// </summary>
    public Rect? Client { get; init; }
}
