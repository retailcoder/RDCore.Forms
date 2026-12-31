using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Porting;

// MSForms' BorderStyle and SpecialEffect of a control that has both, as the window of a UserForm that is not ported answers them. MSForms has one
// edge: a BorderStyle other than None makes the SpecialEffect flat, and a SpecialEffect other than flat makes the BorderStyle None. RDForms has a
// border, and its look: a 3-D border is a BorderStyle of FixedSingle and an Appearance other than Flat.
internal static class MSFormsEdgeMembers
{
    private static readonly MethodDefinition Border = Property("BorderStyle");

    private static readonly MethodDefinition SpecialEffect = Property("SpecialEffect");

    public static MethodDefinition? Find(TypePort? legacyClass, string member) =>
        legacyClass is { Kind: TypePortKind.Class } port && ComponentClasses.ByTypeName(port.RDFormsName) is { } componentClass
            ? new[] { Border, SpecialEffect }.FirstOrDefault(definition => Has(componentClass, definition)
                && definition.Name.Equals(member, StringComparison.OrdinalIgnoreCase))
            : null;

    public static bool Has(ComponentClass componentClass, MethodDefinition method) =>
        (ReferenceEquals(method, Border) || ReferenceEquals(method, SpecialEffect)) && componentClass.Has(P.BorderStyle) && componentClass.Has(P.Appearance);

    public static int Read(ComponentInstance component, MethodDefinition method)
    {
        var (border, appearance) = (component.Get(P.BorderStyle), component.Get(P.Appearance));
        return ReferenceEquals(method, SpecialEffect)
            ? border == BorderStyle.None ? 0 : MSFormsPortData.ValueOf(appearance)
            : appearance == Appearance.Flat ? (int)border : 0;
    }

    public static void Assign(ComponentInstance component, MethodDefinition method, int value)
    {
        if (ReferenceEquals(method, SpecialEffect))
        {
            if (MSFormsPortData.AppearanceOf(value) is not { } appearance || !P.Appearance.AcceptsOn(component, appearance))
                throw new FormErrorException(FormError.InvalidPropertyValue);
            if (appearance != Appearance.Flat)
                component.Set(P.BorderStyle, BorderStyle.FixedSingle);
            // Flat over a single line keeps the line, and in place of another edge leaves none.
            else if (component.Get(P.Appearance) != Appearance.Flat)
                component.Set(P.BorderStyle, BorderStyle.None);
            component.Set(P.Appearance, appearance);
            return;
        }

        if (!Enum.IsDefined((BorderStyle)value))
            throw new FormErrorException(FormError.InvalidPropertyValue);
        // None under another edge changes nothing, as it is None there.
        if (value == (int)BorderStyle.None && component.Get(P.Appearance) != Appearance.Flat)
            return;
        component.Set(P.BorderStyle, (BorderStyle)value).Set(P.Appearance, Appearance.Flat);
    }

    private static MethodDefinition Property(string name) => new(name) { Value = new MethodParameter(name, "Long") };
}
