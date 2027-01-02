using System.Windows;
using System.Windows.Controls;

namespace NyaPad.App;

/// <summary>Two parts side by side, or below each other when there is little room.</summary>
sealed class Columns : Panel
{
    const double Gap = 14, Enough = 700;

    public Columns(UIElement left, UIElement right)
    {
        Children.Add(left);
        Children.Add(right);
    }

    double Part(double width) => width >= Enough && Children.Cast<UIElement>().All(c => c.Visibility != Visibility.Collapsed) ? (width - Gap) / 2 : width;

    protected override Size MeasureOverride(Size room)
    {
        foreach (UIElement c in Children) c.Measure(new Size(Part(room.Width), double.PositiveInfinity));
        var heights = Children.Cast<UIElement>().Select(c => c.DesiredSize.Height);
        return new Size(room.Width, room.Width >= Enough ? heights.Max() : heights.Sum());
    }

    protected override Size ArrangeOverride(Size size)
    {
        double x = 0, y = 0, width = Part(size.Width);
        foreach (UIElement c in Children)
        {
            if (c.Visibility == Visibility.Collapsed) continue;
            c.Arrange(new Rect(x, y, width, c.DesiredSize.Height));
            if (size.Width >= Enough) x += width + Gap;
            else y += c.DesiredSize.Height;
        }
        return size;
    }
}
