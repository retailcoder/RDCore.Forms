using System.Collections;

namespace RDCore.Forms.Model;

/// <summary>
/// A MultiPage's pages, in their order, as a program reaches them: its <c>Pages</c>. A page is a <see cref="ComponentClasses.Page"/>
/// component, placed in the MultiPage, and its index is its place among the MultiPage's <see cref="ComponentInstance.Contents"/>.
/// </summary>
/// <remarks>
/// The MultiPage's <see cref="Properties.SelectedIndex"/> follows its selected page as pages are added and removed:
/// a page added before it, one removed before it, or one moved from one side of it to the other, moves it along; removing the
/// selected page selects the one that takes its place, or the last; a MultiPage with no pages has none selected (-1).
/// <para>
/// On a UserForm that is not ported, a name no page has is -2147024809. A page moved from before the selected one to after it leaves the index
/// as it is, and where the first page is selected, a page moved to the left, to a place after the first, leaves none selected.
/// </para>
/// </remarks>
public sealed class Pages : IReadOnlyList<ComponentInstance>
{
    private readonly FormDefinition form;

    private Pages(FormDefinition form, ComponentInstance multiPage)
    {
        this.form = form;
        MultiPage = multiPage;
    }

    /// <summary>
    /// The pages of a MultiPage of a form.
    /// </summary>
    /// <param name="form">The form the MultiPage is on.</param>
    /// <param name="multiPage">The MultiPage.</param>
    /// <returns>Its pages.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="multiPage"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="multiPage"/> is not a MultiPage of <paramref name="form"/>.</exception>
    public static Pages Of(FormDefinition form, ComponentInstance multiPage)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(multiPage);
        if (!ReferenceEquals(multiPage.Class, ComponentClasses.MultiPage) || !form.Root.Descendants().Contains(multiPage))
            throw new ArgumentException($"{multiPage.Name} is not a MultiPage of {form.Name}.", nameof(multiPage));
        return new Pages(form, multiPage);
    }

    /// <summary>
    /// The MultiPage whose pages these are.
    /// </summary>
    public ComponentInstance MultiPage { get; }

    /// <summary>
    /// How many pages the MultiPage has.
    /// </summary>
    public int Count => MultiPage.Contents.Count;

    /// <summary>
    /// The page at an index, from 0.
    /// </summary>
    /// <param name="index">The page's index.</param>
    /// <returns>The page.</returns>
    /// <exception cref="FormErrorException">No page has the index: 5, Invalid procedure call or argument.</exception>
    public ComponentInstance this[int index] =>
        index >= 0 && index < Count ? MultiPage.Contents[index] : throw new FormErrorException(FormError.InvalidProcedureCall);

    /// <summary>
    /// The page of a name, compared without regard to case.
    /// </summary>
    /// <param name="name">The page's name.</param>
    /// <returns>The page.</returns>
    /// <exception cref="FormErrorException">No page has the name: 730, Control not found.</exception>
    public ComponentInstance this[string name] =>
        MultiPage.Contents.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new FormErrorException(MultiPage.IsOnUserForm ? FormError.UserFormObjectNotFound : FormError.ControlNotFound(name));

    /// <summary>
    /// The selected page, or <see langword="null"/> when the MultiPage's <c>SelectedIndex</c> selects none: the MultiPage's <c>SelectedItem</c>.
    /// </summary>
    public ComponentInstance? SelectedItem =>
        MultiPage.Get(Properties.SelectedIndex) is var selected && selected >= 0 && selected < Count ? MultiPage.Contents[selected] : null;

    /// <summary>
    /// A page's index, from 0: its <c>Index</c>.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>Its index, or -1 when it is not one of these pages.</returns>
    public int IndexOf(ComponentInstance page)
    {
        for (var index = 0; index < Count; index++)
        {
            if (ReferenceEquals(MultiPage.Contents[index], page))
                return index;
        }

        return -1;
    }

    /// <summary>
    /// Adds a page, as the MultiPage's <c>Pages.Add</c> does, and raises the form's <see cref="FormDefinition.ControlAdded"/>.
    /// </summary>
    /// <param name="name">The page's name; <see langword="null"/> names it <c>Page</c> and the first number no component of the form has.</param>
    /// <param name="caption">The page's caption; <see langword="null"/> captions it with its name.</param>
    /// <param name="index">Where among the pages to add it, from 0; <see langword="null"/> adds it last.</param>
    /// <returns>The page added.</returns>
    /// <exception cref="FormErrorException">
    /// <paramref name="index"/> is below 0 or past the last page's: 5, Invalid procedure call or argument. Otherwise as
    /// <see cref="FormDefinition.AddControl(ComponentClass, string, ComponentInstance?)"/> for the name.
    /// </exception>
    public ComponentInstance Add(string? name = null, string? caption = null, int? index = null)
    {
        var at = index ?? Count;
        if (at < 0 || at > Count)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        name ??= form.FreeName(ComponentClasses.Page.DefaultName);
        // The selection before the form's event: a view that shows the pages in between would hide the selected one, which loses the focus.
        return form.AddControl(ComponentClasses.Page, name, MultiPage, at, page =>
        {
            page.Set(Properties.Caption, caption ?? name);
            SelectedIndexes.Inserted(MultiPage, at, Count);
        });
    }

    /// <summary>
    /// Removes the page at an index, with the controls on it, as the MultiPage's <c>Pages.Remove</c> does, and raises the form's
    /// <see cref="FormDefinition.ControlRemoved"/>. A page placed at design time is removed too.
    /// </summary>
    /// <param name="index">The page's index.</param>
    /// <exception cref="FormErrorException">No page has the index: 5, Invalid procedure call or argument.</exception>
    public void Remove(int index)
    {
        var page = this[index];
        void Follow() => SelectedIndexes.Removed(MultiPage, index, Count);
        // As for a page added. The selected page itself goes first, so that the form gives the focus it had to another control.
        var selectedStays = index < MultiPage.Get(Properties.SelectedIndex);
        form.RemovePage(page, selectedStays ? Follow : null);
        if (!selectedStays)
            Follow();
    }

    /// <summary>
    /// Removes the page of a name, compared without regard to case, as <see cref="Remove(int)"/> removes one at an index.
    /// </summary>
    /// <param name="name">The page's name.</param>
    /// <exception cref="FormErrorException">No page has the name: 730, Control not found.</exception>
    public void Remove(string name) => Remove(IndexOf(this[name]));

    /// <summary>
    /// Removes every page, as the MultiPage's <c>Pages.Clear</c> does; the MultiPage then has none selected.
    /// </summary>
    public void Clear()
    {
        while (Count > 0)
        {
            // A UserForm's selected page goes last: the whole Clear raises one Change.
            var last = Count - 1;
            Remove(last > 0 && MultiPage.IsOnUserForm && last == MultiPage.Get(Properties.SelectedIndex) ? last - 1 : last);
        }
    }

    /// <summary>
    /// Moves a page to the index of one of the pages, as an assignment of its <c>Index</c> does. The other pages keep their order, and the
    /// selected page stays selected.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="index">The index it takes, from 0.</param>
    /// <exception cref="ArgumentNullException"><paramref name="page"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="page"/> is not one of these pages.</exception>
    /// <exception cref="FormErrorException">No page has the index: 380, Invalid property value.</exception>
    public void Move(ComponentInstance page, int index)
    {
        ArgumentNullException.ThrowIfNull(page);
        var from = IndexOf(page);
        if (from < 0)
            throw new ArgumentException($"{page.Name} is not a page of {MultiPage.Name}.", nameof(page));
        if (index < 0 || index >= Count)
            throw new FormErrorException(FormError.InvalidPropertyValue);
        if (index == from)
            return;
        if (MultiPage.IsOnUserForm)
        {
            page.SetContainer(MultiPage, index);
            SelectedIndexes.MovedOnUserForm(MultiPage, from, index);
            return;
        }

        var selected = SelectedItem;
        page.SetContainer(MultiPage, index);
        // Set where it stays the same too: the view shows the tabs in their new order as it hears it.
        MultiPage.Set(Properties.SelectedIndex, selected is null ? MultiPage.Get(Properties.SelectedIndex) : IndexOf(selected));
    }

    /// <inheritdoc/>
    public IEnumerator<ComponentInstance> GetEnumerator() => MultiPage.Contents.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

// How a MultiPage's or a TabStrip's SelectedIndex follows its selected page or tab as one is added or removed. On a UserForm, what was measured with MS-VBA
// says which of these raise a Change: the index moving along with the selected page raises none.
internal static class SelectedIndexes
{
    // How many pages or tabs the MultiPage or the TabStrip has.
    public static int Count(ComponentInstance component) =>
        component.Class.Has(Properties.Tabs) ? component.Get(Properties.Tabs).Count : component.Contents.Count;

    // One was added at index, so the collection holds count: the first one added is selected, and one added at or before the selected one moves it along.
    public static void Inserted(ComponentInstance component, int index, int count)
    {
        var selected = component.Get(Properties.SelectedIndex);
        if (count == 1 || selected < 0)
            Follow(component, 0, raises: true);
        else if (index <= selected && selected + 1 < count)
            Follow(component, selected + 1, raises: false);
    }

    // The one at index was removed, so the collection holds count: one before the selected one moves it back, and the selected one's place goes to
    // the one after it, or the last.
    public static void Removed(ComponentInstance component, int index, int count)
    {
        var selected = component.Get(Properties.SelectedIndex);
        if (count == 0)
            Follow(component, -1, raises: selected >= 0);
        else if (index < selected)
            Follow(component, selected - 1, raises: false);
        else if (selected >= count)
            Follow(component, count - 1, raises: true);
        // The page that takes the selected one's place is another, at the same index: a MultiPage raises a Change for it, and a TabStrip none.
        else if (index == selected && IsMultiPageOfUserForm(component))
            Follow(component, selected, raises: true);
    }

    // The one at from was moved to index, on a UserForm. The selected one stays selected but in two cases, each as measured: one moved from before it to after
    // it leaves the index as it is, so that the next one is selected; and one moved to the left, to a place after the first one, leaves none selected where the
    // first one was. A MultiPage raises a Change for these two, and a TabStrip none.
    public static void MovedOnUserForm(ComponentInstance component, int from, int index)
    {
        var selected = component.Get(Properties.SelectedIndex);
        if (selected == from)
            Follow(component, index, raises: false);
        else if (from < selected && index >= selected)
            Follow(component, selected, raises: IsMultiPageOfUserForm(component));
        else if (from > selected && index <= selected)
            Follow(component, selected + 1, raises: false);
        else if (selected == 0 && index < from)
            Follow(component, -1, raises: IsMultiPageOfUserForm(component));
        else
            Follow(component, selected, raises: false);
    }

    // Sets the index where it is the same too: the view shows the pages in their new order as it hears it.
    public static void Follow(ComponentInstance component, int index, bool raises)
    {
        component.RaisesSelection = component.IsOnUserForm ? raises : null;
        try
        {
            component.Set(Properties.SelectedIndex, index);
        }
        finally
        {
            component.RaisesSelection = null;
        }
    }

    private static bool IsMultiPageOfUserForm(ComponentInstance component) =>
        component.IsOnUserForm && ReferenceEquals(component.Class, ComponentClasses.MultiPage);
}
