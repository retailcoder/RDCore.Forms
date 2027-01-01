using System.Globalization;
using RDCore.Forms.Menus;
using RDCore.Forms.Model;
using RDCore.SDK.Workspace.Pictures;

namespace RDCore.Forms.Xaml;

// The text of a property's value in an RDForms document, and the value of a text.
internal static class FormXamlValues
{
    // The text of a value written as an attribute, or null for a value written as an element (a font, a list).
    public static string? Format(object? value) => value switch
    {
        string text => text,
        bool flag => flag ? "True" : "False",
        short or int => Convert.ToString(value, CultureInfo.InvariantCulture),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        AnchorSides sides => sides.ToString(),
        ControlMargin margin => margin.ToString(),
        Enum member => Enum.IsDefined(member.GetType(), member)
            ? member.ToString()
            : Convert.ToInt64(member, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        FormColor color => Format(color),
        byte[] bytes => Convert.ToBase64String(bytes),
        MenuShortcut shortcut => shortcut.ToString(),
        _ => null,
    };

    // The text of a property's value: Format's, and Null for the null of a Boolean that can be Null, such as a ToggleButton's Value.
    public static string? Format(Type type, object? value) => value is null && type == typeof(bool?) ? NullText : Format(value);

    private const string NullText = "Null";

    // In the format 2026.1, a value that starts with { is reserved, and one that is only text has {} before it.
    private const string EscapedBrace = "{}";

    public static bool IsReserved(string text) => text.StartsWith('{') && !text.StartsWith(EscapedBrace, StringComparison.Ordinal);

    public static string Unescaped(string text) => text.StartsWith(EscapedBrace, StringComparison.Ordinal) ? text[EscapedBrace.Length..] : text;

    // A value as a document of the format writes it.
    public static string Escaped(string text, FormFormat format) => format == FormFormat.V2026_1 && text.StartsWith('{') ? EscapedBrace + text : text;

    // The attributes of a Font element, in the order a document has them: null for a part that is inherited, and, where the reader takes a part left out for
    // its default, for one that is the default.
    public static (FormFontParts Part, string Name, string? Value)[] FontAttributes(FormFont font, bool omitDefaults = true)
    {
        var plain = FormFont.Default;
        return
        [
            Of(FormFontParts.Name, font.Name ?? "", false),
            Of(FormFontParts.Size, Format(font.Size), false),
            Of(FormFontParts.Weight, Format(font.Weight), font.Weight == plain.Weight),
            Of(FormFontParts.Italic, Format(font.Italic), font.Italic == plain.Italic),
            Of(FormFontParts.Underline, Format(font.Underline), font.Underline == plain.Underline),
            Of(FormFontParts.Strikethrough, Format(font.Strikethrough), font.Strikethrough == plain.Strikethrough),
            Of(FormFontParts.Charset, Format(font.Charset), font.Charset == plain.Charset),
        ];

        (FormFontParts, string, string?) Of(FormFontParts part, string? value, bool isDefault) =>
            (part, part.ToString(), (font.Inherited & part) != 0 || omitDefaults && isDefault ? null : value);
    }

    // The text of an item's value, the same in every culture: a document has a Long or a text for it (ParseItemValue), and any other kind is written as text.
    public static string FormatItemValue(FormValue value) => value.Kind switch
    {
        FormValueKind.String => value.AsString(),
        FormValueKind.Boolean => value.AsBoolean() ? "True" : "False",
        FormValueKind.Byte or FormValueKind.Integer or FormValueKind.Long or FormValueKind.LongLong =>
            Convert.ToString(value.ClrValue, CultureInfo.InvariantCulture)!,
        FormValueKind.Single => value.AsSingle().ToString("G7", CultureInfo.InvariantCulture),
        FormValueKind.Double => value.AsDouble().ToString("G15", CultureInfo.InvariantCulture),
        FormValueKind.Currency or FormValueKind.Decimal =>
            ((decimal)value.ClrValue!).ToString("0.############################", CultureInfo.InvariantCulture),
        FormValueKind.Date => value.AsDate().ToString(value.AsDate().Date == DateTime.FromOADate(0) ? "T"
            : value.AsDate().TimeOfDay == TimeSpan.Zero ? "d" : "G", CultureInfo.InvariantCulture),
        FormValueKind.Error => string.Create(CultureInfo.InvariantCulture, $"Error {value.AsError()}"),
        _ => "",
    };

    // Whether the text of a picture is the path of its file. Base64 has no point, and a picture's file has an extension.
    public static bool IsPicturePath(string text, FormFormat format) => format == FormFormat.V2026_1 && text.Contains('.');

    // What a document writes for a picture: the path of its file, where it has one, or its bytes. Null for no picture.
    public static string? FormatPicture(string? path, byte[]? picture) => path ?? Format(picture);

    // What a document writes as the attribute of a property of a component, or null where it writes none.
    public static string? AttributeOf(ComponentInstance component, PropertyDefinition property) =>
        property.RunTimeOnly ? null
        : component.PicturePath(property) ?? (component.IsSet(property) ? Format(property.ValueType, component.GetBoxed(property)) : null);

    // A system colour by its name, an RGB colour as #RRGGBB.
    private static string Format(FormColor color) =>
        color.SystemColor is { } system
            ? system.ToString()
            : string.Create(CultureInfo.InvariantCulture, $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}");

    // The value of a text, for a property of the type given; false where the text is not one, or the type is not written as text.
    public static bool TryParse(Type type, string text, out object? value)
    {
        value = null;
        if (type == typeof(bool?))
        {
            if (string.Equals(text.Trim(), NullText, StringComparison.OrdinalIgnoreCase))
                return true;
            if (bool.TryParse(text, out var state))
                value = state;
        }
        else if (type == typeof(string))
            value = text;
        else if (type == typeof(bool) && bool.TryParse(text, out var flag))
            value = flag;
        else if (type == typeof(short) && short.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var small))
            value = small;
        else if (type == typeof(int) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole))
            value = whole;
        else if (type == typeof(double) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && double.IsFinite(number))
            value = number;
        else if (type == typeof(AnchorSides))
            value = ParseSides(text);
        else if (type == typeof(ControlMargin) && ControlMargin.TryParse(text, out var margin))
            value = margin;
        else if (type.IsEnum)
            value = ParseEnum(type, text);
        else if (type == typeof(FormColor))
            value = ParseColor(text);
        else if (type == typeof(byte[]))
            value = ParsePicture(text);
        // A shortcut as VB writes it, as ^O or +{F2}.
        else if ((type == typeof(MenuShortcut?) || type == typeof(MenuShortcut)) && MenuShortcut.TryParse(text.Trim(), out var shortcut))
            value = shortcut;
        return value is not null;
    }

    // A member's name, without regard to case, or a number, which keeps a value the enum does not name.
    private static object? ParseEnum(Type type, string text)
    {
        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            return Enum.ToObject(type, number);
        var name = Enum.GetNames(type).FirstOrDefault(n => string.Equals(n, text.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null ? null : Enum.Parse(type, name);
    }

    // The names of the sides, with commas between them, in any order.
    private static object? ParseSides(string text)
    {
        var sides = AnchorSides.None;
        foreach (var name in text.Split(','))
        {
            if (Enum.GetNames<AnchorSides>().FirstOrDefault(n => string.Equals(n, name.Trim(), StringComparison.OrdinalIgnoreCase)) is not { } side)
                return null;
            sides |= Enum.Parse<AnchorSides>(side);
        }

        return sides;
    }

    private static object? ParseColor(string text)
    {
        text = text.Trim();
        if (text.Length == 7 && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            return FormColor.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        var name = Enum.GetNames<SystemColor>().FirstOrDefault(n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
        return name is null ? null : FormColor.FromSystem(Enum.Parse<SystemColor>(name));
    }

    // A picture's file bytes, in base64. A text that would decode to more than a picture can hold is refused before it is decoded.
    public static byte[]? ParsePicture(string text)
    {
        if ((long)text.Length * 3 / 4 > PictureHeader.MaxBytes + 3)
            return null;
        var bytes = new byte[text.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(text, bytes, out var written) ? bytes[..written] : null;
    }

    // A list item's value: a Long where the text is one exactly as it is written, such as 12, and else a String, such as 007.
    public static FormValue ParseItemValue(string text) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            && number.ToString(CultureInfo.InvariantCulture) == text
            ? FormValue.FromLong(number)
            : FormValue.FromString(text);
}
