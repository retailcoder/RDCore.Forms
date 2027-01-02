using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Model;

// The default and the cancel button of a form: which component its DefaultButtonName and CancelButtonName name, and, where a form in the former
// format names none, which CommandButton says so itself.
internal static class DialogButtons
{
    // The button of a name, with its index where it is in a control array: a CommandButton, or a placed UserControl whose DefaultCancel is True.
    public static ComponentInstance? Named(ComponentInstance root, string name) => name.Length == 0 ? null
        : root.Descendants().FirstOrDefault(c => c.Class.Has(P.Default) && string.Equals(c.ToString(), name, StringComparison.OrdinalIgnoreCase));

    // The name of the first CommandButton whose Default or Cancel is True, or "" where none is.
    public static string Flagged(ComponentInstance root, PropertyDefinition<bool> flag) =>
        root.Descendants().FirstOrDefault(c => ReferenceEquals(c.Class, ComponentClasses.CommandButton) && c.Get(flag))?.ToString() ?? "";

    // The button Enter or Esc clicks, by the root's DefaultButtonName or CancelButtonName. A root that has neither, such as an MDIForm, goes by the
    // buttons' Default and Cancel.
    public static ComponentInstance? Of(ComponentInstance root, PropertyDefinition<string> name) => Named(root,
        root.Class.Has(name) ? root.Get(name) : Flagged(root, ReferenceEquals(name, P.DefaultButtonName) ? P.Default : P.Cancel));

    // Whether a control is its form's default button, as a UserControl's Ambient.DisplayAsDefault says it.
    public static bool IsDefault(ComponentInstance control)
    {
        if (!control.Class.Has(P.Default))
            return false;
        var root = control.Root;
        return root.Class.Has(P.DefaultButtonName) && (root.IsSet(P.DefaultButtonName) || root.Format == FormFormat.V2026_1)
            ? ReferenceEquals(Named(root, root.Get(P.DefaultButtonName)), control)
            : control.Get(P.Default);
    }

    // A form has one default and one cancel button at a time, as VB6 has: a button whose Default or Cancel becomes True takes it from the one that had
    // it. Any other property or value does nothing.
    public static void TakeFromTheOthers(ComponentInstance button, PropertyDefinition property, object? value)
    {
        if (value is not true || !(ReferenceEquals(property, P.Default) || ReferenceEquals(property, P.Cancel)))
            return;
        foreach (var other in button.Root.Descendants().Where(c => !ReferenceEquals(c, button) && c.Class.Has(property) && c.GetBoxed(property) is true).ToArray())
            other.Reset(property);
    }

    // A program renamed a control it added: the names the form holds of it follow.
    public static void Renamed(ComponentInstance root, string before, string after)
    {
        foreach (var property in new[] { P.DefaultButtonName, P.CancelButtonName })
        {
            if (root.Class.Has(property) && root.IsSet(property) && string.Equals(root.Stored(property), before, StringComparison.OrdinalIgnoreCase))
                root.Set(property, after);
        }
    }
}
