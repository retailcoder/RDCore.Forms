// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB ComboBox: a <see cref="ComboBox"/> that shows a <see cref="ComponentClasses.ComboBox"/> component.
/// </summary>
/// <remarks>
/// <para>
/// Its items are the component's <c>Items</c>. At a <c>DropDownStyle</c> of Dropdown Combo, the component's <c>Value</c> is the edit
/// box's: typing sets it, code's <c>Value</c> selects no item, and choosing an item puts its text in the box. At Dropdown List it has no
/// edit box, and <c>Value</c> is its selected item's text.
/// </para>
/// <para>
/// Its events, as measured with VB6: Click is a choice, raised for every pick of an item by the mouse (the one already selected too),
/// every arrow key that moves the selection with the list open or closed, a Dropdown List's character that selects another item,
/// and code's <see cref="ListIndex"/> when it moves; it is the one a Visual Basic 6.0 form that is not ported hears, and an RDForms
/// form hears none. Changed, which is RDForms' own, is raised as the combo's text or its selected item changes, whatever changed it,
/// once for each change and before the Click of a choice; SelectionChanged follows it where the selected item changed, and where a
/// text typed or from code leaves none selected. A Visual Basic 6.0 form that is not ported hears nothing for <see cref="RemoveItem"/>
/// or <see cref="Clear"/>, even where the selected item goes. DropDown is raised as the list opens, and Scroll where it scrolls (see
/// <see cref="TopIndex"/>).
/// It raises GotFocus and LostFocus once as the combo is
/// entered and left, whether the combo or its edit box has the focus. KeyDown, KeyPress and KeyUp are raised for the keys of the combo,
/// of its edit box and of its open list, and the form raises none of its own for them where its <c>KeyPreview</c> is False. A key's
/// Click, Changed or DropDown comes after its KeyDown, and its KeyPress where it types a character, and before its KeyUp.
/// </para>
/// <para>
/// <see cref="AddItem"/>, <see cref="RemoveItem"/> and <see cref="Clear"/> change the component's <c>Items</c>. An added item's value is
/// its text. New <c>Items</c> of the component that have the texts the combo shows, in their order, such as one with another
/// <c>Value</c>, <c>Tag</c>, <c>Name</c> or <c>Icon</c>, keep the selection and raise nothing.
/// </para>
/// <para>
/// An item's icon, its <c>Icon</c>, is drawn before its text in the list, scaled to fit a square as tall as the text. Where any
/// item has one, every item's text starts after that square, so that the text lines up. A Dropdown List draws its selected item's icon
/// in its box too; a Dropdown Combo's edit box shows text only. A metafile icon is not drawn. Item icons are an RD-VBA addition.
/// </para>
/// <para>
/// Where its <c>MatchEntry</c> is Complete, the default, typing completes an item's text as RD-VBA's code completion completes a name (an RD-VBA addition): an item whose text starts with
/// what is typed matches first, then one whose humps it matches (<c>MP</c> matches <c>MultiPlayer</c>), without regard to case. A
/// Dropdown List adds up the characters typed into a word while an item matches it, and selects the best match; a character that no item matches with the
/// word starts a new one, which selects the next item it matches after the selected one. A Dropdown Combo's typing opens its list and
/// shows only the items its text matches, best first and highlighted: Up and Down move the highlight, and Enter chooses the
/// highlighted item, as a click on an item does. The text stays what was typed until an item is chosen, and the list closes where no
/// item matches. At a <c>MatchEntry</c> of FirstLetter, a Dropdown List's character selects the next item that starts with it, and a
/// Dropdown Combo's list shows the items that start with the text's first character. At None, typing selects and shows no item.
/// </para>
/// <para>
/// A Dropdown Combo's and a Dropdown List's list, as measured with VB6, drops under the combo, as wide as the combo whatever its
/// items, or as wide as its <c>ListWidth</c> where that is not 0. It shows a row of a line of its font for each item, <c>ListRows</c> at most, 8 by default, with a scroll bar where it has more, and one row where it
/// has none. Its border takes a pixel on each side: 8 rows are 106 pixels high at the default font.
/// </para>
/// <para>
/// A Simple Combo shows its edit box with its list always shown under it and no button; the list takes the rest of its height, and
/// scrolls where its items do not fit. Its rows are a line of its font high, and its edit box a row and 8 pixels: 13 and 21 at the
/// default font. Where <c>IntegralHeight</c> is True, its height is snapped to whole rows of its list, or to the edit box alone where
/// no row fits; a height from code of the edit box's or less is ignored. A press on the list picks the item under it, or the last
/// item when the press is below the items, even the item already selected; a pick raises Click, after a Changed where it is another item, and leaves
/// the focus in the edit box. A press that moves the focus selects the item before the focus moves, and the text follows before the Click. A double
/// click is one Click, then DblClick. Its list never drops, and it raises no DropDown. Typing does not complete or filter.
/// </para>
/// <para>
/// A <c>Locked</c> combo keeps out the user, not code: its edit box takes no typing, its list does not drop, and neither the keys nor
/// the pointer pick an item. Its key events are raised. Code's <c>Value</c> and <see cref="ListIndex"/> still set it.
/// </para>
/// </remarks>
public sealed class RDFormsComboBox : ComboBox, IRaisesKeyEvents, IRDFormsList
{
    // Avalonia's editable combo selects the first item its Text matches, without regard to case, whether code or typing put the Text
    // there; VB's selects none. So every item reads as this, which no Text can be, and none matches; but not while Avalonia puts the
    // selected item's own text in the box.
    private static readonly string noItemText = $"no item {Guid.NewGuid():N}";
    private static readonly Binding noItemMatches = new(".") { Converter = new FuncValueConverter<object?, string>(_ => noItemText) };

    private readonly ComponentInstance instance;
    private DropDownStyle style;
    // The rows of its list, at every style: VB6's are a line of text high.
    private readonly Style rows = new(x => x.OfType<ComboBoxItem>())
    {
        Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(2, 0)), new Setter(MinHeightProperty, 0d) },
    };
    // Set while the box takes the selected item's text, or the component's.
    private bool textFromSelection;
    private bool textFromComponent;
    private bool textFromTyping;
    // Whether the last selection the combo reported left an item selected (Chose, SelectionLeft).
    private bool itemSelected;
    // A Dropdown List's typing: the word its characters add up, and set while it selects an item.
    private readonly TypedWord word = new();
    private bool searching;
    // A Dropdown Combo's typing: the items its text matches, best first, while they narrow its open list, and the highlighted one's place.
    private List<int>? narrowed;
    private int highlighted;
    private CompletionPanel? panel;
    private bool writingList;
    private int newIndex = -1;
    private TextBox? editBox;
    private Border? listBorder;
    // A Dropdown Combo's and a Dropdown List's popup, the viewer of its rows, and set while it is open.
    private Popup? popup;
    private ScrollViewer? dropped;
    private bool isDropped;
    private bool locked;
    private readonly ItemIcons icons = new();
    private readonly RDFormsDropDown dropDown;
    private readonly ListTop top;
    // Set while the component's selection goes to the edit box, and the edit box's to the component.
    private bool selecting;

    static RDFormsComboBox()
    {
        ControlKeys.Attach<RDFormsComboBox>();
        ControlEvents.AttachFocus<RDFormsComboBox>();
    }

    /// <summary>
    /// Creates a combo that shows a ComboBox.
    /// </summary>
    /// <param name="instance">The ComboBox.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a ComboBox.</exception>
    /// <remarks>
    /// It follows its <c>DropDownStyle</c> set later, from code, as a combo made with the new value: it keeps its items and its selection, and
    /// its text where it has an edit box before and after. A Dropdown List's edit box, where it gains one, takes the selected item's
    /// text, or "" with none. Changing the <c>DropDownStyle</c> raises no event.
    /// </remarks>
    public RDFormsComboBox(ComponentInstance instance)
    {
        this.instance = instance;
        dropDown = new RDFormsDropDown(this);
        // A Dropdown List shows its item in the combo's own padding, too deep for a combo's height.
        Padding = new Thickness(2, 0);
        VerticalContentAlignment = VerticalAlignment.Center;
        Styles.Add(rows);
        ShowStyle(instance?.Get(P.DropDownStyle) ?? DropDownStyle.DropdownCombo, built: false);
        // On the way down, so that the edit box does not take them first.
        AddHandler(KeyDownEvent, TakeKey, RoutingStrategies.Tunnel);
        // Before and after the edit box takes a character.
        AddHandler(TextInputEvent, (_, _) => typedAfter = base.Text ?? "", RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, (_, _) => Typed(), RoutingStrategies.Bubble, handledEventsToo: true);
        // The highlighted match is drawn in the highlight's colours, in the box's variant.
        ActualThemeVariantChanged += (_, _) =>
        {
            if (narrowed is not null)
                ShowNarrowing();
        };
        // The list scrolls as VB6's does, by its TopIndex, and not to every item selected.
        AutoScrollToSelectedItem = false;
        top = new ListTop(this, () => ItemCount, () => style == DropDownStyle.SimpleCombo
            ? (int)Math.Floor(((double.IsNaN(Height) ? Bounds.Height : Height) - EditHeight - ListBorder) / Row)
            : DropDownRows, () => Row);
        top.FollowKeys(() => SelectedIndex, typed: false);
        ComponentBinding.Bind(this, instance!, ComponentClasses.ComboBox, Apply);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(ComboBox);

    // A Dropdown Combo's and a Dropdown List's list, as measured with VB6: its items' rows, ListRows at most (8 by default) and one where it
    // has no item, and a border of a pixel on each side, as the popup's. It is as wide as the combo, whatever its items.
    private int DropDownRows => instance.Get(P.ListRows) is > 0 and var rows ? rows : P.ListRows.Default;
    private const double DropDownBorder = 2;
    private const double ScrollBarRoom = 24;

    /// <summary>
    /// The item in the top row of the combo's list, from 0.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set outside 0 to <see cref="ListCount"/> - 1, and on an empty combo: 380, Invalid property value.
    /// </exception>
    /// <remarks>
    /// The list shows <c>ListRows</c> rows, and a Simple Combo's list the rows its height takes. The top is at most the item in the top row where
    /// the last item fills the last row, and an item set past it shows the last rows. Setting it raises Scroll where the list scrolls.
    /// Where the combo's selection is set, by <see cref="ListIndex"/>, a Dropdown List's <c>Value</c>, an <see cref="AddItem"/> before
    /// the selected item or a <c>List</c> of any item, the selected item goes to the top row, and item 0 with none selected. A key
    /// brings the item it selects into view, at the top row from above and at the last row from below, and raises Scroll after its
    /// Click where the list scrolls. Items removed leave the top where it is. The list is scrolled to it, and the user's scroll bar
    /// raises Scroll there, and the wheel none. A Dropdown Combo's and a Dropdown List's list opens and closes with the selected item
    /// in the top row, and item 0 with none selected; a Dropdown Combo's opening with none selected raises Scroll where the top moves,
    /// and closing raises none. A Dropdown Combo's list narrowed by typing shows its matches from its first row.
    /// </remarks>
    public int TopIndex
    {
        get => top.Value;
        set
        {
            if (value < 0 || value >= ItemCount)
                throw new FormErrorException(FormError.InvalidPropertyValue);
            top.MoveTo(value, raise: true);
        }
    }

    // A Simple Combo's shape, as measured with VB6: its edit box is a row and 8 pixels high, 21 at the default font, and its list's
    // border takes 2 pixels on each side.
    private const double EditBeyondRow = 8;
    private const double ListBorder = 4;

    private double Row => FormFonts.LineHeight(instance.Get(P.Font));

    private double EditHeight => Row + EditBeyondRow;

    // A Simple Combo: its edit box, with its list under it, always shown, and no button. The list scrolls when its items do not fit.
    // Avalonia's ComboBox requires a popup, which is there and never opens. The list's border and padding are VB6's border, so that
    // whole rows fill it.
    private static readonly FuncControlTemplate<RDFormsComboBox> SimpleTemplate = new((combo, scope) =>
    {
        var edit = new TextBox
        {
            Name = "PART_EditableTextBox",
            Height = combo.EditHeight,
            [DockPanel.DockProperty] = Dock.Top,
            [!!TextBox.TextProperty] = combo[!!TextProperty],
            [!TextBox.BackgroundProperty] = combo[!BackgroundProperty],
            [!TextBox.ForegroundProperty] = combo[!ForegroundProperty],
        }.RegisterInNameScope(scope);
        var items = new ItemsPresenter
        {
            Name = "PART_ItemsPresenter",
            [!ItemsPresenter.ItemsPanelProperty] = combo[!ItemsPanelProperty],
        }.RegisterInNameScope(scope);
        var popup = new Popup { Name = "PART_Popup", [DockPanel.DockProperty] = Dock.Top }.RegisterInNameScope(scope);
        var list = new Border
        {
            Name = "PART_List",
            BorderThickness = new Thickness(1),
            Padding = new Thickness(1),
            [!Border.BorderBrushProperty] = combo[!BorderBrushProperty],
            [!Border.BackgroundProperty] = combo[!BackgroundProperty],
            Child = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = items,
            },
        }.RegisterInNameScope(scope);
        return new DockPanel { LastChildFill = true, Children = { edit, popup, list } };
    });

    // A press on a Simple Combo's list picks the item under it, or the last item when the press is below the items, even the item
    // already selected, with Click. A double click's second press raises DblClick and picks nothing more. A Locked combo's list picks nothing.
    private void PressList(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is not Visual source || !IsInList(source))
            return;
        e.Handled = true;
        if (locked || ItemCount == 0)
        {
            editBox?.Focus(NavigationMethod.Pointer);
            return;
        }
        var item = source as ComboBoxItem ?? source.FindAncestorOfType<ComboBoxItem>();
        if (item is not null && e.ClickCount == 2)
        {
            RDFormsControl.Raise(this, Events.DblClick, FormValue.FromBoolean(false));
            return;
        }
        var index = item is null ? ItemCount - 1 : IndexFromContainer(item);
        // A press that takes the focus selects the item first, as VB6's does: the LostFocus and the GotFocus read its ListIndex, and
        // the text from before the pick.
        if (editBox is { IsKeyboardFocusWithin: false } box)
        {
            pressed = index;
            try
            {
                box.Focus(NavigationMethod.Pointer);
            }
            finally
            {
                pressed = null;
            }
        }
        Pick(index);
    }

    // The item a press on a Simple Combo's list selects, while the press moves the focus to it.
    private int? pressed;

    // Its release is the press's: the list's own release would pick the item a second time.
    private void ReleaseList(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Source is Visual source && IsInList(source))
            e.Handled = true;
    }

    private bool IsInList(Visual source) =>
        listBorder is { } list && (ReferenceEquals(source, list) || list.IsVisualAncestorOf(source));

    // A Style's view, as the combo is made and from code: a Simple Combo's template and presses on its list, a Dropdown Combo's
    // completion panel, and an edit box at every style except Dropdown List. Each sets up its own and undoes the others', so that the combo is as one
    // made with the style. The items and the selection stay. An edit box gained takes the selected item's text, and once the combo is
    // built the component's Value takes it too, quietly.
    private void ShowStyle(DropDownStyle value, bool built)
    {
        var focused = built && IsKeyboardFocusWithin;
        style = value;
        if (IsDropDownOpen)
            SetCurrentValue(IsDropDownOpenProperty, false);
        EndNarrowing();
        word.Forget();
        RemoveHandler(PointerPressedEvent, PressList);
        RemoveHandler(PointerReleasedEvent, ReleaseList);
        if (value == DropDownStyle.SimpleCombo)
        {
            Template = SimpleTemplate;
            // On the way down, so that the press is the list's before an item takes it.
            AddHandler(PointerPressedEvent, PressList, RoutingStrategies.Tunnel);
            AddHandler(PointerReleasedEvent, ReleaseList, RoutingStrategies.Tunnel);
        }
        else
            ClearValue(TemplateProperty);
        if (value == DropDownStyle.DropdownCombo)
            ItemsPanel = new FuncTemplate<Panel?>(() => panel = new CompletionPanel(this));
        else
        {
            ClearValue(ItemsPanelProperty);
            panel = null;
        }
        if (value == DropDownStyle.DropdownList)
        {
            TextSearch.SetTextBinding(this, null);
            IsEditable = false;
        }
        else if (!IsEditable)
            GainEditBox(built);
        ShowSelectedIcon();
        // The edit box that had the focus is gone or hidden: the combo keeps it, in its new edit box where it has one, which keeps the
        // component's selection; Avalonia's combo selects the whole text as its edit box takes the focus.
        if (!focused)
            return;
        ApplyTemplate();
        if (IsEditable && editBox is { IsKeyboardFocusWithin: false } box)
        {
            var (start, length) = (instance.Get(P.SelStart), instance.Get(P.SelLength));
            box.Focus(NavigationMethod.Unspecified);
            instance.Set(P.SelStart, start);
            instance.Set(P.SelLength, length);
        }
        else if (!IsKeyboardFocusWithin)
            Focus(NavigationMethod.Unspecified);
    }

    // Avalonia puts the selected item's text in the edit box it shows, and selects the first item of that text: the guard is off while
    // it reads the item's own text, and the selection is put back.
    private void GainEditBox(bool built)
    {
        var chosen = SelectedIndex;
        TextSearch.SetTextBinding(this, null);
        textFromSelection = true;
        try
        {
            IsEditable = true;
            if (SelectedIndex != chosen)
                SelectedIndex = chosen;
            if (built)
                instance.Set(P.TextValue, base.Text ?? "");
        }
        finally
        {
            TextSearch.SetTextBinding(this, noItemMatches);
            textFromSelection = false;
        }
    }

    /// <summary>
    /// The number of items.
    /// </summary>
    public int ListCount => ItemCount;

    /// <summary>
    /// The selected item; -1 for none.
    /// </summary>
    /// <exception cref="FormErrorException">Set outside -1 to <see cref="ListCount"/> - 1: 380, Invalid property value.</exception>
    /// <remarks>
    /// Setting it raises Changed, SelectionChanged, then Click when it moves the selection, and none when it does not.
    /// </remarks>
    public int ListIndex
    {
        get => pressed ?? SelectedIndex;
        set
        {
            if (value < -1 || value >= ItemCount)
                throw new FormErrorException(FormError.InvalidPropertyValue);
            if (value == SelectedIndex)
                return;
            SelectedIndex = value;
            if (value >= 0)
                top.MoveTo(value, raise: false);
            Chose();
        }
    }

    /// <summary>
    /// The <see cref="TextItem.Value"/> of the item at <see cref="ListIndex"/>, or <c>Null</c> where there is none. An RD-VBA addition.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set to a value that no item has: 380, Invalid property value. Set to an object or an array: 13, Type mismatch. Nothing changes.
    /// </exception>
    /// <remarks>
    /// Setting it sets <see cref="ListIndex"/> to the item that has the value, with the same events: the selected item where that has it, and
    /// else the first. Two values are the same where their texts are, without regard to case. A value with no text (<c>Null</c>,
    /// <c>Empty</c> or "") that no item has selects none.
    /// </remarks>
    public new FormValue SelectedValue
    {
        get => ListMembers.ValueAt(instance, ListIndex);
        set => ListIndex = ListMembers.IndexOfValue(instance.Get(P.Items), ListIndex, value);
    }

    /// <summary>
    /// The combo's text: a Dropdown List's selected item, or "" with none; the edit box's otherwise.
    /// </summary>
    public new string Text => style == DropDownStyle.DropdownList
        ? SelectedIndex >= 0 && SelectedIndex < ItemCount ? Items[SelectedIndex] as string ?? "" : ""
        : base.Text ?? "";

    /// <summary>
    /// Sets the combo's text, as code's <c>Value</c> does.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <exception cref="FormErrorException">
    /// On a Dropdown List, no item's whole text is <paramref name="text"/>: 383, described "'Value' property is read-only".
    /// </exception>
    /// <remarks>
    /// On a Dropdown List it selects the first item whose whole text it is, without regard to case. It raises Changed and
    /// SelectionChanged where that moves the selection, and Click every time, even where that item is selected already. Otherwise the
    /// component's <c>Value</c> takes it, the selection clears even where it is an item's text, and Changed is raised, once, then
    /// SelectionChanged where an item was selected; nothing happens where it is the text already, compared exactly.
    /// </remarks>
    public void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (style == DropDownStyle.DropdownList)
        {
            var index = -1;
            for (var i = 0; i < ItemCount && index < 0; i++)
                if (string.Equals(Items[i] as string, text, StringComparison.OrdinalIgnoreCase))
                    index = i;
            if (index < 0)
                throw new FormErrorException(FormError.PropertyIsReadOnly("Value"));
            var moved = index != SelectedIndex;
            SelectedIndex = index;
            top.MoveTo(index, raise: false);
            if (moved)
                Chose();
            else
                RDFormsControl.Raise(this, Events.Click);
            return;
        }
        if (string.Equals(base.Text ?? "", text, StringComparison.Ordinal))
            return;
        SelectedIndex = -1;
        instance.Set(P.TextValue, text);
    }

    /// <summary>
    /// The component's <c>SelStart</c>: where the edit box's selection starts, or its caret's place where nothing is selected; 0 is
    /// before the first character.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set below 0 or above 65535, or read or set on a Dropdown List, which has no edit box: 380, Invalid property value.
    /// </exception>
    /// <remarks>
    /// As a single-line TextBox's <c>SelStart</c>. A text from code, or an item chosen with <see cref="ListIndex"/>, leaves nothing
    /// selected, the caret before the first character.
    /// </remarks>
    public int SelStart
    {
        get => (int)EditSelection(P.SelStart);
        set => SetEditSelection(P.SelStart, value);
    }

    /// <summary>
    /// The component's <c>SelLength</c>: the number of characters selected in the edit box, from <see cref="SelStart"/>.
    /// </summary>
    /// <exception cref="FormErrorException">
    /// Set below 0 or above 65535, or read or set on a Dropdown List: 380, Invalid property value.
    /// </exception>
    /// <remarks>
    /// As a single-line TextBox's <c>SelLength</c>.
    /// </remarks>
    public int SelLength
    {
        get => (int)EditSelection(P.SelLength);
        set => SetEditSelection(P.SelLength, value);
    }

    /// <summary>
    /// The component's <c>SelText</c>: the text selected in the edit box; "" where nothing is selected.
    /// </summary>
    /// <exception cref="ArgumentNullException">Set to <see langword="null"/>.</exception>
    /// <exception cref="FormErrorException">Read or set on a Dropdown List: 380, Invalid property value.</exception>
    /// <remarks>
    /// As a single-line TextBox's <c>SelText</c>: setting it puts the text in place of the selection, the caret after it, and raises
    /// Changed once, even where the text does not change. Where an item is selected, it selects none, <see cref="ListIndex"/> -1.
    /// </remarks>
    public string SelText
    {
        get => (string)EditSelection(P.SelText);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            SetEditSelection(P.SelText, value);
        }
    }

    private object EditSelection(PropertyDefinition property) =>
        instance.TryGet(property, out var value) ? value! : throw new FormErrorException(FormError.InvalidPropertyValue);

    private void SetEditSelection(PropertyDefinition property, object value)
    {
        if (!instance.TrySet(property, value))
            throw new FormErrorException(FormError.InvalidPropertyValue);
    }

    // The component's selection, in the edit box. The caret goes to the selection's end first: setting it empties the selection. A
    // combo whose template is not applied yet has no edit box: the selection goes to it when it has one.
    private void ShowSelection()
    {
        if (!IsEditable || editBox is not { } box)
            return;
        var length = (box.Text ?? "").Length;
        var start = Math.Min(instance.Get(P.SelStart), length);
        var end = Math.Min(start + instance.Get(P.SelLength), length);
        selecting = true;
        try
        {
            box.CaretIndex = end;
            box.SelectionStart = start;
            box.SelectionEnd = end;
        }
        finally
        {
            selecting = false;
        }
    }

    // The user's selection in the edit box, from its anchor to its caret, goes to the component.
    private void TakeSelection(TextBox box)
    {
        selecting = true;
        try
        {
            instance.Set(P.SelStart, Math.Min(box.SelectionStart, box.SelectionEnd));
            instance.Set(P.SelLength, Math.Abs(box.SelectionEnd - box.SelectionStart));
        }
        finally
        {
            selecting = false;
        }
    }

    private void TakeSelection(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!selecting && !textFromComponent && !textFromSelection && sender is TextBox box
            && (e.Property == TextBox.SelectionStartProperty || e.Property == TextBox.SelectionEndProperty || e.Property == TextBox.CaretIndexProperty))
            TakeSelection(box);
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
        var selected = SelectedIndex;
        var added = new ListItem(item).In(instance);
        Items.Insert(at, added.Text);
        var items = instance.Get(P.Items);
        Write([.. items.Take(at), added, .. items.Skip(at)]);
        newIndex = at;
        // The selection moves down with its item, and is set again.
        if (selected >= 0 && at <= selected)
            top.MoveTo(SelectedIndex, raise: false);
    }

    /// <summary>
    /// Removes an item.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 5, Invalid procedure call or argument.</exception>
    public void RemoveItem(int index)
    {
        if (index < 0 || index >= ItemCount)
            throw new FormErrorException(FormError.InvalidProcedureCall);
        Report(() =>
        {
            Items.RemoveAt(index);
            var items = instance.Get(P.Items);
            Write([.. items.Take(index), .. items.Skip(index + 1)]);
            newIndex = -1;
        });
    }

    /// <summary>
    /// Removes every item, as VB's <c>Clear</c> does.
    /// </summary>
    public new void Clear()
    {
        Report(() =>
        {
            Items.Clear();
            Write([]);
            newIndex = -1;
        });
    }

    /// <summary>
    /// The index of the item the last <see cref="AddItem"/> added; -1 where none was added, and after a <see cref="RemoveItem"/>, a
    /// <see cref="Clear"/> or <c>Items</c> of the component with other texts.
    /// </summary>
    public int NewIndex => newIndex;

    string IRDFormsList.Text => Text;

    /// <summary>
    /// Gets an item's text, as code's <c>List(Index)</c> does.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <returns>The item's text, or "" for an index outside the items.</returns>
    public string GetList(int index) => ListMembers.ItemAt(Items, index);

    /// <summary>
    /// Sets an item's text, as code's <c>List(Index) = text</c> does. The item keeps the value it was given, its icon and its selection. Where the
    /// item is the selected one, the combo's <c>Value</c> is the new text, a Dropdown List's and the edit box's, and the combo raises Changed.
    /// Another item's leaves the edit box as it is, and raises nothing.
    /// </summary>
    /// <param name="index">The item's index, from 0.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="FormErrorException"><paramref name="index"/> is outside the items: 381, Invalid property array index.</exception>
    public void SetList(int index, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ListMembers.Require(ItemCount, index);
        var item = instance.Get(P.Items)[index];
        Show(ListMembers.With(instance, index, item.Cells.Count > 0 ? item.WithCell(0, FormValue.FromString(text)) : item with { Text = text }));
    }

    // The text the selected item was chosen by, where it is the item's in another case; null otherwise. A Dropdown List shows the item's.
    internal string? Assigned { get; private set; }

    // Selects an item by its text, whose case the edit box keeps, with the events of ListIndex.
    internal void Choose(int index, string text)
    {
        var moved = index != SelectedIndex;
        var before = Text;
        SelectedIndex = index;
        if (IsEditable && base.Text != text)
        {
            // Matched against the items, the text keeps the item selected, but for one that comes before it and differs in case only.
            textFromSelection = true;
            TextSearch.SetTextBinding(this, null);
            try
            {
                base.Text = text;
                if (SelectedIndex != index)
                    SelectedIndex = index;
                instance.Set(P.TextValue, base.Text ?? "");
            }
            finally
            {
                TextSearch.SetTextBinding(this, noItemMatches);
                textFromSelection = false;
            }
        }

        Assigned = Text == text ? null : text;
        if (moved)
        {
            top.MoveTo(index, raise: false);
            Chose();
        }
        else if (Text != before)
            ValueEvents.Changed(this);
    }

    void IRDFormsList.SetItem(int index, ListItem item, bool chosen)
    {
        var items = ListMembers.With(instance, index, item);
        if (!chosen)
        {
            Show(items);
            return;
        }

        Replace(items);
        Chose();
    }

    void IRDFormsList.SetItems(IReadOnlyList<ListItem> items)
    {
        ListItem[] rows = [.. items.Select(item => item.In(instance))];
        if (SelectedIndex >= 0 && SelectedIndex < rows.Length)
        {
            Show(rows);
            newIndex = -1;
            return;
        }

        Clear();
        instance.Set(P.Items, rows);
    }

    // The columns its list shows, and each item's text and value by them.
    private void ShowColumns()
    {
        if (Items.Count == instance.Get(P.Items).Count && ListMembers.Refitted(instance) is { } items)
            Show(items);
        icons.TakeRows(instance.Get(P.Columns), instance.Get(P.Items));
        icons.ShowAll(this);
        if (isDropped)
            Drop();
    }

    // The combo raises Changed where the items change its text.
    private void Show(IReadOnlyList<ListItem> items) => Report(() => Replace(items));

    // Puts items in the places of its own. The selected index, which is one of theirs or -1, stays, and the combo raises nothing.
    private void Replace(IReadOnlyList<ListItem> items)
    {
        var selected = SelectedIndex;
        // Selecting the item again is a choice of it: the edit box and the component take its new text quietly (see OnPropertyChanged).
        textFromComponent = true;
        try
        {
            ListMembers.Show(items, Items);
            if (SelectedIndex != selected)
                SelectedIndex = selected;
        }
        finally
        {
            textFromComponent = false;
        }
        Write(items);
        top.MoveTo(Math.Max(SelectedIndex, 0), raise: false);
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
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        RDFormsDropDown.NameButton(e);
        if (editBox is { } old)
            old.PropertyChanged -= TakeSelection;
        // The edit box is one line, at a combo's height, too short for a TextBox's own padding.
        editBox = e.NameScope.Find<TextBox>("PART_EditableTextBox");
        listBorder = e.NameScope.Find<Border>("PART_List");
        popup = style == DropDownStyle.SimpleCombo ? null : e.NameScope.Find<Popup>("PART_Popup");
        dropped = (popup?.Child as Border)?.Child as ScrollViewer;
        // The list is scrolled to the top: a Simple Combo's always, a dropping list's while it is open and not narrowed. A closed
        // popup's viewer keeps the extent it last had, which says nothing of the top.
        top.Attach(style == DropDownStyle.SimpleCombo ? listBorder?.Child as ScrollViewer : isDropped && narrowed is null ? dropped : null);
        if (editBox is not { } box)
            return;
        box.PropertyChanged += TakeSelection;
        ShowSelection();
        box.IsReadOnly = locked;
        box.MaxLength = instance.Get(P.MaxLength);
        box.TextAlignment = RDFormsTextBox.ToAvalonia(instance.Get(P.Alignment));
        ShowSimpleBorder();
        box.MinHeight = 0;
        box.Padding = new Thickness(2, 0);
        box.VerticalContentAlignment = VerticalAlignment.Center;
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(box, ScrollBarVisibility.Hidden);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        // Typing clears the selection, and the box keeps what was typed: the Changed is the text's.
        if (change.Property == SelectedItemProperty && IsEditable && !textFromSelection && !textFromTyping)
        {
            // The selected item's own text goes in the box, so the guard is off while Avalonia reads it.
            var chosen = SelectedIndex;
            textFromSelection = true;
            TextSearch.SetTextBinding(this, null);
            try
            {
                base.OnPropertyChanged(change);
                // Avalonia matched that text against every item without regard to case, and selected the first match: for an item
                // whose text another shares, the wrong one.
                if (SelectedIndex != chosen)
                    SelectedIndex = chosen;
                // A choice is no Changed: the component takes the item's text quietly. It selects nothing, the caret before the first
                // character, even where the text is the same; a user's pick then selects the whole text.
                instance.Set(P.TextValue, base.Text ?? "");
                instance.Set(P.SelStart, 0);
            }
            finally
            {
                TextSearch.SetTextBinding(this, noItemMatches);
                textFromSelection = false;
            }
            return;
        }
        if (change.Property == TextProperty && IsEditable && !textFromSelection && !textFromComponent)
        {
            textFromTyping = true;
            try
            {
                base.OnPropertyChanged(change);
            }
            finally
            {
                textFromTyping = false;
            }
            // The text the user changes selects nothing in the component: the edit box's caret, which a deletion leaves in place, is
            // put back.
            selecting = true;
            try
            {
                instance.Set(P.TextValue, base.Text ?? "");
            }
            finally
            {
                selecting = false;
            }
            if (editBox is { } box)
                TakeSelection(box);
            if (style == DropDownStyle.DropdownCombo && editBox?.IsKeyboardFocusWithin == true)
                Narrow(base.Text ?? "");
            return;
        }
        base.OnPropertyChanged(change);
        if (change.Property == IsDropDownOpenProperty)
        {
            // A Simple Combo's list is always shown: it has nothing to drop, and raises no DropDown. A Locked combo's list does not drop.
            if (change.GetNewValue<bool>() && (style == DropDownStyle.SimpleCombo || locked))
                SetCurrentValue(IsDropDownOpenProperty, false);
            else if (change.GetNewValue<bool>())
            {
                Drop();
                isDropped = true;
                RDFormsControl.Raise(this, Events.DropDown);
                // Hidden before, or by the event's handler: the list closes before its popup opens, and leaves TopIndex alone.
                if (!RDFormsDropDown.CanShowList(this))
                {
                    isDropped = false;
                    SetCurrentValue(IsDropDownOpenProperty, false);
                }
                // The list opens, as VB6's, with its selected item in the top row, and item 0 with none; a Dropdown Combo's raises
                // Scroll where none is selected and its top moves. A list opened by typing is narrowed, and shows its matches instead.
                else if (narrowed is null)
                {
                    top.MoveTo(Math.Max(SelectedIndex, 0), raise: style == DropDownStyle.DropdownCombo && SelectedIndex < 0);
                    top.Attach(dropped);
                }
            }
            else
            {
                EndNarrowing();
                // Closing puts the selected item back in the top row, and item 0 with none, and raises nothing.
                if (isDropped)
                {
                    top.Attach(null);
                    top.MoveTo(Math.Max(SelectedIndex, 0), raise: false);
                }
                isDropped = false;
            }
        }
        else if (change.Property == SelectedIndexProperty)
        {
            Assigned = null;
            if (!searching)
                word.Forget();
            if (icons.Any)
                ShowSelectedIcon();
        }
    }

    // The text before the character being typed.
    private string typedAfter = "";

    // The user typed the last character the edit box's MaxLength allows.
    private void Typed()
    {
        var text = base.Text ?? "";
        if (!instance.Get(P.AutoTab) || !IsEditable || instance.Get(P.MaxLength) is not (> 0 and var most) || text.Length < most || text == typedAfter)
            return;
        SetCurrentValue(IsDropDownOpenProperty, false);
        Rendering.RDFormsFormView.MoveTheFocusFrom(this);
    }

    /// <summary>
    /// Whether the combo's text is that of one of its items, without regard to case: its <c>MatchFound</c>.
    /// </summary>
    public bool MatchFound => Items.OfType<string>().Contains(Text, StringComparer.OrdinalIgnoreCase);

    // Whether its MatchRequired keeps the focus in it.
    internal bool NeedsAMatch => instance.Get(P.MatchRequired) && Text.Length > 0 && !MatchFound;

    // Opens the list, as code's DropDown does, and raises DropDown as it opens. It does nothing where the list is open, on a Simple Combo, on a combo that
    // is locked, and while its form is not shown. As in MS-VBA, a combo that is disabled opens its list, and one that is hidden raises DropDown, with no
    // list to show.
    internal void ShowDropDown()
    {
        if (locked || style == DropDownStyle.SimpleCombo || TopLevel.GetTopLevel(this) is not { IsVisible: true })
            return;
        SetCurrentValue(IsDropDownOpenProperty, true);
    }

    // A dropping list is sized as VB6's: its rows, ListRows at most and one where it has no item, at the combo's width.
    private void Drop()
    {
        MaxDropDownHeight = DropDownRows * Row + DropDownBorder;
        if (popup is null)
            return;
        popup.MinHeight = Row + DropDownBorder;
        // A list with columns is as wide as they are, with room for its scroll bar, and never narrower than the combo.
        var columns = instance.Get(P.Columns).Sum(column => column.Width);
        var width = instance.Get(P.ListWidth);
        popup.MinWidth = width > 0 ? width : Bounds.Width;
        popup.MaxWidth = width > 0 ? width : columns > 0 ? Math.Max(Bounds.Width, columns + ScrollBarRoom) : Bounds.Width;
    }

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        container.Height = Row;
        icons.Show(container, item, index);
        ShowNarrowing(container, index);
        dropDown.Prepare(container);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => dropDown.CreatePeer();

    // A Dropdown List's box shows the selected item's icon. A new template each time, so that the box is drawn again: two items of the
    // same text are the same box item.
    private void ShowSelectedIcon() =>
        SelectionBoxItemTemplate = style == DropDownStyle.DropdownList && icons.Any
            ? new FuncDataTemplate<object?>((item, _) => new ItemView(item as string ?? "", icons.At(SelectedIndex)))
            : null;

    /// <inheritdoc/>
    public override bool UpdateSelectionFromEvent(Control container, RoutedEventArgs eventArgs)
    {
        var before = SelectedIndex;
        if (!base.UpdateSelectionFromEvent(container, eventArgs))
            return false;
        // An item picked with the mouse is Click, even the one already selected.
        if (eventArgs is PointerEventArgs)
            Picked(moved: SelectedIndex != before);
        return true;
    }

    /// <inheritdoc/>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        // A Dropdown List completes the word its characters add up; Avalonia's own search would match them as a prefix only.
        if (style != DropDownStyle.DropdownList)
        {
            base.OnTextInput(e);
            return;
        }
        if (e.Handled || string.IsNullOrEmpty(e.Text) || ItemCount == 0)
            return;
        e.Handled = true;
        if (locked)
            return;
        foreach (var character in e.Text)
            Search(character);
    }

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
        if (IsDropDownOpen)
            ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
        Picked(moved: true);
    }

    // A Dropdown Combo's typed text narrows its list to the items it matches, opening it. Where none matches, the list closes once the
    // box has taken the key, so that the closing does not select the text of the box.
    private void Narrow(string text)
    {
        var matches = MatchesOf(text);
        if (matches.Count == 0)
        {
            if (narrowed is not null)
                Dispatcher.UIThread.Post(CloseUnmatched);
            return;
        }
        // A narrowed list shows its matches from its first row, not its top.
        if (narrowed is null)
            top.Attach(null);
        narrowed = matches;
        highlighted = 0;
        if (!IsDropDownOpen)
            SetCurrentValue(IsDropDownOpenProperty, true);
        ShowNarrowing();
    }

    // The items a typed text matches, by the combo's MatchEntry, best first.
    private List<int> MatchesOf(string text) => instance.Get(P.MatchEntry) switch
    {
        MatchEntry.Complete => ItemCompletion.Matches(Items, text),
        MatchEntry.FirstLetter when text.Length > 0 => ListSearch.StartingWith(Items, text[0]),
        _ => [],
    };

    private void CloseUnmatched()
    {
        if (narrowed is null || !IsDropDownOpen || MatchesOf(base.Text ?? "").Count > 0)
            return;
        var (start, end) = editBox is { } box ? (box.SelectionStart, box.SelectionEnd) : (0, 0);
        SetCurrentValue(IsDropDownOpenProperty, false);
        if (editBox is { } closed)
        {
            closed.SelectionStart = start;
            closed.SelectionEnd = end;
        }
    }

    private void EndNarrowing()
    {
        if (narrowed is null)
            return;
        narrowed = null;
        ShowNarrowing();
        if (isDropped)
            top.Attach(dropped);
    }

    private void ShowNarrowing()
    {
        foreach (var container in GetRealizedContainers())
            ShowNarrowing(container, IndexFromContainer(container));
        panel?.InvalidateArrange();
        if (narrowed is { } matches && ContainerFromIndex(matches[highlighted]) is { } best)
        {
            // Arranged first, so that the match is brought into view where it is now, best first, and not where its item was.
            panel?.UpdateLayout();
            best.BringIntoView();
        }
    }

    // An item the text does not match is hidden; the highlighted match is drawn in the highlight's colours.
    private void ShowNarrowing(Control container, int index)
    {
        if (narrowed is null || narrowed.Contains(index))
            container.ClearValue(IsVisibleProperty);
        else
            container.IsVisible = false;
        if (container is not TemplatedControl item)
            return;
        if (narrowed is { } matches && matches[highlighted] == index)
        {
            item.Background = ComponentBinding.Brush(this, SystemColor.Highlight);
            item.Foreground = ComponentBinding.Brush(this, SystemColor.HighlightText);
        }
        else
        {
            item.ClearValue(BackgroundProperty);
            item.ClearValue(ForegroundProperty);
        }
    }

    // Where an item goes in the open list: a narrowed list's matches first, best first, then the items in their order.
    internal int RankOf(Control container)
    {
        var index = IndexFromContainer(container);
        if (narrowed is not { } matches)
            return index;
        var rank = matches.IndexOf(index);
        return rank >= 0 ? rank : matches.Count + index;
    }

    private void Choose(int index)
    {
        SetCurrentValue(IsDropDownOpenProperty, false);
        Pick(index);
    }

    private void Pick(int index)
    {
        var moved = index != SelectedIndex;
        SelectedIndex = index;
        Picked(moved);
    }

    // Up and Down move the selection at once, list open or closed, and raise Click when they move it; Enter in the open list only
    // closes it. Avalonia moves only the focus in an open list, and from no selection Up selects nothing, where VB's selects the
    // first item.
    private void TakeKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) || ItemCount == 0)
            return;
        // A narrowed list's keys move its highlight and choose, and leave the text as typed until then.
        if (narrowed is { } matches && IsDropDownOpen)
        {
            if (e.Key == Key.Enter)
                Choose(matches[highlighted]);
            else if (e.Key is Key.Up or Key.Down)
            {
                highlighted = Math.Clamp(highlighted + (e.Key == Key.Down ? 1 : -1), 0, matches.Count - 1);
                ShowNarrowing();
            }
            else
                return;
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter && IsDropDownOpen)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
            e.Handled = true;
            return;
        }
        if (e.Key is not (Key.Up or Key.Down))
            return;
        e.Handled = true;
        if (locked)
            return;
        var index = SelectedIndex < 0 ? 0 : Math.Clamp(SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, ItemCount - 1);
        if (index == SelectedIndex)
            return;
        SelectedIndex = index;
        if (IsDropDownOpen)
            ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
        Picked(moved: true);
    }

    // A choice puts the item's text in the edit box selected, so that a key typed next replaces it. A Simple Combo's pick leaves the
    // focus in its edit box: what is typed next goes there. It raises Changed, SelectionChanged, then Click, where it moved the
    // selection, and Click alone where it did not.
    private void Picked(bool moved)
    {
        if (style == DropDownStyle.SimpleCombo && editBox is { IsFocused: false } box)
            box.Focus(NavigationMethod.Pointer);
        if (IsEditable)
            editBox?.SelectAll();
        if (moved)
            Chose();
        else
            RDFormsControl.Raise(this, Events.Click);
    }

    // An item chosen, or none, by the user or from code: Changed and SelectionChanged, then the Click VB6 raises for it, which an RDForms
    // form does not hear. Its Changed is the selection's: VB6 raises no Change for it.
    private void Chose()
    {
        itemSelected = SelectedIndex >= 0;
        if (style == DropDownStyle.DropdownList && instance.Get(P.AutoSize))
            Fit();
        ValueEvents.Selected(this, click: true);
    }

    // A text typed, from code or by SelText, or a change of the items, that left no item selected where one was: the selection changed
    // too, after the text's Changed where the text changed.
    private void SelectionLeft()
    {
        if (!itemSelected || SelectedIndex >= 0)
            return;
        itemSelected = false;
        RDFormsControl.Raise(this, Events.SelectionChanged);
    }

    // A change of the combo's items that can change its text or leave no item selected, which it reports once it is done.
    private void Report(Action change)
    {
        var before = Text;
        var selected = SelectedIndex >= 0;
        change();
        if (Text != before)
        {
            // A text that went with the selected item is the selection's change, as a list's is: VB6 raises nothing for it.
            if (selected && SelectedIndex < 0)
                ValueEvents.Unselected(this);
            else
                ValueEvents.Changed(this);
        }
        SelectionLeft();
    }

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        Show(e);
        if (instance.Get(P.AutoSize) && !ComponentBinding.IsReapplying(instance) && (ReferenceEquals(e.Property, P.AutoSize) || !Equals(e.Before, e.After)
            && (ReferenceEquals(e.Property, P.TextValue) || ReferenceEquals(e.Property, P.Font) || ReferenceEquals(e.Property, P.DropDownStyle))))
            Fit();
    }

    // What the combo draws beside its text: its border, its padding and its button, with room for the caret.
    private const double BesideTheText = 28;

    // The width of its text, or a letter's, and the height of a row; a Simple Combo keeps its height, which is its list's.
    private void Fit()
    {
        var text = ButtonFit.TextSize(instance.Get(P.Font), Text is { Length: > 0 } shown ? shown : "W", double.PositiveInfinity);
        instance.Set(P.Width, text.Width + BesideTheText);
        if (style != DropDownStyle.SimpleCombo)
            instance.Set(P.Height, EditHeight);
    }

    // A Simple Combo's edit box and list have a border each.
    private void ShowSimpleBorder()
    {
        if (style != DropDownStyle.SimpleCombo || editBox is not { } box || listBorder is not { } list)
            return;
        list.BorderThickness = box.BorderThickness = BorderThickness;
        list.Padding = new Thickness(2 - BorderThickness.Left);
        if (IsSet(BorderBrushProperty))
            box.BorderBrush = BorderBrush;
        else
            box.ClearValue(BorderBrushProperty);
    }

    private void Show(ComponentPropertyChangedEventArgs e)
    {
        if (ReferenceEquals(e.Property, P.TextValue))
        {
            var text = (string)e.After!;
            var replaced = ReferenceEquals(e.AssignedProperty, P.SelText);
            if (IsEditable && !textFromSelection && (replaced && SelectedIndex >= 0 || (base.Text ?? "") != text))
            {
                // SelText selects no item; the item's text is not the component's.
                textFromComponent = textFromTyping = true;
                try
                {
                    if (replaced)
                        SelectedIndex = -1;
                    base.Text = text;
                }
                finally
                {
                    textFromComponent = textFromTyping = false;
                }
            }
            // A choice's Changed is raised for the choice, not for the text it brings.
            if (IsEditable && !textFromSelection)
            {
                ValueEvents.Changed(this, e);
                SelectionLeft();
            }
        }
        else if (ReferenceEquals(e.Property, P.SelStart) || ReferenceEquals(e.Property, P.SelLength))
        {
            if (!selecting)
                ShowSelection();
        }
        else if (ReferenceEquals(e.Property, P.SelText))
        {
            // Made from the text and the selection, which show it.
        }
        else if (ReferenceEquals(e.Property, P.Items))
        {
            var items = (IReadOnlyList<ListItem>)e.After!;
            icons.Take([.. items.Select(item => item.Icon)]);
            icons.TakeRows(instance.Get(P.Columns), items);
            icons.ShowAll(this);
            ShowSelectedIcon();
            // With the texts it shows, as an item takes another tag or icon, or as the combo joins a tree or takes a new theme, it keeps its
            // selection.
            if (writingList || ListMembers.AreShown(items, Items))
                return;
            Report(() =>
            {
                Items.Clear();
                foreach (var item in items)
                    Items.Add(item.Text);
                newIndex = -1;
                top.Keep();
            });
        }
        else if (ReferenceEquals(e.Property, P.Locked))
        {
            locked = (bool)e.After!;
            if (editBox is { } box)
                box.IsReadOnly = locked;
            if (locked && IsDropDownOpen)
                SetCurrentValue(IsDropDownOpenProperty, false);
        }
        else if (ReferenceEquals(e.Property, P.Columns) || ReferenceEquals(e.Property, P.ValueMember) || ReferenceEquals(e.Property, P.DisplayMember))
            ShowColumns();
        else if (ReferenceEquals(e.Property, P.MatchEntry))
        {
            // Read as a character is typed.
        }
        else if (ReferenceEquals(e.Property, P.MaxLength))
        {
            if (editBox is { } box)
                box.MaxLength = (int)e.After!;
        }
        else if (ReferenceEquals(e.Property, P.Alignment))
        {
            BoxLook.Align(this, (Model.TextAlignment)e.After!);
            if (editBox is { } box)
                box.TextAlignment = RDFormsTextBox.ToAvalonia((Model.TextAlignment)e.After!);
        }
        else if (ReferenceEquals(e.Property, P.ListRows) || ReferenceEquals(e.Property, P.ListWidth))
        {
            if (isDropped)
                Drop();
        }
        else if (ReferenceEquals(e.Property, P.DropDownStyle))
        {
            if ((DropDownStyle)e.After! == style)
                return;
            ShowStyle((DropDownStyle)e.After!, built: true);
            // A Simple Combo's height is snapped to its rows; another's is the component's.
            if (style == DropDownStyle.SimpleCombo)
                Snap(instance.Get(P.Height), null);
            else
                ComponentBinding.ApplyCommon(this, P.Height, instance.Get(P.Height));
        }
        else if (style == DropDownStyle.SimpleCombo && ReferenceEquals(e.Property, P.Height))
        {
            if (!snapping)
                Snap((double)e.After!, Equals(e.Before, e.After) ? null : (double)e.Before!);
        }
        else if (style == DropDownStyle.SimpleCombo && ReferenceEquals(e.Property, P.IntegralHeight) && !Equals(e.Before, e.After))
            Snap(instance.Get(P.Height), null);
        else if (ReferenceEquals(e.Property, P.Font) && !Equals(e.Before, e.After))
        {
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
            if (style == DropDownStyle.SimpleCombo)
                Refont((FormFont)e.Before!);
            else
                ShowRows();
        }
        else if (BoxLook.Apply(this, instance, e.Property))
            ShowSimpleBorder();
        else
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
    }

    // Set while a Simple Combo writes back the height it takes.
    private bool snapping;

    // A Simple Combo's height, as measured with VB6, from the form or, with the height it had, from code. The height asked is whole
    // pixels first. Where it is no more than the edit box's, the edit box alone, from the form; from code, it is ignored, and the
    // combo keeps the pixels it has. Where IntegralHeight is True, the list is whole rows, and the edit box alone where not one fits;
    // otherwise the list takes the rest, and the edit box is alone where its list would be its border or less. The height asked is
    // kept where it rounds to the pixels taken; otherwise the component's Height takes them.
    private void Snap(double asked, double? before)
    {
        var pixels = Math.Round(asked, MidpointRounding.AwayFromZero);
        var (edit, row) = (EditHeight, Row);
        double taken;
        if (pixels <= edit)
            taken = before is { } kept ? Math.Round(kept, MidpointRounding.AwayFromZero) : edit;
        else if (instance.Get(P.IntegralHeight))
            taken = Math.Floor((pixels - edit - ListBorder) / row) is var rows and >= 1 ? edit + ListBorder + rows * row : edit;
        else
            taken = pixels - edit <= ListBorder ? edit : pixels;
        Height = taken;
        var stored = taken == pixels ? asked : taken;
        if (instance.Get(P.Height) == stored)
            return;
        snapping = true;
        try
        {
            instance.Set(P.Height, stored);
        }
        finally
        {
            snapping = false;
        }
    }

    // A font from code sizes the edit box and the rows to it, and keeps the list's pixels, as VB6 does; where IntegralHeight is True,
    // the height then snaps to the new rows.
    private void Refont(FormFont before)
    {
        var list = Math.Max(0, instance.Get(P.Height) - (FormFonts.LineHeight(before) + EditBeyondRow));
        if (editBox is { } box)
            box.Height = EditHeight;
        ShowRows();
        Snap(EditHeight + list, null);
    }

    private void ShowRows()
    {
        foreach (var container in GetRealizedContainers())
            container.Height = Row;
    }

    // Gives the component the items the combo shows, in place of its own.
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
}

// A Dropdown Combo's open list: its items one under the other, in the combo's order of them, a narrowed list's matches first.
internal sealed class CompletionPanel(RDFormsComboBox combo) : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var (width, height) = (0d, 0d);
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            width = Math.Max(width, child.DesiredSize.Width);
            height += child.DesiredSize.Height;
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var top = 0d;
        foreach (var child in Children.OrderBy(combo.RankOf))
        {
            child.Arrange(new Rect(0, top, finalSize.Width, child.DesiredSize.Height));
            top += child.DesiredSize.Height;
        }
        return finalSize;
    }
}
