// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB ListBox: a <see cref="ListBox"/> that shows a <see cref="ComponentClasses.ListBox"/> component.
/// </summary>
/// <remarks>
/// <para>
/// Its items are the component's <c>Items</c>. <see cref="AddItem"/>, <see cref="RemoveItem"/> and <see cref="Clear"/> change them, and
/// keep the selection on the items that stay. An added item's value is its text. New <c>Items</c> of the component that have the texts
/// the list shows, in their order, such as one with another <c>Value</c>, <c>Tag</c>, <c>Name</c> or <c>Icon</c>, keep the selection and
/// raise nothing.
/// </para>
/// <para>
/// An item's icon, its <c>Icon</c>, is drawn before its text, scaled to fit a square as tall as the text. Where any item has one,
/// every item's text starts after that square, so that the text lines up. A metafile icon is not drawn. Item icons are an RD-VBA
/// addition.
/// </para>
/// <para>
/// Its Click comes from two places, as measured with VB6. A left press on an item raises Click at its release, before MouseUp, whether
/// or not the selection changed and wherever the release lands; the press selects at once, and the selection follows the pointer
/// over the items while the button is held. A left press below the items, and any right or middle press, selects nothing and raises
/// no Click. A key or code that moves the selection raises Click, with <see cref="ListIndex"/> already the new value; setting it
/// again, a key that can go no further, and a change to the items raise none.
/// </para>
/// <para>
/// It raises Changed, then SelectionChanged, which are RDForms' own, as its selection changes, whatever changed it: at the press, at
/// each item a drag reaches, and before the Click of a key or of code. Removing the selected item raises them too, then Click. Click
/// comes after the Changed and the SelectionChanged that its press, key or code caused, so that its handler reads the new
/// <see cref="ListIndex"/>; a click on the item already selected raises Click alone. A Visual Basic 6.0 form that is not ported hears
/// that Click as VB6 raises it, and no Changed or SelectionChanged: it hears nothing for <see cref="RemoveItem"/> or <see cref="Clear"/>.
/// </para>
/// <para>
/// With a <c>SelectionMode</c> of Multiple or Extended, <see cref="ListIndex"/> is the item with the focus, 0 from the start, and the
/// selection is a set of items apart from it. Multiple toggles the item pressed, whatever the modifiers; its arrow keys move only the
/// focus, and Space toggles. Extended selects the item pressed alone, toggles it with Ctrl, and with Shift selects from the anchor,
/// the last item pressed or reached without Shift. A drag moves the focus, and on an Extended list selects from the anchor too.
/// Every key such a list takes raises Click, whether or not anything changed.
/// </para>
/// <para>
/// It raises DblClick, GotFocus, LostFocus, KeyDown, KeyPress, KeyUp, MouseDown, MouseMove, MouseUp and Scroll (see
/// <see cref="TopIndex"/>). A key's Click comes after its KeyDown, and its KeyPress where it types a character, and before its KeyUp.
/// Where its <c>SelectionMode</c> is Single, a character typed selects the next item that starts with it, after the selected one and from
/// the top again past the last, compared without regard to case, and raises Click where the selection moved.
/// </para>
/// <para>
/// Its rows are a line of its font high, inside a border of 2 pixels on each side. Where <c>IntegralHeight</c> is True, its height is
/// snapped to whole rows, at least one, as measured with VB6.
/// </para>
/// <para>
/// A <c>Locked</c> list takes the focus, scrolls and raises its mouse and key events, and neither the pointer nor a key changes its selection. Code does.
/// </para>
/// </remarks>
public sealed class RDFormsListBox : ListBox, IRaisesKeyEvents, IMultiSelectList, IRDFormsList
{
    private readonly ComponentInstance instance;
    // A multi-select list's selection; none where its SelectionMode is Single.
    private MultiSelection? multi;
    // Set while the list gives the component the items it shows.
    private bool writingList;
    // Set while the list changes its own selection or items: what it did reports the change, once the list is done.
    private bool selecting;
    private int newIndex = -1;
    private readonly ItemIcons icons = new();
    private readonly ListTop top;

    static RDFormsListBox()
    {
        // First, so that a key's KeyDown comes before the Click of the selection it moves.
        ControlKeys.Attach<RDFormsListBox>();
        ListClicks.Attach<RDFormsListBox>();
        ControlEvents.AttachMouse<RDFormsListBox>(DblClick.InPlaceOfMouseDown);
        // A ListBox takes the focus itself, not only through its items.
        FocusableProperty.OverrideDefaultValue<RDFormsListBox>(true);
        ControlEvents.AttachFocus<RDFormsListBox>();
    }

    /// <summary>
    /// Creates a list that shows a ListBox.
    /// </summary>
    /// <param name="instance">The ListBox.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a ListBox.</exception>
    /// <remarks>
    /// It follows its <c>SelectionMode</c> set later, from code, as a list made with the new value: it keeps its items, and the item at
    /// <see cref="ListIndex"/> stays selected where it was. To Single, no other item stays selected; to Multiple or Extended from Single,
    /// the selected item takes the focus, the first item where none is selected.
    /// </remarks>
    public RDFormsListBox(ComponentInstance instance)
    {
        this.instance = instance;
        multi = MultiSelection.Follow(this, null, instance?.Get(P.SelectionMode) ?? Model.SelectionMode.Single);
        // VB6's border, so that whole rows fill it, and rows a line of text high.
        BorderThickness = new Thickness(1);
        Padding = new Thickness(1);
        Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters = { new Setter(PaddingProperty, new Thickness(2, 0)), new Setter(MinHeightProperty, 0d) },
        });
        // The list scrolls as VB6's does, by its TopIndex, and not to every item selected.
        AutoScrollToSelectedItem = false;
        top = new ListTop(this, () => ItemCount, () => (int)Math.Floor(((double.IsNaN(Height) ? Bounds.Height : Height) - ListBorder) / Row),
            () => Row);
        top.FollowKeys(() => ListIndex, typed: true);
        // The user's press, drag, key or character.
        SelectionChanged += (_, _) =>
        {
            if (!selecting)
                Selected();
        };
        ComponentBinding.Bind(this, instance!, ComponentClasses.ListBox, Apply);
    }

    // Every change of a list's value moves its selection: Changed, then SelectionChanged, then VB6's Click where click is set.
    private void Selected(bool click = false) => ValueEvents.Selected(this, click);

    private void Quietly(Action change)
    {
        selecting = true;
        try
        {
            change();
        }
        finally
        {
            selecting = false;
        }
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(ListBox);

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        top.Attach(e.NameScope.Find<ScrollViewer>("PART_ScrollViewer"));
    }

    /// <summary>
    /// The item in the list's top row, from 0.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set outside 0 to <see cref="ListCount"/> - 1, or to more than 0 on an empty list: 380, Invalid property value.
    /// </exception>
    /// <remarks>
    /// The top is at most the item in the top row where the last item fills the last row, and an item set past it shows the last rows.
    /// Setting it raises Scroll where the list scrolls. <see cref="ListIndex"/>, <c>Value</c> and a key bring the item they select into
    /// view, at the top row from above and at the last row from below; a key's raises Scroll after its Click. Items added or removed
    /// leave the top where it is. The user's scroll bar raises Scroll, and the wheel none.
    /// </remarks>
    public int TopIndex
    {
        get => top.Value;
        set
        {
            if (value < 0 || value > Math.Max(0, ItemCount - 1))
                throw new FormErrorException(FormError.InvalidPropertyValue);
            top.MoveTo(value, raise: true);
        }
    }

    /// <inheritdoc/>
    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
        new RDFormsListItem(GetSelected, SetSelected);

    private bool IsMultiSelect => multi is not null;

    MultiSelection? IMultiSelectList.Multi => multi;

    bool IMultiSelectList.IsLocked => instance.Get(P.Locked);

    /// <summary>
    /// The number of items.
    /// </summary>
    public int ListCount => ItemCount;

    /// <summary>
    /// The selected item, or on a multi-select list the focused one; -1 for none.
    /// </summary>
    /// <exception cref="FormErrorException">Set outside -1 to <see cref="ListCount"/> - 1: 380, Invalid property value.</exception>
    /// <remarks>
    /// Setting it raises Changed, SelectionChanged, then Click when it moves the selection, and none when it is set again. The order is a CheckBox's: Excel's
    /// for a ListBox is the same. On a multi-select list it moves the focus, selects and clears nothing, and raises Click only.
    /// </remarks>
    public int ListIndex
    {
        get => multi?.Focus ?? SelectedIndex;
        set
        {
            if (value < -1 || value >= ItemCount)
                throw new FormErrorException(FormError.InvalidPropertyValue);
            if (value == ListIndex)
                return;
            if (multi is not null)
                multi.Focus = value;
            else
                Quietly(() => SelectedIndex = value);
            top.Show(value, raise: false);
            if (multi is null)
                Selected(click: true);
            else
                RDFormsControl.Raise(this, Events.Click);
        }
    }

    /// <summary>
    /// The <see cref="TextItem.Value"/> of the item at <see cref="ListIndex"/>, or <c>Null</c> where there is none. An RD-VBA addition.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set to a value that no item has: 380, Invalid property value. Set to an object or an array: 13, Type mismatch. Nothing changes.
    /// </exception>
    /// <remarks>
    /// Setting it sets <see cref="ListIndex"/> to the item that has the value, with the same events: the item at <see cref="ListIndex"/> where
    /// that has it, and else the first. Two values are the same where their texts are, without regard to case. A value with no text
    /// (<c>Null</c>, <c>Empty</c> or "") that no item has sets <see cref="ListIndex"/> to -1. On a multi-select list, this moves the focus
    /// and leaves the selected items as they are.
    /// </remarks>
    public new FormValue SelectedValue
    {
        get => ListMembers.ValueAt(instance, ListIndex);
        set => ListIndex = ListMembers.IndexOfValue(instance, instance.Get(P.Items), ListIndex, value);
    }

    /// <summary>
    /// The index of the item the last <see cref="AddItem"/> added; -1 where none was added, and after a <see cref="RemoveItem"/>, a
    /// <see cref="Clear"/> or <c>Items</c> of the component with other texts.
    /// </summary>
    public int NewIndex => newIndex;

    /// <summary>
    /// The number of items selected.
    /// </summary>
    public int SelCount => multi?.Count ?? (SelectedIndex >= 0 ? 1 : 0);

    /// <summary>
    /// Gets an item's text, as code's <c>List(Index)</c> does.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <returns>The item's text, or "" for an index outside the items.</returns>
    public string GetList(int index) => ListMembers.ItemAt(Items, index);

    /// <summary>
    /// Sets an item's text, as code's <c>List(Index) = text</c> does. The item keeps the value it was given, its icon and its selection,
    /// and the list raises nothing.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 381, Invalid property array index.</exception>
    public void SetList(int index, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        RequireItem(index);
        var item = instance.Get(P.Items)[index];
        Show(ListMembers.With(instance, index, item.Cells.Count > 0 ? item.WithCell(0, FormValue.FromString(text)) : item with { Text = text }));
    }

    // Other items in the places of its own: each place keeps its selection while it has an item, and the list raises nothing.
    private void Show(IReadOnlyList<ListItem> items)
    {
        var focus = multi?.Focus;
        Quietly(() =>
        {
            while (Items.Count > items.Count)
                Items.RemoveAt(Items.Count - 1);
            for (var index = 0; index < items.Count; index++)
            {
                if (index == Items.Count)
                {
                    Items.Add(items[index].Text);
                    continue;
                }
                if (Items[index] as string == items[index].Text)
                    continue;
                var selected = multi?.IsSelected(index) ?? index == SelectedIndex;
                Items[index] = items[index].Text;
                if (multi is null && selected)
                    SelectedIndex = index;
                else if (selected)
                    Selection.Select(index);
            }
        });
        if (multi is not null)
        {
            multi.Focus = focus!.Value;
            multi.Removed();
        }
        Write(items);
    }

    // The columns it shows, and each item's text and value by them.
    private void ShowColumns()
    {
        var columns = instance.Get(P.Columns);
        ScrollViewer.SetHorizontalScrollBarVisibility(this, columns.Count > 0 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        if (Items.Count == instance.Get(P.Items).Count && ListMembers.Refitted(instance) is { } items)
            Show(items);
        icons.TakeRows(instance, instance.Get(P.Items));
        icons.ShowAll(this);
    }

    /// <summary>
    /// The text of the item at <see cref="ListIndex"/>, or "" where there is none.
    /// </summary>
    public string Text => ListIndex >= 0 && ListIndex < ItemCount ? Items[ListIndex] as string ?? "" : "";

    /// <summary>
    /// Gets whether an item is selected.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <returns>Whether it is selected.</returns>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 381, Invalid property array index.</exception>
    public bool GetSelected(int index)
    {
        RequireItem(index);
        return multi?.IsSelected(index) ?? index == SelectedIndex;
    }

    /// <summary>
    /// Selects or clears an item, and raises Changed, SelectionChanged, then Click when that changes something.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <param name="selected">Whether to select it.</param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 381, Invalid property array index.</exception>
    /// <remarks>
    /// On a single-select list it moves the selection. On a multi-select one, selecting an item adds it and moves the focus to it,
    /// and clearing it removes it and leaves the focus.
    /// </remarks>
    public void SetSelected(int index, bool selected)
    {
        RequireItem(index);
        if (multi is null)
        {
            if (selected)
                ListIndex = index;
            else if (index == SelectedIndex)
                ListIndex = -1;
            return;
        }
        var changed = false;
        Quietly(() => changed = multi.Set(index, selected));
        if (changed)
            Selected(click: true);
    }

    /// <summary>
    /// Selects the first item whose whole text is <paramref name="text"/>, without regard to case, or none. It raises Changed and
    /// SelectionChanged when the selection moves, and Click even when it does not. On a multi-select list it raises Click and changes nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    public void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!IsMultiSelect)
        {
            var index = -1;
            for (var i = 0; i < ItemCount && index < 0; i++)
                if (string.Equals(Items[i] as string, text, StringComparison.OrdinalIgnoreCase))
                    index = i;
            var moved = index != SelectedIndex;
            Quietly(() => SelectedIndex = index);
            top.Show(index, raise: false);
            if (moved)
                Selected();
        }
        RDFormsControl.Raise(this, Events.Click);
    }

    /// <summary>
    /// Adds an item.
    /// </summary>
    /// <param name="item">The item's text.</param>
    /// <param name="index">
    /// Where it goes, from 0, sorted or not; where it is <see langword="null"/>, at the end, or where <see cref="ListOrder.IndexOf"/> says
    /// in a <see cref="P.Sorted"/> list.
    /// </param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside 0 to <see cref="ListCount"/>: 5, Invalid procedure call or argument.</exception>
    public void AddItem(string item, int? index = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        var at = ListMembers.PlaceOf(instance, item, index);
        var added = new ListItem(item).In(instance);
        Items.Insert(at, added.Text);
        var items = instance.Get(P.Items);
        Write([.. items.Take(at), added, .. items.Skip(at)]);
        newIndex = at;
    }

    /// <summary>
    /// Removes an item, and raises Changed, SelectionChanged, then Click where it was selected.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 5, Invalid procedure call or argument.</exception>
    public void RemoveItem(int index)
    {
        if (index < 0 || index >= ItemCount)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        var selected = GetSelected(index);
        Quietly(() => Items.RemoveAt(index));
        multi?.Removed();
        var items = instance.Get(P.Items);
        Write([.. items.Take(index), .. items.Skip(index + 1)]);
        newIndex = -1;
        if (selected)
        {
            Selected();
            RDFormsControl.RaiseRemovalClick(this);
        }
    }

    /// <summary>
    /// Removes every item, and raises Changed, then SelectionChanged, where one was selected.
    /// </summary>
    public void Clear()
    {
        var selected = SelCount > 0;
        Quietly(Items.Clear);
        multi?.Reset();
        Write([]);
        newIndex = -1;
        if (selected)
            Selected();
    }

    /// <summary>
    /// Gets an item's <see cref="TextItem.Value"/> as a Long, as VB6's <c>ItemData(Index)</c> does.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <returns>The value, or 0 for an item that was given none.</returns>
    /// <exception cref="FormErrorException">
    /// <paramref name="index"/> is outside the items: 381, Invalid property array index. The value is not a number: 13, Type mismatch. It is
    /// <c>Null</c>: 94, Invalid use of Null. It is past a Long's range: 6, Overflow.
    /// </exception>
    public int GetItemData(int index) => ListMembers.DataOf(instance, index);

    /// <summary>
    /// Sets an item's <see cref="TextItem.Value"/> to a Long, as VB6's <c>ItemData(Index)</c> does.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 381, Invalid property array index.</exception>
    public void SetItemData(int index, int value) => ListMembers.Change(instance, index, item => item with { Value = FormValue.FromLong(value) });

    /// <summary>
    /// Gets an item's icon, the picture drawn before its text. Item icons are an RD-VBA addition.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <returns>The picture, as the bytes of its file, or <see langword="null"/> where the item has none.</returns>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 381, Invalid property array index.</exception>
    public byte[]? GetItemIcon(int index) => ListItems.Of(instance)[index].Icon;

    /// <summary>
    /// Sets an item's icon, the picture drawn before its text. Item icons are an RD-VBA addition.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <param name="picture">The picture, as the bytes of its file; <see langword="null"/> or no bytes for none.</param>
    /// <exception cref="FormErrorException">
    /// <paramref name="index"/> is outside the items: 381, Invalid property array index. <paramref name="picture"/> is refused by
    /// <see cref="FormPictures.Inspect"/>: 481, Invalid picture.
    /// </exception>
    public void SetItemIcon(int index, byte[]? picture) => ListMembers.Change(instance, index, item => item with { Icon = picture });

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // A multi-select list's keys are taken on the way down; Avalonia's own would select as Avalonia does.
        if (IsMultiSelect)
            return;
        var before = SelectedIndex;
        base.OnKeyDown(e);
        ListClicks.KeyMoved(this, before);
    }

    /// <inheritdoc/>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (e.Handled || IsMultiSelect || string.IsNullOrEmpty(e.Text) || ItemCount == 0 || instance.Get(P.Locked))
            return;
        e.Handled = true;
        foreach (var character in e.Text)
            Search(character);
    }

    // The word its characters add up where its MatchEntry is Complete, and set while it selects an item.
    private readonly TypedWord word = new();
    private bool searching;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // Any other change of the selection starts the word again. A property set as the list is made comes before its word is.
        if (change.Property == SelectedIndexProperty && !searching)
            word?.Forget();
    }

    // The item a character selects takes the keyboard focus, so that an arrow moves on from it.
    private void Search(char character)
    {
        if (word.Next(Items, SelectedIndex, character, instance.Get(P.MatchEntry)) is not { } index)
            return;
        searching = true;
        try
        {
            SelectedIndex = index;
        }
        finally
        {
            searching = false;
        }
        ScrollIntoView(index);
        ContainerFromIndex(index)?.Focus(NavigationMethod.Unspecified);
        RDFormsControl.Raise(this, Events.Click);
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        if (ReferenceEquals(e.Property, P.Items))
        {
            var items = (IReadOnlyList<ListItem>)e.After!;
            icons.Take([.. items.Select(item => item.Icon)]);
            icons.TakeRows(instance, items);
            icons.ShowAll(this);
            // With the texts it shows, as an item takes another tag or icon, or as the list joins a tree or takes a new theme, it keeps its
            // selection.
            if (writingList || ListMembers.AreShown(items, Items))
                return;
            var selected = SelCount > 0;
            Quietly(() =>
            {
                Items.Clear();
                foreach (var item in items)
                    Items.Add(item.Text);
            });
            multi?.Reset();
            newIndex = -1;
            top.Keep();
            if (selected)
                Selected();
        }
        else if (ReferenceEquals(e.Property, P.Height))
        {
            if (!snapping)
                Snap((double)e.After!);
        }
        else if (ReferenceEquals(e.Property, P.Font))
        {
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
            foreach (var container in GetRealizedContainers())
                container.Height = Row;
            Snap(instance.Get(P.Height));
        }
        else if (ReferenceEquals(e.Property, P.Columns) || ReferenceEquals(e.Property, P.ValueMember) || ReferenceEquals(e.Property, P.DisplayMember))
            ShowColumns();
        else if (ReferenceEquals(e.Property, P.MatchEntry))
        {
            // Read as a character is typed.
        }
        else if (ReferenceEquals(e.Property, P.IntegralHeight))
            Snap(instance.Get(P.Height));
        else if (ReferenceEquals(e.Property, P.SelectionMode))
        {
            // To Single, the items that don't stay selected are a change; a list that gains a mode keeps its selection.
            var selected = SelCount;
            Quietly(() => multi = MultiSelection.Follow(this, multi, (Model.SelectionMode)e.After!));
            if (SelCount != selected)
                Selected();
        }
        else if (ReferenceEquals(e.Property, P.Alignment))
            BoxLook.Align(this, (Model.TextAlignment)e.After!);
        else if (BoxLook.Apply(this, instance, e.Property))
            // Its rows stay where they are, with a border or without.
            Padding = new Thickness(2 - BorderThickness.Left);
        else
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
    }

    // A list's rows are a line of its font high, inside a border of 2 pixels on each side, as measured with VB6.
    private const double ListBorder = 4;

    private double Row => FormFonts.LineHeight(instance.Get(P.Font));

    // Set while the list writes back the height it takes.
    private bool snapping;

    // A list's height, as measured with VB6, from the form or from code: the height asked is whole pixels first. Where IntegralHeight
    // is True, its border and whole rows, at least one; otherwise the pixels asked. The height asked is kept where it rounds to the
    // pixels taken; otherwise the component's Height takes them.
    private void Snap(double asked)
    {
        var pixels = Math.Round(asked, MidpointRounding.AwayFromZero);
        var taken = instance.Get(P.IntegralHeight)
            ? ListBorder + Math.Max(1, Math.Floor((pixels - ListBorder) / Row)) * Row
            : pixels;
        Height = taken;
        var stored = taken == pixels ? asked : taken;
        if (instance.Get(P.Height) == stored)
            return;
        snapping = true;
        try
        {
            FormLayout.Settle(instance, P.Height, stored);
        }
        finally
        {
            snapping = false;
        }
    }

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        container.Height = Row;
        icons.Show(container, item, index);
    }

    // Gives the component the items the list shows, in place of its own.
    private void Write(IReadOnlyList<ListItem> items)
    {
        writingList = true;
        try
        {
            instance.Set(P.Items, items);
        }
        finally
        {
            writingList = false;
        }
        top.Keep();
    }

    // As MS-VBA's List = array: the selected row stays, by its index, and the list raises its events even where it has the same rows.
    void IRDFormsList.SetItems(IReadOnlyList<ListItem> items)
    {
        if (items.Count == 0)
        {
            Clear();
            return;
        }
        var selected = SelCount > 0;
        Show(items);
        newIndex = -1;
        if (selected)
            Selected();
    }

    private void RequireItem(int index) => ListMembers.Require(ItemCount, index);
}
