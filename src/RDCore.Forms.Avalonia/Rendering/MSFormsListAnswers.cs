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
    public static FormValue Invoke(ComponentInstance component, IRDFormsList list, MethodDefinition method, FormValue?[] given)
    {
        var columns = MSFormsColumns.Of(component);
        if (ReferenceEquals(method, M.AddItem))
        {
            // The first row of an empty list makes it one filled by AddItem.
            if (list.ListCount == 0 && columns.OfArray is not null)
                component.MSFormsColumns = columns with { OfArray = null };
            list.AddItem(given[0] is { } item ? MethodArguments.String(component, item) : "", given[1] is { } at ? MethodArguments.Long(component, at) : null);
            if (given[0] is null)
                list.SetItem(list.NewIndex, component.Get(P.Items)[list.NewIndex].WithCell(0, FormValue.Null), chosen: false);
            return FormValue.Empty;
        }
        if (ReferenceEquals(method, M.List) || ReferenceEquals(method, M.Column))
        {
            if (list.ListCount == 0)
                return FormValue.Null;
            var transposed = ReferenceEquals(method, M.Column);
            return CellOf(component, columns, list, transposed, given, FormError.HostedInvalidArgument) is var (row, column)
                ? component.Get(P.Items)[row].CellAt(column) ?? FormValue.Null
                : Rows(component, transposed);
        }
        return ReferenceEquals(method, M.Value) ? ValueOf(component, list, columns)
            : ReferenceEquals(method, M.Text) ? FormValue.FromString(TextOf(list, columns))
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
            if (CellOf(component, columns, list, transposed, given, FormError.InvalidPropertyValue) is var (row, column))
                SetCell(component, list, columns, row, column, value);
            else
            {
                var (rows, width) = ItemsOf(component, value, transposed);
                component.MSFormsColumns = columns with { OfArray = width };
                list.SetItems(rows);
            }
            // A ColumnCount of -1 follows the rows.
            if (MSFormsColumns.Of(component) is { Count: < 0 } following)
                following.ApplyTo(component, WidestRow(component));
            return;
        }
        if (ReferenceEquals(property, M.Value))
        {
            SetValue(component, list, columns, value);
            return;
        }
        if (ReferenceEquals(property, M.Text))
        {
            SetText(component, list, columns, MethodArguments.String(component, value));
            return;
        }
        if (ReferenceEquals(property, M.ColumnHeads))
            columns = columns with { HasHeads = MethodArguments.Boolean(component, value) };
        else if (ReferenceEquals(property, M.ColumnWidths))
            columns = columns with
            {
                Widths = MSFormsColumns.TryParseWidths(MethodArguments.String(component, value), out var widths) ? widths
                    : throw new FormErrorException(FormError.HostedTypeMismatch),
            };
        else if (ReferenceEquals(property, M.ColumnCount))
            columns = columns with { Count = AtLeast(component, -1, value) };
        else if (ReferenceEquals(property, M.BoundColumn))
            columns = columns with { Bound = AtLeast(component, 0, value) };
        else
            columns = columns with { Text = AtLeast(component, -1, value) is var text && (list.ListCount == 0 || text <= columns.Held) ? text : throw Invalid() };
        columns.ApplyTo(component, WidestRow(component));
    }

    private static FormErrorException Invalid() => new(FormError.InvalidPropertyValue);

    private static int AtLeast(ComponentInstance component, int least, FormValue value) =>
        MethodArguments.Long(component, value) is var number && number >= least && number <= short.MaxValue ? number : throw Invalid();

    private static void Require(FormValue cell)
    {
        if (cell.Kind is FormValueKind.Object or FormValueKind.Array)
            throw new FormErrorException(FormError.TypeMismatch);
    }

    // A cell a program writes is its text, whatever the type given. That of the selected row's value is a choice of the row again.
    private static void SetCell(ComponentInstance component, IRDFormsList list, MSFormsColumns columns, int row, int column, FormValue value)
    {
        if (value.Kind is FormValueKind.Null or FormValueKind.Object or FormValueKind.Array)
            throw new FormErrorException(FormError.HostedTypeMismatch);
        var cell = FormValue.FromString(MethodArguments.TextOf(component, value));
        var item = component.Get(P.Items)[row];
        var chosen = row == list.ListIndex && column == columns.Bound - 1 && !IsMultiSelect(component) && item.CellAt(column) != cell;
        list.SetItem(row, item.WithCell(column, cell), chosen);
    }

    private static int WidestRow(ComponentInstance component) =>
        component.Get(P.Items).Select(item => item.Cells.Count).DefaultIfEmpty().Max();

    // The cell List(row, column) or Column(column, row) names, or null where neither has an argument: the whole list. A row left out of Column is the
    // selected one, and a column left out of List the first.
    private static (int Row, int Column)? CellOf(
        ComponentInstance component, MSFormsColumns columns, IRDFormsList list, bool transposed, FormValue?[] given, FormError noSuchColumn)
    {
        var (givenRow, givenColumn) = transposed ? (given[1], given[0]) : (given[0], given[1]);
        if (givenRow is null && givenColumn is null)
            return null;
        if (transposed ? givenColumn is null : givenRow is null)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        var row = givenRow is { } at ? MethodArguments.Long(component, at) : list.ListIndex;
        var column = givenColumn is { } across ? MethodArguments.Long(component, across) : 0;
        ListMembers.Require(list.ListCount, row);
        return column >= 0 && column < columns.Held ? (row, column) : throw new FormErrorException(noSuchColumn);
    }

    // The list as an array of its cells from 0, rows by columns or columns by rows.
    private static FormValue Rows(ComponentInstance component, bool transposed)
    {
        var items = component.Get(P.Items);
        var width = MSFormsColumns.Of(component).Held;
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

    // The rows of an array a program assigns, and their columns: one of two dimensions, whatever its bounds, or one of one dimension, which is one
    // column to List and one row to Column.
    private static (ListItem[] Rows, int Columns) ItemsOf(ComponentInstance component, FormValue value, bool transposed)
    {
        ListItem Item(IEnumerable<FormValue> cells)
        {
            FormValue[] own = [.. cells];
            foreach (var cell in own)
                Require(cell);
            return new ListItem(MethodArguments.TextOf(component, own[0])) { Cells = own };
        }
        if (value.Kind == FormValueKind.Array)
        {
            FormValue[] elements = [.. value.AsArray().Elements];
            return !transposed ? ([.. elements.Select(cell => Item([cell]))], 1)
                : elements.Length > 0 ? ([Item(elements)], elements.Length) : throw Invalid();
        }

        if (value.Kind != FormValueKind.Object)
            throw new FormErrorException(FormError.InvalidPropertyArrayIndex);
        if (value.ClrValue is not FormValue[,] cells)
            throw Invalid();
        var (first, second) = (cells.GetLowerBound(0), cells.GetLowerBound(1));
        var (rows, columns) = transposed ? (cells.GetLength(1), cells.GetLength(0)) : (cells.GetLength(0), cells.GetLength(1));
        if (columns == 0)
            throw Invalid();
        return ([.. Enumerable.Range(0, rows).Select(row => Item(Enumerable.Range(0, columns).Select(column =>
            transposed ? cells[first + column, second + row] : cells[first + row, second + column])))], columns);
    }

    // Whether the control's own text is its value: that of a ComboBox whose bound column is the one it shows.
    private static bool IsText(ComponentInstance component, IRDFormsList list, MSFormsColumns columns) =>
        list is RDFormsComboBox && columns.Bound > 0 && Column.TextIndexOf(component) == columns.Bound - 1;

    private static bool IsMultiSelect(ComponentInstance component) =>
        component.Class.Has(P.SelectionMode) && component.Get(P.SelectionMode) != Model.SelectionMode.Single;

    private static FormValue ValueOf(ComponentInstance component, IRDFormsList list, MSFormsColumns columns)
    {
        if (IsText(component, list, columns))
            return FormValue.FromString((list as RDFormsComboBox)?.Assigned ?? list.Text);
        var index = list.ListIndex;
        var items = component.Get(P.Items);
        if (IsMultiSelect(component) || index < 0 || index >= items.Count)
            return FormValue.Null;
        return columns.Bound == 0 ? FormValue.FromLong(index) : items[index].CellAt(columns.Bound - 1) ?? FormValue.Null;
    }

    // The shown column's cell of the selected row, or its index with a TextColumn of 0; the text of a ComboBox with no row selected.
    private static string TextOf(IRDFormsList list, MSFormsColumns columns) =>
        columns.Text == 0 && list.ListIndex >= 0 ? list.ListIndex.ToString(CultureInfo.CurrentCulture)
            : (list as RDFormsComboBox)?.Assigned ?? list.Text;

    // Selects the first row that has the text, without regard to case. With none, a ComboBox that takes text has it, and any other list is 380.
    private static void SetText(ComponentInstance component, IRDFormsList list, MSFormsColumns columns, string text)
    {
        if (IsMultiSelect(component))
        {
            list.SetText(text);
            return;
        }

        var items = component.Get(P.Items);
        for (var row = 0; row < items.Count && text.Length > 0; row++)
        {
            if (!string.Equals(columns.Text == 0 ? row.ToString(CultureInfo.CurrentCulture) : items[row].Text, text, StringComparison.OrdinalIgnoreCase))
                continue;
            list.ListIndex = row;
            return;
        }

        if (list is not RDFormsComboBox || component.Get(P.DropDownStyle) == DropDownStyle.DropdownList)
            throw Invalid();
        list.SetText(text);
    }

    private static void SetValue(ComponentInstance component, IRDFormsList list, MSFormsColumns columns, FormValue value)
    {
        Require(value);
        if (IsMultiSelect(component))
            return;
        var takesText = IsText(component, list, columns) && component.Get(P.DropDownStyle) != DropDownStyle.DropdownList;
        var text = MethodArguments.TextOf(component, value);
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
            list.ListIndex = MethodArguments.Long(component, value);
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
            if (list is RDFormsComboBox combo && IsText(component, list, columns))
                combo.Choose(row, text);
            else
                list.ListIndex = row;
            return;
        }

        if (takesText)
        {
            // The text of the selected row, which its value does not find, selects none.
            if (list.ListIndex >= 0 && list.Text == text)
                list.ListIndex = -1;
            list.SetText(text);
            return;
        }

        throw Invalid();
    }
}
