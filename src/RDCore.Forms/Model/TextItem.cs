namespace RDCore.Forms.Model;

/// <summary>
/// An item that shows a text and stands for a value: a <see cref="ListItem"/> or a <see cref="TreeItem"/>.
/// </summary>
public abstract record TextItem : ComponentItem
{
    private readonly FormValue? own;

    private protected TextItem(string text) => Text = text;

    /// <summary>
    /// What the control shows.
    /// </summary>
    public string Text { get; init; }

    /// <summary>
    /// What the item stands for, such as the number of a record: the value it was given, of the type it was given, or its
    /// <see cref="Text"/> where it was given none. In a list with a <see cref="Properties.ValueMember"/>, it is the item's cell of that column.
    /// The <c>SelectedValue</c> of its control is its selected item's.
    /// </summary>
    public FormValue Value
    {
        get => Bound ?? own ?? FormValue.FromString(Text);
        init => own = value;
    }

    // The value it was given, or null for none.
    internal FormValue? Own => own;

    // The cell its list's ValueMember names, which is its value, or null in a list with none.
    internal FormValue? Bound { get; init; }

    // Whether the item was given a value, so that it does not follow its text.
    internal bool HasOwnValue => own is not null;

    // An object, Nothing included, or an array is no item's value: error 13.
    internal void RequireValue()
    {
        if ((own ?? Value).Kind is FormValueKind.Object or FormValueKind.Array)
            throw new FormErrorException(FormError.TypeMismatch);
    }

    /// <summary>
    /// Whether another item is of the same class, with the same name, tag, text and given value.
    /// </summary>
    /// <param name="other">The other item.</param>
    /// <returns><see langword="true"/> when they are the same.</returns>
    public virtual bool Equals(TextItem? other) =>
        other is not null && base.Equals(other) && Text == other.Text && Nullable.Equals(own, other.own);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Text, own);
}
