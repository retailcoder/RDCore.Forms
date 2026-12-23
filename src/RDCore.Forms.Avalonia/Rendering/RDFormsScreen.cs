using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace RDCore.Forms.Avalonia.Rendering;

/// <summary>
/// The screen a program's forms are shown on.
/// </summary>
public static class RDFormsScreen
{
    /// <summary>
    /// Gets the size of the primary screen in pixels of 1/96 inch, the unit a form's window is placed in: the whole screen, taskbar and menu bar
    /// included, rounded to whole pixels.
    /// </summary>
    /// <returns>The size. A platform that names no primary screen gives the first screen it has.</returns>
    /// <exception cref="InvalidOperationException">The call is not on the UI thread, or the platform has no screen.</exception>
    public static Size Primary()
    {
        Dispatcher.UIThread.VerifyAccess();

        // Avalonia gives the screens through a window only: this one is never shown.
        var window = new Window();
        try
        {
            var screens = window.Screens;
            var screen = screens.Primary ?? screens.All.FirstOrDefault()
                ?? throw new InvalidOperationException("The platform has no screen.");
            return SizeOf(screen.Bounds, screen.Scaling, OperatingSystem.IsMacOS());
        }
        finally
        {
            window.Close();
        }
    }

    // macOS gives the bounds in points, which its windows are placed in: a window's DesktopScaling is 1 there, and its screen's Scaling elsewhere.
    internal static Size SizeOf(PixelRect bounds, double scaling, bool inPoints)
    {
        var divisor = inPoints ? 1 : scaling;
        return new Size(
            Math.Round(bounds.Width / divisor, MidpointRounding.AwayFromZero),
            Math.Round(bounds.Height / divisor, MidpointRounding.AwayFromZero));
    }
}
