namespace RDCore.Forms.Model;

/// <summary>
/// The items of a ListBox or ComboBox, in their order, as a program reaches them: its <c>Items</c>.
/// </summary>
/// <remarks>
/// <para>
/// Items are added and removed by the list's own <c>AddItem</c>, <c>RemoveItem</c> and <c>Clear</c> (<see cref="Methods"/>). This collection's
/// <c>Add</c>, <c>Remove</c> and <c>Clear</c> are error 438, Object doesn't support this property or method.
/// </para>
/// <para>
/// <c>Replace</c> puts an item whose <see cref="ListItem.Icon"/> has no bytes there with none. A <see cref="TextItem.Value"/> that is an
/// object, <c>Nothing</c> included, or an array is error 13, Type mismatch, and an icon that <see cref="FormPictures.Inspect"/> refuses is
/// 481, Invalid picture, unless the item there has it.
/// </para>
/// </remarks>
public sealed class ListItems : ItemCollection<ListItem>
{
    private ListItems(ComponentInstance component)
        : base(component, Properties.Items)
    {
    }

    /// <summary>
    /// The items of a ListBox or ComboBox.
    /// </summary>
    /// <param name="component">The ListBox or ComboBox.</param>
    /// <returns>Its items.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> is neither a ListBox nor a ComboBox.</exception>
    public static ListItems Of(ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (!component.Class.Has(Properties.Items))
            throw new ArgumentException($"{component.Name} is neither a ListBox nor a ComboBox.", nameof(component));
        return new ListItems(component);
    }

    /// <inheritdoc/>
    public override ComponentItem Add(IReadOnlyList<FormValue?> arguments) => throw NoSuchMember();

    /// <inheritdoc/>
    public override void Remove(int index) => throw NoSuchMember();

    /// <inheritdoc/>
    public override void Clear() => throw NoSuchMember();

    private static FormErrorException NoSuchMember() => new(FormError.ObjectDoesntSupportPropertyOrMethod);

    private protected override ListItem Checked(ListItem item, ListItem current)
    {
        item.RequireValue();
        // In a list with a ValueMember, the item's value is its cell of that column.
        var bound = Column.IndexOf(Component.Get(Properties.Columns), Component.Get(Properties.ValueMember));
        if (bound >= 0 && item.Own is { } value && !Nullable.Equals(item.Own, current.Own))
            item = item.WithCell(bound, value);
        return (item with { Icon = FormPictures.IconOf(item.Icon, current.Icon) }).In(Component);
    }
}
