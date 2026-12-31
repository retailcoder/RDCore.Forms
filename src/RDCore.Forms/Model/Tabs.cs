using System.Runtime.CompilerServices;

namespace RDCore.Forms.Model;

/// <summary>
/// A TabStrip's tabs, in their order, as a program reaches them: its <c>Tabs</c>. They are the TabStrip's
/// <see cref="Properties.Tabs"/>, which every change here sets anew, so that its view and its <c>PropertyChanged</c> follow.
/// </summary>
/// <remarks>
/// The TabStrip's <c>SelectedIndex</c> follows its selected tab as tabs are added and removed, as a MultiPage's follows its page
/// (<see cref="Pages"/>).
/// <para>
/// On a UserForm that is not ported, a tab can take a name another tab has, and an index or a name that finds no tab is -2147024809.
/// </para>
/// </remarks>
public sealed class Tabs : ItemCollection<Tab>
{
    // The tabs of a TabStrip that has been given none: its own, for no other to have an item of the same identity.
    private static readonly ConditionalWeakTable<ComponentInstance, IReadOnlyList<Tab>> defaults = [];

    private Tabs(ComponentInstance tabStrip) : base(tabStrip, Properties.Tabs)
    {
    }

    /// <summary>
    /// The tabs of a TabStrip.
    /// </summary>
    /// <param name="tabStrip">The TabStrip.</param>
    /// <returns>Its tabs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tabStrip"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="tabStrip"/> is not a TabStrip.</exception>
    public static Tabs Of(ComponentInstance tabStrip)
    {
        ArgumentNullException.ThrowIfNull(tabStrip);
        if (!ReferenceEquals(tabStrip.Class, ComponentClasses.TabStrip))
            throw new ArgumentException($"{tabStrip.Name} is not a TabStrip.", nameof(tabStrip));
        return new Tabs(tabStrip);
    }

    /// <summary>
    /// The selected tab, or <see langword="null"/> when the TabStrip's <c>SelectedIndex</c> selects none: the TabStrip's <c>SelectedItem</c>.
    /// </summary>
    public Tab? SelectedItem => Component.Get(Properties.SelectedIndex) is var selected && selected >= 0 && selected < Count ? All[selected] : null;

    /// <summary>
    /// Adds a tab, as the TabStrip's <c>Tabs.Add</c> does.
    /// </summary>
    /// <param name="name">The tab's name; <see langword="null"/> names it <c>Tab</c> and the first number no tab has.</param>
    /// <param name="caption">The tab's caption; <see langword="null"/> captions it with its name.</param>
    /// <param name="index">Where among the tabs to add it, from 0; <see langword="null"/> adds it last.</param>
    /// <returns>The tab added.</returns>
    /// <exception cref="FormErrorException">
    /// <paramref name="index"/> is below 0 or past the last tab's: 381, Invalid property array index. Another tab has the name, compared without
    /// regard to case: 5, Invalid procedure call or argument.
    /// </exception>
    public Tab Add(string? name = null, string? caption = null, int? index = null)
    {
        var at = index ?? Count;
        if (Component.IsOnUserForm && (at < 0 || at > Count))
            throw new FormErrorException(FormError.UserFormNotInserted);
        name ??= FreeName();
        var tab = Insert(new Tab(name, caption ?? name), at);
        SelectedIndexes.Inserted(Component, at, Count);
        return tab;
    }

    /// <inheritdoc/>
    public override ComponentItem Add(IReadOnlyList<FormValue?> arguments)
    {
        var given = Given(arguments);
        return Add(MethodArguments.StringOrNone(Component, given[0]), MethodArguments.StringOrNone(Component, given[1]), MethodArguments.LongOrNone(Component, given[2]));
    }

    /// <inheritdoc/>
    public override void Remove(int index)
    {
        if (Component.IsOnUserForm && (index < 0 || index >= Count))
            throw new FormErrorException(FormError.UserFormNotDeleted);
        base.Remove(index);
        SelectedIndexes.Removed(Component, index, Count);
    }

    /// <inheritdoc/>
    public override void Clear()
    {
        base.Clear();
        // On a UserForm, a TabStrip raises no Change for it, where a MultiPage raises one.
        SelectedIndexes.Follow(Component, -1, raises: false);
    }

    // Moves a tab to the index of one of the tabs. The others keep their order, and the selected tab stays selected.
    internal Tab Move(Tab tab, int index)
    {
        if (index < 0 || index >= Count)
            throw new FormErrorException(FormError.InvalidPropertyValue);
        var from = IndexOf(tab);
        if (index == from)
            return tab;
        var selected = SelectedItem;
        Store(Kept.RemoveAt(from).Insert(index, tab), tab, null);
        if (Component.IsOnUserForm)
        {
            SelectedIndexes.MovedOnUserForm(Component, from, index);
            return tab;
        }

        if (selected is not null && IndexOf(selected) is >= 0 and var at && at != Component.Get(Properties.SelectedIndex))
            Component.Set(Properties.SelectedIndex, at);
        return tab;
    }

    private protected override IReadOnlyList<Tab> All => Component.IsSet(Properties.Tabs) ? base.All
        : defaults.GetValue(Component, static tabStrip => Copied(tabStrip.Class.DefaultOf(Properties.Tabs)));

    private protected override FormError NoItem => Component.IsOnUserForm ? FormError.UserFormNoItem : base.NoItem;

    // Microsoft Forms takes a name another tab has.
    private protected override bool TakesNameOfAnother => Component.IsOnUserForm;

    // A tab named "" is found by it.
    private protected override bool IsName(string name) => true;

    private string FreeName()
    {
        var number = 1;
        while (IndexOf("Tab" + number.ToString(System.Globalization.CultureInfo.InvariantCulture)) >= 0)
            number++;
        return "Tab" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
