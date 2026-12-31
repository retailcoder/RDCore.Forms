namespace RDCore.Forms.Avalonia.Rendering;

/// <summary>
/// A program whose forms are shown in <see cref="RDFormsFormWindow"/>s: its windows share one active form, which the form events that follow the activation
/// (<c>Activate</c>, <c>Deactivate</c>, and the <c>GotFocus</c> and <c>LostFocus</c> that come with them) are raised for.
/// </summary>
/// <remarks>
/// <para>
/// As in VB6, a program's active form is its own: a window of another program that takes the activation raises nothing on this program's forms, and this
/// program's active form stays active for it.
/// </para>
/// <para>
/// A process that shows the forms of more than one program gives each program its own <see cref="RDFormsProgram"/>, and sets it on each window it makes
/// (<see cref="RDFormsFormWindow.Program"/>). Every window given none is a window of <see cref="Default"/>: in a process that shows one program's forms,
/// that is the program.
/// </para>
/// <para>
/// An <see cref="RDFormsProgram"/> is used on the thread of the windows (Avalonia's UI thread).
/// </para>
/// </remarks>
public sealed class RDFormsProgram
{
    /// <summary>
    /// The program of every window that is given none.
    /// </summary>
    public static RDFormsProgram Default { get; } = new();

    // The form an Activate was last raised for: the program's active form.
    internal RDFormsFormInside? Active { get; set; }

    // The program's windows, the front one last, in the order they were opened, activated or moved by a form's ZOrder. A closed window is in none of the
    // program's lists: the window system can tell its activation after the close, and code can ask for its ZOrder.
    private readonly List<RDFormsFormWindow> stack = [];

    internal void IsInFront(RDFormsFormWindow window) => Put(window, toFront: true);

    internal void IsClosed(RDFormsFormWindow window) => stack.Remove(window);

    // A form's ZOrder, among the program's windows: one goes to the back as the others go over it, the front one last.
    internal void ZOrder(RDFormsFormWindow window, bool toFront)
    {
        Put(window, toFront);
        foreach (var raised in toFront ? [window] : stack.Skip(1).Where(other => other.IsVisible).ToList())
            Raise(raised);
    }

    // The one place where a window joins the list.
    private void Put(RDFormsFormWindow window, bool toFront)
    {
        stack.Remove(window);
        if (!window.IsClosed)
            stack.Insert(toFront ? stack.Count : 0, window);
    }

    // Over the other windows, without activating it: a window that stops being topmost is left above every other that is not.
    private static void Raise(RDFormsFormWindow window)
    {
        if (window.Topmost)
            return;
        window.Topmost = true;
        window.Topmost = false;
    }
}
