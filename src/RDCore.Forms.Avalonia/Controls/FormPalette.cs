using Avalonia.Media;
using Avalonia.Styling;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

/// <summary>
/// The colours a form's <see cref="SystemColor"/> entries are drawn in.
/// </summary>
/// <remarks>
/// The light palette is Windows 11's default, as <c>GetSysColor</c> reads it with the default theme, on every platform, so a form
/// looks the same wherever it runs. <c>GetSysColor</c> gives the same colours in Windows' dark mode, so the dark palette is WinUI 3's
/// dark theme instead: each system colour is the colour of the resource that plays its part there, drawn over the dark background
/// where the resource is translucent. The accent, <c>Highlight</c>, is the same in both.
/// </remarks>
public static class FormPalette
{
    /// <summary>
    /// The colour a form colour is drawn in, with the light palette.
    /// </summary>
    /// <param name="color">The form colour, an RGB colour or a system colour.</param>
    /// <returns>The colour, opaque.</returns>
    public static Color ToColor(FormColor color) => ToColor(color, ThemeVariant.Light);

    /// <summary>
    /// The colour a form colour is drawn in under a theme variant.
    /// </summary>
    /// <param name="color">The form colour, an RGB colour or a system colour.</param>
    /// <param name="variant">
    /// The theme variant. <see cref="ThemeVariant.Dark"/>, or a variant that inherits it, draws a system colour in the dark palette, the
    /// colours of Windows' dark theme as WinUI 3 gives them; any other variant, or none, draws it in the light palette.
    /// </param>
    /// <returns>The colour, opaque. An RGB colour is the same under every variant.</returns>
    public static Color ToColor(FormColor color, ThemeVariant? variant)
    {
        if (color.SystemColor is { } system)
        {
            var rgb = SystemPalette.Of(system, IsDark(variant));
            return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
        return Color.FromRgb(color.Red, color.Green, color.Blue);
    }

    /// <summary>
    /// A brush that paints a form colour, with the light palette.
    /// </summary>
    /// <param name="color">The form colour.</param>
    /// <returns>A solid brush of <see cref="ToColor(FormColor)"/>'s colour.</returns>
    public static IBrush ToBrush(FormColor color) => new SolidColorBrush(ToColor(color));

    /// <summary>
    /// A brush that paints a form colour under a theme variant.
    /// </summary>
    /// <param name="color">The form colour.</param>
    /// <param name="variant">The theme variant, as <see cref="ToColor(FormColor, ThemeVariant?)"/> reads it.</param>
    /// <returns>A solid brush of <see cref="ToColor(FormColor, ThemeVariant?)"/>'s colour.</returns>
    public static IBrush ToBrush(FormColor color, ThemeVariant? variant) => new SolidColorBrush(ToColor(color, variant));

    private static bool IsDark(ThemeVariant? variant)
    {
        for (var step = variant; step is not null; step = step.InheritVariant)
        {
            if (step == ThemeVariant.Dark)
                return true;
        }
        return false;
    }
}
