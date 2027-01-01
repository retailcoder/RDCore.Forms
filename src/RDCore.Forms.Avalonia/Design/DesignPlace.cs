using Avalonia;
using RDCore.Forms.Design;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Design;

/// <summary>
/// Where the form, or one of its controls, is in a design picture, in device-independent pixels from the picture's top left corner.
/// </summary>
/// <param name="Name">The control's name, empty for a panel without one; <see langword="null"/> for the form itself.</param>
/// <param name="Index">Its index in its control array, or <see langword="null"/>.</param>
/// <param name="ClassName">Its class, such as <c>TextBox</c>.</param>
/// <param name="Bounds">
/// Where it is. The form's is its client area, below its menu bar. A Line's is the rectangle its two ends make, so a level line's has no height
/// and an upright one's no width.
/// </param>
/// <param name="IsShown">Whether it is in the picture: <see langword="false"/> on a page that is not the selected one.</param>
/// <param name="Failure">Why the control could not be made and a box stands for it, or <see langword="null"/>.</param>
/// <param name="Parent">The control, or the panel without a name, that directly holds it; <see langword="null"/> where the form does.</param>
/// <param name="Page">The page of <paramref name="Parent"/> it is on, from 0, or <see langword="null"/>.</param>
/// <param name="Inside">Where a child at <c>Left</c> 0, <c>Top</c> 0 is, outside any cell; for a control that holds none, its own corner.</param>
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

    /// <summary>
    /// For a MultiPage, where the tab of each of its <see cref="Pages"/> is, in the same order; empty for a tab the picture does not show. None for any other
    /// control.
    /// </summary>
    public IReadOnlyList<Rect> Tabs { get; init; } = [];

    /// <summary>
    /// The control, as the other functions of a designer name it; <see langword="null"/> for the form.
    /// </summary>
    public DesignControl? Control { get; init; }

    /// <summary>
    /// For a panel without a name, what a list of the controls shows for it: its class and its first controls, as <c>(StackPanel: cmdOK, cmdCancel)</c>.
    /// <see langword="null"/> for any other control, and for the form.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    /// Whether it is one of the four panels, with or without a name.
    /// </summary>
    public bool IsPanel { get; init; }

    /// <summary>
    /// Whether it is the panel without a name that gives a page its rows, columns and padding. It always fills the page, so a designer
    /// offers neither to move nor to resize it, and <see cref="DesignForm.Move"/> and <see cref="DesignForm.Place"/> refuse it.
    /// </summary>
    public bool IsOwnArea { get; init; }

    /// <summary>
    /// Whether it decides the place of every control in it, as a StackPanel and a WrapPanel do.
    /// </summary>
    public bool PlacesControls { get; init; }

    /// <summary>
    /// Where the cells of a form or a container with rows and columns are, one row after the other. None for any other control, and for a MultiPage: the panel
    /// that is the own area of a page has the page's. An empty cell, as an empty panel, is at least 16 by 16.
    /// </summary>
    public IReadOnlyList<Rect> Cells { get; init; } = [];

    /// <summary>
    /// The cell it is in, from 0 in the <see cref="Cells"/> of what directly holds it; <see langword="null"/> outside a cell.
    /// </summary>
    public int? Cell { get; init; }

    /// <summary>
    /// Whether its container decides its place, as a StackPanel does, and as the control's own <c>Dock</c> does.
    /// </summary>
    public bool IsPlaced { get; init; }

    /// <summary>
    /// The edge the control is docked to, whose opposite side alone changes its size; <see cref="DockSide.None"/> where it is not docked.
    /// </summary>
    public DockSide Dock { get; init; }
}
