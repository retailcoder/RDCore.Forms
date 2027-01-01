using System.Runtime.InteropServices;
using RDCore.SDK.Model.Types;
using RDCore.SDK.Model.Types.Abstract;

namespace RDCore.Forms.Model;

// The arguments of a method call, checked as VB6 checks them, and the values a program gives a component's or an item's members, let-coerced to the type the
// member needs by the program's own rules (ComponentInstance.LetCoercion).
internal static class MethodArguments
{
    // One argument per parameter, null where one is left out. Too many is 450 and a required one left out 449.
    internal static FormValue?[] Given(MethodDefinition method, IReadOnlyList<FormValue?> arguments)
    {
        if (arguments.Count > method.Parameters.Count)
            throw new FormErrorException(FormError.WrongNumberOfArguments);
        var given = new FormValue?[method.Parameters.Count];
        for (var i = 0; i < arguments.Count; i++)
            given[i] = arguments[i];
        for (var i = 0; i < method.RequiredCount; i++)
        {
            if (given[i] is null)
                throw new FormErrorException(FormError.ArgumentNotOptional);
        }
        return given;
    }

    // The arguments, where one left out before one given is 448, as VB6's Move 600, , 4800 is, but for ScaleX and ScaleY, each of whose scales has
    // a default of its own.
    internal static FormValue?[] Of(MethodDefinition method, IReadOnlyList<FormValue?> arguments)
    {
        var given = Given(method, arguments);
        if (ReferenceEquals(method, Methods.ScaleX) || ReferenceEquals(method, Methods.ScaleY))
            return given;
        var last = Array.FindLastIndex(given, argument => argument is not null);
        for (var i = 0; i < last; i++)
        {
            if (given[i] is null)
                throw new FormErrorException(FormError.NamedArgumentNotFound);
        }
        return given;
    }

    internal static float Single(ComponentInstance component, FormValue value) => (float)Coerced(component, value, VBSingleType.TypeInfo);

    internal static double Double(ComponentInstance component, FormValue value) => (double)Coerced(component, value, VBDoubleType.TypeInfo);

    // An Integer, for which Null is what the caller says.
    internal static short Integer(ComponentInstance component, FormValue value, FormError ofNull) =>
        value.Kind == FormValueKind.Null ? throw new FormErrorException(ofNull) : (short)Coerced(component, value, VBIntegerType.TypeInfo);

    internal static int Long(ComponentInstance component, FormValue value) => (int)Coerced(component, value, VBLongType.TypeInfo);

    // A Long that a program may leave out.
    internal static int? LongOrNone(ComponentInstance component, FormValue? value) => value is { } given ? Long(component, given) : null;

    internal static bool Boolean(ComponentInstance component, FormValue value) => (bool)Coerced(component, value, VBBooleanType.TypeInfo);

    internal static string String(ComponentInstance component, FormValue value) => (string)Coerced(component, value, VBStringType.TypeInfo);

    // A String that a program may leave out.
    internal static string? StringOrNone(ComponentInstance component, FormValue? value) => value is { } given ? String(component, given) : null;

    // The text a list shows and finds a value by: "" for a value that has none, such as Null, an object or an array, and an Error's as Print writes it.
    internal static string TextOf(ComponentInstance component, FormValue value) => value.Kind switch
    {
        FormValueKind.Null or FormValueKind.Object or FormValueKind.Array => "",
        FormValueKind.Error => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Error {value.AsError()}"),
        _ => String(component, value),
    };

    // An item's picture: the bytes of a picture's file, or Nothing for none. Anything else is 13.
    internal static byte[]? Picture(FormValue value) => value switch
    {
        { Kind: FormValueKind.Object, ClrValue: null } => null,
        { Kind: FormValueKind.Object, ClrValue: byte[] picture } => picture,
        _ => throw new FormErrorException(FormError.TypeMismatch),
    };

    private static object Coerced(ComponentInstance component, FormValue value, VBType type)
    {
        // A String or a Long that is one already needs no program: a designer's list has both.
        if (value.Kind == FormValueKind.String && ReferenceEquals(type, VBStringType.TypeInfo) || value.Kind == FormValueKind.Long && ReferenceEquals(type, VBLongType.TypeInfo))
            return value.ClrValue!;
        // An object's default member is read before the form is given its value: one that is still an object has none.
        if (value.Kind is FormValueKind.Object or FormValueKind.Array)
            throw new FormErrorException(FormError.TypeMismatch);
        var given = value.Kind switch
        {
            FormValueKind.Empty => null,
            FormValueKind.Null => DBNull.Value,
            FormValueKind.Currency => new CurrencyWrapper(value.AsCurrency()),
            FormValueKind.Error => new ErrorWrapper(unchecked((int)0x800A0000) | value.AsError()),
            _ => value.ClrValue,
        };
        return component.LetCoercion.LetCoerce(given, type, out var result) switch
        {
            0 => result!,
            6 => throw new FormErrorException(FormError.Overflow),
            94 => throw new FormErrorException(FormError.InvalidUseOfNull),
            _ => throw new FormErrorException(FormError.TypeMismatch),
        };
    }
}
