using RDCore.Forms.Model;

namespace RDCore.Forms.Porting;

// The members of MSForms' ListBox and ComboBox that RDForms has under no name, or with fewer arguments or another answer: the window of a UserForm
// that is not ported answers them (FormsPortMap.HostedMemberOf). RDForms' own classes have none of them.
internal static class MSFormsListMembers
{
    private static readonly MethodParameter Row = new("pvargIndex", "Variant", IsOptional: true);
    private static readonly MethodParameter Cell = new("pvargColumn", "Variant", IsOptional: true);

    public static readonly MethodDefinition AddItem = new("AddItem", new MethodParameter("pvargItem", "String", IsOptional: true), Row);

    public static readonly MethodDefinition List = Property("List", "Variant", Row, Cell);

    public static readonly MethodDefinition Column = Property("Column", "Variant", Cell, Row);

    public static readonly MethodDefinition ColumnCount = Property("ColumnCount", "Long");

    public static readonly MethodDefinition ColumnWidths = Property("ColumnWidths", "String");

    public static readonly MethodDefinition ColumnHeads = Property("ColumnHeads", "Boolean");

    public static readonly MethodDefinition BoundColumn = Property("BoundColumn", "Variant");

    public static readonly MethodDefinition TextColumn = Property("TextColumn", "Variant");

    public static readonly MethodDefinition Value = Property("Value", "Variant");

    public static readonly MethodDefinition Text = Property("Text", "String");

    private static readonly MethodDefinition[] All =
        [AddItem, List, Column, ColumnCount, ColumnWidths, ColumnHeads, BoundColumn, TextColumn, Value, Text];

    public static MethodDefinition? Find(string className, string member) =>
        className.Equals("ListBox", StringComparison.OrdinalIgnoreCase) || className.Equals("ComboBox", StringComparison.OrdinalIgnoreCase)
            ? All.FirstOrDefault(definition => definition.Name.Equals(member, StringComparison.OrdinalIgnoreCase))
            : null;

    public static bool Has(ComponentClass componentClass, MethodDefinition method) => componentClass.Has(Properties.ValueMember) && All.Contains(method);

    private static MethodDefinition Property(string name, string type, params MethodParameter[] parameters) =>
        new(name, parameters) { Value = new MethodParameter(name, type) };
}
