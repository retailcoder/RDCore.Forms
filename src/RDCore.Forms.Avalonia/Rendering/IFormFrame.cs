using Avalonia.Controls;
using Avalonia.VisualTree;
using FormState = RDCore.Forms.Model.WindowState;

namespace RDCore.Forms.Avalonia.Rendering;

// What is around a form's inside, and gives it a place, a size and a state: its window. It follows the root's Caption, Icon and size itself.
internal interface IFormFrame
{
    RDFormsFormInside Inside { get; }

    bool IsVisible { get; }

    // Whether the window system has it active.
    bool IsActive { get; }

    // The state the form last followed: Normal until it is shown, whatever was asked for.
    FormState State { get; }

    void Activate();

    // Closes it, and raises neither QueryUnload nor Unload.
    void Close();

    // The frame of the form a control is on: the nearest one around it, or null for a control in no window. One whose window has closed is in no
    // window, whatever is still around it.
    static IFormFrame? Of(Control control) => TopLevel.GetTopLevel(control) is null ? null : control.FindAncestorOfType<IFormFrame>();
}
