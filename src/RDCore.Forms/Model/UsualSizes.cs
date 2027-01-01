using C = RDCore.Forms.Model.ComponentClasses;

namespace RDCore.Forms.Model;

// The size of a component whose document writes none, in the format 2026.1. The numbers are frozen: a document without a size means them for good,
// whatever size the toolbox gives a new control one day. A class that is not here has no usual size: a page fills its MultiPage, a Line has its ends,
// and a component that a form does not show has none.
internal static class UsualSizes
{
    private static readonly Dictionary<ComponentClass, (double Width, double Height)> Sizes = new()
    {
        [C.Label] = (96, 24),
        [C.TextBox] = (96, 24),
        [C.ComboBox] = (96, 24),
        [C.CommandButton] = (96, 32),
        [C.ToggleButton] = (96, 32),
        [C.CheckBox] = (144, 24),
        [C.OptionButton] = (144, 24),
        [C.ListBox] = (96, 96),
        [C.PictureBox] = (96, 96),
        [C.Image] = (96, 96),
        [C.Frame] = (288, 192),
        [C.MultiPage] = (240, 160),
        [C.TabStrip] = (240, 160),
        [C.DataGrid] = (240, 120),
        [C.TreeView] = (160, 160),
        [C.DriveListBox] = (160, 24),
        [C.DirListBox] = (160, 120),
        [C.FileListBox] = (160, 120),
        [C.Shape] = (96, 64),
        [C.StatusBar] = (240, 24),
        [C.Data] = (160, 24),
        [C.StackPanel] = (288, 192),
        [C.WrapPanel] = (288, 192),
        [C.DockPanel] = (288, 192),
        [C.GridPanel] = (288, 192),
        // As their Orientation is Auto; the other way turns them.
        [C.ScrollBar] = (17, 85),
        [C.SpinButton] = (17, 34),
        [C.ProgressBar] = (160, 24),
        [C.Form] = (480, 320),
        [C.MDIForm] = (480, 320),
        [C.UserControl] = (480, 320),
        [C.PropertyPage] = (480, 320),
    };

    public static (double Width, double Height)? Of(ComponentClass componentClass, ControlOrientation orientation = ControlOrientation.Auto)
    {
        if (!Sizes.TryGetValue(componentClass, out var size))
            return null;
        var isTurned = orientation switch
        {
            ControlOrientation.Horizontal => size.Width < size.Height,
            ControlOrientation.Vertical => size.Width > size.Height,
            _ => false,
        };
        return isTurned ? (size.Height, size.Width) : size;
    }

    // The usual width or height of a component whose form is in the format 2026.1; null for any other property, class or form.
    public static double? Of(ComponentInstance component, PropertyDefinition property)
    {
        var isWidth = ReferenceEquals(property, Properties.Width);
        if (!isWidth && !ReferenceEquals(property, Properties.Height) || component.Format != FormFormat.V2026_1)
            return null;
        var orientation = component.Class.Has(Properties.Orientation) ? component.Get(Properties.Orientation) : ControlOrientation.Auto;
        return Of(component.Class, orientation) is not { } size ? null : isWidth ? size.Width : size.Height;
    }
}
