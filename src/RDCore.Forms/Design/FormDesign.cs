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
        DesignTexts.In(culture, () =>
        {
            if (DesignDocument.Read(document, out _) is not { } read || !read.TryFind(controls, out var components, out _))
                return null;
            var properties = new List<DesignProperty>
            {
                Identity("Name", ComponentInstance.NameDescription, DesignEditor.Text, components.Select(c => c.Name)),
            };
            if (components.All(c => c.Index is not null))
                properties.Add(Identity("Index", ComponentInstance.IndexDescription, DesignEditor.Number, components.Select(c => FormXamlValues.Format(c.Index))));
            properties.AddRange(Shared(components).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(p => p == P.Items ? DescribeItems(read, components) : Describe(p, components)));
            return (IReadOnlyList<DesignProperty>)properties;
        });

    // What a designer lists. A CommandButton's Value is what a running program sets to click it: no designer shows it.
    private static bool IsListed(PropertyDefinition property) => !property.RunTimeOnly && property != P.CommandButtonValue;

    // One definition is one meaning: a TextBox's Value and a CheckBox's are two properties of one name.
    private static IEnumerable<PropertyDefinition> Shared(IReadOnlyList<ComponentInstance> components) =>
        components[0].Class.Properties.Where(p => IsListed(p) && components.All(c => c.Class.Property(p.Name) == p));

    // The language server renames a control, and a control's index is not a property the model sets.
    private static DesignProperty Identity(string name, string description, DesignEditor editor, IEnumerable<string?> values) =>
        new(name, PropertyCategory.Misc.Title(), description, Common(values), false, editor, [], IsReadOnly: true);

    private static DesignProperty Describe(PropertyDefinition property, IReadOnlyList<ComponentInstance> components)
    {
        var editor = EditorOf(property);
        var fonts = property == P.Font ? components.Select(c => c.Get(P.Font)).Distinct().Take(2).ToArray() : [];
        return new(property.Name, property.Category.Title(), property.Description,
            editor == DesignEditor.None ? "" : Common(components.Select(c => TextOf(property, c.GetBoxed(property)))),
            !components.Any(c => c.IsSet(property)), editor,
            editor switch
            {
                DesignEditor.Choice or DesignEditor.Color => [.. property.Choices.Select(choice => new DesignChoice(choice, choice))],
                DesignEditor.YesNo => [.. new[] { true, false }.Select(value => new DesignChoice(TextOf(property, value), DesignTexts.Get(value ? "True" : "False")))],
                _ => [],
            },
            IsReadOnly: editor == DesignEditor.None,
            Display: fonts is [var shown] ? FontDisplay(shown) : null)
        {
            Font = fonts is [var font] ? font : null,
        };
    }

    private static string? Common(IEnumerable<string?> values)
    {
        var distinct = values.Distinct().Take(2).ToArray();
        return distinct.Length == 1 ? distinct[0] : null;
    }

    private static DesignEditor EditorOf(PropertyDefinition property) => property == P.Items ? DesignEditor.Items : property.Editor switch
    {
        PropertyEditor.Text => DesignEditor.Text,
        PropertyEditor.Number => DesignEditor.Number,
        PropertyEditor.Choice when property.ValueType == typeof(bool) => DesignEditor.YesNo,
        PropertyEditor.Choice => DesignEditor.Choice,
        PropertyEditor.Color => DesignEditor.Color,
        PropertyEditor.Font => DesignEditor.Font,
        _ => DesignEditor.None,
    };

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
    internal static string FontText(FormFont font, string prefix) =>
        $"<{prefix}Font{string.Concat(FontAttributes(font).Where(a => a.Value is not null).Select(a => $" {a.Name}=\"{DesignTextEditor.Escaped(a.Value!, '"')}\""))} />";

    // A font's attributes, null for the ones a document leaves out.
    internal static (string Name, string? Value)[] FontAttributes(FormFont font) =>
    [
        ("Name", font.Name),
        ("Size", FormXamlValues.Format(font.Size)),
        ("Weight", font.Weight == FormFont.NormalWeight ? null : FormXamlValues.Format(font.Weight)),
        ("Italic", font.Italic ? "True" : null),
        ("Underline", font.Underline ? "True" : null),
        ("Strikethrough", font.Strikethrough ? "True" : null),
        ("Charset", font.Charset == 0 ? null : FormXamlValues.Format(font.Charset)),
    ];
}
