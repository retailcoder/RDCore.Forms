namespace RDCore.Forms.Porting;

/// <summary>
/// What converting a member's values from the legacy library to RDForms involves: a <see cref="MemberPort.Unit"/>.
/// </summary>
public enum PortUnit
{
    /// <summary>
    /// The member is not a length: its values need no unit conversion.
    /// </summary>
    None,

    /// <summary>
    /// The member is a length in the library's <see cref="FormsPortMap.LegacyUnit"/>, and converts to DIP by a constant.
    /// </summary>
    Length,

    /// <summary>
    /// The member is a length in the scale of the control's container: its <c>ScaleMode</c>. A VB6 control's
    /// <c>Left</c>, <c>Top</c>, <c>Width</c> and <c>Height</c> are such lengths. Converting one to DIP takes the container's scale,
    /// which the designer file gives. It is twips where the file leaves it out.
    /// </summary>
    ContainerLength,

    /// <summary>
    /// The member is a coordinate in the scale of the control's container, in the legacy library and in RDForms: an end of a VB Line. It
    /// keeps its values where the container has a <c>ScaleMode</c>, which the ported form states. In a container that has none, such as a
    /// Frame, it is in the library's <see cref="FormsPortMap.LegacyUnit"/>, and converts to DIP by a constant.
    /// </summary>
    ContainerScaleLength,

    /// <summary>
    /// The member is a length that becomes a scale length in RDForms: points in the legacy library, and pixels in RDForms, the
    /// default <c>ScaleMode</c>, which a ported UserForm has. A pixel is 0.75 point. A UserForm's <c>InsideWidth</c> is such a length.
    /// </summary>
    ScaleLength,
}
