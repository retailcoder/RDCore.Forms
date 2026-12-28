namespace RDCore.Forms.Design;

/// <summary>
/// The name of a control in a form's document, as a designer names it.
/// </summary>
/// <param name="Name">The control's name.</param>
/// <param name="Index">Its index in its control array; <see langword="null"/> outside one.</param>
public sealed record DesignControl(string Name, int? Index);
