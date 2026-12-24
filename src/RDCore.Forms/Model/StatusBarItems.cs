namespace RDCore.Forms.Model;

/// <summary>
/// The items of a StatusBar, in their order, as a program reaches them: its <c>Items</c>.
/// </summary>
/// <remarks>
/// <c>Replace</c> refuses an item with a <see cref="StatusBarItem.Width"/> below 0, or an <see cref="StatusBarItem.Alignment"/> that is none,
/// with error 380, Invalid property value, and one with an icon that <see cref="FormPictures.Inspect"/> refuses with 481, Invalid picture,
/// unless the item there has it.
/// </remarks>
public sealed class StatusBarItems : ItemCollection<StatusBarItem>
{
    private StatusBarItems(ComponentInstance component)
        : base(component, Properties.StatusBarItems, FormError.InvalidPropertyArrayIndex)
    {
    }

    /// <summary>
    /// The items of a StatusBar.
    /// </summary>
    /// <param name="component">The StatusBar.</param>
    /// <returns>Its items.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="component"/> is not a StatusBar.</exception>
    public static StatusBarItems Of(ComponentInstance component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return component.Class.Has(Properties.StatusBarItems) ? new(component) : throw new ArgumentException($"{component.Name} is not a StatusBar.", nameof(component));
    }

    /// <summary>
    /// Adds an item, as the StatusBar's <c>Items.Add</c> does.
    /// </summary>
    /// <param name="name">The item's name; <see langword="null"/> or an empty one gives it none.</param>
    /// <param name="caption">The item's caption; <see langword="null"/> captions it with its name, as a tab.</param>
    /// <param name="index">Where among the items to add it, from 0; <see langword="null"/> adds it last.</param>
    /// <returns>The item added.</returns>
    /// <exception cref="FormErrorException">
    /// <paramref name="index"/> is below 0 or past the last item's: 381, Invalid property array index. Another item has the name, compared
    /// without regard to case: 5, Invalid procedure call or argument.
    /// </exception>
    public StatusBarItem Add(string? name = null, string? caption = null, int? index = null) =>
        Insert(new StatusBarItem { Name = name ?? "", Caption = caption ?? name ?? "" }, index);

    /// <summary>
    /// Removes the item at an index, as the StatusBar's <c>Items.Remove</c> does.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <exception cref="FormErrorException">No item has the index: 381, Invalid property array index.</exception>
    public void Remove(int index) => RemoveAt(index);

    /// <summary>
    /// Removes the item of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The item's name.</param>
    /// <exception cref="FormErrorException">No item has the name: 381, Invalid property array index.</exception>
    public void Remove(string name) => RemoveAt(IndexOf(name));

    /// <summary>
    /// Removes every item, as the StatusBar's <c>Items.Clear</c> does.
    /// </summary>
    public void Clear() => Component.Set(Properties.StatusBarItems, []);

    private protected override StatusBarItem Checked(StatusBarItem item, StatusBarItem current) =>
        !item.HasValidLayout ? throw new FormErrorException(FormError.InvalidPropertyValue)
        : item with { Icon = FormPictures.IconOf(item.Icon, current.Icon) };
}
