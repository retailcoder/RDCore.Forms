using System.Globalization;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using M = RDCore.Forms.Porting.MSFormsListMembers;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Rendering;

// What a ListBox and a ComboBox of a UserForm that is not ported answer for MSForms' own list members, over RDForms' Columns, Cells, ValueMember and
// DisplayMember. The answers of Value are those measured with MS-VBA.
internal static class MSFormsListAnswers
{
    // The columns of a list a program fills by itself, whatever its ColumnCount.
    private const int UnboundColumns = 10;

    public static FormValue Invoke(ComponentInstance component, IRDFormsList list, MethodDefinition method, FormValue?[] given)
    {
        var columns = MSFormsColumns.Of(component);
        if (ReferenceEquals(method, M.AddItem))
        {
            list.AddItem(given[0] is { } item ? MethodArguments.String(item) : "", given[1] is { } at ? MethodArguments.Long(at) : null);
            return FormValue.Empty;
        }
        if (ReferenceEquals(method, M.List) || ReferenceEquals(method, M.Column))
        {
            var transposed = ReferenceEquals(method, M.Column);
            return CellOf(component, list, transposed, given) is var (row, column)
                ? component.Get(P.Items)[row].CellAt(column) ?? FormValue.Null
                : Rows(component, transposed);
        }
        return ReferenceEquals(method, M.Value) ? ValueOf(component, list, columns)
            : ReferenceEquals(method, M.ColumnCount) ? FormValue.FromLong(columns.Count)
            : ReferenceEquals(method, M.ColumnWidths) ? FormValue.FromString(columns.WidthsText)
            : ReferenceEquals(method, M.ColumnHeads) ? FormValue.FromBoolean(columns.HasHeads)
            : FormValue.FromLong(ReferenceEquals(method, M.BoundColumn) ? columns.Bound : columns.Text);
    }

    public static void Assign(ComponentInstance component, IRDFormsList list, MethodDefinition property, FormValue?[] given, FormValue value)
    {
        var columns = MSFormsColumns.Of(component);
        if (ReferenceEquals(property, M.List) || ReferenceEquals(property, M.Column))
        {
            var transposed = ReferenceEquals(property, M.Column);
            if (CellOf(component, list, transposed, given) is var (row, column))
            {
                Require(value);
                list.SetItem(row, component.Get(P.Items)[row].WithCell(column, value));
            }
            else
                list.SetItems(ItemsOf(value, transposed));
            // A ColumnCount of -1 follows the rows.
            if (columns.Count < 0)
                columns.ApplyTo(component, WidestRow(component));
            return;
        }
        if (ReferenceEquals(property, M.Value))
        {
            SetValue(component, list, columns, value);
            return;
        }
        if (ReferenceEquals(property, M.ColumnHeads))
            columns = columns with { HasHeads = MethodArguments.Boolean(value) };
        else if (ReferenceEquals(property, M.ColumnWidths))
            columns = columns with
            {
                Widths = MSFormsColumns.TryParseWidths(MethodArguments.String(value), out var widths) ? widths : throw Invalid(),
            };
        else if (ReferenceEquals(property, M.ColumnCount))
            columns = columns with { Count = AtLeast(-1, value) };
        else if (ReferenceEquals(property, M.BoundColumn))
            columns = columns with { Bound = AtLeast(0, value) };
        else
            // A Text that is the row's index is not one RDForms has.
            columns = columns with { Text = AtLeast(-1, value) is not 0 and var text ? text : throw Invalid() };
        columns.ApplyTo(component, WidestRow(component));
    }

    private static FormErrorException Invalid() => new(FormError.InvalidPropertyValue);

    private static int AtLeast(int least, FormValue value) =>
        MethodArguments.Long(value) is var number && number >= least && number <= short.MaxValue ? number : throw Invalid();

    private static void Require(FormValue cell)
    {
        if (cell.Kind is FormValueKind.Object or FormValueKind.Array)
            throw new FormErrorException(FormError.TypeMismatch);
    }

    private static int WidestRow(ComponentInstance component) =>
        component.Get(P.Items).Select(item => item.Cells.Count).DefaultIfEmpty().Max();

    // The cell List(row, column) or Column(column, row) names, or null where neither has an argument: the whole list. A row left out of Column is the
    // selected one, and a column left out of List the first.
    private static (int Row, int Column)? CellOf(ComponentInstance component, IRDFormsList list, bool transposed, FormValue?[] given)
    {
        var (givenRow, givenColumn) = transposed ? (given[1], given[0]) : (given[0], given[1]);
        if (givenRow is null && givenColumn is null)
            return null;
        if (transposed ? givenColumn is null : givenRow is null)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        var row = givenRow is { } at ? MethodArguments.Long(at) : list.ListIndex;
        var column = givenColumn is { } across ? MethodArguments.Long(across) : 0;
        ListMembers.Require(list.ListCount, row);
        ListMembers.Require(Math.Max(UnboundColumns, Math.Max(MSFormsColumns.Of(component).Count, WidestRow(component))), column);
        return (row, column);
    }

    // The list as an array of its cells from 0, rows by columns or columns by rows; Null for a list with no rows.
    private static FormValue Rows(ComponentInstance component, bool transposed)
    {
        var items = component.Get(P.Items);
        if (items.Count == 0)
            return FormValue.Null;
        var width = Math.Max(1, Math.Max(MSFormsColumns.Of(component).Count, WidestRow(component)));
        var cells = transposed ? new FormValue[width, items.Count] : new FormValue[items.Count, width];
        for (var row = 0; row < items.Count; row++)
            for (var column = 0; column < width; column++)
            {
                var cell = items[row].CellAt(column) ?? FormValue.Null;
                if (transposed)
                    cells[column, row] = cell;
                else
                    cells[row, column] = cell;
            }
        return FormValue.FromObject(cells);
    }

    // The rows of an array a program assigns: one of two dimensions, whatever its bounds, or, to List, one of one dimension, which is one column.
    private static ListItem[] ItemsOf(FormValue value, bool transposed)
    {
        static ListItem Item(IEnumerable<FormValue> cells)
        {
            FormValue[] own = [.. cells];
            foreach (var cell in own)
                Require(cell);
            return new ListItem(own[0].ToText(CultureInfo.CurrentCulture)) { Cells = own };
        }
        if (value is { Kind: FormValueKind.Array } && !transposed)
            return [.. value.AsArray().Elements.Select(cell => Item([cell]))];
        if (value is not { Kind: FormValueKind.Object, ClrValue: FormValue[,] cells })
            throw Invalid();
        var (first, second) = (cells.GetLowerBound(0), cells.GetLowerBound(1));
        var (rows, columns) = transposed ? (cells.GetLength(1), cells.GetLength(0)) : (cells.GetLength(0), cells.GetLength(1));
        if (columns == 0)
            throw Invalid();
        return [.. Enumerable.Range(0, rows).Select(row => Item(Enumerable.Range(0, columns).Select(column =>
            transposed ? cells[first + column, second + row] : cells[first + row, second + column])))];
    }

    // Whether the control's own text is its value: that of a ComboBox whose bound column is the one it shows.
    private static bool IsText(ComponentInstance component, IRDFormsList list, MSFormsColumns columns) =>
        list is RDFormsComboBox && columns.Bound > 0 && Column.TextIndexOf(component) == columns.Bound - 1;

    private static bool IsMultiSelect(ComponentInstance component) =>
        component.Class.Has(P.SelectionMode) && component.Get(P.SelectionMode) != Model.SelectionMode.Single;

    private static FormValue ValueOf(ComponentInstance component, IRDFormsList list, MSFormsColumns columns)
    {
        if (IsText(component, list, columns))
            return FormValue.FromString(list.Text);
        var index = list.ListIndex;
        var items = component.Get(P.Items);
        if (IsMultiSelect(component) || index < 0 || index >= items.Count)
            return FormValue.Null;
        return columns.Bound == 0 ? FormValue.FromLong(index) : items[index].CellAt(columns.Bound - 1) ?? FormValue.Null;
    }

    private static void SetValue(ComponentInstance component, IRDFormsList list, MSFormsColumns columns, FormValue value)
    {
        Require(value);
        if (IsMultiSelect(component))
            return;
        var takesText = IsText(component, list, columns) && component.Get(P.DropDownStyle) != DropDownStyle.DropdownList;
        var text = value.ToText(CultureInfo.CurrentCulture);
        if (text.Length == 0)
        {
            if (takesText)
                list.SetText("");
            else
                list.ListIndex = -1;
            return;
        }
        if (columns.Bound == 0)
        {
            list.ListIndex = MethodArguments.Long(value);
            return;
        }

        // Only a String among the cells is found, as measured: no row has the value 10 after List = Array(5, 10).
        var items = component.Get(P.Items);
        bool Has(int row, string wanted) => row >= 0 && row < items.Count && items[row].CellAt(columns.Bound - 1) is { Kind: FormValueKind.String } cell
            && string.Equals(cell.AsString(), wanted, StringComparison.OrdinalIgnoreCase);
        for (var row = 0; row < items.Count; row++)
        {
            if (!Has(row, text))
                continue;
            list.ListIndex = row;
            return;
        }

        var selected = list.ListIndex;
        if (takesText)
        {
            // The text of the selected row, which its value does not find, selects none.
            if (selected >= 0 && list.Text == text)
                list.ListIndex = -1;
            list.SetText(text);
            return;
        }

        // Refused, the list looks for the value it had, and a cell that is not a String is not found either.
        if (selected >= 0 && items[selected].CellAt(columns.Bound - 1) is not { Kind: FormValueKind.String })
            list.ListIndex = -1;
        throw Invalid();
    }
}
