using System.Globalization;
using System.Resources;

namespace RDCore.Forms.Design;

// What a designer is told in words, in the current UI culture.
internal static class DesignTexts
{
    internal static readonly ResourceManager Texts = new("RDCore.Forms.Design.DesignTexts", typeof(DesignTexts).Assembly);

    public static string Get(string key) => Texts.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string Format(string key, params object[] arguments) => string.Format(CultureInfo.CurrentUICulture, Get(key), arguments);

    // What the model says is in the current UI culture: a designer's request is answered in its client's.
    public static T In<T>(CultureInfo culture, Func<T> answer)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = culture;
        try
        {
            return answer();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}
