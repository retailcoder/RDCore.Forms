namespace RDCore.Forms.Model;

/// <summary>
/// The colours a form is drawn in: its <see cref="Properties.Theme"/>.
/// </summary>
public enum FormTheme
{
    /// <summary>
    /// The desktop's theme, followed as it changes: light where the platform says none. In a host that has a theme of its own, the host's.
    /// </summary>
    System = 0,

    /// <summary>
    /// Light, as VB6 shows a form in Windows' light colours.
    /// </summary>
    Light = 1,

    /// <summary>
    /// Dark.
    /// </summary>
    Dark = 2,
}
