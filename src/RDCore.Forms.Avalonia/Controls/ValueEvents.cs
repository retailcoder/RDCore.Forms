using Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// The events of a control's changed value, whatever changed it: the user, the program, one of its handlers, or the control's group. Every
// control with a value reports here, once its new value can be read, so that each of them raises Changed once. A list or a tab control
// whose selected item moved raises SelectionChanged after it. Where VB6 raises a Click for the change (an item, a state, an option
// chosen), click raises it last: no RDForms class that passes click declares Click, so only a Visual Basic 6.0 form that is not ported hears
// it. The window keeps the change as an edit for the control's Validated.
internal static class ValueEvents
{
    // A change of the component's property, where the value differs.
    public static void Changed(Control control, ComponentPropertyChangedEventArgs e, bool click = false)
    {
        if (!Equals(e.Before, e.After))
            Changed(control, click);
    }

    // A value the control holds itself, which the control found changed.
    public static void Changed(Control control, bool click = false) => Raise(control, selection: false, click);

    // A change of the component's property that moves the selected item, where the value differs.
    public static void Selected(Control control, ComponentPropertyChangedEventArgs e, bool click = false)
    {
        var raises = !Equals(e.Before, e.After);
        if (RDFormsControl.GetInstance(control) is { RaisesSelection: { } asked } instance)
        {
            raises = asked;
            // For this change only: a handler's own assignment of the index is one like any other.
            instance.RaisesSelection = null;
        }
        if (raises)
            Selected(control, click);
    }

    // The selected item of a list or a tab control moved, or left with a list's items, which the control found. Its Changed is the
    // selection's: a VB6 form that is not ported hears it as no Change (see ComponentInstance.ChangedBySelection).
    public static void Selected(Control control, bool click = false) => Raise(control, selection: true, click);

    // The Changed of a combo's selected item that left with its items. It is the selection's too; the combo raises its SelectionChanged,
    // which a handler of the Changed can make needless by selecting another item.
    public static void Unselected(Control control) => Raise(control, selection: true, click: false, selectionChanged: false);

    private static void Raise(Control control, bool selection, bool click, bool selectionChanged = true)
    {
        if (IFormFrame.Of(control) is { } frame)
            frame.Inside.Edited(control);
        // Set for this Changed only: one that a handler of it causes says its own.
        var instance = RDFormsControl.GetInstance(control);
        var outer = instance?.ChangedBySelection ?? false;
        if (instance is not null)
            instance.ChangedBySelection = selection;
        try
        {
            RDFormsControl.Raise(control, Events.Changed);
        }
        finally
        {
            if (instance is not null)
                instance.ChangedBySelection = outer;
        }
        if (selection && selectionChanged)
            RDFormsControl.Raise(control, Events.SelectionChanged);
        if (click)
            RDFormsControl.Raise(control, Events.Click);
    }
}
