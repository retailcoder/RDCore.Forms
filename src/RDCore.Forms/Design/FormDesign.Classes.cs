using System.Globalization;
using RDCore.Forms.Model;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    private sealed record ToolboxEntry(ComponentClass Class, string Group, double Width, double Height, string Icon);

    // The toolbox, in its order, with the size of a new control: MSForms' where it has the class, in pixels. A component that a running
    // form does not show has its box's size in the designer. Each class's icon is in FormDesign.Icons.cs.
    private static readonly ToolboxEntry[] Toolbox =
    [
        new(C.Label, "Common", 96, 24, Icons.Label),
        new(C.TextBox, "Common", 96, 24, Icons.TextBox),
        new(C.CommandButton, "Common", 96, 32, Icons.CommandButton),
        new(C.CheckBox, "Common", 144, 24, Icons.CheckBox),
        new(C.OptionButton, "Common", 144, 24, Icons.OptionButton),
        new(C.ToggleButton, "Common", 96, 32, Icons.ToggleButton),
        new(C.ComboBox, "Common", 96, 24, Icons.ComboBox),
        new(C.ListBox, "Common", 96, 96, Icons.ListBox),
        new(C.Frame, "Containers", 288, 192, Icons.Frame),
        new(C.PictureBox, "Containers", 96, 96, Icons.PictureBox),
        new(C.MultiPage, "Containers", 240, 160, Icons.MultiPage),
        new(C.Page, "Containers", 0, 0, Icons.Page),
        new(C.TabStrip, "Containers", 240, 160, Icons.TabStrip),
        new(C.ScrollBar, "Numbers", 17, 85, Icons.ScrollBar),
        new(C.SpinButton, "Numbers", 17, 34, Icons.SpinButton),
        new(C.ProgressBar, "Numbers", 160, 24, Icons.ProgressBar),
        new(C.DataGrid, "Lists", 240, 120, Icons.DataGrid),
        new(C.TreeView, "Lists", 160, 160, Icons.TreeView),
        new(C.DriveListBox, "Lists", 160, 24, Icons.DriveListBox),
        new(C.DirListBox, "Lists", 160, 120, Icons.DirListBox),
        new(C.FileListBox, "Lists", 160, 120, Icons.FileListBox),
        new(C.Image, "Drawing", 96, 96, Icons.Image),
        new(C.Shape, "Drawing", 96, 64, Icons.Shape),
        new(C.Line, "Drawing", 96, 0, Icons.Line),
        new(C.StatusBar, "Components", 240, 24, Icons.StatusBar),
        new(C.Timer, "Components", 32, 32, Icons.Timer),
        new(C.ImageList, "Components", 32, 32, Icons.ImageList),
        new(C.CommonDialog, "Components", 32, 32, Icons.CommonDialog),
    ];

    /// <summary>
    /// The classes of the toolbox: every control a designer can add, group by group.
    /// </summary>
    /// <param name="culture">The culture of the labels and of the groups' titles.</param>
    /// <returns>The classes. A <c>Page</c> goes in a MultiPage alone, and every other class anywhere but there.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="culture"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<DesignClass> Classes(CultureInfo culture) => DesignTexts.In(culture, () =>
        (IReadOnlyList<DesignClass>)[.. Toolbox.Select(entry => new DesignClass(entry.Class.ClassName,
            DesignTexts.Get($"Class.{entry.Class.ClassName}"), DesignTexts.Get($"Group.{entry.Group}"), entry.Width, entry.Height,
            entry.Class.IsContainer, CanMove(entry.Class), entry.Class == C.Line || entry.Class.Has(P.Width), entry.Icon))]);

    // A StatusBar is docked, and a page fills its MultiPage.
    private static bool CanMove(ComponentClass componentClass) =>
        componentClass == C.Line || componentClass.Has(P.Left) && componentClass != C.StatusBar;
}
