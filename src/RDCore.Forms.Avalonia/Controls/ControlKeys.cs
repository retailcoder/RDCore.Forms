using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// A control's own KeyDown, KeyPress and KeyUp, as measured with VB6, native and p-code agreeing: KeyDown, then KeyPress, then what the
// key does (a list's Click, a combo's Changed), then KeyUp. Where the form's KeyPreview is True, the form raises each one first
// (FormKeys). A key with no KeyCode raises none (KeyCodes).
//  - KeyPress has the TextBox's rules: KeyAscii is the character's UTF-16 code, 0 types nothing, and another code is taken in place of the
//    character. Backspace is KeyAscii 8 and Ctrl+A is 1, and only 0 changes what they do.
//  - Space's KeyPress is raised with its KeyDown: a button takes Space as it goes down, and the window system then types no space.
//    Its KeyAscii is the space typed after it, where one is.
//  - On a button, a check box and an option button, an arrow moves the focus and raises no key event, the form's included. A button,
//    check box or option button that takes the focus raises no KeyUp for it either; another control raises its KeyUp alone.
//  - Enter and Esc raise KeyPress 13 and 27, and Ctrl+Enter 10, where no button takes them. Where one does, the control raises its
//    KeyDown alone, and the form raises nothing (RDFormsFormInside).
//  - Tab and Shift+Tab raise KeyDown 9 and no KeyPress, then the form moves the focus (RDFormsFormView), and the control that has it then
//    raises the KeyUp. Where a KeyDown handler moved the focus itself, the form moves it no further, as measured in Excel.
//  - On a VB6 form that is not ported, Tab raises none, a button that takes Enter or Esc leaves the control no KeyDown, and KeyAscii is the
//    character's code in the ANSI code page, all as measured with VB6: € is 128, and ą, which Windows-1252 has as an a, is 97 and types an a.
//  - A KeyCode of 0 that the control's own KeyDown leaves stops the key, whatever it is, as measured in Excel: it does nothing and raises
//    no KeyPress, and KeyUp is still raised. The form's 0 raises no KeyDown on the control and stops nothing, except on a scroll bar.
// The handlers go on the way down, so that they come before the control's own handling of the key.
internal static class ControlKeys
{
    // The control whose Space raised its KeyPress with its KeyDown, and the code its handlers left, for the space it may still type.
    private static (Control Control, short Code)? spacePressed;

    // The keys whose last KeyDown a KeyCode of 0 stopped, until they go down again.
    private static readonly HashSet<Key> stopped = [];

    public static void Attach<T>(bool arrowsMoveTheFocus = false) where T : Control, IRaisesKeyEvents
    {
        InputElement.KeyDownEvent.AddClassHandler<T>((control, e) => KeyDown(control, e, arrowsMoveTheFocus), RoutingStrategies.Tunnel);
        InputElement.KeyUpEvent.AddClassHandler<T>((control, e) =>
        {
            if (e.Key == Key.Space)
                spacePressed = null;
            if (Takes(control, e, arrowsMoveTheFocus) is { } code)
                RaiseKeyUp(control, e, code);
        }, RoutingStrategies.Tunnel);
        InputElement.TextInputEvent.AddClassHandler<T>(TextInput, RoutingStrategies.Tunnel);
    }

    // Raises a key event of the control, its form's first, and answers the code its handlers left: 0 where the form's KeyDown or
    // KeyPress set it to 0, and so raised none on the control.
    public static short Raise(Control control, EventDefinition definition, short code, short? shift = null)
    {
        var previewed = FormKeys.Preview(control, definition, code, shift);
        return previewed == 0 ? (short)0 : RaiseOnControl(control, definition, previewed, shift);
    }

    // Raises the control's KeyDown, its form's first where the form previews the key, stops the key where a KeyCode of 0 does, and
    // answers whether the control's own did.
    public static bool RaiseKeyDown(Control control, KeyEventArgs e, short code, bool preview = true)
    {
        var active = IFormFrame.Of(control)?.Inside.ActiveControl;
        stopped.Remove(e.Key);
        var shift = ControlEvents.ShiftOf(e.KeyModifiers);
        var previewed = preview ? FormKeys.Preview(control, Events.KeyDown, code, shift) : code;
        // Of the controls, only a scroll bar is stopped by the form's 0.
        if (previewed == 0 ? control is not RDFormsScrollBar : RaiseOnControl(control, Events.KeyDown, previewed, shift) != 0)
        {
            // SetFocus names the ActiveControl at once, and the focus follows after the key.
            if (e.Key == Key.Tab && !ReferenceEquals(active, IFormFrame.Of(control)?.Inside.ActiveControl))
                e.Handled = true;
            return false;
        }
        stopped.Add(e.Key);
        // The window system types no character for a key handled as it goes down.
        e.Handled = true;
        return previewed != 0;
    }

    // Raises the control's KeyUp, its form's first where the form previews the key.
    public static void RaiseKeyUp(Control control, KeyEventArgs e, short code, bool preview = true)
    {
        var shift = ControlEvents.ShiftOf(e.KeyModifiers);
        if (preview)
            Raise(control, Events.KeyUp, code, shift);
        else
            RaiseOnControl(control, Events.KeyUp, code, shift);
        // A button clicks as Space goes up, even where it did not take it as it went down.
        if (stopped.Contains(e.Key))
            e.Handled = true;
    }

    // Whether a KeyCode of 0 stopped this key, for a handler that takes handled keys too.
    public static bool Stopped(RoutedEventArgs e) => e is KeyEventArgs key && stopped.Contains(key.Key);

    private static short RaiseOnControl(Control control, EventDefinition definition, short code, short? shift)
    {
        FormValue[] arguments = shift is { } mask
            ? [FormValue.FromInteger(code), FormValue.FromInteger(mask)]
            : [FormValue.FromInteger(code)];
        return RDFormsControl.Raise(control, definition, arguments) is { } after && after[0].Kind == FormValueKind.Integer
            ? after[0].AsInteger()
            : code;
    }

    // Whether a control is on a VB6 form that is not ported, which runs as VB6 runs it.
    public static bool IsOnVB6Form(Control control) => RDFormsControl.GetInstance(control)?.CodeUnit == CodeUnit.VB6;

    // Whether a text typed raises a KeyPress for each of its characters: € is KeyAscii 8364, as measured in Excel. A character of two
    // UTF-16 code units has no code of its own, and is typed with none.
    public static bool RaisesKeyPress(Control control, [NotNullWhen(true)] string? text) =>
        !string.IsNullOrEmpty(text) && !text.Any(char.IsSurrogate) && text.All(character => CodeOf(control, character) != 0);

    // The KeyAscii of a character typed on a control or a form: its UTF-16 code, or its code in the ANSI code page of a VB6 form that is not
    // ported. 0 for a character that page has no single code for, which is typed with no KeyPress.
    public static short CodeOf(Control control, char character)
    {
        if (RDFormsControl.GetInstance(control)?.Ansi is not { } ansi)
            return (short)character;
        // The encoding gives a ? for a character it has nothing like.
        return ansi.GetBytes([character]) is [var code] && (code != '?' || character == '?') ? code : (short)0;
    }

    // The character a KeyPress leaves to type, the form's first: none for 0. A character past U+7FFF has a negative KeyAscii, as AscW
    // gives it, and the casts between char and short keep its 16 bits.
    public static char? KeyPress(Control control, short ascii) => Raise(control, Events.KeyPress, ascii) switch
    {
        0 => null,
        var code and > 0 and <= 255 when RDFormsControl.GetInstance(control)?.Ansi is { } ansi => ansi.GetString([(byte)code])[0],
        var code => (char)code,
    };

    // The innermost control of a component that an element is in, or none. An open list is in its own popup, whose visual tree is
    // not the control's: its way back is through its logical parents.
    public static Control? Owner(object? element)
    {
        for (var step = element as StyledElement; step is not null; step = Up(step))
            if (step is Control control && RDFormsControl.GetInstance(control) is not null)
                return control;
        return null;
    }

    // A popup's host, in its own window or in the window's overlay, goes on from its popup, in the control that opened it. A window
    // ends the walk: its host's logical parent is the window again. So does the frame of a form.
    private static StyledElement? Up(StyledElement step) => step switch
    {
        PopupRoot or OverlayPopupHost when step.Parent is { } popup => popup,
        TopLevel or IFormFrame => null,
        Visual visual => visual.GetVisualParent() ?? step.Parent,
        _ => step.Parent,
    };

    private static void KeyDown(Control control, KeyEventArgs e, bool arrowsMoveTheFocus)
    {
        if (Takes(control, e, arrowsMoveTheFocus) is not { } code || RaiseKeyDown(control, e, code))
            return;
        // Its 0 types no space, and leaves the key to the control.
        if (e.Key == Key.Space && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
            spacePressed = (control, KeyPress(control, 32) is { } character ? (short)character : (short)0);
        // Backspace and Ctrl+A type a character with no text.
        else if ((e.Key == Key.Back || e.Key == Key.A && e.KeyModifiers == KeyModifiers.Control)
                 && KeyPress(control, e.Key == Key.Back ? (short)8 : (short)1) is null)
            e.Handled = true;
        else if (AsciiOf(e) is { } ascii)
            KeyPress(control, ascii);
        // Enter that no button took clicks no button, and toggles no check box or option button.
        if (e.Key == Key.Enter && control is Button)
            e.Handled = true;
    }

    // The KeyAscii of Enter and Esc, which type no text: 13 for Enter, alone or with Shift, 10 with Ctrl, and 27 for Esc, alone or
    // with Shift. Another modifier raises no KeyPress.
    public static short? AsciiOf(KeyEventArgs e) => (e.Key, e.KeyModifiers) switch
    {
        (Key.Enter, KeyModifiers.None or KeyModifiers.Shift) => 13,
        (Key.Enter, KeyModifiers.Control) => 10,
        (Key.Escape, KeyModifiers.None or KeyModifiers.Shift) => 27,
        _ => null,
    };

    private static void TextInput(Control control, TextInputEventArgs e)
    {
        if (e.Handled || !RaisesKeyPress(control, e.Text) || !ReferenceEquals(Owner(e.Source), control))
            return;
        var typed = new System.Text.StringBuilder(e.Text.Length);
        foreach (var character in e.Text)
        {
            // The space of a Space whose KeyPress its KeyDown raised.
            if (character == ' ' && spacePressed is { } space && ReferenceEquals(space.Control, control))
            {
                spacePressed = null;
                if (space.Code != 0)
                    typed.Append((char)space.Code);
            }
            else if (KeyPress(control, CodeOf(control, character)) is { } kept)
                typed.Append(kept);
        }
        if (typed.Length == 0)
            e.Handled = true;
        else
            e.Text = typed.ToString();
    }

    // The KeyCode of a key the control raises its events for, or none.
    private static short? Takes(Control control, KeyEventArgs e, bool arrowsMoveTheFocus)
    {
        if (e.Handled || !ReferenceEquals(Owner(e.Source), control)
            || arrowsMoveTheFocus && e.KeyModifiers == KeyModifiers.None && e.Key is Key.Left or Key.Up or Key.Right or Key.Down)
            return null;
        return KeyCodes.Of(control, e);
    }
}
