using System.Windows;
using System.Windows.Controls;

namespace NyaPad.App;

/// <summary>A few choices in one line. When that doesn't fit they get even columns, so none is left alone at the end.</summary>
sealed class Choices : Panel
{
    const double Gap = 6;

    public Choices(IEnumerable<UIElement> items)
    {
        foreach (var i in items) Children.Add(i);
    }

    // Places for the children, and the size of all
    (Rect[] Places, Size Size) Layout(double width)
    {
        var sizes = Children.Cast<UIElement>().Select(c => c.Visibility == Visibility.Collapsed ? default : c.DesiredSize).ToArray();
        var seen = Enumerable.Range(0, sizes.Length).Where(i => sizes[i].Width > 0).ToArray();
        var places = new Rect[sizes.Length];
        if (seen.Length == 0) return (places, default);
        var height = sizes.Max(s => s.Height);
        var line = seen.Sum(i => sizes[i].Width) + Gap * (seen.Length - 1);
        if (line <= width)
        {
            var x = 0.0;
            foreach (var i in seen)
            {
                places[i] = new Rect(x, 0, sizes[i].Width, height);
                x += sizes[i].Width + Gap;
            }
            return (places, new Size(line, height));
        }
        var widest = seen.Max(i => sizes[i].Width);
        var columns = seen.Length;
        while (columns > 1 && (columns * (widest + Gap) - Gap > width || seen.Length % columns != 0)) columns--;
        var part = Math.Min(width, (width - Gap * (columns - 1)) / columns);
        for (var n = 0; n < seen.Length; n++) places[seen[n]] = new Rect(n % columns * (part + Gap), n / columns * (height + Gap), part, height);
        var lines = (seen.Length + columns - 1) / columns;
        return (places, new Size(width, lines * (height + Gap) - Gap));
    }

    protected override Size MeasureOverride(Size room)
    {
        foreach (UIElement c in Children) c.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Layout(room.Width).Size;
    }

    protected override Size ArrangeOverride(Size size)
    {
        var (places, _) = Layout(size.Width);
        for (var i = 0; i < places.Length; i++) Children[i].Arrange(places[i]);
        return size;
    }
}
