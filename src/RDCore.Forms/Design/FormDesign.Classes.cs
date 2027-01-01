using System.Globalization;
using RDCore.Forms.Model;
using C = RDCore.Forms.Model.ComponentClasses;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

public static partial class FormDesign
{
    private sealed record ToolboxEntry(ComponentClass Class, string Group, double Width, double Height, string Icon)
    {
        public bool IsOffered { get; init; } = true;

        // A class that has a usual size starts at it.
        public ToolboxEntry(ComponentClass componentClass, string group, string icon)
            : this(componentClass, group, UsualSizes.Of(componentClass)!.Value.Width, UsualSizes.Of(componentClass)!.Value.Height, icon)
        {
        }
    }

    // The toolbox, in its order, with the size of a new control. A component that a running form does not show has its box's size in the designer.
    // Each class's icon is in FormDesign.Icons.cs.
    private static readonly ToolboxEntry[] Toolbox =
    [
        new(C.Label, "Common", Icons.Label),
        new(C.TextBox, "Common", Icons.TextBox),
        new(C.CommandButton, "Common", Icons.CommandButton),
        new(C.CheckBox, "Common", Icons.CheckBox),
        new(C.OptionButton, "Common", Icons.OptionButton),
        new(C.ToggleButton, "Common", Icons.ToggleButton),
        new(C.ComboBox, "Common", Icons.ComboBox),
        new(C.ListBox, "Common", Icons.ListBox),
        new(C.Frame, "Containers", Icons.Frame),
        new(C.PictureBox, "Containers", Icons.PictureBox),
        new(C.MultiPage, "Containers", Icons.MultiPage),
        new(C.Page, "Containers", 0, 0, Icons.Page),
        new(C.TabStrip, "Containers", Icons.TabStrip) { IsOffered = false },
        new(C.StackPanel, "Containers", Icons.StackPanel),
        new(C.WrapPanel, "Containers", Icons.WrapPanel),
        new(C.DockPanel, "Containers", Icons.DockPanel),
        new(C.GridPanel, "Containers", Icons.GridPanel),
        new(C.ScrollBar, "Numbers", Icons.ScrollBar),
        new(C.SpinButton, "Numbers", Icons.SpinButton),
        new(C.ProgressBar, "Numbers", Icons.ProgressBar),
        new(C.DataGrid, "Lists", Icons.DataGrid),
        new(C.TreeView, "Lists", Icons.TreeView),
        new(C.DriveListBox, "Lists", Icons.DriveListBox),
        new(C.DirListBox, "Lists", Icons.DirListBox),
        new(C.FileListBox, "Lists", Icons.FileListBox),
        new(C.Image, "Drawing", Icons.Image),
        new(C.Shape, "Drawing", Icons.Shape),
        new(C.Line, "Drawing", 96, 0, Icons.Line),
        new(C.StatusBar, "Components", Icons.StatusBar),
        new(C.Timer, "Components", 32, 32, Icons.Timer),
        new(C.ImageList, "Components", 32, 32, Icons.ImageList),
        new(C.CommonDialog, "Components", 32, 32, Icons.CommonDialog),
    ];

    /// <summary>
    /// The classes of the toolbox: every control a designer can add, group by group, and the <c>TabStrip</c>, which a designer shows and edits but no longer
    /// offers (<see cref="DesignClass.IsOffered"/>).
    /// </summary>
    /// <param name="culture">The culture of the labels and of the groups' titles.</param>
    /// <returns>The classes. A <c>Page</c> goes in a MultiPage alone, and every other class anywhere but there. The four panels go only
    /// in a form of the format 2026.1.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="culture"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<DesignClass> Classes(CultureInfo culture) => DesignTexts.In(culture, () =>
        (IReadOnlyList<DesignClass>)[.. Toolbox.Select(entry => new DesignClass(entry.Class.ClassName,
            DesignTexts.Get($"Class.{entry.Class.ClassName}"), DesignTexts.Get($"Group.{entry.Group}"), entry.Width, entry.Height,
            entry.Class.IsContainer, CanMove(entry.Class), entry.Class == C.Line || entry.Class.Has(P.Width), entry.Icon)
        {
            IsPanel = C.IsPanel(entry.Class),
            IsOffered = entry.IsOffered,
        })]);

    // A StatusBar is docked, and a page fills its MultiPage.
    private static bool CanMove(ComponentClass componentClass) =>
        componentClass == C.Line || componentClass.Has(P.Left) && componentClass != C.StatusBar;
}
