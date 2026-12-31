// Derived from HexIDE (https://github.com/hexide-io/HexIDE), commit ae17f1db.
// Copyright (c) 2024 Bartosz Korczyński. Copyright (c) 2026 The HexIDE Authors. MIT License; see NOTICE.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using ScrollBars = RDCore.Forms.Model.ScrollBars;
using ModelTextAlignment = RDCore.Forms.Model.TextAlignment;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// A VB TextBox: a <see cref="TextBox"/> that shows a <see cref="ComponentClasses.TextBox"/> component.
/// </summary>
/// <remarks>
/// <para>
/// The component's <c>Value</c> is the box's text: typing sets it, and a change to it from code shows in the box. <c>Changed</c> is raised
/// from the component's <c>Value</c>, whichever way it changed, and only when it changed, except that each step of a <c>SelText</c>
/// raises one, whether or not it changed the text.
/// </para>
/// <para>
/// The component's <c>SelStart</c> and <c>SelLength</c> are the box's selection: a selection set from code shows in the box, and the
/// user's sets them.
/// </para>
/// <para>
/// Where <c>AutoSize</c> is True, a single-line box takes the size of its text as it changes, and a multi-line one keeps its width and takes the
/// height of its lines, or is a letter wide where it has no text. Where <c>AutoTab</c> is True, typing the last character <c>MaxLength</c>
/// allows moves the focus as Tab does. Where <c>TabKeyBehavior</c> is True, Tab types a tab in a multi-line box.
/// </para>
/// <para>
/// It raises KeyDown, KeyPress and KeyUp. A character typed is a KeyPress first, with its <c>KeyAscii</c>: a handler that sets it to
/// 0 cancels the character, and one that sets another code types that character instead. Backspace is KeyAscii 8, and Ctrl+A is 1.
/// <c>KeyAscii</c> is the character's UTF-16 code, negative past U+7FFF as <c>AscW</c> gives it. A character of two code units, such as
/// an emoji, is typed with no KeyPress. On a VB6 form that is not ported, <c>KeyAscii</c> is the character's code in the ANSI code page, as
/// <c>Asc</c> gives it.
/// Where its form's <c>KeyPreview</c> is True, the form raises each of them first: a KeyCode the form sets to 0 in KeyDown raises no
/// KeyDown on the box, and the box's KeyPress has the KeyAscii the form's left.
/// A KeyCode of 0 left by the box's own KeyDown stops the key: it does nothing and raises no KeyPress, and KeyUp is still raised.
/// It raises Click, DblClick, GotFocus, LostFocus, MouseDown, MouseMove and MouseUp, MouseUp before Click.
/// </para>
/// </remarks>
public sealed class RDFormsTextBox : TextBox, IRaisesKeyEvents
{
    private readonly ComponentInstance instance;

    // Set while the box's text goes to the component, or the component's comes to the box.
    private bool syncing;

    // Set while the component's selection goes to the box, and the box's to the component.
    private bool selecting;

    static RDFormsTextBox()
    {
        ControlEvents.AttachMouse<RDFormsTextBox>(DblClick.InPlaceOfMouseDown);
        ControlEvents.AttachClick<RDFormsTextBox>(ClickRelease.Anywhere);
        ControlEvents.AttachFocus<RDFormsTextBox>();
        KeyDownEvent.AddClassHandler<RDFormsTextBox>((box, e) =>
        {
            if (box.CodeOf(e) is { } code)
                ControlKeys.RaiseKeyDown(box, e, code);
        }, RoutingStrategies.Tunnel);
        KeyUpEvent.AddClassHandler<RDFormsTextBox>((box, e) =>
        {
            if (box.CodeOf(e) is { } code)
                ControlKeys.RaiseKeyUp(box, e, code);
        }, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Creates a box that shows a TextBox.
    /// </summary>
    /// <param name="instance">The TextBox.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="instance"/> is not a TextBox.</exception>
    public RDFormsTextBox(ComponentInstance instance)
    {
        this.instance = instance;
        Padding = new Thickness(1);
        NewLine = "\r\n";
        ComponentBinding.Bind(this, instance, ComponentClasses.TextBox, Apply);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(TextBox);

    /// <summary>
    /// The component's <c>SelStart</c>: where the selection starts, or the caret's place where nothing is selected; 0 is before the
    /// first character.
    /// </summary>
    /// <exception cref="FormErrorException">Set below 0 or above 65535: 380, Invalid property value.</exception>
    /// <remarks>
    /// A value past the end of the text puts the caret at the end. Setting it selects nothing.
    /// </remarks>
    public int SelStart
    {
        get => instance.Get(P.SelStart);
        set => Select(P.SelStart, value);
    }

    /// <summary>
    /// The component's <c>SelLength</c>: the number of characters selected, from <see cref="SelStart"/>.
    /// </summary>
    /// <exception cref="FormErrorException">Set below 0 or above 65535: 380, Invalid property value.</exception>
    /// <remarks>
    /// A value past the end of the text selects up to the end.
    /// </remarks>
    public int SelLength
    {
        get => instance.Get(P.SelLength);
        set => Select(P.SelLength, value);
    }

    /// <summary>
    /// The component's <c>SelText</c>: the selected text; "" where nothing is selected.
    /// </summary>
    /// <exception cref="ArgumentNullException">Set to <see langword="null"/>.</exception>
    /// <remarks>
    /// Setting it puts the text in place of the selection, or at the caret, and the caret after it, with nothing selected. Where the
    /// box has a <c>MaxLength</c>, what does not fit is left out. A <c>Locked</c> box takes it too. A single-line box raises Changed
    /// once, even where its text does not change, and none where nothing is selected and a text other than "" does not fit at all. A
    /// multi-line box takes it in two steps, each with its Changed: the selection is deleted, where there is one, then the text is
    /// inserted, where some of it fits.
    /// </remarks>
    public string SelText
    {
        get => instance.Get(P.SelText);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Select(P.SelText, value);
        }
    }

    // The number of lines the box's text takes: the ones it wraps count, an empty text is one, and a text that ends with a new line has an empty line
    // after it. A box that is not multi-line has one. The lines of a box that is not shown, or whose form is not, are those of a box of its size.
    internal int LineCount
    {
        get
        {
            if (!instance.Get(P.MultiLine))
                return 1;
            UpdateLayout();
            if (presenter is { IsArrangeValid: true, IsEffectivelyVisible: true, Bounds.Width: > 0 } shown)
                return shown.TextLayout.TextLines.Count;
            var beside = BorderThickness.Left + BorderThickness.Right + Padding.Left + Padding.Right
                + (ScrollViewer.GetVerticalScrollBarVisibility(this) == ScrollBarVisibility.Visible ? ScrollBarWidth : 0);
            using var layout = new TextLayout(Text ?? "", new Typeface(FontFamily, FontStyle, FontWeight), FontSize, null,
                textWrapping: TextWrapping, maxWidth: TextWrapping == TextWrapping.NoWrap ? double.PositiveInfinity : Math.Max(1, instance.Get(P.Width) - beside));
            return layout.TextLines.Count;
        }
    }

    private double ScrollBarWidth => this.TryFindResource("ScrollBarThickness", out var width) && width is double thickness ? thickness : 0;

    private void Select(PropertyDefinition property, object value)
    {
        if (!instance.TrySet(property, value))
            throw new FormErrorException(FormError.InvalidPropertyValue);
    }

    // The component's selection, in the box. The caret goes to the selection's end first: setting it empties the selection. The
    // component's selection can start or end between the CR and the LF of a new line, where the box's caret does not stop: the box
    // shows it as near as it can.
    private void ShowSelection()
    {
        var length = (Text ?? "").Length;
        var start = Math.Min(instance.Get(P.SelStart), length);
        var end = Math.Min(start + instance.Get(P.SelLength), length);
        selecting = true;
        try
        {
            CaretIndex = end;
            SelectionStart = start;
            SelectionEnd = end;
        }
        finally
        {
            selecting = false;
        }
    }

    // The user's selection, from its anchor to its caret, goes to the component.
    private void TakeSelection()
    {
        selecting = true;
        try
        {
            instance.Set(P.SelStart, Math.Min(SelectionStart, SelectionEnd));
            instance.Set(P.SelLength, Math.Abs(SelectionEnd - SelectionStart));
        }
        finally
        {
            selecting = false;
        }
    }

    // The underline and the strikethrough of its font, drawn over its text.
    private TextBoxLines? lines;

    private TextPresenter? presenter;

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        // Avalonia's presenter draws neither: they are drawn over it, in the panel that scrolls it.
        lines = null;
        presenter = e.NameScope.Find<TextPresenter>("PART_TextPresenter");
        if (presenter is { } shown && shown.GetVisualParent() is Panel panel)
        {
            lines = new TextBoxLines(shown, () => instance.Get(P.Font));
            panel.Children.Add(lines);
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // A property set as the box is made comes before its component is.
        if (instance is null)
            return;
        if (change.Property == TextProperty && !syncing)
        {
            // The text the user changes selects nothing in the component: the box's caret, which a deletion leaves in place, is put back.
            Sync(() => instance.Set(P.TextValue, Text ?? ""));
            TakeSelection();
        }
        else if ((change.Property == SelectionStartProperty || change.Property == SelectionEndProperty || change.Property == CaretIndexProperty)
            && !selecting && !syncing)
            TakeSelection();
    }

    /// <inheritdoc/>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (e.Handled || string.IsNullOrEmpty(e.Text))
            return;
        var before = Text;
        if (!ControlKeys.RaisesKeyPress(this, e.Text))
            base.OnTextInput(e);
        else
        {
            e.Handled = true;
            foreach (var character in e.Text)
            {
                var ascii = KeyPress(ControlKeys.CodeOf(this, character));
                if (ascii != 0)
                    base.OnTextInput(new TextInputEventArgs { Text = ((char)ascii).ToString() });
            }
        }
        // Not where the box was full already, and the character was not typed.
        if (instance.Get(P.AutoTab) && MaxLength > 0 && (Text ?? "").Length >= MaxLength && Text != before && IsKeyboardFocusWithin)
            RDFormsFormView.MoveTheFocusFrom(this);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!e.Handled && (e.Key == Key.Back || e.Key == Key.A && e.KeyModifiers == KeyModifiers.Control))
        {
            var ascii = KeyPress(e.Key == Key.Back ? 8 : 1);
            if (ascii == 0)
            {
                e.Handled = true;
                return;
            }
            if (ascii is not (8 or 1))
            {
                e.Handled = true;
                base.OnTextInput(new TextInputEventArgs { Text = ((char)ascii).ToString() });
                return;
            }
        }
        else if (!e.Handled && e is { Key: Key.Tab, KeyModifiers: KeyModifiers.None } && instance.Get(P.MultiLine) && instance.Get(P.TabKeyBehavior))
        {
            e.Handled = true;
            var ascii = KeyPress(9);
            if (ascii != 0)
                base.OnTextInput(new TextInputEventArgs { Text = ((char)ascii).ToString() });
            return;
        }
        // Enter and Esc, where no button took them, type nothing in a single-line box. In a multi-line one, Enter and Ctrl+Enter type
        // a new line, CR LF, unless the KeyPress cancels it or types another character. Where the box's EnterKeyBehavior is False, Enter
        // moves the focus as Tab does, unless the KeyPress cancels it.
        else if (!e.Handled && ControlKeys.AsciiOf(e) is { } code)
        {
            var ascii = KeyPress(code);
            if (code == 13 && !instance.Get(P.EnterKeyBehavior))
            {
                e.Handled = true;
                if (ascii != 0)
                    RDFormsFormView.MoveTheFocusFrom(this);
                return;
            }
            if (code is 13 or 10 && instance.Get(P.MultiLine))
            {
                e.Handled = true;
                if (ascii != 0)
                    base.OnTextInput(new TextInputEventArgs { Text = ascii is 13 or 10 ? "\r\n" : ((char)ascii).ToString() });
                return;
            }
        }
        base.OnKeyDown(e);
    }

    // The code of the character the handlers left, the form's first, the one typed where there are none, or 0 to type nothing.
    private int KeyPress(int ascii) => ControlKeys.KeyPress(this, (short)ascii) ?? 0;

    // The KeyCode of a key the box raises its events for, or none.
    private short? CodeOf(KeyEventArgs e) => !e.Handled && RDFormsControl.Owns(this, e.Source) ? KeyCodes.Of(this, e) : null;

    private void Apply(ComponentPropertyChangedEventArgs e)
    {
        Show(e);
        if (instance.Get(P.AutoSize) && !ComponentBinding.IsReapplying(instance) && (ReferenceEquals(e.Property, P.AutoSize) || !Equals(e.Before, e.After)
            && (ReferenceEquals(e.Property, P.TextValue) || ReferenceEquals(e.Property, P.Font) || ReferenceEquals(e.Property, P.WordWrap)
                || ReferenceEquals(e.Property, P.MultiLine) || ReferenceEquals(e.Property, P.ScrollBars) || ReferenceEquals(e.Property, P.PasswordChar))))
            Fit();
    }

    // The room beside the text for the caret after it.
    private const double Caret = 2;

    private void Fit()
    {
        var text = instance.Get(P.TextValue);
        if (PasswordChar != '\0')
            text = new string(PasswordChar, text.Length);
        var font = instance.Get(P.Font);
        var (across, down) = (2 * (1 + Padding.Left) + Caret, 2 * (1 + Padding.Top));
        if (ScrollViewer.GetVerticalScrollBarVisibility(this) == ScrollBarVisibility.Visible)
            across += ScrollBarWidth;
        if (ScrollViewer.GetHorizontalScrollBarVisibility(this) == ScrollBarVisibility.Visible)
            down += ScrollBarWidth;
        var keepsItsWidth = instance.Get(P.MultiLine) && text.Length > 0;
        var room = keepsItsWidth && TextWrapping != TextWrapping.NoWrap ? instance.Get(P.Width) - across : double.PositiveInfinity;
        var size = ButtonFit.TextSize(font, text.Length > 0 ? text : "W", room);
        if (!keepsItsWidth)
            instance.Set(P.Width, size.Width + across);
        instance.Set(P.Height, size.Height + down);
    }

    private void Show(ComponentPropertyChangedEventArgs e)
    {
        if (ReferenceEquals(e.Property, P.TextValue))
        {
            var text = (string)e.After!;
            if (!syncing && Text != text)
                Sync(() => Text = text);
            ValueEvents.Changed(this, e);
        }
        else if (ReferenceEquals(e.Property, P.SelStart) || ReferenceEquals(e.Property, P.SelLength))
        {
            if (!syncing && !selecting)
                ShowSelection();
        }
        else if (ReferenceEquals(e.Property, P.SelText))
        {
            // Made from the text and the selection, which show it.
        }
        else if (ReferenceEquals(e.Property, P.Locked))
            IsReadOnly = (bool)e.After!;
        else if (ReferenceEquals(e.Property, P.Alignment))
            TextAlignment = ToAvalonia((ModelTextAlignment)e.After!);
        else if (ReferenceEquals(e.Property, P.MultiLine) || ReferenceEquals(e.Property, P.ScrollBars) || ReferenceEquals(e.Property, P.WordWrap))
            ApplyLines();
        else if (ReferenceEquals(e.Property, P.EnterKeyBehavior))
        {
            // Read as Enter is pressed.
        }
        else if (ReferenceEquals(e.Property, P.PasswordChar))
            PasswordChar = e.After is string { Length: 1 } character ? character[0] : '\0';
        else if (ReferenceEquals(e.Property, P.MaxLength))
            MaxLength = (int)e.After!;
        else if (!BoxLook.Apply(this, instance, e.Property))
            ComponentBinding.ApplyCommon(this, e.Property, e.After);
    }

    // A single-line box scrolls along its line with no scroll bar. A multi-line box wraps its lines unless its WordWrap is False or it has a
    // horizontal scroll bar, and scrolls down them with or without a vertical one. On a UserForm its WordWrap alone decides, and a box that wraps
    // has nothing to scroll across, so it shows no horizontal bar.
    private void ApplyLines()
    {
        var multiLine = instance.Get(P.MultiLine);
        var bars = multiLine ? instance.Get(P.ScrollBars) : ScrollBars.None;
        var horizontal = bars is ScrollBars.Horizontal or ScrollBars.Both && !(instance.IsOnUserForm && instance.Get(P.WordWrap));
        AcceptsReturn = multiLine;
        var wraps = multiLine && !horizontal && instance.Get(P.WordWrap);
        TextWrapping = wraps ? TextWrapping.Wrap : TextWrapping.NoWrap;
        ScrollViewer.SetHorizontalScrollBarVisibility(this,
            horizontal ? ScrollBarVisibility.Visible : wraps ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden);
        ScrollViewer.SetVerticalScrollBarVisibility(this,
            bars is ScrollBars.Vertical or ScrollBars.Both ? ScrollBarVisibility.Visible : ScrollBarVisibility.Hidden);
    }

    private void Sync(Action action)
    {
        syncing = true;
        try
        {
            action();
        }
        finally
        {
            syncing = false;
        }
    }

    internal static global::Avalonia.Media.TextAlignment ToAvalonia(ModelTextAlignment alignment) => alignment switch
    {
        ModelTextAlignment.RightJustify => global::Avalonia.Media.TextAlignment.Right,
        ModelTextAlignment.Center => global::Avalonia.Media.TextAlignment.Center,
        _ => global::Avalonia.Media.TextAlignment.Left,
    };
}
