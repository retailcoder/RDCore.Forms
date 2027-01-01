using System.Globalization;
using System.Runtime.InteropServices;
using RDCore.SDK.Model.Types.Abstract;
using RDCore.SDK.Runtime;

namespace RDCore.Forms.Tests;

/// <summary>
/// Stands for the program that runs a form: .NET's conversions in the culture given, and VB's error numbers. What a program really converts a value to is
/// RDCore's to test.
/// </summary>
internal sealed class TestLetCoercion(CultureInfo culture) : ILetCoercion
{
    public static TestLetCoercion Instance { get; } = new(CultureInfo.InvariantCulture);

    public int LetCoerce(object? value, VBType type, out object? result)
    {
        result = null;
        var number = value switch
        {
            bool truth when type.Name is not ("Boolean" or "String") => truth ? -1 : 0,
            DateTime date when type.Name is not ("Date" or "String") => date.ToOADate(),
            CurrencyWrapper currency => currency.WrappedObject,
            _ => value,
        };
        try
        {
            result = number switch
            {
                DBNull => null,
                null when type.Name == "String" => "",
                _ => type.Name switch
                {
                    "Integer" => Convert.ToInt16(number, culture),
                    "Long" => Convert.ToInt32(number, culture),
                    "Single" => Convert.ToSingle(number, culture) is var single && float.IsFinite(single) ? single : throw new OverflowException(),
                    "Double" => Convert.ToDouble(number, culture),
                    "Boolean" => Convert.ToBoolean(number, culture),
                    "String" when number is decimal amount => amount.ToString("0.############################", culture),
                    "String" when number is not ErrorWrapper => Convert.ToString(number, culture),
                    _ => throw new InvalidCastException(),
                },
            };
            return number is DBNull ? 94 : 0;
        }
        catch (OverflowException)
        {
            return 6;
        }
        catch (Exception refused) when (refused is FormatException or InvalidCastException)
        {
            return 13;
        }
    }
}
