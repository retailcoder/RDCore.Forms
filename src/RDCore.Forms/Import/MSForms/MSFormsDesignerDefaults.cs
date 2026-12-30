using System.Globalization;

namespace RDCore.Forms.Import.MSForms;

// What a fresh control, or a fresh form, of the Forms designer (FM20) has for the properties RDForms has none of. The file format's
// defaults are not always these: a new ComboBox stores MatchEntry 1, where the format's default is 2.
internal static class MSFormsDesignerDefaults
{
    // Whether the value is the designer's default, or null for a name the table does not have. Numbers are compared by value,
    // whatever their type.
    public static bool? IsDefault(string legacyClass, string name, object value) => DefaultOf(legacyClass, name) switch
    {
        null => null,
        bool expected => value is bool flag ? flag == expected : IsNumber(value) && (Number(value) != 0) == expected,
        // an empty text, or no column whose width is set.
        string => value is string { Length: 0 } || value is IReadOnlyList<double> widths && widths.All(width => width < 0),
        var expected => IsNumber(value) && Number(value) == Number(expected),
    };

    private static bool IsNumber(object value) => value is byte or sbyte or short or ushort or int or uint or long or float or double;

    private static double Number(object value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);

    private static object? DefaultOf(string legacyClass, string name) => name switch
    {
        "AutoSize" or "AutoTab" or "EnterKeyBehavior" or "TabKeyBehavior" or "ColumnHeads" or "MatchRequired" or "Locked"
            or "PictureTiling" or "TripleState" => false,
        "AutoWordSelect" or "HideSelection" or "IntegralHeight" or "TakeFocusOnClick" or "ProportionalThumb" or "SelectionMargin" => true,
        "WordWrap" => legacyClass != "CommandButton",
        "BorderStyle" or "Cycle" or "PictureSizeMode" or "ListStyle" or "ListWidth" or "MaxLength"
            or "EnterFieldBehavior" or "DragBehavior" or "TransitionEffect" or "TransitionPeriod" or "ScrollBars" or "ScrollLeft"
            or "ScrollTop" or "ScrollWidth" or "ScrollHeight" or "IMEMode" or "VerticalScrollBarSide" => 0,
        "MatchEntry" => legacyClass == "ComboBox" ? 1 : 0,
        "Alignment" or "BackStyle" or "BoundColumn" or "ColumnCount" or "DropButtonStyle" => 1,
        "TextAlign" => legacyClass == "ToggleButton" ? 2 : 1,
        "PictureAlignment" or "ShowDropButtonWhen" => 2,
        "KeepScrollBarsVisible" => 3,
        "PicturePosition" => 7,
        "ListRows" => 8,
        "Delay" => 50,
        "Zoom" => 100,
        "TextColumn" => -1,
        "ColumnWidths" or "GroupName" => "",
        "BorderColor" => legacyClass is "UserForm" or "Frame" ? 0x80000012u : 0x80000006u,
        "ForeColor" when legacyClass == "CommandButton" => 0x80000012u,
        "BackColor" when legacyClass == "Image" => 0x8000000Fu,
        _ => null,
    };
}
