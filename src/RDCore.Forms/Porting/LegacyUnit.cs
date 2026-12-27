namespace RDCore.Forms.Porting;

/// <summary>
/// The unit a legacy library's code uses for the places and sizes of controls and for mouse coordinates.
/// </summary>
/// <remarks>
/// RDForms places and sizes controls in device-independent pixels (DIP, 1/96 inch): one DIP is 15 twips, and 0.75 point. Its mouse
/// events give <c>X</c> and <c>Y</c> in DIP too, and those of a form and of a PictureBox in its own scale.
/// </remarks>
public enum LegacyUnit
{
    /// <summary>
    /// Twips (1/1440 inch), VB6's unit. A VB6 control's place is in its container's <c>ScaleMode</c>, which VB6 leaves out of a file where it is twips: see
    /// <see cref="PortUnit.ContainerLength"/>.
    /// </summary>
    Twips,

    /// <summary>
    /// Points (1/72 inch), MSForms' unit.
    /// </summary>
    Points,
}
