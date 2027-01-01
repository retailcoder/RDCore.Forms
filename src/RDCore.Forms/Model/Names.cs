namespace RDCore.Forms.Model;

// How the library compares a name that VBA code or a form's file gives, whatever it names: a control, a group, a page, a format. As in VBA, case is not regarded.
internal static class Names
{
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    public static bool Same(string? name, string? other) => Comparer.Equals(name, other);
}
