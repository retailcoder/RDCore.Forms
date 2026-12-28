using System.Globalization;
using RDCore.Forms.Model;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    private sealed record ToolboxEntry(ComponentClass Class, string Group, double Width, double Height);

    // The toolbox, in its order, with the size of a new control: MSForms' where it has the class, in pixels. A component that a running
    // form does not show has its box's size in the designer.
    private static readonly ToolboxEntry[] Toolbox =
    [
        new(C.Label, "Common", 96, 24),
        new(C.TextBox, "Common", 96, 24),
        new(C.CommandButton, "Common", 96, 32),
        new(C.CheckBox, "Common", 144, 24),
        new(C.OptionButton, "Common", 144, 24),
        new(C.ToggleButton, "Common", 96, 32),
        new(C.ComboBox, "Common", 96, 24),
        new(C.ListBox, "Common", 96, 96),
        new(C.Frame, "Containers", 288, 192),
        new(C.PictureBox, "Containers", 96, 96),
        new(C.MultiPage, "Containers", 240, 160),
        new(C.Page, "Containers", 0, 0),
        new(C.TabStrip, "Containers", 240, 160),
        new(C.ScrollBar, "Numbers", 17, 85),
        new(C.SpinButton, "Numbers", 17, 34),
        new(C.ProgressBar, "Numbers", 160, 24),
        new(C.DataGrid, "Lists", 240, 120),
        new(C.TreeView, "Lists", 160, 160),
        new(C.DriveListBox, "Lists", 160, 24),
        new(C.DirListBox, "Lists", 160, 120),
        new(C.FileListBox, "Lists", 160, 120),
        new(C.Image, "Drawing", 96, 96),
        new(C.Shape, "Drawing", 96, 64),
        new(C.Line, "Drawing", 96, 0),
        new(C.StatusBar, "Components", 240, 24),
        new(C.Timer, "Components", 32, 32),
        new(C.ImageList, "Components", 32, 32),
        new(C.CommonDialog, "Components", 32, 32),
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
            entry.Class.IsContainer, CanMove(entry.Class), entry.Class == C.Line || entry.Class.Has(P.Width)))]);

    // A StatusBar is docked, and a page fills its MultiPage.
    private static bool CanMove(ComponentClass componentClass) =>
        componentClass == C.Line || componentClass.Has(P.Left) && componentClass != C.StatusBar;
}
