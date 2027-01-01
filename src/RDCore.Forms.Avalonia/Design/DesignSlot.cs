using Avalonia;
using RDCore.Forms.Design;

namespace RDCore.Forms.Avalonia.Design;

/// <summary>
/// Where controls can go in a container of a form that a designer shows.
/// </summary>
/// <param name="Slots">
/// The slots. The first one whose <see cref="DesignSlot.Zone"/> has the mouse in it is the one the user means. Together, the zones cover all of the container
/// that the picture shows.
/// </param>
/// <param name="Problem">Why the controls cannot go in the container, in a sentence; <see langword="null"/> where they can.</param>
public sealed record DesignDrop(IReadOnlyList<DesignSlot> Slots, string? Problem);

/// <summary>
/// A place in a container where controls can go: between two controls of a panel, in a cell, at an edge, or anywhere in an area.
/// </summary>
/// <param name="Number">
/// The number of the slot, for <see cref="DesignForm.Move"/> and <see cref="DesignForm.Add"/>. Two slots have the same one where two zones mean one place, as
/// the end of a line of a WrapPanel and the start of the next. It is good for one text, and for the controls or the class that were asked about.
/// </param>
/// <param name="Zone">The part of the picture where the mouse means this slot. It is the same wherever the other controls go.</param>
/// <param name="IsFree">Whether the controls go where the user lets them go, and not to a place the container decides.</param>
/// <param name="Origin">For a free slot, where a control at <c>Left</c> 0 and <c>Top</c> 0 in it is; <see langword="null"/> for any other.</param>
/// <param name="Place">
/// Where the controls land, in the order they were given. In a free slot, they are where they are now, each in the size it has once it is let go there; none
/// for a new control.
/// </param>
/// <param name="Moves">Where the other controls of the container go; none in a free slot, and in a container of more than 40 others.</param>
public sealed record DesignSlot(int Number, Rect Zone, bool IsFree, Point? Origin, IReadOnlyList<DesignLanding> Place, IReadOnlyList<DesignLanding> Moves);

/// <summary>
/// Where a control is to be in a design picture, in device-independent pixels from the picture's top left corner.
/// </summary>
/// <param name="Control">The control; <see langword="null"/> for the form, which takes its size alone, and for a new control.</param>
/// <param name="Bounds">Where it is.</param>
public sealed record DesignLanding(DesignControl? Control, Rect Bounds);
