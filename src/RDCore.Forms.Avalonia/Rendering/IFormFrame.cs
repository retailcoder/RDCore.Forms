using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using RDCore.Forms.Model;
using FormState = RDCore.Forms.Model.WindowState;

namespace RDCore.Forms.Avalonia.Rendering;

// What is around a form's inside, and gives it a place, a size and a state: its window. It follows the root's Caption, Icon and size itself.
internal interface IFormFrame
{
    RDFormsFormInside Inside { get; }

    bool IsVisible { get; }

    // Whether the window system has it active.
    bool IsActive { get; }

    // Whether it takes input: not while a host has it disabled, behind a modal form.
    bool IsEnabled { get; }

    // The state the form last followed: Normal until it is shown, whatever was asked for.
    FormState State { get; }

    // Its Left, Top, Width or Height as a whole, in pixels.
    double ExtentOf(PropertyDefinition<double> property);

    void SetExtent(PropertyDefinition<double> property, double outer);

    // Sets as many of the four as it is given, in their order: the form raises one Resize for them all.
    void Move(IReadOnlyList<(PropertyDefinition<double> Property, double Outer)> moves);

    // Over the program's other frames, or under them, without activating it.
    void ZOrder(bool toFront);

    // The system's file dialogs. A form that is not shown yet is in no window, and can open one.
    IStorageProvider StorageProvider { get; }

    void Activate();

    // Closes it, and raises neither QueryUnload nor Unload.
    void Close();

    // The frame of the form a control is on: the nearest one around it, or null for a control in no window. One whose window has closed is in no
    // window, whatever is still around it.
    static IFormFrame? Of(Control control) => TopLevel.GetTopLevel(control) is null ? null : control.FindAncestorOfType<IFormFrame>(includeSelf: true);
}
