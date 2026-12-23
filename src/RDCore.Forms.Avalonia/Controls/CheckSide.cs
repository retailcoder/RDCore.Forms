using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using RDCore.Forms.Model;

namespace RDCore.Forms.Avalonia.Controls;

// Puts the box of a Standard CheckBox, or the circle of an OptionButton, on the side its CheckAlign names. The theme's template is a
// Grid of the box's column, then the caption's: for the right side the grid is mirrored, and mirrored back for the left. The whole
// control keeps its pointer, its focus rectangle and its drawing direction. A Graphical one is drawn with a push button's template,
// which has no such Grid, and stays as it is.
internal static class CheckSide
{
    public static void Place(TemplatedControl control, CheckAlign side)
    {
        // The template's own presenter, which holds the caption. None before the template is applied.
        var caption = control.GetVisualDescendants().OfType<ContentPresenter>()
            .FirstOrDefault(part => ReferenceEquals(part.TemplatedParent, control));
        if (caption?.GetVisualParent() is not Grid grid || (Grid.GetColumn(caption) == 0) == (side == CheckAlign.Right))
            return;
        var count = grid.ColumnDefinitions.Count;
        var mirrored = Enumerable.Reverse(grid.ColumnDefinitions).ToList();
        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.AddRange(mirrored);
        foreach (var part in grid.Children)
        {
            Grid.SetColumn(part, count - Grid.GetColumn(part) - Grid.GetColumnSpan(part));
            var margin = part.Margin;
            part.Margin = new Thickness(margin.Right, margin.Top, margin.Left, margin.Bottom);
        }
    }
}
