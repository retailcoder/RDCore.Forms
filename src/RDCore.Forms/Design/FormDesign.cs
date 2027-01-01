using System.Globalization;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Design;

/// <summary>
/// What a visual designer asks of a form's document: the properties of its controls, the classes to add, and the small replacements of the text
/// that an action makes.
/// </summary>
/// <remarks>
/// Every function takes the document's whole text and keeps nothing. The text outside the replacements stays as it is: comments, order,
/// quotes, line ends and indentation. Names and sentences are in the culture given, English or French.
/// </remarks>
public static partial class FormDesign
{
    /// <summary>
    /// The text of the document of a new form: an empty one, with its name as its caption.
    /// </summary>
    /// <param name="name">The form's name. Whether code can use it is the caller's to check.</param>
    /// <returns>The text, as <see cref="FormXaml.Write"/> writes a form.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/>, empty or white space.</exception>
    public static string EmptyForm(string name) => EmptyForm(name, FormXaml.NewFormat);

    // The same, in a format: 320 by 240 pixels in a former document, and the usual size of a form in 2026.1.
    internal static string EmptyForm(string name, FormFormat format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var (width, height) = format == FormFormat.V2026_1 ? UsualSizes.Of(ComponentClasses.Form)!.Value : (320, 240);
        var root = new ComponentInstance(ComponentClasses.Form, name) { Format = format }.Set(P.Caption, name).Set(P.Width, width).Set(P.Height, height)
            .Set(P.StartUpPosition, StartUpPosition.WindowsDefault);
        return FormXaml.Write(new FormDefinition(root));
    }

    /// <summary>
    /// The properties a designer lists for some controls: those that they all have.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls; none for the form.</param>
    /// <param name="culture">The culture of the texts.</param>
    /// <returns>
    /// The controls' name and index first, then the properties by name; <see langword="null"/> where the text holds no form, or the form
    /// does not have one of the controls.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IReadOnlyList<DesignProperty>? PropertiesOf(string document, IReadOnlyList<DesignControl> controls, CultureInfo culture) =>
        PropertiesOf(document, controls, isDark: false, culture);

    /// <summary>
    /// The properties a designer lists for some controls, with the system colors of a theme.
    /// </summary>
    /// <param name="document">The document's text.</param>
    /// <param name="controls">The controls; none for the form.</param>
    /// <param name="isDark">Whether the designer is in a dark theme, which a form whose <c>Theme</c> is <see cref="FormTheme.System"/> follows.</param>
    /// <param name="culture">The culture of the texts.</param>
    /// <returns>
    /// The controls' name and index first, then the properties by name; <see langword="null"/> where the text holds no form, or the form
    /// does not have one of the controls.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IReadOnlyList<DesignProperty>? PropertiesOf(string document, IReadOnlyList<DesignControl> controls, bool isDark, CultureInfo culture) =>
        DesignTexts.In(culture, () =>
        {
            if (DesignDocument.Read(document, out _) is not { } read || !read.TryFind(controls, out var components, out _))
                return null;
            var theme = read.Form.Root.Class.Has(P.Theme) ? read.Form.Root.Get(P.Theme) : FormTheme.Light;
            isDark = theme == FormTheme.Dark || theme == FormTheme.System && isDark;
            var properties = new List<DesignProperty>
            {
                Identity("Name", ComponentInstance.NameDescription, DesignEditor.Text, components.Select(c => c.Name),
                    isReadOnly: components is not [{ IsUnnamed: true }]),
            };
            if (components.All(c => c.Index is not null))
                properties.Add(Identity("Index", ComponentInstance.IndexDescription, DesignEditor.Number, components.Select(c => FormXamlValues.Format(c.Index))));
            properties.AddRange(Shared(components).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(p => p == P.Items ? DescribeItems(read, components) : Describe(p, components, isDark)));
            return (IReadOnlyList<DesignProperty>)properties;
        });

    // What a designer lists. A CommandButton's Value is what a running program sets to click it: no designer shows it.
    // Nor does one show a property that the form's format does not have.
    private static bool IsListed(PropertyDefinition property, FormFormat format) =>
        !property.RunTimeOnly && property != P.CommandButtonValue && FormLayout.Has(format, property);

    // One definition is one meaning: a TextBox's Value and a CheckBox's are two properties of one name.
    private static IEnumerable<PropertyDefinition> Shared(IReadOnlyList<ComponentInstance> components) =>
        components[0].Class.Properties.Concat(components[0].OwnArea is null ? [] : AreaProperties)
            .Where(p => IsListed(p, components[0].Format) && components.All(c => SourceOf(c, p.Name).Class.Property(p.Name) == p && IsRead(c, p)));

    // What a panel without a name gives the component whose own area it is.
    private static readonly PropertyDefinition[] AreaProperties = [P.RowHeights, P.ColumnWidths, P.Padding];

    // All that a panel without a name has: the other properties of its class stay in the text and have no effect.
    private static readonly HashSet<PropertyDefinition> PanelProperties =
    [
        P.Left, P.Top, P.Width, P.Height, P.Anchor, P.Margin, P.Dock, P.GridRow, P.GridColumn, P.Padding, P.Spacing, P.PanelOrientation, P.RowHeights, P.ColumnWidths,
    ];

    // What has a property of a component: its own area has the rows, the columns and the padding.
    private static ComponentInstance SourceOf(ComponentInstance component, string property) =>
        component.OwnArea is { } area && AreaProperties.Any(p => p.Name.Equals(property, StringComparison.OrdinalIgnoreCase)) ? area : component;

    // Whether a property does something where the component is: the container of a control reads its place, its cell and its edge, or does not.
    private static bool IsRead(ComponentInstance component, PropertyDefinition property)
    {
        if (component.Format != FormFormat.V2026_1)
            return true;
        if (component.IsOwnArea)
            return AreaProperties.Contains(property);
        if (component.IsUnnamed && !PanelProperties.Contains(property))
            return false;
        if (property == P.GridRow || property == P.GridColumn)
            return component.Holder is { } holder && (holder.Class == ComponentClasses.GridPanel || holder.OwnArea is not null);
        if (property == P.Dock)
            return !FormLayout.IsInLine(component);
        return property != P.Left && property != P.Top || !FormLayout.IsInLine(component) && FormLayout.EdgeOf(component) == DockSide.None;
    }

    // The language server renames a control, and a control's index is not a property the model sets.
    private static DesignProperty Identity(string name, string description, DesignEditor editor, IEnumerable<string?> values, bool isReadOnly = true) =>
        new(name, PropertyCategory.Misc.Title(), description, Common(values), false, editor, [], isReadOnly);

    private static DesignProperty Describe(PropertyDefinition property, IReadOnlyList<ComponentInstance> selected, bool isDark)
    {
        ComponentInstance[] components = [.. selected.Select(c => SourceOf(c, property.Name))];
        var editor = EditorOf(property, components[0].Format);
        var path = editor == DesignEditor.Picture ? PathOf(property, components) : null;
        var fonts = property == P.Font ? components.Select(c => c.Get(P.Font)).Distinct().Take(2).ToArray() : [];
        return new(property.Name, property.Category.Title(), property.Description,
            editor switch
            {
                DesignEditor.None => "",
                DesignEditor.Picture => path,
                _ => Common(components.Select(c => TextOf(property, c.GetBoxed(property)))),
            },
            // A picture whose file was not read has its path alone.
            !components.Any(c => c.IsSet(property) || c.PicturePath(property) is not null), editor,
            editor switch
            {
                DesignEditor.Choice => [.. property.Choices.Select(choice => new DesignChoice(choice, choice))],
                DesignEditor.Color => [.. property.Choices.Select(choice => new DesignChoice(choice, choice)
                {
                    Color = Enum.TryParse<SystemColor>(choice, out var system) ? $"#{SystemPalette.Of(system, isDark):X6}" : null,
                })],
                DesignEditor.Sides => [.. Sides.Select(side => new DesignChoice(side.ToString(), DesignTexts.Get($"Side.{side}")))],
                DesignEditor.YesNo => [.. new[] { true, false }.Select(value => new DesignChoice(TextOf(property, value), DesignTexts.Get(value ? "True" : "False")))],
                _ => [],
            },
            IsReadOnly: editor == DesignEditor.None,
            Display: fonts is [var shown] ? FontDisplay(shown) : path is "" && components[0].IsSet(property) ? DesignTexts.Get("PictureInForm") : null)
        {
            PictureExtensions = editor != DesignEditor.Picture ? [] : property.TakesIconOnly ? IconExtensions : PictureExtensions,
            Font = fonts is [var font] ? font : null,
            IsInherited = components.All(c => !c.IsSet(property) && InheritedProperties.HolderOf(c, property) is not null),
        };
    }

    private static readonly string[] IconExtensions = ["ico", "cur"];

    // What a form draws: a metafile is a picture too, and is not drawn.
    private static readonly string[] PictureExtensions = ["png", "jpg", "jpeg", "gif", "bmp", .. IconExtensions];

    // The path of the controls' picture, empty where it has none: there is no picture, or the document itself holds it. Null where the pictures differ.
    private static string? PathOf(PropertyDefinition property, IReadOnlyList<ComponentInstance> components)
    {
        var path = components[0].PicturePath(property);
        return components.Skip(1).All(c => c.PicturePath(property) == path && BytesOf(c).SequenceEqual(BytesOf(components[0]))) ? path ?? "" : null;

        ReadOnlySpan<byte> BytesOf(ComponentInstance component) => (byte[]?)component.GetBoxed(property);
    }

    private static string? Common(IEnumerable<string?> values)
    {
        var distinct = values.Distinct().Take(2).ToArray();
        return distinct.Length == 1 ? distinct[0] : null;
    }

    private static DesignEditor EditorOf(PropertyDefinition property, FormFormat format) => property == P.Items ? DesignEditor.Items : property == P.Anchor ? DesignEditor.Sides : property.Editor switch
    {
        PropertyEditor.Text => DesignEditor.Text,
        PropertyEditor.Number => DesignEditor.Number,
        PropertyEditor.Choice when property.ValueType == typeof(bool) => DesignEditor.YesNo,
        PropertyEditor.Choice => DesignEditor.Choice,
        PropertyEditor.Color => DesignEditor.Color,
        PropertyEditor.Font => DesignEditor.Font,
        PropertyEditor.Picture when format == FormFormat.V2026_1 => DesignEditor.Picture,
        _ => DesignEditor.None,
    };

    private static readonly AnchorSides[] Sides = [AnchorSides.Left, AnchorSides.Top, AnchorSides.Right, AnchorSides.Bottom];

    // A value as a document writes it, a font as its element. A menu item with no shortcut has none to write.
    private static string TextOf(PropertyDefinition property, object? value) =>
        value is FormFont font ? FontText(font, "") : FormXamlValues.Format(property.ValueType, value) ?? "";

    // A font in words, as a person reads it: its name, its size, and what is not plain about it.
    private static string FontDisplay(FormFont font)
    {
        var culture = CultureInfo.CurrentUICulture;
        var text = DesignTexts.Format("FontNameAndSize", font.Name, font.Size.ToString(culture));
        if (font.Bold)
            text += ", " + DesignTexts.Get("FontBold");
        else if (font.Weight != FormFont.NormalWeight)
            text += ", " + DesignTexts.Format("FontWeight", font.Weight);
        if (font.Italic)
            text += ", " + DesignTexts.Get("FontItalic");
        if (font.Underline)
            text += ", " + DesignTexts.Get("FontUnderline");
        if (font.Strikethrough)
            text += ", " + DesignTexts.Get("FontStrikethrough");
        return text;
    }

    // The Font element, as FormXamlWriter writes it, with the prefix of the document's elements.
    internal static string FontText(FormFont font, string prefix, bool omitDefaults = true) =>
        $"<{prefix}Font{string.Concat(FormXamlValues.FontAttributes(font, omitDefaults).Where(a => a.Value is not null).Select(a => $" {a.Name}=\"{DesignTextEditor.Escaped(a.Value!, '"')}\""))} />";
}
