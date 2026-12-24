namespace RDCore.Forms.Model;

/// <summary>
/// A TabStrip's tabs, in their order, as a program reaches them: its <c>Tabs</c>. They are the TabStrip's
/// <see cref="Properties.Tabs"/>, which every change here sets anew, so that its view and its <c>PropertyChanged</c> follow.
/// </summary>
/// <remarks>
/// The TabStrip's <c>SelectedIndex</c> follows its selected tab as tabs are added and removed, as a MultiPage's follows its page
/// (<see cref="Pages"/>).
/// </remarks>
public sealed class Tabs : ItemCollection<Tab>
{
    private Tabs(ComponentInstance tabStrip) : base(tabStrip, Properties.Tabs, FormError.InvalidProcedureCall)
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
    /// <paramref name="index"/> is below 0 or past the last tab's, or another tab has the name, compared without regard to case: 5,
    /// Invalid procedure call or argument.
    /// </exception>
    public Tab Add(string? name = null, string? caption = null, int? index = null)
    {
        var at = index ?? Count;
        name ??= FreeName();
        var tab = Insert(new Tab(name, caption ?? name), at);
        SelectedIndexes.Inserted(Component, at, Count);
        return tab;
    }

    /// <summary>
    /// Removes the tab at an index, as the TabStrip's <c>Tabs.Remove</c> does.
    /// </summary>
    /// <param name="index">The tab's index.</param>
    /// <exception cref="FormErrorException">No tab has the index: 5, Invalid procedure call or argument.</exception>
    public void Remove(int index)
    {
        RemoveAt(index);
        SelectedIndexes.Removed(Component, index, Count);
    }

    /// <summary>
    /// Removes the tab of a name, compared without regard to case, as <see cref="Remove(int)"/> removes one at an index.
    /// </summary>
    /// <param name="name">The tab's name.</param>
    /// <exception cref="FormErrorException">No tab has the name: 5, Invalid procedure call or argument.</exception>
    public void Remove(string name) => Remove(IndexOf(name));

    /// <summary>
    /// Removes every tab, as the TabStrip's <c>Tabs.Clear</c> does; the TabStrip then has none selected.
    /// </summary>
    public void Clear()
    {
        Component.Set(Properties.Tabs, []);
        Component.Set(Properties.SelectedIndex, -1);
    }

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
