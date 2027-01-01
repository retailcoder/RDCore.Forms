using System.Globalization;

namespace RDCore.Forms.Model;

/// <summary>
/// One item of a ListBox or ComboBox: an item of its <see cref="Properties.Items"/>. Two are equal where their texts, names, tags and the
/// values they were given are the same, their cells are, and their icons have the same bytes, whatever file each is from.
/// </summary>
/// <param name="Text">What the list shows.</param>
public sealed record ListItem(string Text) : TextItem(Text)
{
    /// <summary>
    /// The picture shown before the item's text, as the bytes of its file, or <see langword="null"/> for none. An RD-VBA addition: VB6's
    /// ListBox and ComboBox show no pictures.
    /// </summary>
    public byte[]? Icon
    {
        get;
        init
        {
            if (!ReferenceEquals(field, value))
                IconPath = null;
            field = value;
        }
    }

    /// <summary>
    /// The path of the file that the form's document names for the <see cref="Icon"/>, such as <c>assets/save.png</c>, as the document writes it, or
    /// <see langword="null"/> where it names none. An item given another icon has none.
    /// </summary>
    public string? IconPath { get; internal init; }

    /// <summary>
    /// The item's cells, one for each column of its list from the first, each of the type it was given; none for an item that has only its
    /// <see cref="TextItem.Text"/>, which is then its first cell. A row can have fewer cells than its list has columns, or more. A form's document does
    /// not hold them.
    /// </summary>
    public IReadOnlyList<FormValue> Cells { get; init; } = [];

    /// <inheritdoc/>
    public bool Equals(ListItem? other) =>
        other is not null && base.Equals(other) && Cells.SequenceEqual(other.Cells)
        && (Icon is null ? other.Icon is null : other.Icon is not null && Icon.AsSpan().SequenceEqual(other.Icon));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Icon?.Length);

    // The cell of a column, from 0, or null for one the item was never given.
    internal FormValue? CellAt(int column) =>
        column < Cells.Count ? Cells[column] : column == 0 ? FormValue.FromString(Text) : null;

    // The item with a cell of its own at a column, from 0. The cells between, which it was never given, are Null.
    internal ListItem WithCell(int column, FormValue value)
    {
        var cells = new FormValue[Math.Max(column + 1, Math.Max(1, Cells.Count))];
        for (var at = 0; at < cells.Length; at++)
            cells[at] = at == column ? value : CellAt(at) ?? FormValue.Null;
        return this with { Cells = cells };
    }

    // The item as its list shows it: its text is the DisplayMember's cell, or the first shown column's, and its value the ValueMember's.
    internal ListItem In(ComponentInstance list)
    {
        var columns = list.Get(Properties.Columns);
        if (columns.Count == 0 && Cells.Count == 0 && Bound is null)
            return this;
        FormValue[] cells = Cells.Count > 0 ? [.. Cells] : [FormValue.FromString(Text)];
        var bound = Column.IndexOf(columns, list.Get(Properties.ValueMember));
        var shown = Column.TextIndexOf(list);
        var text = shown < cells.Length ? cells[shown].ToText(CultureInfo.CurrentCulture) : "";
        FormValue? value = bound < 0 ? null : bound < cells.Length ? cells[bound] : FormValue.Null;
        // An item that is as its list shows it stays the same object.
        return text == Text && Cells.Count > 0 && Nullable.Equals(value, Bound) ? this : this with { Text = text, Cells = cells, Bound = value };
    }

    // The items of a legacy file with its ItemData, the Long of each item's place, or 0 past the data's end. Data that is 0 for every item
    // says nothing, and gives none a value; other data gives one to every item that has none, 0 included.
    internal static ListItem[] WithItemData(IReadOnlyList<ListItem> items, IReadOnlyList<int> data)
    {
        int DataOf(int index) => index < data.Count ? data[index] : 0;
        return Enumerable.Range(0, items.Count).All(index => DataOf(index) == 0)
            ? [.. items]
            : [.. items.Select((item, index) => item.HasOwnValue ? item : item with { Value = FormValue.FromLong(DataOf(index)) })];
    }
}
