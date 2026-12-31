using RDCore.Forms.Menus;

namespace RDCore.Forms.Model;

/// <summary>
/// The kinds of editor a designer has for a property: <see cref="PropertyDefinition.Editor"/>.
/// </summary>
public enum PropertyEditor
{
    /// <summary>
    /// A line of text, such as a caption, a menu item's shortcut, a margin, or the sides a control is held to.
    /// </summary>
    Text,
    /// <summary>
    /// A number.
    /// </summary>
    Number,
    /// <summary>
    /// One of the values in <see cref="PropertyDefinition.Choices"/>.
    /// </summary>
    Choice,
    /// <summary>
    /// A colour: a system colour in <see cref="PropertyDefinition.Choices"/>, or an RGB colour.
    /// </summary>
    Color,
    /// <summary>
    /// A font.
    /// </summary>
    Font,
    /// <summary>
    /// A picture or an icon.
    /// </summary>
    Picture,
    /// <summary>
    /// A list, such as a ListBox's items or a DataGrid's columns.
    /// </summary>
    Items,
}

// What a value type says of its editor. A type that is not named here is refused, so that a new one is noticed.
internal sealed record ValueFacts(PropertyEditor Editor, IReadOnlyList<string> Choices)
{
    public static ValueFacts Of(Type type)
    {
        if (type == typeof(string) || type == typeof(MenuShortcut?) || type == typeof(ControlMargin) || type == typeof(AnchorSides))
            return new(PropertyEditor.Text, []);
        if (type == typeof(short) || type == typeof(int) || type == typeof(double))
            return new(PropertyEditor.Number, []);
        if (type.IsEnum)
            return new(PropertyEditor.Choice, [.. Enum.GetNames(type)]);
        if (type == typeof(bool))
            return new(PropertyEditor.Choice, ["True", "False"]);
        if (type == typeof(bool?))
            return new(PropertyEditor.Choice, ["True", "False", "Null"]);
        if (type == typeof(FormColor))
            return new(PropertyEditor.Color, [.. Enum.GetNames<SystemColor>()]);
        if (type == typeof(FormFont))
            return new(PropertyEditor.Font, []);
        if (type == typeof(byte[]))
            return new(PropertyEditor.Picture, []);
        if (type == typeof(IReadOnlyList<ListItem>) || type == typeof(IReadOnlyList<StatusBarItem>) || type == typeof(IReadOnlyList<TreeItem>)
            || type == typeof(IReadOnlyList<ListImage>) || type == typeof(IReadOnlyList<Column>) || type == typeof(IReadOnlyList<Tab>))
            return new(PropertyEditor.Items, []);

        throw new NotSupportedException($"No editor is named for a property of type {type}.");
    }
}
