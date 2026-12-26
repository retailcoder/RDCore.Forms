using System.Globalization;
using System.Resources;

namespace RDCore.Forms.Model;

// What a designer is told in words, from the resources, in the current UI culture.
internal static class PropertyTexts
{
    // Why a value is refused, by the key of the rule that refuses it.
    internal static readonly ResourceManager Refusals = new("RDCore.Forms.Model.PropertyRefusals", typeof(PropertyTexts).Assembly);

    public static string Refusal(ValueRule rule)
    {
        var message = Refusals.GetString(rule.Key, CultureInfo.CurrentUICulture) ?? rule.Key;

        // A message with nothing to fill in is not a format: VB writes a key as {F2}.
        return rule.Arguments.Length == 0 ? message : string.Format(CultureInfo.CurrentUICulture, message, rule.Arguments);
    }
}

// Why a value is refused: a message's key in PropertyRefusals, and what the message names.
internal sealed record ValueRule(string Key, params object[] Arguments);
